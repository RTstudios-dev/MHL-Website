using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace TinyBarnMHL
{
    internal sealed class MHLIceCapSync : MonoBehaviour
    {
        private const string PublicRosterUrl = "https://mhlwebsite.rtstudios.uk/api/mod/public-roster";
        private const string ProtectedRosterUrl = "https://mhlwebsite.rtstudios.uk/api/mod/roster";
        private const string WebsiteDataUrl = "https://mhlwebsite.rtstudios.uk/api/data";
        private const float PhaseCheckIntervalSeconds = 0.5f;
        private const float RefreshCoalesceSeconds = 1f;

        private bool _fetching;
        private bool _successLogged;
        private bool _wasConnectedToServer;
        private bool _initialFetchRequested;
        private bool _teamDirectoryLoaded;
        private bool _refreshQueued;
        private bool _refreshScheduled;
        private bool _applicationLostFocus;
        private bool _incompletePlayerDataRefreshPending;
        private bool _wasInPlay;
        private bool _wasInPeriodBreak;
        private string _activeRefreshPhase;
        private bool _refreshAttemptedInPhase;
        private string _lastAppliedRosterJson;
        private string _pendingRosterJson;
        private float _nextPhaseCheckTime;
        private Action<GoalScored> _goalScoredListener;
        private readonly HashSet<string> _incompletePlayerRefreshRequests =
            new HashSet<string>(StringComparer.Ordinal);

        internal static void RequestPlayerBannerRefresh()
        {
            UnityEngine.Object.FindAnyObjectByType<MHLIceCapSync>()?.RequestRosterRefresh();
        }

        internal static void RequestIncompletePlayerDataRefresh(string steamId)
        {
            if (string.IsNullOrEmpty(steamId) || steamId.Length != 17
                || !ulong.TryParse(steamId, out _)
                || !MyMod.UI.MyModUISettings.MhlClientFeaturesEnabled
                || !MHLRosterData.IsAvailable
                || MHLRosterData.TryGetProfileStats(steamId, out _))
                return;

            MHLIceCapSync sync = UnityEngine.Object.FindAnyObjectByType<MHLIceCapSync>();
            if (sync != null && sync._incompletePlayerRefreshRequests.Add(steamId))
            {
                sync._incompletePlayerDataRefreshPending = true;
                sync.RequestRosterRefresh();
            }
        }

        private void Awake()
        {
            _goalScoredListener = OnGoalScored;
        }

        private void OnEnable()
        {
            if (_goalScoredListener == null)
                _goalScoredListener = OnGoalScored;
            EventManager.Subscribe(_goalScoredListener);
        }

        private void OnDisable()
        {
            if (_goalScoredListener != null)
                EventManager.Unsubscribe(_goalScoredListener);

            _activeRefreshPhase = null;
            _refreshAttemptedInPhase = false;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                _applicationLostFocus = true;
                return;
            }

            if (_applicationLostFocus)
            {
                _applicationLostFocus = false;
                RequestRosterRefresh();
            }
        }

        private void Update()
        {
            if (!MyMod.UI.MyModUISettings.MhlClientFeaturesEnabled)
            {
                _initialFetchRequested = false;
                _refreshQueued = false;
                _activeRefreshPhase = null;
                _refreshAttemptedInPhase = false;
                return;
            }

            bool connectedToServer = MHLScoreboardIntegration.IsActiveNetworkSession();
            if (_wasConnectedToServer && !connectedToServer)
            {
                MHLScoreboardIntegration.RemoveAllBudgetRows();
                _incompletePlayerRefreshRequests.Clear();
                _incompletePlayerDataRefreshPending = false;
            }
            _wasConnectedToServer = connectedToServer;

            if (!_initialFetchRequested)
            {
                _initialFetchRequested = true;
                RequestRosterRefresh();
            }

            if (Time.unscaledTime >= _nextPhaseCheckTime)
            {
                _nextPhaseCheckTime = Time.unscaledTime + PhaseCheckIntervalSeconds;
                CheckForPeriodBreak();
                UpdateRefreshWindow();
            }
        }

        private void OnGoalScored(GoalScored message)
        {
            RequestRosterRefresh();
        }

        private void CheckForPeriodBreak()
        {
            var gameManager = MHLGameApi.GameManager;
            if (gameManager == null)
            {
                _wasInPlay = false;
                _wasInPeriodBreak = false;
                return;
            }

            string phase = gameManager.Phase.ToString();
            bool isPlaying = string.Equals(phase, "Play", StringComparison.OrdinalIgnoreCase);
            bool isPeriodBreak = IsPeriodBreakPhase(phase);
            bool leftPlayForStoppage = _wasInPlay
                && !isPlaying
                && !IsSetupOrFinishedPhase(phase);

            if ((isPeriodBreak && !_wasInPeriodBreak) || leftPlayForStoppage)
                RequestRosterRefresh();

            _wasInPlay = isPlaying;
            _wasInPeriodBreak = isPeriodBreak;
        }

        private static bool IsPeriodBreakPhase(string phase)
        {
            return phase.IndexOf("intermission", StringComparison.OrdinalIgnoreCase) >= 0
                || phase.IndexOf("periodbreak", StringComparison.OrdinalIgnoreCase) >= 0
                || phase.IndexOf("betweenperiod", StringComparison.OrdinalIgnoreCase) >= 0
                || phase.IndexOf("periodend", StringComparison.OrdinalIgnoreCase) >= 0
                || phase.IndexOf("endofperiod", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsSetupOrFinishedPhase(string phase)
        {
            return string.Equals(phase, "None", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phase, "Warmup", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phase, "PreGame", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phase, "GameOver", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phase, "PostGame", StringComparison.OrdinalIgnoreCase);
        }

        private void RequestRosterRefresh()
        {
            if (!MyMod.UI.MyModUISettings.MhlClientFeaturesEnabled)
                return;

            string phase = GetCurrentPhase();
            if (IsRosterRefreshPhase(phase)
                && string.Equals(_activeRefreshPhase, phase, StringComparison.OrdinalIgnoreCase)
                && _refreshAttemptedInPhase)
                return;

            _refreshQueued = true;
        }

        private void UpdateRefreshWindow()
        {
            string phase = GetCurrentPhase();
            if (!IsRosterRefreshPhase(phase))
            {
                _activeRefreshPhase = null;
                _refreshAttemptedInPhase = false;
                return;
            }

            if (!string.Equals(_activeRefreshPhase, phase, StringComparison.OrdinalIgnoreCase))
            {
                _activeRefreshPhase = phase;
                _refreshAttemptedInPhase = _fetching || _refreshScheduled;
                if (!_refreshAttemptedInPhase)
                    _refreshQueued = true;
            }

            if (_pendingRosterJson != null && !_fetching)
            {
                string pendingJson = _pendingRosterJson;
                _pendingRosterJson = null;
                _refreshQueued = false;
                _refreshAttemptedInPhase = true;
                if (TryApplyRoster(pendingJson, out string error))
                    StartCoroutine(FetchWebsiteTeamDirectory());
                else
                    Debug.LogWarning("[MHL] Rejected queued roster response: " + error);
                return;
            }

            if (!_refreshQueued || _refreshAttemptedInPhase || _fetching || _refreshScheduled)
                return;

            _refreshQueued = false;
            _refreshAttemptedInPhase = true;
            _refreshScheduled = true;
            StartCoroutine(FetchRosterAfterCoalesce());
        }

        private static string GetCurrentPhase()
        {
            var gameManager = MHLGameApi.GameManager;
            return gameManager != null ? gameManager.Phase.ToString() : string.Empty;
        }

        internal static bool IsLeaderboardRefreshPhase()
        {
            return IsRosterRefreshPhase(GetCurrentPhase());
        }

        private static bool IsRosterRefreshPhase(string phase)
        {
            return string.Equals(phase, "None", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phase, "Warmup", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phase, "PreGame", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phase, "GameOver", StringComparison.OrdinalIgnoreCase)
                || string.Equals(phase, "PostGame", StringComparison.OrdinalIgnoreCase)
                || phase.IndexOf("replay", StringComparison.OrdinalIgnoreCase) >= 0
                || IsPeriodBreakPhase(phase);
        }

        private IEnumerator FetchRosterAfterCoalesce()
        {
            yield return new WaitForSecondsRealtime(RefreshCoalesceSeconds);
            _refreshScheduled = false;
            if (!MyMod.UI.MyModUISettings.MhlClientFeaturesEnabled)
                yield break;

            if (!IsRosterRefreshPhase(GetCurrentPhase()))
            {
                _refreshQueued = true;
                yield break;
            }

            yield return FetchRoster();
        }

        private IEnumerator FetchRoster()
        {
            _fetching = true;
            try
            {
                string publicFailure;
                using (var request = UnityWebRequest.Get(PublicRosterUrl))
                {
                    request.timeout = 15;
                    request.SetRequestHeader("Cache-Control", "no-cache");
                    request.SetRequestHeader("Pragma", "no-cache");
                    yield return request.SendWebRequest();

                    if (request.result == UnityWebRequest.Result.Success && request.responseCode == 200)
                    {
                        string rosterJson = request.downloadHandler.text;
                        if (!IsRosterRefreshPhase(GetCurrentPhase()))
                        {
                            _pendingRosterJson = rosterJson;
                            _refreshQueued = true;
                            yield break;
                        }

                        if (TryApplyRoster(rosterJson, out string error))
                        {
                            yield return FetchWebsiteTeamDirectory();
                            yield break;
                        }

                        Debug.LogWarning("[MHL] Rejected public roster response: " + error);
                        yield break;
                    }

                    publicFailure = "HTTP " + request.responseCode + ": " + request.error;
                }

                if (!IsRosterRefreshPhase(GetCurrentPhase()))
                {
                    _refreshQueued = true;
                    yield break;
                }

                string apiKey = MHLIntegrationSettings.CanEditApiKey
                    ? MHLIntegrationSettings.ApiKey
                    : string.Empty;
                if (string.IsNullOrEmpty(apiKey))
                {
                    Debug.LogWarning("[MHL] Public roster request failed (" + publicFailure
                        + "). The public roster endpoint may not be deployed yet.");
                    yield break;
                }

                using (var request = UnityWebRequest.Get(ProtectedRosterUrl))
                {
                    request.timeout = 15;
                    request.SetRequestHeader("Cache-Control", "no-cache");
                    request.SetRequestHeader("Pragma", "no-cache");
                    request.SetRequestHeader("Authorization", "Bearer " + apiKey);
                    yield return request.SendWebRequest();

                    if (request.result != UnityWebRequest.Result.Success || request.responseCode != 200)
                    {
                        Debug.LogWarning("[MHL] Public roster request failed (" + publicFailure
                            + "); private fallback failed (HTTP " + request.responseCode + "): " + request.error);
                        yield break;
                    }

                    string rosterJson = request.downloadHandler.text;
                    if (!IsRosterRefreshPhase(GetCurrentPhase()))
                    {
                        _pendingRosterJson = rosterJson;
                        _refreshQueued = true;
                        yield break;
                    }

                    if (!TryApplyRoster(rosterJson, out string error))
                    {
                        Debug.LogWarning("[MHL] Rejected private roster response: " + error);
                        yield break;
                    }

                    yield return FetchWebsiteTeamDirectory();
                }

            }
            finally
            {
                _fetching = false;
                if (_refreshQueued)
                {
                    _refreshQueued = false;
                    RequestRosterRefresh();
                }
            }
        }

        private IEnumerator FetchWebsiteTeamDirectory()
        {
            if (_teamDirectoryLoaded)
                yield break;

            using (var request = UnityWebRequest.Get(WebsiteDataUrl))
            {
                request.timeout = 15;
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success || request.responseCode != 200)
                {
                    Debug.LogWarning("[MHL] Could not load website teams for scoreboard branding (HTTP "
                        + request.responseCode + "): " + request.error);
                    yield break;
                }

                if (!MHLWebsiteTeamDirectory.TryApply(request.downloadHandler.text, out string error))
                {
                    Debug.LogWarning("[MHL] Rejected website team directory response: " + error);
                    yield break;
                }
            }

            _teamDirectoryLoaded = true;
            MHLTopScoreboardStyle.RefreshAll();
        }

        private bool TryApplyRoster(string json, out string error)
        {
            using (MHLPerformanceDiagnostics.Measure(MHLPerformanceMetric.RosterApply))
                return TryApplyRosterCore(json, out error);
        }

        private bool TryApplyRosterCore(string json, out string error)
        {
            if (string.Equals(json, _lastAppliedRosterJson, StringComparison.Ordinal))
            {
                error = null;
                if (_incompletePlayerDataRefreshPending)
                    RefreshIncompletePlayerViews();
                return true;
            }

            MHLRosterSnapshot snapshot;
            try
            {
                snapshot = JsonConvert.DeserializeObject<MHLRosterSnapshot>(json);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }

            if (!MHLRosterData.TryApply(snapshot, out error))
                return false;

            _lastAppliedRosterJson = json;
            _incompletePlayerRefreshRequests.RemoveWhere(steamId =>
                MHLRosterData.TryGetProfileStats(steamId, out _));
            bool refreshIncompleteViews = _incompletePlayerDataRefreshPending;
            _incompletePlayerDataRefreshPending = false;
            MHLScoreboardIntegration.RefreshAll(refreshIncompleteViews);
            MHLTopScoreboardStyle.RefreshAll();
            MyMod.UI.MyModUI.Instance?.RefreshPlayerBanners(refreshIncompleteViews);
            if (!_successLogged)
            {
                Debug.Log("[MHL] Roster loaded (" + MHLRosterData.PlayerCount + " linked players).");
                _successLogged = true;
            }

            return true;
        }

        private void RefreshIncompletePlayerViews()
        {
            _incompletePlayerDataRefreshPending = false;
            MHLScoreboardIntegration.RefreshAll(true);
            MyMod.UI.MyModUI.Instance?.RefreshPlayerBanners(true);
        }
    }
}
