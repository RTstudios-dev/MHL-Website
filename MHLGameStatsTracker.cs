using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using HarmonyLib;
using Newtonsoft.Json;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Networking;

namespace TinyBarnMHL
{
    [HarmonyPatch(typeof(GameManager), "Server_NotifyGoalScoredRpc")]
    internal static class MHLGameStatsGoalPatch
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(MethodBase __originalMethod, object[] __args)
        {
            MHLGameStatsTracker.Instance?.RecordGoalEvent(__originalMethod, __args);
        }
    }

    [HarmonyPatch(typeof(GameManager), "Server_SetGameState")]
    internal static class MHLGameStatsGameOverPatch
    {
        private static void Postfix(GameManager __instance)
        {
            MHLGameStatsTracker.Instance?.RecordGameResult(__instance);
        }
    }

    [Serializable]
    internal sealed class MHLGameStatsReport
    {
        public string gameId;
        public string playedAt;
        public string target = "pug";
        public bool completed;
        public int blueScore = -1;
        public int redScore = -1;
        public MHLGameStatsParticipant[] players = new MHLGameStatsParticipant[0];
        public MHLGameStatsEvent[] events;
    }

    [Serializable]
    internal sealed class MHLGameStatsParticipant
    {
        public string steamId;
        public string team;
        public string name;
    }

    [Serializable]
    internal sealed class MHLGameStatsOutbox
    {
        public MHLGameStatsReport[] reports;
    }

    [Serializable]
    internal sealed class MHLGameStatsEvent
    {
        public string eventId;
        public string type;
        public string scorerSteamId;
        public string assist1SteamId;
        public string assist2SteamId;
        public bool volleyGoal;
        public bool gameWinningGoal;
        public string steamId;
        public string stat;
        public int count;
        public int savePercentageBasisPoints = -1;
        public int goalsScored;
        public int assists;
        public int gameWinningGoals;
        public int savesInGame;
        public int shotsInGame;
        public int goalsAgainst = -1;
        public int blockedShots = -1;
        public int hits = -1;
        public int takeaways = -1;
        public int giveaways = -1;
        public int faceoffs = -1;
        public double timeOnIce = -1;
        public double distanceSkated = -1;
        public string role;
    }

    internal sealed class MHLGameStatsPostGameSummary
    {
        internal readonly Dictionary<string, double> StatValues =
            new Dictionary<string, double>(StringComparer.Ordinal);
        internal readonly Dictionary<string, double> StatXpValues =
            new Dictionary<string, double>(StringComparer.Ordinal);
        internal bool HasTrackedGameStats;
        internal bool HasScoreboardStats;
        internal bool StatXpEligible;
        internal int SavePercentageBasisPoints = -1;
    }

    internal sealed class MHLGameStatsTracker : MonoBehaviour
    {
        private struct NativeMetricDefinition
        {
            internal string Name;
            internal string[] MemberNames;

            internal NativeMetricDefinition(string name, params string[] memberNames)
            {
                Name = name;
                MemberNames = memberNames;
            }
        }

        private struct SavePercentageStats
        {
            internal int Saves;
            internal int Shots;
        }

        private const string StatsTypeName = "StatsTooltip.Stats";
        private const string StatsAssemblyName = "StatsTooltip";
        private const string StatsUrl = "https://mhlwebsite.rtstudios.uk/api/mod/stats";
        private const string OutboxDirectoryName = "MHL Stats";
        private const string OutboxFileName = "MHLGameStatsPending.json";
        private const int MaxOutboxBytes = 2 * 1024 * 1024;
        private const int MinPlayersForTracking = 6;
        private const float RoleCaptureDelaySeconds = 120f;
        private const float RetrySeconds = 20f;
        private const float ReportFlushSeconds = 5f;
        private const float StatsCaptureSeconds = 2f;
        private static readonly NativeMetricDefinition[] NativeMetricDefinitions =
        {
            new NativeMetricDefinition("blockedShots", "blockedShots", "shotsBlocked", "blocks"),
            new NativeMetricDefinition("hits", "hits"),
            new NativeMetricDefinition("takeaways", "takeaways"),
            new NativeMetricDefinition("giveaways", "giveaways"),
            new NativeMetricDefinition("faceoffs", "faceoffs", "faceoffsWon", "faceoffWins"),
            new NativeMetricDefinition("timeOnIce", "timeOnIce", "timeOnIceSeconds"),
            new NativeMetricDefinition("distanceSkated", "distanceSkated", "distance"),
        };
        private static readonly string[] ShotCounterFieldNames =
        {
            "_shotAttempts", "_shotsAttempted", "_attemptedShots", "_shots", "_shotsTaken",
        };
        private static readonly BindingFlags StaticMembers =
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private static Type _cachedStatsType;
        private static float _nextStatsTypeLookupTime;

        private readonly List<MHLGameStatsEvent> _gameEvents = new List<MHLGameStatsEvent>();
        private readonly Dictionary<string, MHLGameStatsPostGameSummary> _postGameSummaries =
            new Dictionary<string, MHLGameStatsPostGameSummary>(StringComparer.Ordinal);
        private readonly List<MHLGameStatsReport> _pendingReports = new List<MHLGameStatsReport>();
        private readonly Dictionary<string, int> _lastSaveCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _lastStickSaveCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _lastBodySaveCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _lastPassCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _lastShotCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _trackedPlayerNames =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _gameSaveCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _recordedSaveCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _recordedStickSaveCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _recordedBodySaveCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _recordedPassCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _recordedShotCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _statSequences = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, PlayerTeam> _trackedPlayers =
            new Dictionary<string, PlayerTeam>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _gameGoalCounts =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _gameShotCounts =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _scoreboardShotCounts =
            new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, SavePercentageStats> _scoreboardSavePercentageStats =
            new Dictionary<string, SavePercentageStats>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _gameRoles =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly object _outboxWriteLock = new object();

        private string _outboxPath;
        private Task _outboxWriteTask = Task.CompletedTask;
        private Coroutine _sendCoroutine;
        private string _gameId;
        private string _gamePlayedAt;
        private string _statsTarget = "pug";
        private int _goalEventSequence;
        private int _queuedEventCount;
        private float _nextSendTime;
        private float _nextReportFlushTime;
        private float _nextStatsCaptureTime;
        private bool _gameActive;
        private bool _gameCompleted;
        private int _gameBlueScore = -1;
        private int _gameRedScore = -1;
        private bool _outboxLoadFailed;
        private bool _loggedOutboxPath;
        private bool _warnedStatsApiMismatch;
        private bool _warnedMissingApiKey;
        private bool _trackingEligibilityCheckedForGame;
        private bool _gameOverHandled;
        private bool _gamePhaseActive;
        private bool _rolesCaptured;
        private float _gameStartedAt;
        private float _nextScoreboardStatsRefreshTime;

        internal static MHLGameStatsTracker Instance { get; private set; }

        internal static bool TryGetScoreboardStats(
            string steamId, out int shots, out int savePercentageBasisPoints)
        {
            shots = -1;
            savePercentageBasisPoints = -1;
            if (string.IsNullOrEmpty(steamId) || Instance == null)
                return false;

            Instance.RefreshScoreboardStatsCache();
            bool available = false;
            if (Instance._scoreboardShotCounts.TryGetValue(steamId, out int shotCount))
            {
                shots = Math.Max(0, shotCount);
                available = true;
            }

            if (Instance._scoreboardSavePercentageStats.TryGetValue(
                steamId, out SavePercentageStats saveStats))
            {
                available = true;
                if (saveStats.Shots > 0)
                {
                    savePercentageBasisPoints = (int)Math.Round(
                        (double)saveStats.Saves * 10000 / saveStats.Shots);
                    savePercentageBasisPoints = Math.Min(10000, Math.Max(0, savePercentageBasisPoints));
                }
            }

            return available;
        }

        internal static MHLGameStatsPostGameSummary GetPostGameSummary(string steamId)
        {
            if (string.IsNullOrEmpty(steamId))
                return new MHLGameStatsPostGameSummary();

            MHLGameStatsPostGameSummary summary = null;
            if (Instance != null)
                Instance._postGameSummaries.TryGetValue(steamId, out summary);
            if (summary == null)
                summary = new MHLGameStatsPostGameSummary();

            if (Instance != null && TryGetScoreboardStats(
                steamId, out int shots, out int savePercentageBasisPoints))
            {
                if (shots >= 0)
                    summary.StatValues["shots"] = shots;
                if (savePercentageBasisPoints >= 0)
                    summary.StatValues["savePercentage"] = savePercentageBasisPoints / 100d;
                summary.HasScoreboardStats = true;
            }
            return summary;
        }

        private void RefreshScoreboardStatsCache()
        {
            if (Time.unscaledTime < _nextScoreboardStatsRefreshTime)
                return;

            _nextScoreboardStatsRefreshTime = Time.unscaledTime + 1f;
            _scoreboardShotCounts.Clear();
            _scoreboardSavePercentageStats.Clear();

            foreach (KeyValuePair<string, int> entry in ReadShotAttemptCounts())
                _scoreboardShotCounts[entry.Key] = entry.Value;
            foreach (KeyValuePair<string, SavePercentageStats> entry in ReadSavePercentageStats())
                _scoreboardSavePercentageStats[entry.Key] = entry.Value;
        }

        private void Awake()
        {
            Instance = this;
            string gameDirectory = Path.GetDirectoryName(Application.dataPath);
            _outboxPath = Path.Combine(gameDirectory, OutboxDirectoryName, OutboxFileName);
            LoadOutbox();
        }

        private void Update()
        {
            using (MHLPerformanceDiagnostics.Measure(MHLPerformanceMetric.StatsTrackerUpdate))
                UpdateCore();
        }

        private void UpdateCore()
        {
            UpdateGameSession();
            TrySendReport();
        }

        private void OnDisable()
        {
            EndGameSession();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        internal void RecordGoalEvent(MethodBase originalMethod, object[] arguments)
        {
            var gameManager = MHLGameApi.GameManager;
            if (!IsServer() || gameManager == null || !IsGameStarted(gameManager.Phase)
                || !MatchStartVoteManager.CanTrackStats)
                return;

            if (!_gameActive)
            {
                if (!CanStartTracking())
                    return;

                BeginGameSession();
                CaptureTrackedPlayers();
            }

            _gameOverHandled = false;
            string scorer = ReadGoalParticipantSteamId(
                originalMethod, arguments, "goalPlayerNetworkObjectReference", 1);
            if (!IsSteamId(scorer))
            {
                WarnStatsApiMismatch("The game's goal event did not expose a readable scorer.");
                return;
            }

            string primaryAssist = ReadGoalParticipantSteamId(
                originalMethod, arguments, "assistPlayerNetworkObjectReference", 2);
            string secondaryAssist = ReadGoalParticipantSteamId(
                originalMethod, arguments, "secondAssistPlayerNetworkObjectReference", 3);
            _goalEventSequence++;
            IncrementGameGoalCount(scorer);
            _gameEvents.Add(new MHLGameStatsEvent
            {
                eventId = _gameId + ":goal:" + _goalEventSequence,
                type = "goal",
                scorerSteamId = scorer,
                assist1SteamId = IsSteamId(primaryAssist) ? primaryAssist : string.Empty,
                assist2SteamId = IsSteamId(secondaryAssist) ? secondaryAssist : string.Empty,
                volleyGoal = false,
            });
            PersistOutbox();
        }

        private void UpdateGameSession()
        {
            var gameManager = MHLGameApi.GameManager;
            bool gameStarted = gameManager != null && IsGameStarted(gameManager.Phase);
            if (gameStarted && !_gamePhaseActive)
            {
                _gameStartedAt = Time.unscaledTime;
                _gamePlayedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                _gamePhaseActive = true;
            }
            else if (!gameStarted)
            {
                _gamePhaseActive = false;
                _trackingEligibilityCheckedForGame = false;
            }

            if (!IsServer() || !MatchStartVoteManager.CanTrackStats)
            {
                EndGameSession();
                return;
            }

            if (!gameStarted)
            {
                if (gameManager != null && gameManager.Phase == GamePhase.GameOver)
                    RecordGameResult(gameManager);
                else
                    EndGameSession();
                return;
            }

            _gameOverHandled = false;
            if (!_gameActive)
            {
                if (_trackingEligibilityCheckedForGame)
                    return;
                _trackingEligibilityCheckedForGame = true;
                if (!CanStartTracking())
                    return;

                BeginGameSession();
                CaptureTrackedPlayers();
            }

            if (!_rolesCaptured && Time.unscaledTime >= _gameStartedAt + RoleCaptureDelaySeconds)
            {
                CapturePlayerRoles();
                _rolesCaptured = true;
            }

            if (Time.unscaledTime >= _nextStatsCaptureTime)
            {
                CaptureTrackedPlayers();
                CaptureStatCounterEvents();
                _nextStatsCaptureTime = Time.unscaledTime + StatsCaptureSeconds;
            }
        }

        private static bool IsGameStarted(GamePhase phase)
        {
            return phase != GamePhase.None
                && phase != GamePhase.Warmup
                && phase != GamePhase.PreGame
                && phase != GamePhase.GameOver
                && phase != GamePhase.PostGame;
        }

        private bool CanStartTracking()
        {
            var gameManager = MHLGameApi.GameManager;
            return IsServer()
                && MatchStartVoteManager.CanTrackStats
                && gameManager != null
                && IsGameStarted(gameManager.Phase)
                && PlayerCountIsEligible();
        }

        private static bool IsServer()
        {
            var networkManager = NetworkManager.Singleton;
            return networkManager != null && networkManager.IsServer;
        }

        private static bool PlayerCountIsEligible()
        {
            var playerManager = MHLGameApi.Players;
            var players = playerManager != null ? playerManager.GetPlayers() : null;
            return players != null && players.Count >= MinPlayersForTracking;
        }

        private void BeginGameSession()
        {
            if (!_gamePhaseActive)
            {
                _gameStartedAt = Time.unscaledTime;
                _gamePhaseActive = true;
            }
            if (string.IsNullOrEmpty(_gamePlayedAt))
            {
                var gameManager = MHLGameApi.GameManager;
                if (gameManager != null && IsGameStarted(gameManager.Phase))
                    _gamePlayedAt = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            }

            _gameActive = true;
            _gameCompleted = false;
            _gameBlueScore = -1;
            _gameRedScore = -1;
            _gameId = Guid.NewGuid().ToString("N");
            _statsTarget = MatchStartVoteManager.StatsTarget;
            _gameEvents.Clear();
            _postGameSummaries.Clear();
            _statSequences.Clear();
            _trackedPlayers.Clear();
            _trackedPlayerNames.Clear();
            _lastSaveCounts.Clear();
            _lastStickSaveCounts.Clear();
            _lastBodySaveCounts.Clear();
            _lastPassCounts.Clear();
            _lastShotCounts.Clear();
            _gameSaveCounts.Clear();
            _gameGoalCounts.Clear();
            _gameShotCounts.Clear();
            _gameRoles.Clear();
            _recordedSaveCounts.Clear();
            _recordedStickSaveCounts.Clear();
            _recordedBodySaveCounts.Clear();
            _recordedPassCounts.Clear();
            _recordedShotCounts.Clear();
            CopyCounterSnapshot(ReadSaveCounts(), _lastSaveCounts);
            CopyCounterSnapshot(ReadIntegerStats("_stickSaves"), _lastStickSaveCounts);
            CopyCounterSnapshot(ReadIntegerStats("_bodySaves"), _lastBodySaveCounts);
            CopyCounterSnapshot(ReadPassCounts(), _lastPassCounts);
            CopyCounterSnapshot(ReadShotAttemptCounts(), _lastShotCounts);
            _rolesCaptured = false;
            _queuedEventCount = 0;
            _nextReportFlushTime = Time.unscaledTime + ReportFlushSeconds;
            _nextStatsCaptureTime = Time.unscaledTime + StatsCaptureSeconds;
        }

        internal void RecordGameResult(GameManager gameManager)
        {
            if (gameManager == null || gameManager.Phase != GamePhase.GameOver || _gameOverHandled)
                return;

            _gameOverHandled = true;
            if (!IsServer())
            {
                EndGameSession();
                return;
            }

            if (!_gameActive)
            {
                if (!PlayerCountIsEligible()
                    || !MatchStartVoteManager.CanTrackStats)
                    return;
                BeginGameSession();
            }

            CaptureTrackedPlayers();
            CaptureStatCounterEvents();
            _gameCompleted = true;
            _gameBlueScore = gameManager.BlueScore;
            _gameRedScore = gameManager.RedScore;
            MarkGameWinningGoal();

            Dictionary<string, SavePercentageStats> savePercentages = ReadSavePercentageStats();
            foreach (KeyValuePair<string, PlayerTeam> player in _trackedPlayers)
            {
                if (player.Value != PlayerTeam.Blue && player.Value != PlayerTeam.Red)
                    continue;

                int savePercentageBasisPoints = -1;
                SavePercentageStats playerSaveStats;
                bool hasSaveStats = savePercentages.TryGetValue(player.Key, out playerSaveStats);
                bool hasNativeSaves = TryGetTrackedPlayerInt(player.Key, out int nativeSaves, "saves");
                bool hasNativeShots = TryGetTrackedPlayerInt(
                    player.Key, out int nativeShots, "shotsOnGoal", "shots_on_goal");
                int savesInGame = hasNativeSaves
                    ? Math.Min(1000, Math.Max(0, nativeSaves))
                    : hasSaveStats
                        ? Math.Min(1000, Math.Max(0, playerSaveStats.Saves))
                        : _gameSaveCounts.TryGetValue(player.Key, out int capturedSaves)
                            ? capturedSaves
                            : 0;
                int shotsInGame = hasNativeShots
                    ? Math.Min(1000, Math.Max(0, nativeShots))
                    : _gameShotCounts.TryGetValue(player.Key, out int capturedShots)
                        ? capturedShots
                        : hasSaveStats
                            ? Math.Min(1000, Math.Max(0, playerSaveStats.Shots))
                            : 0;
                if (hasNativeSaves && hasNativeShots)
                {
                    playerSaveStats = new SavePercentageStats
                    {
                        Saves = nativeSaves,
                        Shots = nativeShots,
                    };
                    hasSaveStats = true;
                }
                if (hasSaveStats && playerSaveStats.Shots > 0)
                {
                    savePercentageBasisPoints = (int)Math.Round(
                        (double)playerSaveStats.Saves * 10000 / playerSaveStats.Shots);
                    savePercentageBasisPoints = Math.Min(10000, Math.Max(0, savePercentageBasisPoints));
                }

                TryGetTrackedPlayerInt(player.Key, out int nativeGoals, "goals");
                TryGetTrackedPlayerInt(player.Key, out int nativeAssists, "assists");
                int gameWinningGoals = 0;
                foreach (MHLGameStatsEvent gameEvent in _gameEvents)
                {
                    if (gameEvent.type == "goal"
                        && gameEvent.gameWinningGoal
                        && string.Equals(gameEvent.scorerSteamId, player.Key, StringComparison.Ordinal))
                    {
                        gameWinningGoals++;
                    }
                }
                _gameEvents.Add(new MHLGameStatsEvent
                {
                    eventId = _gameId + ":game:" + player.Key,
                    type = "game",
                    steamId = player.Key,
                    savePercentageBasisPoints = savePercentageBasisPoints,
                    goalsScored = Math.Max(0, nativeGoals > 0
                        ? nativeGoals
                        : _gameGoalCounts.TryGetValue(player.Key, out int goalsScored) ? goalsScored : 0),
                    assists = Math.Max(0, nativeAssists),
                    gameWinningGoals = gameWinningGoals,
                    savesInGame = savesInGame,
                    shotsInGame = shotsInGame,
                    goalsAgainst = ReadPlayerNativeStat(player.Key, "goalsAgainst", "goals_against"),
                    blockedShots = ReadTrackedNativeMetric(player.Key, "blockedShots"),
                    hits = ReadTrackedNativeMetric(player.Key, "hits"),
                    takeaways = ReadTrackedNativeMetric(player.Key, "takeaways"),
                    giveaways = ReadTrackedNativeMetric(player.Key, "giveaways"),
                    faceoffs = ReadTrackedNativeMetric(player.Key, "faceoffs"),
                    timeOnIce = ReadTrackedNativeMetricValue(player.Key, "timeOnIce"),
                    distanceSkated = ReadTrackedNativeMetricValue(player.Key, "distanceSkated"),
                    role = _gameRoles.TryGetValue(player.Key, out string role)
                        ? role
                        : string.Empty,
                });
            }

            if (gameManager.BlueScore != gameManager.RedScore)
            {
                PlayerTeam winningTeam = gameManager.BlueScore > gameManager.RedScore
                    ? PlayerTeam.Blue
                    : PlayerTeam.Red;
                foreach (KeyValuePair<string, PlayerTeam> player in _trackedPlayers)
                {
                    if (player.Value != PlayerTeam.Blue && player.Value != PlayerTeam.Red)
                        continue;

                    _gameEvents.Add(new MHLGameStatsEvent
                    {
                        eventId = _gameId + ":result:" + player.Key,
                        type = player.Value == winningTeam ? "win" : "loss",
                        steamId = player.Key,
                        count = 1,
                    });
                }
            }

            CachePostGameSummaries();
            EndGameSession();
        }

        private void CachePostGameSummaries()
        {
            _postGameSummaries.Clear();
            foreach (MHLGameStatsEvent gameEvent in _gameEvents)
            {
                if (gameEvent.type != "game")
                    continue;

                var summary = new MHLGameStatsPostGameSummary
                {
                    HasTrackedGameStats = true,
                    StatXpEligible = string.Equals(_statsTarget, "pug", StringComparison.Ordinal),
                    SavePercentageBasisPoints = gameEvent.savePercentageBasisPoints,
                };
                AddPostGameStat(summary, "goals", gameEvent.goalsScored);
                AddPostGameStat(summary, "assists", gameEvent.assists);
                AddPostGameStat(summary, "saves", gameEvent.savesInGame);
                AddPostGameStat(summary, "shots", gameEvent.shotsInGame);
                AddPostGameStat(summary, "points", gameEvent.goalsScored + gameEvent.assists);
                AddPostGameStat(summary, "gamesPlayed", 1);
                if (gameEvent.savePercentageBasisPoints >= 0)
                    AddPostGameStat(summary, "savePercentage", gameEvent.savePercentageBasisPoints / 100d);
                else if (HasConfiguredStatXp("savePercentage"))
                    AddPostGameStat(summary, "savePercentage", 0);
                if (gameEvent.shotsInGame > 0)
                    AddPostGameStat(summary, "goalPercentage",
                        gameEvent.goalsScored * 100d / gameEvent.shotsInGame);
                else if (HasConfiguredStatXp("goalPercentage"))
                    AddPostGameStat(summary, "goalPercentage", 0);

                if (gameEvent.role == "goalie")
                    AddPostGameStat(summary, "goalieGames", 1);
                else if (gameEvent.role == "skater")
                    AddPostGameStat(summary, "skaterGames", 1);
                else
                {
                    AddConfiguredZero(summary, "goalieGames");
                    AddConfiguredZero(summary, "skaterGames");
                }

                AddGameMilestone(summary, "gamesScoredIn", gameEvent.goalsScored >= 1);
                AddGameMilestone(summary, "gamesWith3Goals", gameEvent.goalsScored >= 3);
                AddGameMilestone(summary, "gamesWith5Goals", gameEvent.goalsScored >= 5);
                AddGameMilestone(summary, "gamesWith10Goals", gameEvent.goalsScored >= 10);
                AddGameMilestone(summary, "gamesWith100PercentGoalPercentage",
                    gameEvent.goalsScored >= 2 && gameEvent.shotsInGame == gameEvent.goalsScored);
                AddGameMilestone(summary, "gamesWith100PercentSavePercentage",
                    gameEvent.savePercentageBasisPoints == 10000);
                AddGameMilestone(summary, "gamesWith10Saves", gameEvent.savesInGame >= 10);
                AddGameMilestone(summary, "gamesWith20Saves", gameEvent.savesInGame >= 20);
                AddGameMilestone(summary, "gamesWith30Saves", gameEvent.savesInGame >= 30);
                AddConfiguredZero(summary, "wins");
                AddConfiguredZero(summary, "losses");

                AddOptionalGameStat(summary, "gameWinningGoals", gameEvent.gameWinningGoals);
                AddOptionalGameStat(summary, "goalsAgainst", gameEvent.goalsAgainst);
                AddOptionalGameStat(summary, "blockedShots", gameEvent.blockedShots);
                AddOptionalGameStat(summary, "hits", gameEvent.hits);
                AddOptionalGameStat(summary, "takeaways", gameEvent.takeaways);
                AddOptionalGameStat(summary, "giveaways", gameEvent.giveaways);
                AddOptionalGameStat(summary, "faceoffs", gameEvent.faceoffs);
                AddOptionalGameStat(summary, "timeOnIce", gameEvent.timeOnIce);
                AddOptionalGameStat(summary, "distanceSkated", gameEvent.distanceSkated);

                double volleyGoals = 0;
                double stickSaves = 0;
                double bodySaves = 0;
                double passes = 0;
                bool hasStickSaveEvents = false;
                bool hasBodySaveEvents = false;
                bool hasPassEvents = false;
                foreach (MHLGameStatsEvent statEvent in _gameEvents)
                {
                    if (!string.Equals(statEvent.steamId, gameEvent.steamId, StringComparison.Ordinal))
                    {
                        if (statEvent.type != "goal"
                            || !string.Equals(statEvent.scorerSteamId, gameEvent.steamId, StringComparison.Ordinal))
                            continue;
                    }

                    if (statEvent.type == "goal" && statEvent.volleyGoal
                        && string.Equals(statEvent.scorerSteamId, gameEvent.steamId, StringComparison.Ordinal))
                        volleyGoals++;
                    else if (statEvent.type == "stickSave")
                    {
                        stickSaves += statEvent.count;
                        hasStickSaveEvents = true;
                    }
                    else if (statEvent.type == "bodySave")
                    {
                        bodySaves += statEvent.count;
                        hasBodySaveEvents = true;
                    }
                    else if (statEvent.type == "pass")
                    {
                        passes += statEvent.count;
                        hasPassEvents = true;
                    }
                    else if (statEvent.type == "win")
                        AddPostGameStat(summary, "wins", statEvent.count);
                    else if (statEvent.type == "loss")
                        AddPostGameStat(summary, "losses", statEvent.count);
                }
                AddOptionalGameStat(summary, "volleyGoals", volleyGoals);
                AddOptionalGameStat(summary, "stickSaves", stickSaves, hasStickSaveEvents);
                AddOptionalGameStat(summary, "bodySaves", bodySaves, hasBodySaveEvents);
                AddOptionalGameStat(summary, "passes", passes, hasPassEvents);
                if (summary.StatXpEligible
                    && MHLRosterData.TryCalculateStatXpGains(
                        gameEvent.steamId,
                        summary.StatValues,
                        summary.SavePercentageBasisPoints,
                        out Dictionary<string, double> statXpValues))
                {
                    foreach (KeyValuePair<string, double> statXp in statXpValues)
                        summary.StatXpValues[statXp.Key] = statXp.Value;
                }
                _postGameSummaries[gameEvent.steamId] = summary;
            }
        }

        private static bool HasConfiguredStatXp(string stat)
        {
            return MHLRosterData.GetStatXpRate(stat) > 0;
        }

        private static void AddPostGameStat(
            MHLGameStatsPostGameSummary summary, string stat, double value)
        {
            summary.StatValues[stat] = Math.Max(0, value);
        }

        private static void AddConfiguredZero(MHLGameStatsPostGameSummary summary, string stat)
        {
            if (HasConfiguredStatXp(stat))
                AddPostGameStat(summary, stat, 0);
        }

        private static void AddOptionalGameStat(
            MHLGameStatsPostGameSummary summary, string stat, double value, bool available = true)
        {
            if (available)
                AddPostGameStat(summary, stat, value);
            else
                AddConfiguredZero(summary, stat);
        }

        private static void AddGameMilestone(
            MHLGameStatsPostGameSummary summary, string stat, bool reached)
        {
            if (reached || HasConfiguredStatXp(stat))
                AddPostGameStat(summary, stat, reached ? 1 : 0);
        }

        private void CaptureTrackedPlayers()
        {
            var playerManager = MHLGameApi.Players;
            var players = playerManager != null ? playerManager.GetPlayers() : null;
            if (players == null)
                return;

            foreach (var player in players)
            {
                if (player == null)
                    continue;

                string steamId = MHLGameApi.GetPlayerSteamId(player);
                if (IsSteamId(steamId)
                    && (player.Team == PlayerTeam.Blue || player.Team == PlayerTeam.Red))
                {
                    _trackedPlayers[steamId] = player.Team;
                    string username = MHLGameApi.GetPlayerUsername(player);
                    if (!string.IsNullOrWhiteSpace(username))
                        _trackedPlayerNames[steamId] = username.Trim();
                }
            }
        }

        private void CapturePlayerRoles()
        {
            var playerManager = MHLGameApi.Players;
            var players = playerManager != null ? playerManager.GetPlayers() : null;
            if (players == null)
                return;

            foreach (var player in players)
            {
                if (player == null)
                    continue;

                string steamId = MHLGameApi.GetPlayerSteamId(player);
                if (!IsSteamId(steamId))
                    continue;

                if (player.Role == PlayerRole.Goalie)
                    _gameRoles[steamId] = "goalie";
                else if (player.Role == PlayerRole.Attacker)
                    _gameRoles[steamId] = "skater";
            }
        }

        private void IncrementGameGoalCount(string steamId)
        {
            _gameGoalCounts.TryGetValue(steamId, out int count);
            _gameGoalCounts[steamId] = count + 1;
        }

        private void MarkGameWinningGoal()
        {
            if (_gameBlueScore == _gameRedScore)
                return;

            PlayerTeam winningTeam = _gameBlueScore > _gameRedScore
                ? PlayerTeam.Blue
                : PlayerTeam.Red;
            int goalThreshold = Math.Min(_gameBlueScore, _gameRedScore) + 1;
            int winningTeamGoals = 0;
            foreach (MHLGameStatsEvent gameEvent in _gameEvents)
            {
                if (gameEvent.type != "goal"
                    || !_trackedPlayers.TryGetValue(gameEvent.scorerSteamId, out PlayerTeam scorerTeam)
                    || scorerTeam != winningTeam)
                {
                    continue;
                }

                winningTeamGoals++;
                if (winningTeamGoals == goalThreshold)
                {
                    gameEvent.gameWinningGoal = true;
                    return;
                }
            }
        }

        private void CaptureStatCounterEvents()
        {
            if (!_gameActive || !IsServer())
                return;

            CaptureCounterDeltas("save", ReadSaveCounts(), _lastSaveCounts, _recordedSaveCounts);
            CaptureCounterDeltas("stickSave", ReadIntegerStats("_stickSaves"), _lastStickSaveCounts, _recordedStickSaveCounts);
            CaptureCounterDeltas("bodySave", ReadIntegerStats("_bodySaves"), _lastBodySaveCounts, _recordedBodySaveCounts);
            CaptureCounterDeltas("pass", ReadPassCounts(), _lastPassCounts, _recordedPassCounts);
            CaptureCounterDeltas("shots", ReadShotAttemptCounts(), _lastShotCounts, _recordedShotCounts);
        }

        private void CaptureCounterDeltas(
            string eventType,
            Dictionary<string, int> currentCounts,
            Dictionary<string, int> previousCounts,
            Dictionary<string, int> recordedCounts)
        {
            foreach (KeyValuePair<string, int> current in currentCounts)
            {
                if (!IsSteamId(current.Key) || current.Value < 0)
                    continue;

                previousCounts.TryGetValue(current.Key, out int previous);
                if (current.Value > previous)
                {
                    int increase = current.Value - previous;
                    AppendCounterEvents(eventType, eventType, current.Key, increase);
                    if (eventType == "shots")
                    {
                        _gameShotCounts.TryGetValue(current.Key, out int gameShots);
                        _gameShotCounts[current.Key] = gameShots + increase;
                    }
                    else if (eventType == "save")
                    {
                        _gameSaveCounts.TryGetValue(current.Key, out int gameSaves);
                        _gameSaveCounts[current.Key] = gameSaves + increase;
                    }
                    recordedCounts.TryGetValue(current.Key, out int recorded);
                    recordedCounts[current.Key] = recorded + increase;
                }
                else if (current.Value < previous)
                {
                    recordedCounts.TryGetValue(current.Key, out int recorded);
                    int decrease = Math.Min(previous - current.Value, recorded);
                    if (decrease > 0)
                    {
                        AppendCounterEvents("statAdjustment", eventType, current.Key, decrease);
                        if (eventType == "shots")
                        {
                            _gameShotCounts.TryGetValue(current.Key, out int gameShots);
                            _gameShotCounts[current.Key] = Math.Max(0, gameShots - decrease);
                        }
                        else if (eventType == "save")
                        {
                            _gameSaveCounts.TryGetValue(current.Key, out int gameSaves);
                            _gameSaveCounts[current.Key] = Math.Max(0, gameSaves - decrease);
                        }
                        recordedCounts[current.Key] = recorded - decrease;
                    }
                }
                previousCounts[current.Key] = current.Value;
            }

            var missingPlayers = new List<string>();
            foreach (string steamId in previousCounts.Keys)
            {
                if (!currentCounts.ContainsKey(steamId))
                    missingPlayers.Add(steamId);
            }

            foreach (string steamId in missingPlayers)
                previousCounts[steamId] = 0;
        }

        private void AppendCounterEvents(string eventType, string stat, string steamId, int count)
        {
            string sequenceKey = eventType == "statAdjustment"
                ? eventType + ":" + stat + ":" + steamId
                : eventType + ":" + steamId;
            while (count > 0)
            {
                _statSequences.TryGetValue(sequenceKey, out int sequence);
                sequence++;
                _statSequences[sequenceKey] = sequence;
                int eventCount = Math.Min(1000, count);
                _gameEvents.Add(new MHLGameStatsEvent
                {
                    eventId = _gameId + ":" + sequenceKey + ":" + sequence,
                    type = eventType,
                    steamId = steamId,
                    stat = eventType == "statAdjustment" ? stat : null,
                    count = eventCount,
                });
                count -= eventCount;
            }
        }

        private static void CopyCounterSnapshot(
            Dictionary<string, int> source,
            Dictionary<string, int> destination)
        {
            destination.Clear();
            foreach (KeyValuePair<string, int> item in source)
                destination[item.Key] = item.Value;
        }

        private Dictionary<string, int> ReadSaveCounts()
        {
            var counts = ReadNativePlayerCounts("saves");
            foreach (KeyValuePair<string, SavePercentageStats> item in ReadTooltipSavePercentageStats())
            {
                if (!counts.ContainsKey(item.Key))
                    counts[item.Key] = item.Value.Saves;
            }
            return counts;
        }

        private Dictionary<string, int> ReadPassCounts()
        {
            var counts = ReadNativePlayerCounts("passes");
            if (counts.Count == 0)
                counts = ReadIntegerStats("_passes");
            return counts;
        }

        private Dictionary<string, int> ReadNativePlayerCounts(params string[] memberNames)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var players = MHLGameApi.Players.GetPlayers();
            foreach (Player player in players)
            {
                if (player == null)
                    continue;

                string steamId = MHLGameApi.GetPlayerSteamId(player);
                if (IsSteamId(steamId)
                    && MHLGameApi.TryGetPlayerInt(player, out int value, memberNames)
                    && value >= 0)
                {
                    counts[steamId] = value;
                }
            }

            return counts;
        }

        private Dictionary<string, int> ReadIntegerStats(string fieldName)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            object collection = ReadStatsField(fieldName);
            var entries = collection as IEnumerable;
            if (entries == null)
            {
                WarnStatsApiMismatch("The goalie-stats mod " + fieldName + " counter is unavailable.");
                return counts;
            }

            foreach (object entry in entries)
            {
                if (entry == null)
                    continue;

                Type entryType = entry.GetType();
                PropertyInfo keyProperty = entryType.GetProperty("Key");
                PropertyInfo valueProperty = entryType.GetProperty("Value");
                if (keyProperty == null || valueProperty == null)
                    continue;

                string steamId = Convert.ToString(keyProperty.GetValue(entry, null)) ?? string.Empty;
                if (!IsSteamId(steamId))
                    continue;

                counts[steamId] = Convert.ToInt32(valueProperty.GetValue(entry, null));
            }

            return counts;
        }

        private Dictionary<string, int> ReadShotAttemptCounts()
        {
            var nativeCounts = ReadNativePlayerCounts("shotsOnGoal", "shots_on_goal");
            if (nativeCounts.Count > 0)
                return nativeCounts;

            Type statsType = FindStatsType();
            if (statsType != null)
            {
                foreach (string fieldName in ShotCounterFieldNames)
                {
                    if (statsType.GetField(fieldName, StaticMembers) != null)
                        return ReadIntegerStats(fieldName);
                }
            }

            return nativeCounts;
        }

        private Dictionary<string, SavePercentageStats> ReadSavePercentageStats()
        {
            var values = new Dictionary<string, SavePercentageStats>(StringComparer.Ordinal);
            Dictionary<string, int> nativeSaves = ReadNativePlayerCounts("saves");
            Dictionary<string, int> nativeShots = ReadNativePlayerCounts("shotsOnGoal", "shots_on_goal");
            foreach (KeyValuePair<string, int> entry in nativeSaves)
            {
                nativeShots.TryGetValue(entry.Key, out int shots);
                values[entry.Key] = new SavePercentageStats
                {
                    Saves = entry.Value,
                    Shots = shots,
                };
            }

            foreach (KeyValuePair<string, int> entry in nativeShots)
            {
                if (!values.ContainsKey(entry.Key))
                {
                    values[entry.Key] = new SavePercentageStats
                    {
                        Saves = 0,
                        Shots = entry.Value,
                    };
                }
            }

            Dictionary<string, SavePercentageStats> tooltipValues = ReadTooltipSavePercentageStats();
            foreach (KeyValuePair<string, SavePercentageStats> entry in tooltipValues)
            {
                if (!values.ContainsKey(entry.Key))
                    values[entry.Key] = entry.Value;
            }

            return values;
        }

        private Dictionary<string, SavePercentageStats> ReadTooltipSavePercentageStats()
        {
            var values = new Dictionary<string, SavePercentageStats>(StringComparer.Ordinal);
            object collection = ReadStatsField("_savePerc");
            var entries = collection as IEnumerable;
            if (entries == null)
            {
                return values;
            }

            foreach (object entry in entries)
            {
                if (entry == null)
                    continue;

                Type entryType = entry.GetType();
                PropertyInfo keyProperty = entryType.GetProperty("Key");
                PropertyInfo valueProperty = entryType.GetProperty("Value");
                if (keyProperty == null || valueProperty == null)
                    continue;

                string steamId = Convert.ToString(keyProperty.GetValue(entry, null)) ?? string.Empty;
                object pair = valueProperty.GetValue(entry, null);
                if (!IsSteamId(steamId) || pair == null)
                    continue;

                Type pairType = pair.GetType();
                FieldInfo savesField = pairType.GetField("Item1");
                FieldInfo shotsField = pairType.GetField("Item2");
                if (savesField == null || shotsField == null)
                {
                    WarnStatsApiMismatch("The goalie-stats mod save-percentage value format changed.");
                    continue;
                }

                values[steamId] = new SavePercentageStats
                {
                    Saves = Convert.ToInt32(savesField.GetValue(pair)),
                    Shots = Convert.ToInt32(shotsField.GetValue(pair)),
                };
            }

            return values;
        }

        private bool TryGetTrackedPlayerInt(string steamId, out int value, params string[] memberNames)
        {
            Player player = MHLGameApi.Players.GetPlayerBySteamId(steamId);
            return MHLGameApi.TryGetPlayerInt(player, out value, memberNames);
        }

        private int ReadPlayerNativeStat(string steamId, params string[] memberNames)
        {
            return TryGetTrackedPlayerInt(steamId, out int value, memberNames)
                ? Math.Max(0, value)
                : -1;
        }

        private int ReadTrackedNativeMetric(string steamId, string metricName)
        {
            double value = ReadTrackedNativeMetricValue(steamId, metricName);
            if (value < 0 || value > int.MaxValue)
                return -1;
            return (int)Math.Round(value);
        }

        private double ReadTrackedNativeMetricValue(string steamId, string metricName)
        {
            Player player = MHLGameApi.Players.GetPlayerBySteamId(steamId);
            if (player == null)
                return -1;

            foreach (NativeMetricDefinition definition in NativeMetricDefinitions)
            {
                if (!string.Equals(definition.Name, metricName, StringComparison.Ordinal))
                    continue;

                object value = MHLGameApi.ReadPlayerNetworkValue(player, definition.MemberNames);
                if (value == null)
                    return -1;
                double numericValue = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                return numericValue >= 0 ? numericValue : -1;
            }

            return -1;
        }

        private void EndGameSession()
        {
            if (!_gameActive)
                return;

            QueueUnreportedEvents();

            _gameEvents.Clear();
            _statSequences.Clear();
            _trackedPlayers.Clear();
            _trackedPlayerNames.Clear();
            _lastSaveCounts.Clear();
            _lastStickSaveCounts.Clear();
            _lastBodySaveCounts.Clear();
            _lastPassCounts.Clear();
            _lastShotCounts.Clear();
            _recordedSaveCounts.Clear();
            _recordedStickSaveCounts.Clear();
            _recordedBodySaveCounts.Clear();
            _recordedPassCounts.Clear();
            _recordedShotCounts.Clear();
            _gameGoalCounts.Clear();
            _gameShotCounts.Clear();
            _gameSaveCounts.Clear();
            _gameRoles.Clear();
            _gameId = null;
            _gamePlayedAt = null;
            _gameCompleted = false;
            _gameBlueScore = -1;
            _gameRedScore = -1;
            _statsTarget = "pug";
            _queuedEventCount = 0;
            _nextReportFlushTime = 0f;
            _nextStatsCaptureTime = 0f;
            _gameActive = false;
            _rolesCaptured = false;
            PersistOutbox();
        }

        private static Type FindStatsType()
        {
            if (_cachedStatsType != null || Time.unscaledTime < _nextStatsTypeLookupTime)
                return _cachedStatsType;

            _nextStatsTypeLookupTime = Time.unscaledTime + 5f;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!string.Equals(assembly.GetName().Name, StatsAssemblyName, StringComparison.Ordinal))
                    continue;
                _cachedStatsType = assembly.GetType(StatsTypeName, false);
                return _cachedStatsType;
            }
            return null;
        }

        private static string ReadGoalParticipantSteamId(
            MethodBase originalMethod, object[] arguments, string parameterName, int fallbackIndex)
        {
            if (originalMethod == null || arguments == null)
                return string.Empty;

            ParameterInfo[] parameters = originalMethod.GetParameters();
            for (int index = 0; index < parameters.Length && index < arguments.Length; index++)
            {
                if (string.Equals(parameters[index].Name, parameterName, StringComparison.OrdinalIgnoreCase))
                    return ResolveGoalParticipant(arguments[index]);
            }

            return fallbackIndex >= 0 && fallbackIndex < arguments.Length
                ? ResolveGoalParticipant(arguments[fallbackIndex])
                : string.Empty;
        }

        private static string ResolveGoalParticipant(object value)
        {
            if (!(value is NetworkObjectReference networkObjectReference)
                || !networkObjectReference.TryGet(out NetworkObject networkObject, NetworkManager.Singleton)
                || networkObject == null)
            {
                return string.Empty;
            }

            Player player = networkObject.GetComponent<Player>();
            return MHLGameApi.GetPlayerSteamId(player);
        }

        private static object ReadStatsField(string name)
        {
            Type statsType = FindStatsType();
            FieldInfo field = statsType != null ? statsType.GetField(name, StaticMembers) : null;
            return field != null ? field.GetValue(null) : null;
        }

        private void TrySendReport()
        {
            if (_gameActive && Time.unscaledTime >= _nextReportFlushTime)
            {
                QueueUnreportedEvents();
                _nextReportFlushTime = Time.unscaledTime + ReportFlushSeconds;
            }

            if (MHLGameApi.IsLivePlay)
                return;

            if (_sendCoroutine != null || _pendingReports.Count == 0 || Time.unscaledTime < _nextSendTime)
                return;

            string apiKey = MHLIntegrationSettings.ApiKey;
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                if (!_warnedMissingApiKey)
                {
                    Debug.LogWarning("[MHL] Game stats are queued, but the MHL mod API key is not configured.");
                    _warnedMissingApiKey = true;
                }
                _nextSendTime = Time.unscaledTime + RetrySeconds;
                return;
            }

            _sendCoroutine = StartCoroutine(SendReport(_pendingReports[0], apiKey));
        }

        private void QueueUnreportedEvents()
        {
            if (string.IsNullOrEmpty(_gameId) || _gameEvents.Count <= _queuedEventCount)
                return;

            _pendingReports.Add(new MHLGameStatsReport
            {
                gameId = _gameId,
                playedAt = _gamePlayedAt,
                target = _statsTarget,
                completed = _gameCompleted,
                blueScore = _gameBlueScore,
                redScore = _gameRedScore,
                players = GetTrackedParticipants(),
                events = _gameEvents.GetRange(
                    _queuedEventCount, _gameEvents.Count - _queuedEventCount).ToArray(),
            });
            _queuedEventCount = _gameEvents.Count;
            PersistOutbox();
        }

        private System.Collections.IEnumerator SendReport(MHLGameStatsReport report, string apiKey)
        {
            Task<byte[]> serializationTask = Task.Run(
                () => Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(report)));
            while (!serializationTask.IsCompleted)
                yield return null;

            byte[] body;
            try
            {
                body = serializationTask.GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MHL] Could not serialize a game stats batch: " + ex.Message);
                _nextSendTime = Time.unscaledTime + RetrySeconds;
                _sendCoroutine = null;
                yield break;
            }

            using (var request = new UnityWebRequest(StatsUrl, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(body);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 15;
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Authorization", "Bearer " + apiKey);
                yield return request.SendWebRequest();

                string responseBody = request.downloadHandler != null
                    ? request.downloadHandler.text
                    : string.Empty;
                if (request.result == UnityWebRequest.Result.Success && request.responseCode == 200)
                {
                    if (_pendingReports.Count > 0 && _pendingReports[0] == report)
                        _pendingReports.RemoveAt(0);
                    Debug.Log("[MHL] Game stats batch uploaded (" + report.events.Length
                        + " event(s)): " + responseBody);
                    _nextSendTime = Time.unscaledTime;
                    PersistOutbox();
                }
                else
                {
                    Debug.LogWarning("[MHL] Game stats upload failed (HTTP " + request.responseCode
                        + "): " + request.error
                        + (string.IsNullOrEmpty(responseBody) ? string.Empty : " Response: " + responseBody));
                    _nextSendTime = Time.unscaledTime + RetrySeconds;
                }
            }

            _sendCoroutine = null;
        }

        private void LoadOutbox()
        {
            if (!File.Exists(_outboxPath))
                return;

            try
            {
                var outbox = JsonConvert.DeserializeObject<MHLGameStatsOutbox>(
                    File.ReadAllText(_outboxPath, Encoding.UTF8));
                if (outbox == null || outbox.reports == null)
                    throw new InvalidDataException("The pending stats JSON is missing its reports array.");

                foreach (MHLGameStatsReport report in outbox.reports)
                {
                    if (!IsValidReport(report))
                        throw new InvalidDataException("The pending stats JSON contains an invalid report.");
                }

                _pendingReports.AddRange(outbox.reports);
                Debug.Log("[MHL] Loaded " + _pendingReports.Count
                    + " pending stats report(s) from " + _outboxPath);
                if (new FileInfo(_outboxPath).Length > MaxOutboxBytes)
                    PersistOutbox();
            }
            catch (Exception ex)
            {
                _outboxLoadFailed = true;
                Debug.LogError("[MHL] Could not load pending stats JSON at "
                    + _outboxPath + ": " + ex.Message);
            }
        }

        private void PersistOutbox()
        {
            if (_outboxLoadFailed)
                return;

            var reports = new List<MHLGameStatsReport>(_pendingReports);
            if (_gameActive && !string.IsNullOrEmpty(_gameId) && _gameEvents.Count > _queuedEventCount)
            {
                reports.Add(new MHLGameStatsReport
                {
                    gameId = _gameId,
                    playedAt = _gamePlayedAt,
                    target = _statsTarget,
                    completed = _gameCompleted,
                    blueScore = _gameBlueScore,
                    redScore = _gameRedScore,
                    players = GetTrackedParticipants(),
                    events = _gameEvents.GetRange(
                        _queuedEventCount, _gameEvents.Count - _queuedEventCount).ToArray(),
                });
            }

            MHLGameStatsOutbox outbox = reports.Count == 0
                ? null
                : new MHLGameStatsOutbox { reports = reports.ToArray() };
            lock (_outboxWriteLock)
            {
                _outboxWriteTask = _outboxWriteTask.ContinueWith(
                    _ => WriteOutbox(outbox),
                    TaskScheduler.Default);
            }
        }

        private void WriteOutbox(MHLGameStatsOutbox outbox)
        {
            try
            {
                if (outbox == null)
                {
                    if (File.Exists(_outboxPath))
                        File.Delete(_outboxPath);
                    return;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(_outboxPath));
                string temporaryPath = _outboxPath + ".tmp";
                var reports = new List<MHLGameStatsReport>(outbox.reports);
                string json = JsonConvert.SerializeObject(new MHLGameStatsOutbox
                {
                    reports = reports.ToArray(),
                });
                int removedReports = 0;
                while (reports.Count > 1 && Encoding.UTF8.GetByteCount(json) > MaxOutboxBytes)
                {
                    reports.RemoveAt(0);
                    removedReports++;
                    json = JsonConvert.SerializeObject(new MHLGameStatsOutbox
                    {
                        reports = reports.ToArray(),
                    });
                }

                if (Encoding.UTF8.GetByteCount(json) > MaxOutboxBytes)
                {
                    Debug.LogError("[MHL] A single pending stats report exceeds the 2 MiB outbox limit; "
                        + "the oversized outbox was discarded.");
                    if (File.Exists(_outboxPath))
                        File.Delete(_outboxPath);
                    return;
                }

                if (removedReports > 0)
                    Debug.LogWarning("[MHL] Removed " + removedReports
                        + " oldest pending stats report(s) to keep the local outbox under 2 MiB.");

                if (string.IsNullOrEmpty(json))
                {
                    if (File.Exists(_outboxPath))
                        File.Delete(_outboxPath);
                    return;
                }

                File.WriteAllText(temporaryPath, json, new UTF8Encoding(false));
                if (File.Exists(_outboxPath))
                    File.Replace(temporaryPath, _outboxPath, null);
                else
                    File.Move(temporaryPath, _outboxPath);

                if (!_loggedOutboxPath)
                {
                    Debug.Log("[MHL] Pending stats JSON: " + _outboxPath);
                    _loggedOutboxPath = true;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[MHL] Could not save pending stats JSON at "
                    + _outboxPath + ": " + ex.Message);
            }
        }

        private static bool IsValidReport(MHLGameStatsReport report)
        {
            if (report == null || !IsValidGameId(report.gameId)
                || report.events == null || report.events.Length == 0 || report.events.Length > 2000)
            {
                return false;
            }
            if (report.players == null || report.players.Length > 128
                || report.blueScore < -1 || report.blueScore > 99
                || report.redScore < -1 || report.redScore > 99
                || (report.completed && (report.blueScore < 0 || report.redScore < 0)))
            {
                return false;
            }

            foreach (MHLGameStatsParticipant player in report.players)
            {
                if (player == null || !IsSteamId(player.steamId)
                    || (player.team != "Blue" && player.team != "Red"))
                {
                    return false;
                }
            }

            foreach (MHLGameStatsEvent gameEvent in report.events)
            {
                if (gameEvent == null || string.IsNullOrEmpty(gameEvent.eventId)
                    || gameEvent.eventId.Length > 180
                    || !gameEvent.eventId.StartsWith(report.gameId + ":", StringComparison.Ordinal))
                {
                    return false;
                }

                if (gameEvent.type == "goal")
                {
                    if (!IsSteamId(gameEvent.scorerSteamId)
                        || (!string.IsNullOrEmpty(gameEvent.assist1SteamId) && !IsSteamId(gameEvent.assist1SteamId))
                        || (!string.IsNullOrEmpty(gameEvent.assist2SteamId) && !IsSteamId(gameEvent.assist2SteamId)))
                    {
                        return false;
                    }
                }
                else if (gameEvent.type == "save"
                    || gameEvent.type == "stickSave"
                    || gameEvent.type == "bodySave"
                    || gameEvent.type == "pass"
                    || gameEvent.type == "shots")
                {
                    if (!IsSteamId(gameEvent.steamId) || gameEvent.count < 1 || gameEvent.count > 1000)
                        return false;
                }
                else if (gameEvent.type == "game")
                {
                    if (!IsSteamId(gameEvent.steamId)
                        || gameEvent.savePercentageBasisPoints < -1
                        || gameEvent.savePercentageBasisPoints > 10000
                        || gameEvent.goalsScored < 0
                        || gameEvent.goalsScored > 1000
                        || gameEvent.assists < 0
                        || gameEvent.assists > 1000
                        || gameEvent.gameWinningGoals < 0
                        || gameEvent.gameWinningGoals > 1
                        || gameEvent.savesInGame < 0
                        || gameEvent.savesInGame > 1000
                        || gameEvent.shotsInGame < 0
                        || gameEvent.shotsInGame > 1000
                        || gameEvent.goalsAgainst < -1
                        || gameEvent.goalsAgainst > 1000
                        || gameEvent.blockedShots < -1
                        || gameEvent.hits < -1
                        || gameEvent.takeaways < -1
                        || gameEvent.giveaways < -1
                        || gameEvent.faceoffs < -1
                        || gameEvent.blockedShots > 10000
                        || gameEvent.hits > 10000
                        || gameEvent.takeaways > 10000
                        || gameEvent.giveaways > 10000
                        || gameEvent.faceoffs > 10000
                        || double.IsNaN(gameEvent.timeOnIce)
                        || double.IsInfinity(gameEvent.timeOnIce)
                        || gameEvent.timeOnIce < -1
                        || gameEvent.timeOnIce > 86400
                        || double.IsNaN(gameEvent.distanceSkated)
                        || double.IsInfinity(gameEvent.distanceSkated)
                        || gameEvent.distanceSkated < -1
                        || gameEvent.distanceSkated > 10000000
                        || (!string.IsNullOrEmpty(gameEvent.role)
                            && gameEvent.role != "goalie" && gameEvent.role != "skater"))
                    {
                        return false;
                    }
                }
                else if (gameEvent.type == "statAdjustment")
                {
                    if (!IsSteamId(gameEvent.steamId)
                        || (gameEvent.stat != "save"
                            && gameEvent.stat != "stickSave"
                            && gameEvent.stat != "bodySave"
                            && gameEvent.stat != "pass"
                            && gameEvent.stat != "shots")
                        || gameEvent.count < 1 || gameEvent.count > 1000)
                    {
                        return false;
                    }
                }
                else if (gameEvent.type == "win" || gameEvent.type == "loss")
                {
                    if (!IsSteamId(gameEvent.steamId))
                        return false;
                }
                else
                {
                    return false;
                }
            }

            return true;
        }

        private MHLGameStatsParticipant[] GetTrackedParticipants()
        {
            var participants = new List<MHLGameStatsParticipant>(_trackedPlayers.Count);
            foreach (KeyValuePair<string, PlayerTeam> player in _trackedPlayers)
            {
                if (player.Value != PlayerTeam.Blue && player.Value != PlayerTeam.Red)
                    continue;

                participants.Add(new MHLGameStatsParticipant
                {
                    steamId = player.Key,
                    team = player.Value == PlayerTeam.Blue ? "Blue" : "Red",
                    name = _trackedPlayerNames.TryGetValue(player.Key, out string playerName)
                        ? playerName
                        : string.Empty,
                });
            }
            return participants.ToArray();
        }

        private static bool IsValidGameId(string gameId)
        {
            if (string.IsNullOrEmpty(gameId) || gameId.Length > 120)
                return false;
            foreach (char character in gameId)
            {
                if (!(character >= 'a' && character <= 'z')
                    && !(character >= 'A' && character <= 'Z')
                    && !(character >= '0' && character <= '9')
                    && character != '.' && character != '_' && character != ':' && character != '-')
                {
                    return false;
                }
            }
            return true;
        }

        private void WarnStatsApiMismatch(string message)
        {
            if (_warnedStatsApiMismatch)
                return;
            _warnedStatsApiMismatch = true;
            Debug.LogWarning("[MHL] " + message);
        }

        private static bool IsSteamId(string steamId)
        {
            if (steamId == null || steamId.Length != 17)
                return false;
            for (int i = 0; i < steamId.Length; i++)
                if (steamId[i] < '0' || steamId[i] > '9')
                    return false;
            return true;
        }
    }
}
