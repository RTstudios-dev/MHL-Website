// MyModUI.cs — standalone UI Toolkit menu for the MHL mod.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;
using UnityCursor = UnityEngine.Cursor;
using MyMod.Scenery;
using MyMod.Shadows;
using MyMod.Trees;
using TinyBarnMHL;

namespace MyMod.UI
{
    public class MyModUI : MonoBehaviour
    {
        private const string DiscordNaInviteUrl = "https://discord.gg/W7FVEGqADT";
        private const string DiscordEuInviteUrl = "https://discord.gg/kyhzv9eZB";
        private const string RtStudiosUrl = "https://rtstudios.uk";

        // ── Toggle key ──────────────────────────────────────────────────
        private static readonly Key ToggleKey = Key.F2;

        // ── Color theme (matches the website's arena-inspired navy and gold palette) ──
        private static readonly Color PanelBg       = (Color)new Color32(11, 24, 39, 230);
        private static readonly Color PanelBorder   = (Color)new Color32(150, 178, 204, 46);
        private static readonly Color RowBg         = (Color)new Color32(11, 24, 39, 245);
        private static readonly Color RowBgHover    = (Color)new Color32(20, 40, 61, 245);
        private static readonly Color ButtonBg      = (Color)new Color32(11, 24, 39, 255);
        private static readonly Color TabInactiveBg = (Color)new Color32(8, 19, 32, 255);
        private static readonly Color Backdrop      = (Color)new Color32(1, 7, 13, 200);

        private static readonly Color Accent        = (Color)new Color32(216, 177, 93, 255);
        private static readonly Color AccentDim     = (Color)new Color32(216, 177, 93, 158);
        private static readonly Color NotificationRed = (Color)new Color32(200, 16, 46, 255);

        private static readonly Color TextPrimary   = (Color)new Color32(241, 245, 248, 255);
        private static readonly Color TextMuted     = (Color)new Color32(154, 171, 186, 255);
        private static readonly Color TextDim       = (Color)new Color32(103, 125, 145, 255);
        private static Font _bannerDisplayFont;
        private static Font _bannerBodyFont;

        // ── UI Toolkit references ──────────────────────────────────────
        private UITK.UIDocument _doc;
        private UITK.PanelSettings _ownedPanelSettings;
        private UITK.VisualElement _backdrop;
        private UITK.VisualElement _panel;
        private Coroutine _panelSlideRoutine;
        private UITK.Button _menuPrompt;
        private UITK.Button _editBannerButton;
        private bool _editBannerButtonHovered;
        private UITK.VisualElement _linkWatermarks;
        private Coroutine _wmContrastRoutine;
        private bool _wmDarkText;          // false = white text, true = black text
        private Texture2D _wmSampleTex;
        private UITK.VisualElement _joinPopupBackdrop;
        private UITK.VisualElement _joinPopup;
        private RinkVotePopup _votePopup;
        private UITK.VisualElement _tabOneSection;
        private UITK.VisualElement _tabTwoSection;
        private UITK.VisualElement _tabThreeSection;
        private UITK.VisualElement _tabFourSection;
        private UITK.VisualElement _tabFiveSection;
        private UITK.VisualElement _tabSixSection;
        private UITK.VisualElement _onlinePlayersList;
        private UITK.VisualElement _menuPlayerBannerOverlay;
        private UITK.VisualElement _levelIndicator;
        private string _levelIndicatorSignature = string.Empty;
        private UITK.VisualElement _hoveredClickableButton;
        private float _nextLevelIndicatorRefreshTime;
        private UITK.Button _tabOneBtn;
        private UITK.Button _tabTwoBtn;
        private UITK.Button _tabThreeBtn;
        private UITK.Button _tabFourBtn;
        private UITK.Button _tabFiveBtn;
        private UITK.Button _tabSixBtn;
        private readonly List<UITK.Button> _rinkVoteButtons = new List<UITK.Button>();
        private readonly List<UITK.VisualElement> _rinkVoteButtonOverlays = new List<UITK.VisualElement>();
        private readonly List<UITK.Button> _bannerEditorBadgeTargetButtons = new List<UITK.Button>();
        private readonly Dictionary<string, Texture2D> _onlinePlayerAvatarTextures =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private readonly HashSet<string> _requestedOnlinePlayerAvatars =
            new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, Texture2D> _onlinePlayerCardImageTextures =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private readonly HashSet<string> _requestedOnlinePlayerCardImages =
            new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, List<PlayerCardImageTarget>> _pendingPlayerCardImages =
            new Dictionary<string, List<PlayerCardImageTarget>>(StringComparer.Ordinal);
        private float _nextRinkVoteAvailabilityCheck;
        private float _nextOnlinePlayersRefreshTime;
        private float _nextOverlayVisibilityCheck;
        private string _onlinePlayersSignature;
        private int _currentTab = 1;
        private UITK.Toggle _stickShadowToggle;
        private UITK.Toggle _sceneryHiddenToggle;
        private PuckRingColorPicker _ringPicker;
        private UITK.Button _ringColorSwatch;
        private UITK.IVisualElementScheduledItem _ringSaveItem;
        private UITK.VisualElement _editBannerPopup;
        private UITK.VisualElement _editBannerPositioner;
        private UITK.Image _editBannerSprite;
        private UITK.Label _editBannerStatus;
        private UITK.Slider _editBannerScaleSlider;
        private UITK.VisualElement _bannerEditorPanel;
        private UITK.VisualElement _nativeBannerEditorView;
        private UITK.VisualElement _nativeAchievementsView;
        private UITK.VisualElement _nativeAchievementList;
        private UITK.VisualElement _nativeAchievementFilterRow;
        private UITK.Label _nativeAchievementStatus;
        private UITK.Label _bannerEditorHeading;
        private UITK.Button _nativeAchievementsTab;
        private UITK.Button _nativeBannerEditorTab;
        private UITK.VisualElement _bannerEditorPreview;
        private UITK.VisualElement _bannerEditorInventory;
        private UITK.VisualElement _bannerEditorCategoryRow;
        private UITK.VisualElement _bannerEditorInventoryGrid;
        private UITK.Label _bannerEditorSaveError;
        private UITK.Label _bannerEditorSaveStatus;
        private UITK.Label _bannerEditorTargetNotice;
        private UITK.Button _bannerEditorPoseButton;
        private UITK.Button _bannerEditorSaveButton;
        private TinyBarnMHL.MHLRosterPlayer _bannerEditorProfile;
        private readonly Dictionary<string, string[]> _bannerEditorPoseSpriteSelections =
            new Dictionary<string, string[]>(StringComparer.Ordinal);
        private string _bannerEditorSteamId = string.Empty;
        private string _bannerEditorCategory = "Badges";
        private string _bannerEditorTargetCategory = string.Empty;
        private string _bannerEditorTargetItemId = string.Empty;
        private string _bannerEditorTargetStat = string.Empty;
        private string _nativeAchievementFilter = "all";
        private GameAchievementsApiResponse _nativeAchievements;
        private bool _bannerEditorDirty;
        private bool _bannerEditorLoading;
        private bool _nativeAchievementLoading;
        private bool _refreshNativeAchievementsAfterCurrentLoad;
        private readonly List<Action<bool>> _nativeAchievementLoadCallbacks =
            new List<Action<bool>>();
        private readonly List<Action<bool>> _postGameAchievementRefreshCallbacks =
            new List<Action<bool>>();
        private static readonly string[] BannerEditorCategories =
            { "Badges", "Helmets", "Torso", "Stick", "Borders", "Stats" };
        private static readonly string[] BannerEditorStats =
        {
            "Goals", "Volley Goals", "Assists", "Saves", "Wins", "Losses", "Stick Saves",
            "Body Saves", "Passes", "Games Played", "Shots", "Goal Percentage",
            "Goalie Games", "Skater Games", "Save Percentage", "Games Scored In",
            "3-Goal Games", "5-Goal Games", "10-Goal Games",
            "Games With 100% Goal Percentage", "100% Save Percentage Games",
            "10-Save Games", "20-Save Games", "30-Save Games", "Skater Value", "Goalie Value"
        };
        private readonly Dictionary<TinyBarnMHL.PassPracticeAbility, UITK.Button> _keybindButtons =
            new Dictionary<TinyBarnMHL.PassPracticeAbility, UITK.Button>();
        private readonly List<UITK.Button> _densityButtons = new List<UITK.Button>();
        private int _selectedDensityIndex = 1; // index into densityLevels; Medium by default

        private bool _isVisible;
        private bool _savedCursorState;
        private CursorLockMode _prevLockState;
        private bool _prevCursorVisible;
        private bool _postGameCursorRecoveryRequested;
        private bool _postGameMouseStateSaved;
        private bool _postGamePreviousMouseRequired;

        // ── Standalone UI state ────────────────────────────────────────
        private UITK.VisualElement _lastRoot;
        private float _nextStandaloneCheck;
        private bool _warnedMissingDocumentRoot;
        private bool _openWhenReady;
        private bool _joinPopupShown;

        public static MyModUI Instance { get; private set; }

        // ── Rink spawning ───────────────────────────────────────────────
        // Cache of loaded AssetBundles, keyed by bundle file name, so each
        // bundle is only loaded from disk once even if spawned repeatedly.
        private static readonly Dictionary<string, AssetBundle> _loadedBundles = new Dictionary<string, AssetBundle>();

        private struct RinkOption
        {
            public string Label;
            public string BundleFileName; // file name of the AssetBundle on disk (no extension)
            public string PrefabName;     // name of the prefab asset inside the bundle

            public RinkOption(string label, string bundleFileName, string prefabName)
            {
                Label = label;
                BundleFileName = bundleFileName;
                PrefabName = prefabName;
            }
        }

        private string NativeBannerSpriteRequirements(
            string category, TinyBarnMHL.MHLBannerAsset asset)
        {
            string requirements = BannerRequirementsText(asset.requirements, asset.requireAllStats);
            if (category != "Torso")
                return requirements;

            var backgrounds = _bannerEditorProfile.backgroundSprites;
            if (backgrounds == null)
                return requirements;
            foreach (var background in backgrounds)
            {
                if (background == null || background.unlocked
                    || background.poseId != asset.poseId
                    || !string.Equals(
                        (background.name ?? string.Empty).Trim(),
                        (asset.name ?? string.Empty).Trim(),
                        StringComparison.OrdinalIgnoreCase))
                    continue;

                string pairedRequirements = BannerRequirementsText(
                    background.requirements, background.requireAllStats);
                if (string.IsNullOrEmpty(pairedRequirements))
                    continue;
                if (string.Equals(requirements, pairedRequirements, StringComparison.Ordinal))
                    return requirements;
                return string.IsNullOrEmpty(requirements)
                    ? pairedRequirements
                    : requirements + " · " + pairedRequirements;
            }
            return requirements;
        }

        private static readonly RinkOption[] RinkOptions =
        {
            new RinkOption("Stubby Rink", "rinkchanges", "SmallRink"),
            new RinkOption("Square Rink", "SqaureRink",  "sqaurerink"),
            new RinkOption("Circle Rink", "CircleRink",  "circlerink"),
        };

        // ── Lifecycle ───────────────────────────────────────────────────
        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_wmSampleTex != null) Destroy(_wmSampleTex);
            foreach (var texture in _onlinePlayerAvatarTextures.Values)
                if (texture != null) Destroy(texture);
            _onlinePlayerAvatarTextures.Clear();
            foreach (var texture in _onlinePlayerCardImageTextures.Values)
                if (texture != null) Destroy(texture);
            _onlinePlayerCardImageTextures.Clear();
            _pendingPlayerCardImages.Clear();
            _panel?.RemoveFromHierarchy();
            _menuPlayerBannerOverlay?.RemoveFromHierarchy();
            _backdrop?.RemoveFromHierarchy();
            _menuPrompt?.RemoveFromHierarchy();
            _editBannerButton = null;
            _linkWatermarks?.RemoveFromHierarchy();
            _joinPopup?.RemoveFromHierarchy();
            _joinPopupBackdrop?.RemoveFromHierarchy();
            _votePopup?.Destroy();
            _votePopup = null;
            _ringPicker?.Destroy();
            _ringPicker = null;
            _hoveredClickableButton = null;
            TinyBarnMHL.PuckHeightRing.SaveSettings();

            if (_ownedPanelSettings != null)
            {
                Destroy(_ownedPanelSettings);
                _ownedPanelSettings = null;
            }
        }

        private void Update()
        {
            using (TinyBarnMHL.MHLPerformanceDiagnostics.Measure(
                TinyBarnMHL.MHLPerformanceMetric.MyModUIUpdate))
                UpdateCore();
        }

        private void UpdateCore()
        {
            bool livePlay = MHLGameApi.IsLivePlay;

            if (!livePlay && Time.unscaledTime >= _nextOverlayVisibilityCheck)
            {
                _nextOverlayVisibilityCheck = Time.unscaledTime + 0.25f;
                UpdateConnectionOverlayVisibility();
            }

            if (!livePlay && _levelIndicator != null && Time.unscaledTime >= _nextLevelIndicatorRefreshTime)
            {
                _nextLevelIndicatorRefreshTime = Time.unscaledTime + 1f;
                RefreshLevelIndicator();
            }

            if (!livePlay && _isVisible && _currentTab == 5 && Time.unscaledTime >= _nextOnlinePlayersRefreshTime)
            {
                _nextOnlinePlayersRefreshTime = Time.unscaledTime + 1f;
                RefreshOnlinePlayerStats();
            }

            if (!livePlay && _isVisible && Time.unscaledTime >= _nextRinkVoteAvailabilityCheck)
            {
                _nextRinkVoteAvailabilityCheck = Time.unscaledTime + 0.5f;
                UpdateRinkVoteButtonAvailability();
            }

            if (!livePlay && Time.unscaledTime >= _nextStandaloneCheck)
            {
                _nextStandaloneCheck = Time.unscaledTime + 1f;
                EnsureStandaloneUI();
                TryShowJoinPopup();
            }

            bool isPostGame = IsPostGamePhase();
            UpdatePostGameCursorRecovery(isPostGame);
            if (!_isVisible)
                EnsureCursorForGameUI();

            var kb = Keyboard.current;
            if (kb == null) return;
            bool escapePressed = kb.escapeKey.wasPressedThisFrame;
            if (isPostGame && escapePressed)
                RequestPostGameCursorRecovery();
            if (_joinPopup != null && _joinPopup.style.display == DisplayStyle.Flex && escapePressed)
                CloseJoinPopup();

            // Don't let our own hotkeys (F2 toggle, ESC close) fire while
            // PassPractice is mid-capture for a keybind rebind — the very
            // key the player is about to press to set a new binding could
            // otherwise also trigger one of these (e.g. rebinding to Escape,
            // or just pressing F2 to check the current binding).
            if (TinyBarnMHL.PassPractice.Instance != null && TinyBarnMHL.PassPractice.Instance.IsAwaitingRebind)
            {
                if (isPostGame && escapePressed)
                    ApplyPostGameCursorRecovery();
                return;
            }

            // Vote popup (Tab = accept, Esc = decline) takes priority over the menu hotkeys.
            if (_votePopup != null && _votePopup.Tick(kb))
            {
                if (isPostGame && escapePressed)
                    ApplyPostGameCursorRecovery();
                return;
            }

            if (kb[ToggleKey].wasPressedThisFrame)
            {
                MarkF2Pressed();
                Debug.Log("[MHL:UI] F2 pressed; toggling standalone menu.");
                ToggleUI();
            }
            else if (_isVisible && kb.escapeKey.wasPressedThisFrame)
            {
                FullHideUI();
            }

            if (isPostGame && escapePressed)
                ApplyPostGameCursorRecovery();
        }

        private static bool IsPostGamePhase()
        {
            var gameManager = MHLGameApi.GameManager;
            return gameManager != null
                && (gameManager.Phase == GamePhase.GameOver || gameManager.Phase == GamePhase.PostGame);
        }

        private void RequestPostGameCursorRecovery()
        {
            if (!_postGameMouseStateSaved)
            {
                _postGamePreviousMouseRequired = GlobalStateManager.UIState.IsMouseRequired;
                _postGameMouseStateSaved = true;
            }

            _postGameCursorRecoveryRequested = true;
            ApplyPostGameCursorRecovery();
        }

        private static void ApplyPostGameCursorRecovery()
        {
            MHLGameApi.SetMouseRequired(true);
            UnityCursor.lockState = CursorLockMode.None;
            UnityCursor.visible = true;
        }

        private void UpdatePostGameCursorRecovery(bool isPostGame)
        {
            if (!_postGameCursorRecoveryRequested)
                return;

            if (isPostGame)
            {
                ApplyPostGameCursorRecovery();
                return;
            }

            if (_postGameMouseStateSaved)
            {
                MHLGameApi.SetMouseRequired(_postGamePreviousMouseRequired);
            }

            _postGameCursorRecoveryRequested = false;
            _postGameMouseStateSaved = false;
        }

        private void RestoreCursorState(CursorLockMode lockState, bool visible)
        {
            if (IsPostGamePhase())
            {
                RequestPostGameCursorRecovery();
                return;
            }

            if (GlobalStateManager.UIState.IsMouseRequired)
            {
                EnsureCursorForGameUI();
                return;
            }

            UnityCursor.lockState = lockState;
            UnityCursor.visible = visible;
        }

        private static void EnsureCursorForGameUI()
        {
            if (!GlobalStateManager.UIState.IsMouseRequired)
                return;

            if (UnityCursor.lockState != CursorLockMode.None)
                UnityCursor.lockState = CursorLockMode.None;
            if (!UnityCursor.visible)
                UnityCursor.visible = true;
        }

        private void EnsureStandaloneUI()
        {
            try
            {
                if (_doc == null)
                {
                    _doc = GetComponent<UITK.UIDocument>();
                    if (_doc == null)
                        _doc = gameObject.AddComponent<UITK.UIDocument>();
                }

                if (_doc.panelSettings == null)
                {
                    UITK.PanelSettings sourceSettings = null;
                    foreach (var panelSettings in Resources.FindObjectsOfTypeAll<UITK.PanelSettings>())
                    {
                        if (panelSettings != null && panelSettings.themeStyleSheet != null)
                        {
                            sourceSettings = panelSettings;
                            break;
                        }
                    }

                    _ownedPanelSettings = sourceSettings != null
                        ? Instantiate(sourceSettings)
                        : ScriptableObject.CreateInstance<UITK.PanelSettings>();
                    _ownedPanelSettings.name = "MHL Runtime Panel Settings";
                    _ownedPanelSettings.sortingOrder = 1000;
                    _doc.panelSettings = _ownedPanelSettings;
                    _doc.sortingOrder = 1000;
                    if (sourceSettings != null)
                    {
                        Debug.Log("[MHL:UI] Cloned game panel settings '" + sourceSettings.name
                            + "' with its theme and scaling.");
                    }
                    else
                    {
                        Debug.LogError("[MHL:UI] No themed game PanelSettings found; using default panel settings.");
                    }
                    Debug.Log("[MHL:UI] Created standalone UI document.");
                }

                var root = _doc.rootVisualElement;
                if (root == null)
                {
                    if (!_warnedMissingDocumentRoot)
                    {
                        Debug.LogWarning("[MHL:UI] Standalone UI document has no root visual element yet.");
                        _warnedMissingDocumentRoot = true;
                    }
                    return;
                }

                if (_lastRoot != root)
                {
                    // Root changed (e.g. scene/menu change) — rebuild our panel on it.
                    if (_panelSlideRoutine != null)
                    {
                        StopCoroutine(_panelSlideRoutine);
                        _panelSlideRoutine = null;
                    }
                    _lastRoot = root;
                    _panel?.RemoveFromHierarchy();
                    _menuPlayerBannerOverlay?.RemoveFromHierarchy();
                    _backdrop?.RemoveFromHierarchy();
                    _menuPrompt?.RemoveFromHierarchy();
                    _linkWatermarks?.RemoveFromHierarchy();
                    _joinPopup?.RemoveFromHierarchy();
                    _joinPopupBackdrop?.RemoveFromHierarchy();
                    _votePopup?.Destroy();
                    _votePopup = null;
                    _ringPicker?.Destroy();
                    _ringPicker = null;
                    _panel = null;
                    _menuPlayerBannerOverlay = null;
                    _onlinePlayersList = null;
                    _onlinePlayersSignature = null;
                    _backdrop = null;
                    _menuPrompt = null;
                    _editBannerButton = null;
                    _bannerEditorPoseButton = null;
                    _linkWatermarks = null;
                    _joinPopup = null;
                    _joinPopupBackdrop = null;
                }

                if (_panel == null) CreateUI();
                if (_panel != null && _openWhenReady)
                {
                    _openWhenReady = false;
                    ShowUI();
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[MHL:UI] Standalone UI setup failed: " + ex.GetType().FullName
                    + ": " + ex.Message + "\n" + ex.StackTrace);
            }
        }

        private void TryShowJoinPopup()
        {
            var localPlayer = MHLGameApi.Players?.GetLocalPlayer();
            if (localPlayer == null)
            {
                _joinPopupShown = false;
                return;
            }

            if (_joinPopupShown || _joinPopup == null || _doc == null)
                return;

            _joinPopupShown = true;
            _joinPopupBackdrop.style.display = DisplayStyle.Flex;
            _joinPopup.style.display = DisplayStyle.Flex;
            _joinPopupBackdrop.BringToFront();
            _joinPopup.BringToFront();
        }

        private void ToggleUI()
        {
            if (_isVisible) HideUI();
            else ShowUI();
        }

        // Persists that this player has now pressed F2 at least once, so the
        // periodic reminder below stops nagging them forever. Cheap no-op on
        // every press after the first, since SetHasPressedF2 only writes to
        // disk on an actual change.
        private void MarkF2Pressed()
        {
            TinyBarnMHL.SettingsSave.Instance?.SetHasPressedF2(true);
        }

        private void ShowUI()
        {
            EnsureStandaloneUI();
            if (_panel == null)
            {
                _openWhenReady = true;
                return;
            }

            _prevLockState     = UnityCursor.lockState;
            _prevCursorVisible = UnityCursor.visible;
            _savedCursorState  = true;

            UnityCursor.lockState = CursorLockMode.None;
            UnityCursor.visible   = true;

            // Bring our panel to the front of the current root.
            var root = _doc != null ? _doc.rootVisualElement : null;
            if (root != null)
            {
                _backdrop.RemoveFromHierarchy();
                _panel.RemoveFromHierarchy();
                root.Add(_backdrop);
                if (_linkWatermarks != null)
                    root.Add(_linkWatermarks);
                if (_menuPrompt != null)
                    root.Add(_menuPrompt);
                root.Add(_panel);
                if (_menuPlayerBannerOverlay != null)
                {
                    _menuPlayerBannerOverlay.RemoveFromHierarchy();
                    root.Add(_menuPlayerBannerOverlay);
                }
            }

            _backdrop.style.display = DisplayStyle.Flex;
            _panel.style.left = new UITK.Length(-100, UITK.LengthUnit.Percent);
            if (_menuPrompt != null)
                _menuPrompt.style.left = 0;
            _panel.style.display    = DisplayStyle.Flex;
            _isVisible = true;
            TinyBarnMHL.MHLTopScoreboardStyle.OnStandaloneMenuOpened();
            UpdateConnectionOverlayVisibility();
            LoadNativeBannerEditor();
            LoadNativeAchievements();
            if (_panelSlideRoutine != null)
                StopCoroutine(_panelSlideRoutine);
            _panelSlideRoutine = StartCoroutine(SlidePanelIn());
            UpdateRinkVoteButtonAvailability();
            _nextRinkVoteAvailabilityCheck = Time.unscaledTime + 0.5f;
        }

        private System.Collections.IEnumerator SlidePanelIn()
        {
            const float duration = 0.32f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                t = 1f - Mathf.Pow(1f - t, 3f);
                _panel.style.left = new UITK.Length(Mathf.Lerp(-100f, 0f, t), UITK.LengthUnit.Percent);
                if (_menuPrompt != null)
                    _menuPrompt.style.left = new UITK.Length(Mathf.Lerp(0f, 50f, t), UITK.LengthUnit.Percent);
                yield return null;
            }

            _panel.style.left = 0;
            if (_menuPrompt != null)
                _menuPrompt.style.left = new UITK.Length(50, UITK.LengthUnit.Percent);
            _panelSlideRoutine = null;
        }

        private void HideUI()
        {
            if (_panel == null) return;

            _ringPicker?.Close();
            TinyBarnMHL.PuckHeightRing.SaveSettings();

            _backdrop.style.display = DisplayStyle.None;
            _panel.style.display    = DisplayStyle.None;
            if (_menuPlayerBannerOverlay != null)
                _menuPlayerBannerOverlay.style.display = DisplayStyle.None;
            if (_menuPrompt != null)
                _menuPrompt.style.left = 0;
            if (_panelSlideRoutine != null)
            {
                StopCoroutine(_panelSlideRoutine);
                _panelSlideRoutine = null;
            }
            _isVisible = false;
            UpdateConnectionOverlayVisibility();
            TinyBarnMHL.MHLTopScoreboardStyle.OnStandaloneMenuClosed();

            if (_savedCursorState)
            {
                RestoreCursorState(_prevLockState, _prevCursorVisible);
                _savedCursorState = false;
            }

        }

        private void FullHideUI()
        {
            if (_panel == null) return;

            _ringPicker?.Close();
            TinyBarnMHL.PuckHeightRing.SaveSettings();

            _backdrop.style.display = DisplayStyle.None;
            _panel.style.display    = DisplayStyle.None;
            if (_menuPlayerBannerOverlay != null)
                _menuPlayerBannerOverlay.style.display = DisplayStyle.None;
            if (_menuPrompt != null)
                _menuPrompt.style.left = 0;
            if (_panelSlideRoutine != null)
            {
                StopCoroutine(_panelSlideRoutine);
                _panelSlideRoutine = null;
            }
            _isVisible = false;
            UpdateConnectionOverlayVisibility();
            TinyBarnMHL.MHLTopScoreboardStyle.OnStandaloneMenuClosed();

            if (_savedCursorState)
            {
                RestoreCursorState(_prevLockState, _prevCursorVisible);
                _savedCursorState = false;
            }

        }

        // ── UI construction ────────────────────────────────────────────
        private void CreateUI()
        {
            try
            {
                var root = _doc != null ? _doc.rootVisualElement : null;
                if (root == null) return;
                root.RegisterCallback<UITK.PointerMoveEvent>(HandleMenuPointerMove);
                root.RegisterCallback<UITK.PointerLeaveEvent>(
                    _ => _hoveredClickableButton = null);

                // Full-screen backdrop behind the menu panel.
                _backdrop = new UITK.VisualElement { name = "MyMod_Backdrop" };
                _backdrop.style.position = Position.Absolute;
                _backdrop.style.left = 0; _backdrop.style.top = 0;
                _backdrop.style.right = 0; _backdrop.style.bottom = 0;
                _backdrop.style.backgroundColor = new UITK.StyleColor(Backdrop);
                _backdrop.style.display = DisplayStyle.None;
                _backdrop.pickingMode = UITK.PickingMode.Position;
                _backdrop.RegisterCallback<UITK.PointerUpEvent>(_ => HideUI());

                // Full-screen shell; existing controls stay in the left half.
                _panel = new UITK.VisualElement { name = "MyMod_Panel" };
                _panel.style.position = UITK.Position.Absolute;
                _panel.style.left = new UITK.Length(-100, UITK.LengthUnit.Percent);
                _panel.style.top = 0;
                _panel.style.bottom = 0;
                _panel.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
                _panel.style.flexDirection = UITK.FlexDirection.Row;
                _panel.style.backgroundColor = new UITK.StyleColor(PanelBg);
                _panel.style.display = DisplayStyle.None;
                _panel.RegisterCallback<UITK.PointerUpEvent>(e => e.StopPropagation());

                var leftColumn = new UITK.VisualElement { name = "MHL_MenuControls" };
                leftColumn.style.width = new UITK.Length(50, UITK.LengthUnit.Percent);
                leftColumn.style.height = new UITK.Length(100, UITK.LengthUnit.Percent);
                leftColumn.style.flexShrink = 0;
                leftColumn.style.flexDirection = UITK.FlexDirection.Column;
                leftColumn.style.backgroundColor = new UITK.StyleColor(PanelBg);
                leftColumn.style.paddingLeft = 34;
                leftColumn.style.paddingRight = 34;
                leftColumn.style.paddingTop = 28;
                leftColumn.style.paddingBottom = 22;
                leftColumn.style.borderRightWidth = 1;
                leftColumn.style.borderRightColor = new UITK.StyleColor(PanelBorder);

                // Website-inspired wordmark and subtitle.
                var heading = new UITK.VisualElement();
                heading.style.flexDirection = UITK.FlexDirection.Column;
                heading.style.flexShrink = 0;
                var titleRow = new UITK.VisualElement();
                titleRow.style.flexDirection = UITK.FlexDirection.Row;
                titleRow.style.alignItems = UITK.Align.Center;
                var title = new UITK.Label("MHL");
                title.style.fontSize = 42;
                title.style.height = 56;
                title.style.flexShrink = 0;
                title.style.color = Accent;
                title.style.unityFontStyleAndWeight = FontStyle.Bold;
                title.style.letterSpacing = 4;
                title.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleLeft);
                titleRow.Add(title);

                var version = new UITK.Label("v" + typeof(MyModUI).Assembly.GetName().Version.ToString(2));
                version.style.fontSize = 14;
                version.style.height = 56;
                version.style.marginLeft = 10;
                version.style.color = TextMuted;
                version.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleLeft);
                titleRow.Add(version);
                heading.Add(titleRow);

                var subtitle = new UITK.Label("MINIATURE HOCKEY LEAGUE");
                subtitle.style.fontSize = 11;
                subtitle.style.height = 20;
                subtitle.style.flexShrink = 0;
                subtitle.style.marginTop = 4;
                subtitle.style.marginBottom = 20;
                subtitle.style.color = TextMuted;
                subtitle.style.letterSpacing = 3;
                subtitle.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleLeft);
                heading.Add(subtitle);
                leftColumn.Add(heading);

                // Tab buttons.
                var tabButtonsRow = new UITK.VisualElement { name = "MyMod_TabRow" };
                tabButtonsRow.style.flexDirection = UITK.FlexDirection.Row;
                // Never let the panel's flex layout squash the tab row (and its line).
                tabButtonsRow.style.flexShrink = 0;
                tabButtonsRow.style.flexGrow = 0;
                tabButtonsRow.style.height = 42;
                tabButtonsRow.style.borderBottomWidth = 1;
                tabButtonsRow.style.borderBottomColor = new UITK.StyleColor(PanelBorder);
                tabButtonsRow.style.marginBottom = 18;
                leftColumn.Add(tabButtonsRow);

                bool canEditMhlApiKey = TinyBarnMHL.MHLIntegrationSettings.CanEditApiKey;
                _tabOneBtn = MakeTab("Rink", () => SelectTab(1));
                _tabTwoBtn = MakeTab("Settings", () => SelectTab(2));
                _tabThreeBtn = MakeTab("Scenery", () => SelectTab(3));
                _tabFourBtn = MakeTab("Passes", () => SelectTab(4));
                _tabFiveBtn = MakeTab("Players", () => SelectTab(5));
                _tabFiveBtn.style.display = MyModUISettings.MhlClientFeaturesEnabled
                    ? DisplayStyle.Flex : DisplayStyle.None;
                _tabSixBtn = canEditMhlApiKey ? MakeTab("MHL", () => SelectTab(6)) : null;
                tabButtonsRow.Add(_tabOneBtn);
                tabButtonsRow.Add(_tabTwoBtn);
                tabButtonsRow.Add(_tabThreeBtn);
                tabButtonsRow.Add(_tabFourBtn);
                tabButtonsRow.Add(_tabFiveBtn);
                if (_tabSixBtn != null)
                    tabButtonsRow.Add(_tabSixBtn);

                // Scrollable content area.
                var scroll = new UITK.ScrollView
                {
                    verticalScrollerVisibility   = UITK.ScrollerVisibility.Auto,
                    horizontalScrollerVisibility = UITK.ScrollerVisibility.Hidden
                };
                scroll.style.flexGrow = 1;
                leftColumn.Add(scroll);

                _tabOneSection = new UITK.VisualElement();
                _tabTwoSection = new UITK.VisualElement();
                _tabThreeSection = new UITK.VisualElement();
                _tabFourSection = new UITK.VisualElement();
                _tabFiveSection = new UITK.VisualElement();
                _tabSixSection = canEditMhlApiKey ? new UITK.VisualElement() : null;
                scroll.Add(_tabOneSection);
                scroll.Add(_tabTwoSection);
                scroll.Add(_tabThreeSection);
                scroll.Add(_tabFourSection);
                scroll.Add(_tabFiveSection);
                if (_tabSixSection != null)
                    scroll.Add(_tabSixSection);

                BuildTabOne();
                BuildTabTwo();
                BuildTabThree();
                BuildTabFour();
                BuildTabPlayers();
                if (_tabSixSection != null)
                    BuildTabSix();
                Debug.Log("[MHL:UI] Created panel and all tab sections.");
                SelectTab(1);

                // Footer actions.
                var footer = new UITK.VisualElement();
                footer.style.flexDirection = UITK.FlexDirection.Column;
                footer.style.alignItems = UITK.Align.Stretch;
                footer.style.flexShrink = 0;
                footer.style.marginTop = 14;
                footer.style.paddingTop = 14;
                footer.style.borderTopWidth = 1;
                footer.style.borderTopColor = new UITK.StyleColor(PanelBorder);

                var discordRow = MakeFooterButtonRow();
                var discordEuButton = SocialLogos.CreateDiscordLinkButton(DiscordEuInviteUrl, "Discord EU");
                StyleFooterLinkButton(discordEuButton);
                discordEuButton.style.flexGrow = 1;
                discordEuButton.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
                discordRow.Add(discordEuButton);
                footer.Add(discordRow);

                var socialRow = MakeFooterButtonRow();
                var rtStudiosButton = SocialLogos.CreateRtStudiosLinkButton(RtStudiosUrl);
                var instagramButton = SocialLogos.CreateInstagramLinkButton();
                StyleFooterLinkButton(rtStudiosButton);
                StyleFooterLinkButton(instagramButton);
                rtStudiosButton.style.marginRight = 4;
                instagramButton.style.marginLeft = 4;
                socialRow.Add(rtStudiosButton);
                socialRow.Add(instagramButton);
                footer.Add(socialRow);

                footer.Add(SocialLogos.CreateMhlWebsiteButton());

                var closeBtn = new UITK.Button(HideUI) { text = "BACK" };
                closeBtn.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
                closeBtn.style.height = 38;
                closeBtn.style.flexShrink = 0;
                closeBtn.style.marginTop = 8;
                closeBtn.style.paddingLeft = 0;
                closeBtn.style.paddingRight = 0;
                closeBtn.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
                closeBtn.style.alignItems = UITK.Align.Center;
                closeBtn.style.justifyContent = UITK.Justify.Center;
                closeBtn.style.backgroundColor = new UITK.StyleColor(PanelBg);
                closeBtn.style.color = Accent;
                closeBtn.style.borderTopLeftRadius = 5; closeBtn.style.borderTopRightRadius = 5;
                closeBtn.style.borderBottomLeftRadius = 5; closeBtn.style.borderBottomRightRadius = 5;
                SetBorderWidth(closeBtn, 1f);
                SetBorderColor(closeBtn, Accent);
                footer.Add(closeBtn);

                leftColumn.Add(footer);
                _panel.Add(leftColumn);
                BuildNativeBannerEditor(_panel);

                CreateJoinPopup(root);
                _votePopup = new RinkVotePopup(root);

                _ringPicker = new PuckRingColorPicker(
                    root,
                    (initial, onChange) => CreateStyledValueSlider(0f, 1f, initial, onChange),
                    TinyBarnMHL.PuckHeightRing.DefaultRgb);

                root.Add(_backdrop);
                root.Add(_panel);
                CreateMenuPlayerBannerOverlay(root);
                CreateMenuPrompt(root);
            }
            catch (Exception ex)
            {
                Debug.LogError("[MHL:UI] CreateUI failed: " + ex.GetType().FullName
                    + ": " + ex.Message + "\n" + ex.StackTrace);
            }
        }

        private void CreateJoinPopup(UITK.VisualElement root)
        {
            _joinPopupBackdrop = new UITK.VisualElement { name = "MyMod_JoinPopupBackdrop" };
            _joinPopupBackdrop.style.position = UITK.Position.Absolute;
            _joinPopupBackdrop.style.left = 0;
            _joinPopupBackdrop.style.top = 0;
            _joinPopupBackdrop.style.right = 0;
            _joinPopupBackdrop.style.bottom = 0;
            _joinPopupBackdrop.style.backgroundColor = new UITK.StyleColor(Color.clear);
            _joinPopupBackdrop.style.display = DisplayStyle.None;
            _joinPopupBackdrop.pickingMode = UITK.PickingMode.Position;
            _joinPopupBackdrop.RegisterCallback<UITK.PointerUpEvent>(e => e.StopPropagation());

            _joinPopup = new UITK.VisualElement { name = "MyMod_JoinPopup" };
            _joinPopup.style.position = UITK.Position.Absolute;
            _joinPopup.style.left = new UITK.Length(50, UITK.LengthUnit.Percent);
            _joinPopup.style.top = new UITK.Length(50, UITK.LengthUnit.Percent);
            _joinPopup.style.translate = new UITK.Translate(
                new UITK.Length(-50, UITK.LengthUnit.Percent),
                new UITK.Length(-50, UITK.LengthUnit.Percent), 0f);
            _joinPopup.style.width = 520;
            _joinPopup.style.minHeight = 260;
            _joinPopup.style.flexDirection = UITK.FlexDirection.Column;
            _joinPopup.style.backgroundColor = new UITK.StyleColor(PanelBg);
            _joinPopup.style.paddingLeft = 18;
            _joinPopup.style.paddingRight = 18;
            _joinPopup.style.paddingTop = 16;
            _joinPopup.style.paddingBottom = 14;
            _joinPopup.style.borderTopLeftRadius = 10;
            _joinPopup.style.borderTopRightRadius = 10;
            _joinPopup.style.borderBottomLeftRadius = 10;
            _joinPopup.style.borderBottomRightRadius = 10;
            _joinPopup.style.borderTopColor = new UITK.StyleColor(Accent);
            _joinPopup.style.borderTopWidth = 3;
            _joinPopup.style.borderBottomWidth = 0;
            _joinPopup.style.borderLeftWidth = 0;
            _joinPopup.style.borderRightWidth = 0;
            _joinPopup.style.display = DisplayStyle.None;
            _joinPopup.RegisterCallback<UITK.PointerUpEvent>(e => e.StopPropagation());

            var title = new UITK.Label("MHL");
            title.style.fontSize = 32;
            title.style.color = TextPrimary;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.letterSpacing = 2;
            _joinPopup.Add(title);

            var message = new UITK.Label("Press F2 to open the UI menu");
            message.style.fontSize = 16;
            message.style.color = TextPrimary;
            message.style.whiteSpace = UITK.WhiteSpace.Normal;
            message.style.marginTop = 16;
            message.style.marginBottom = 10;
            _joinPopup.Add(message);

            var communityMessage = new UITK.Label("Join Our Community Today");
            communityMessage.style.fontSize = 15;
            communityMessage.style.color = TextPrimary;
            communityMessage.style.marginBottom = 10;
            _joinPopup.Add(communityMessage);

            var broughtBy = new UITK.Label("brought to you by RT Studios");
            broughtBy.style.fontSize = 13;
            broughtBy.style.color = TextMuted;
            broughtBy.style.marginBottom = 20;
            _joinPopup.Add(broughtBy);

            var footer = new UITK.VisualElement();
            footer.style.flexDirection = UITK.FlexDirection.Row;
            footer.style.justifyContent = UITK.Justify.FlexStart;
            footer.style.alignItems = UITK.Align.Center;
            footer.style.marginTop = new UITK.Length(1, UITK.LengthUnit.Percent);
            footer.style.flexGrow = 1;

            // Bottom-left: Discord NA / Discord EU / Instagram icons.
            footer.Add(SocialLogos.CreateIconRow(DiscordNaInviteUrl, DiscordEuInviteUrl, 30f));

            // Bottom-right: RT STUDIOS link + CLOSE.
            var popupRight = new UITK.VisualElement();
            popupRight.style.flexDirection = UITK.FlexDirection.Row;
            popupRight.style.alignItems = UITK.Align.Center;
            popupRight.style.marginLeft = UITK.StyleKeyword.Auto;

            var websiteButton = SocialLogos.CreateRtStudiosButton(RtStudiosUrl, 30f);
            popupRight.Add(websiteButton);

            var closeButton = new UITK.Button(CloseJoinPopup) { text = "CLOSE" };
            StyleActionButton(closeButton);
            closeButton.style.marginLeft = 6;
            popupRight.Add(closeButton);

            footer.Add(popupRight);

            _joinPopup.Add(footer);
            root.Add(_joinPopupBackdrop);
            root.Add(_joinPopup);
        }

        private void CreateMenuPlayerBannerOverlay(UITK.VisualElement root)
        {
            _menuPlayerBannerOverlay = new UITK.VisualElement
            {
                name = "MHL_MenuPlayerBannerOverlay"
            };
            _menuPlayerBannerOverlay.style.position = UITK.Position.Absolute;
            _menuPlayerBannerOverlay.style.top = 24;
            _menuPlayerBannerOverlay.style.right = 24;
            _menuPlayerBannerOverlay.style.flexDirection = UITK.FlexDirection.Column;
            _menuPlayerBannerOverlay.style.alignItems = UITK.Align.Stretch;
            _menuPlayerBannerOverlay.style.display = DisplayStyle.None;
            _menuPlayerBannerOverlay.pickingMode = UITK.PickingMode.Position;
            _menuPlayerBannerOverlay.RegisterCallback<UITK.PointerUpEvent>(
                evt => evt.StopPropagation());
            root.Add(_menuPlayerBannerOverlay);
        }

        private void HandleMenuPointerMove(UITK.PointerMoveEvent evt)
        {
            UITK.VisualElement target = evt.target as UITK.VisualElement;
            UITK.Button hoveredButton = null;
            while (target != null)
            {
                hoveredButton = target as UITK.Button;
                if (hoveredButton != null)
                    break;
                target = target.parent;
            }

            if (hoveredButton == _hoveredClickableButton)
                return;

            _hoveredClickableButton = hoveredButton;
            if (hoveredButton != null && hoveredButton.enabledInHierarchy)
                EventManager.Trigger(new UISoundPlayRequested(UISound.Select, 1f));
        }

        private void CreateLevelIndicator(UITK.VisualElement header)
        {
            _levelIndicator = new UITK.VisualElement { name = "MHL_LevelIndicator" };
            _levelIndicator.style.width = 420;
            _levelIndicator.style.height = 62;
            _levelIndicator.style.flexShrink = 0;
            _levelIndicator.style.flexDirection = UITK.FlexDirection.Row;
            _levelIndicator.style.alignItems = UITK.Align.Center;
            _levelIndicator.style.paddingLeft = 7;
            _levelIndicator.style.paddingRight = 7;
            _levelIndicator.style.backgroundColor = new UITK.StyleColor(PanelBg);
            _levelIndicator.style.borderTopLeftRadius = 4;
            _levelIndicator.style.borderTopRightRadius = 4;
            _levelIndicator.style.borderBottomLeftRadius = 4;
            _levelIndicator.style.borderBottomRightRadius = 4;
            SetBorderWidth(_levelIndicator, 1f);
            SetBorderColor(_levelIndicator, PanelBorder);
            _levelIndicator.pickingMode = UITK.PickingMode.Ignore;
            header.Add(_levelIndicator);
            RefreshLevelIndicator();
        }

        private void RefreshLevelIndicator()
        {
            if (_levelIndicator == null)
                return;

            long xp = 0;
            int level = 1;
            string tier = "blue-gold";
            string levelBadgeImage = string.Empty;
            string steamId = TinyBarnMHL.MHLWebsiteLauncher.GetCurrentSteamId();
            if (!string.IsNullOrEmpty(steamId)
                && TinyBarnMHL.MHLRosterData.TryGetPlayer(steamId, out var profile))
            {
                level = Mathf.Max(1, profile.level);
                tier = profile.levelTier;
                xp = Math.Max(0L, profile.xp);
            }

            if (_nativeAchievements != null)
            {
                level = Math.Max(1, _nativeAchievements.level);
                tier = _nativeAchievements.levelTier;
                xp = Math.Max(0L, _nativeAchievements.xp);
                levelBadgeImage = _nativeAchievements.levelBadgeImage;
            }

            string signature = level.ToString(CultureInfo.InvariantCulture)
                + "|" + tier + "|" + xp.ToString(CultureInfo.InvariantCulture)
                + "|" + levelBadgeImage;
            if (string.Equals(signature, _levelIndicatorSignature, StringComparison.Ordinal))
                return;
            _levelIndicatorSignature = signature;

            _levelIndicator.Clear();
            var badge = new UITK.VisualElement { name = "MHL_LevelIndicatorBadge" };
            badge.style.width = 48;
            badge.style.height = 48;
            badge.style.flexShrink = 0;
            badge.style.marginRight = 8;
            badge.pickingMode = UITK.PickingMode.Ignore;
            AddLevelBadgeBackground(badge, 0f, 0f, 48f, 1f);
            if (!string.IsNullOrEmpty(levelBadgeImage))
            {
                var border = new UITK.Image();
                border.pickingMode = UITK.PickingMode.Ignore;
                border.style.position = UITK.Position.Absolute;
                border.style.width = 48;
                border.style.height = 48;
                badge.Add(border);
                LoadPlayerCardImage(levelBadgeImage, border, null);
            }
            AddLevelBadgeNumber(badge, level, tier, 0f, 0f, 48f, 1f);
            _levelIndicator.Add(badge);

            var levelDetails = new UITK.VisualElement();
            levelDetails.style.flexGrow = 1;
            levelDetails.style.minWidth = 0;
            levelDetails.style.flexDirection = UITK.FlexDirection.Column;
            levelDetails.pickingMode = UITK.PickingMode.Ignore;
            long xpIntoLevel = xp % 10000L;
            var levelLabel = new UITK.Label(
                "LEVEL " + level.ToString(CultureInfo.InvariantCulture)
                + "  |  " + FormatLevelProgressXp(xpIntoLevel) + "/10k");
            levelLabel.style.color = Accent;
            levelLabel.style.fontSize = 11;
            levelLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            levelLabel.pickingMode = UITK.PickingMode.Ignore;
            levelDetails.Add(levelLabel);

            var progressTrack = new UITK.VisualElement();
            progressTrack.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
            progressTrack.style.height = 12;
            progressTrack.style.minHeight = 12;
            progressTrack.style.flexShrink = 0;
            progressTrack.style.marginTop = 6;
            progressTrack.style.backgroundColor = new UITK.StyleColor(ButtonBg);
            progressTrack.style.overflow = UITK.Overflow.Hidden;
            progressTrack.pickingMode = UITK.PickingMode.Ignore;
            var progressFill = new UITK.VisualElement();
            progressFill.style.height = new UITK.Length(100, UITK.LengthUnit.Percent);
            progressFill.style.width = new UITK.Length(
                Mathf.Clamp01(xpIntoLevel / 10000f) * 100, UITK.LengthUnit.Percent);
            progressFill.style.backgroundColor =
                new UITK.StyleColor((Color)new Color32(75, 145, 190, 255));
            progressFill.pickingMode = UITK.PickingMode.Ignore;
            progressTrack.Add(progressFill);
            levelDetails.Add(progressTrack);
            _levelIndicator.Add(levelDetails);

            _levelIndicator.tooltip = "Level " + level.ToString(CultureInfo.InvariantCulture)
                + " | " + xpIntoLevel.ToString("N0", CultureInfo.InvariantCulture)
                + " / 10,000 XP to next level";
        }

        private static string FormatLevelProgressXp(long xp)
        {
            return xp >= 1000
                ? (Math.Floor(xp / 100d) / 10d)
                    .ToString("0.#", CultureInfo.InvariantCulture) + "k"
                : xp.ToString(CultureInfo.InvariantCulture);
        }

        private void RefreshMenuPlayerBanner(bool force = false)
        {
            if (_menuPlayerBannerOverlay != null)
                _menuPlayerBannerOverlay.style.display = DisplayStyle.None;
            if (_isVisible && _bannerEditorProfile != null)
                RenderNativeBannerPreview();
        }

        private void SetEditBannerButtonHoverState(bool hovered)
        {
            _editBannerButtonHovered = hovered;
            SetNativeBannerActionButtonHoverState(_editBannerButton, hovered);
        }

        private void StyleNativeBannerActionButton(UITK.Button button)
        {
            button.style.height = 46;
            button.style.flexGrow = 1;
            button.style.flexShrink = 1;
            button.style.minWidth = 0;
            button.style.paddingLeft = 8;
            button.style.paddingRight = 8;
            button.style.fontSize = 11;
            button.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.letterSpacing = 1;
            button.style.backgroundColor = new UITK.StyleColor(ButtonBg);
            button.style.color = new UITK.StyleColor(Accent);
            button.style.borderTopLeftRadius = 0;
            button.style.borderTopRightRadius = 0;
            button.style.borderBottomLeftRadius = 0;
            button.style.borderBottomRightRadius = 0;
            SetBorderWidth(button, 2f);
            SetBorderColor(button, Accent);
        }

        private void SetNativeBannerActionButtonHoverState(UITK.Button button, bool hovered)
        {
            if (button == null)
                return;

            button.style.backgroundColor = new UITK.StyleColor(hovered ? Accent : ButtonBg);
            button.style.color = new UITK.StyleColor(hovered ? PanelBg : Accent);
            SetBorderColor(button, Accent);
        }

        private void BuildTabPlayers()
        {
            _tabFiveSection.Clear();

            var heading = new UITK.Label("PLAYERS IN SERVER");
            heading.style.color = TextMuted;
            heading.style.fontSize = 11;
            heading.style.letterSpacing = 1.5f;
            heading.style.marginBottom = 8;
            _tabFiveSection.Add(heading);

            _onlinePlayersList = new UITK.VisualElement();
            _onlinePlayersList.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
            _onlinePlayersList.style.flexDirection = UITK.FlexDirection.Row;
            _onlinePlayersList.style.flexWrap = UITK.Wrap.Wrap;
            _onlinePlayersList.style.justifyContent = UITK.Justify.SpaceBetween;
            _onlinePlayersList.RegisterCallback<UITK.GeometryChangedEvent>(evt =>
            {
                if (Mathf.Abs(evt.newRect.width - evt.oldRect.width) > 0.5f)
                    RefreshOnlinePlayerStats(force: true);
            });
            _tabFiveSection.Add(_onlinePlayersList);
            RefreshOnlinePlayerStats(force: true);
        }

        internal void RefreshOnlinePlayerStats(bool force = false)
        {
            using (TinyBarnMHL.MHLPerformanceDiagnostics.Measure(
                TinyBarnMHL.MHLPerformanceMetric.OnlinePlayerRefresh))
                RefreshOnlinePlayerStatsCore(force);
        }

        internal void RefreshPlayerBanners(bool force = false)
        {
            RefreshOnlinePlayerStats(force);
            RefreshMenuPlayerBanner();
            if (_isVisible && !_bannerEditorLoading && !_bannerEditorDirty
                && _bannerEditorProfile == null)
                LoadNativeBannerEditor();
        }

        private void RefreshOnlinePlayerStatsCore(bool force)
        {
            if (_onlinePlayersList == null)
                return;

            var playerManager = MHLGameApi.Players;
            var players = playerManager != null ? playerManager.GetPlayers() : null;
            Debug.Log("[MHL:UI] Refreshing Players tab: force=" + force
                + ", PlayerManager=" + (playerManager != null)
                + ", players=" + (players != null ? players.Count : -1)
                + ", rosterAvailable=" + TinyBarnMHL.MHLRosterData.IsAvailable);
            if ((players == null || players.Count == 0)
                && TinyBarnMHL.MHLScoreboardIntegration.IsActiveNetworkSession()
                && _onlinePlayersList.childCount > 0)
                return;

            const float cardGap = 12f;
            float listWidth = _onlinePlayersList.resolvedStyle.width;
            float cardWidth = listWidth > 0
                ? Mathf.Min(220f, (listWidth - cardGap * 2) / 3f)
                : 200f;
            cardWidth = Mathf.Max(1f, cardWidth);
            float cardScale = cardWidth / 430f;
            var signature = new StringBuilder();
            string localSteamId = TinyBarnMHL.MHLWebsiteLauncher.GetCurrentSteamId();
            if (players != null)
            {
                foreach (var player in players)
                {
                    if (player == null)
                        continue;

                    string steamId = player.SteamId != null
                        ? player.SteamId
                        : string.Empty;
                    string name = player.Username.ToString();
                    signature.Append(steamId).Append('|')
                        .Append(name).Append('|')
                        .Append(player.Role).Append('|');
                    if (TinyBarnMHL.MHLRosterData.TryGetProfileStats(steamId, out var profile))
                    {
                        signature.Append(GetBannerProfileSignature(profile));
                    }
                    signature.Append(';');
                }
            }

            string currentSignature = signature.ToString()
                + "|" + (players != null ? players.Count : -1)
                + "|" + localSteamId;
            if (!force && string.Equals(_onlinePlayersSignature, currentSignature, StringComparison.Ordinal))
                return;

            _onlinePlayersSignature = currentSignature;
            _onlinePlayersList.Clear();
            if (players == null || players.Count == 0)
            {
                var empty = new UITK.Label("No players are currently connected.");
                empty.style.color = TextMuted;
                empty.style.whiteSpace = UITK.WhiteSpace.Normal;
                _onlinePlayersList.Add(empty);
                return;
            }

            foreach (var player in players)
            {
                if (player == null)
                    continue;

                string steamId = player.SteamId != null
                    ? player.SteamId
                    : string.Empty;
                try
                {
                    var card = CreateOnlinePlayerCard(
                        player,
                        cardWidth,
                        cardScale,
                        cardGap,
                        !string.IsNullOrEmpty(localSteamId)
                            && string.Equals(steamId, localSteamId, StringComparison.Ordinal));
                    _onlinePlayersList.Add(card);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MHL:UI] Could not render player card for " + steamId
                        + ": " + ex.GetType().FullName + ": " + ex.Message
                        + "\n" + ex.StackTrace);
                }
            }
        }

        internal UITK.VisualElement CreateMatchIntroPlayerCard(Player player, float cardWidth)
        {
            float cardScale = cardWidth / 430f;
            var card = CreateOnlinePlayerCard(player, cardWidth, cardScale, 0f);
            card.style.position = Position.Absolute;
            SetPlayerCardPickingMode(card);
            return card;
        }

        internal UITK.VisualElement CreateMatchIntroLevelBadge(
            int level, string tier, string badgeImage, float size)
        {
            var badge = new UITK.VisualElement { name = "MHL_PostGameLevelBadge" };
            SetMatchIntroLevelBadge(badge, level, tier, badgeImage, size);
            return badge;
        }

        internal void SetMatchIntroLevelBadge(
            UITK.VisualElement badge, int level, string tier, string badgeImage, float size)
        {
            if (badge == null)
                return;

            badge.Clear();
            badge.style.width = size;
            badge.style.height = size;
            badge.style.flexShrink = 0;
            badge.pickingMode = UITK.PickingMode.Ignore;
            AddLevelBadgeBackground(badge, 0f, 0f, size, 1f);
            if (!string.IsNullOrEmpty(badgeImage))
            {
                var image = new UITK.Image();
                image.pickingMode = UITK.PickingMode.Ignore;
                image.style.position = UITK.Position.Absolute;
                image.style.width = size;
                image.style.height = size;
                badge.Add(image);
                LoadPlayerCardImage(badgeImage, image, null);
            }
            AddLevelBadgeNumber(badge, level, tier, 0f, 0f, size, 1f);
        }

        private static void SetPlayerCardPickingMode(UITK.VisualElement element)
        {
            element.pickingMode = UITK.PickingMode.Ignore;
            foreach (UITK.VisualElement child in element.Children())
                SetPlayerCardPickingMode(child);
        }

        private UITK.VisualElement CreateOnlinePlayerCard(
            Player player, float cardWidth, float cardScale, float cardGap, bool isOwnCard = false)
        {
            string steamId = player.SteamId != null
                ? player.SteamId
                : string.Empty;
            bool hasProfile = TinyBarnMHL.MHLRosterData.TryGetProfileStats(steamId, out var profile);
            if (!hasProfile)
                TinyBarnMHL.MHLIceCapSync.RequestIncompletePlayerDataRefresh(steamId);
            var bannerFrame = CreatePlayerBannerFrame(
                cardWidth * 1200f / 849f,
                steamId,
                hasProfile ? profile : null,
                cardScale,
                isOwnCard);
            bannerFrame.name = "MHL_OnlinePlayerBanner";
            bannerFrame.style.marginBottom = cardGap;
            if (!hasProfile)
                bannerFrame.Add(CreateUnavailablePlayerBannerPlaceholder(cardScale));
            return bannerFrame;
        }

        private UITK.VisualElement CreateUnavailablePlayerBannerPlaceholder(float cardScale)
        {
            var placeholder = new UITK.VisualElement();
            placeholder.style.position = Position.Absolute;
            placeholder.style.left = 0;
            placeholder.style.right = 0;
            placeholder.style.top = 0;
            placeholder.style.bottom = 0;
            placeholder.style.flexDirection = FlexDirection.Column;
            placeholder.style.alignItems = Align.Center;
            placeholder.style.justifyContent = Justify.Center;
            placeholder.pickingMode = PickingMode.Ignore;

            var title = new UITK.Label("MHL");
            title.style.color = Accent;
            title.style.fontSize = Mathf.Max(18f, 32f * cardScale);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.letterSpacing = 4f * cardScale;
            title.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            placeholder.Add(title);

            var subtitle = new UITK.Label("player banner");
            subtitle.style.color = TextMuted;
            subtitle.style.fontSize = Mathf.Max(10f, 11f * cardScale);
            subtitle.style.letterSpacing = Mathf.Max(1f, 3f * cardScale);
            subtitle.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            placeholder.Add(subtitle);
            return placeholder;
        }

        internal UITK.VisualElement CreateLeaderboardPlayerBannerPreview(
            string steamId, TinyBarnMHL.MHLRosterPlayer profile)
        {
            const float bannerHeight = 240f;
            var frame = CreatePlayerBannerFrame(
                bannerHeight, steamId, profile, 0.5f, false, false);
            frame.name = "MHL_LeaderboardPlayerBannerPreview";
            if (profile == null)
                frame.Add(CreateUnavailablePlayerBannerPlaceholder(0.5f));
            return frame;
        }

        private UITK.VisualElement CreatePlayerBannerFrame(
            float height,
            string steamId,
            TinyBarnMHL.MHLRosterPlayer profile,
            float cardScale,
            bool isOwnCard,
            bool logDetails = true)
        {
            float width = height * 849f / 1200f;
            float unit = width / 849f;
            var frame = new UITK.VisualElement();
            frame.style.width = Mathf.Ceil(width);
            frame.style.height = Mathf.Ceil(height);
            frame.style.flexShrink = 0;
            frame.style.position = UITK.Position.Relative;
            frame.style.overflow = UITK.Overflow.Visible;
            frame.style.backgroundColor = new UITK.StyleColor(RowBg);
            var bannerCanvas = new UITK.VisualElement();
            bannerCanvas.pickingMode = UITK.PickingMode.Ignore;
            bannerCanvas.style.position = UITK.Position.Absolute;
            bannerCanvas.style.left = 0;
            bannerCanvas.style.top = 0;
            bannerCanvas.style.width = Mathf.Ceil(width);
            bannerCanvas.style.height = Mathf.Ceil(height);
            bannerCanvas.style.overflow = UITK.Overflow.Hidden;
            bannerCanvas.style.backgroundColor = new UITK.StyleColor(RowBg);
            frame.Add(bannerCanvas);

            if (profile == null)
            {
                if (isOwnCard)
                {
                    var fallback = new UITK.Label("ADD PLAYER BANNER");
                    fallback.style.position = UITK.Position.Absolute;
                    fallback.style.left = 0;
                    fallback.style.right = 0;
                    fallback.style.top = 0;
                    fallback.style.bottom = 0;
                    fallback.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
                    fallback.style.color = TextMuted;
                    fallback.RegisterCallback<UITK.ClickEvent>(evt =>
                        TinyBarnMHL.MHLWebsiteLauncher.OpenInSteamOverlayOrBrowser(
                            TinyBarnMHL.MHLWebsiteLauncher.PlayerBannerUrl));
                    frame.Add(fallback);
                }
                return frame;
            }

            if (logDetails)
            {
                Debug.Log("[MHL:UI] Building complete portrait for " + profile.steamId
                    + ": " + width.ToString("F1", CultureInfo.InvariantCulture) + "x"
                    + height.ToString("F1", CultureInfo.InvariantCulture)
                    + ", sprites=" + CountBannerAssets(profile.bannerSprites, profile.backgroundSprites,
                        profile.borderSprites, profile.helmetSprites, profile.torsoSprites,
                        profile.stickSprites, profile.puckSprites)
                    + ", badges=" + (profile.badges != null ? profile.badges.Length : 0)
                    + ", customLayers=" + (profile.bannerLayers != null ? profile.bannerLayers.Length : 0)
                    + ", equippedStats=" + (profile.equippedStats != null ? string.Join(",", profile.equippedStats) : string.Empty));
            }
            var config = profile.bannerConfig ?? new TinyBarnMHL.MHLBannerConfig();
            var defaults = profile.bannerDefaults ?? new TinyBarnMHL.MHLBannerDefaults();
            if (defaults.playerNameTransform == null) defaults.playerNameTransform = new TinyBarnMHL.MHLBannerTransform { x = 424.5f, y = 45f, scale = 1f };
            if (defaults.playerValueTransform == null) defaults.playerValueTransform = new TinyBarnMHL.MHLBannerTransform { x = 50f, y = 120f, scale = 1f };

            var collections = new Dictionary<string, TinyBarnMHL.MHLBannerAsset[]>(StringComparer.Ordinal)
            {
                { "banner", profile.bannerSprites },
                { "border", profile.borderSprites },
                { "background", profile.backgroundSprites },
                { "helmet", profile.helmetSprites },
                { "torso", profile.torsoSprites },
                { "stick", profile.stickSprites },
                { "puck", profile.puckSprites },
            };
            string activePose = !string.IsNullOrEmpty(config.poseId) ? config.poseId : defaults.poseId;
            var validKeys = new HashSet<string>(StringComparer.Ordinal)
                { "badges", "stick", "torso", "helmet", "puck", "border" };
            if (profile.bannerLayers != null)
                foreach (var layer in profile.bannerLayers)
                    if (layer != null) validKeys.Add("custom:" + layer.id);
            var layerOrder = new List<string>();
            if (defaults.layerOrder != null)
                foreach (string key in defaults.layerOrder)
                    if (validKeys.Contains(key) && !layerOrder.Contains(key)) layerOrder.Add(key);
            foreach (string key in new[] { "border", "badges", "stick", "torso", "helmet" })
                if (!layerOrder.Contains(key)) layerOrder.Add(key);
            if (profile.bannerLayers != null)
                foreach (var layer in profile.bannerLayers)
                    if (layer != null)
                    {
                        string key = "custom:" + layer.id;
                        if (!layerOrder.Contains(key)) layerOrder.Insert(0, key);
                    }

            for (int layerIndex = layerOrder.Count - 1; layerIndex >= 0; layerIndex--)
            {
                string key = layerOrder[layerIndex];
                int zIndex = 10 + layerOrder.Count - layerOrder.IndexOf(key);
                if (key.StartsWith("custom:", StringComparison.Ordinal))
                {
                    var layer = profile.bannerLayers == null ? null : Array.Find(profile.bannerLayers, candidate => candidate != null && ("custom:" + candidate.id) == key);
                    if (layer != null)
                        AddBannerAssetImage(bannerCanvas, layer.image, layer.naturalWidth, layer.naturalHeight, layer.transform, unit, zIndex, profile);
                    continue;
                }
                if (key == "badges") continue;
                string collectionKey = key == "border" ? "border" :
                    key == "helmet" ? "helmet" :
                    key == "torso" ? "torso" :
                    key == "stick" ? "stick" : "puck";
                string selectedId = collectionKey == "helmet" ? config.helmetSpriteId :
                    collectionKey == "border" ? config.borderSpriteId :
                    collectionKey == "torso" ? config.torsoSpriteId :
                    collectionKey == "stick" ? config.stickSpriteId : config.puckSpriteId;
                string defaultId = collectionKey == "helmet" ? defaults.helmet :
                    collectionKey == "border" ? defaults.border :
                    collectionKey == "torso" ? defaults.torso :
                    collectionKey == "stick" ? defaults.stick : defaults.puck;
                var assets = collections[collectionKey];
                var item = FindBannerAsset(assets, activePose, selectedId, defaultId);
                var layerTarget = key == "border" ? frame : bannerCanvas;
                if (item != null && key != "torso")
                {
                    var transform = item.transform != null ? item.transform : new TinyBarnMHL.MHLBannerTransform { x = 334f, y = 510f, scale = 1f };
                    AddBannerAssetImage(layerTarget, item.image, item.naturalWidth, item.naturalHeight, transform, unit, zIndex, profile);
                }

                if (key == "torso" && item != null)
                {
                    var paired = FindPairedBackground(profile.backgroundSprites, activePose, item.name);
                    if (paired != null)
                        AddBannerAssetImage(bannerCanvas, paired.image, paired.naturalWidth, paired.naturalHeight,
                            paired.transform != null ? paired.transform : new TinyBarnMHL.MHLBannerTransform(), unit, zIndex, profile);
                    if (item != null)
                        AddBannerAssetImage(bannerCanvas, item.image, item.naturalWidth, item.naturalHeight,
                            item.transform != null ? item.transform : new TinyBarnMHL.MHLBannerTransform { x = 334f, y = 510f, scale = 1f },
                            unit, zIndex, profile);
                }
            }

            var nameTransform = defaults.playerNameTransform;
            if (defaults.canvasVersion < 5)
                nameTransform = new TinyBarnMHL.MHLBannerTransform
                {
                    x = 424.5f,
                    y = nameTransform.y,
                    scale = nameTransform.scale
                };
            AddBannerText(bannerCanvas, !string.IsNullOrEmpty(profile.name) ? profile.name : "Player",
                "name", nameTransform, unit, 100, true);
            long value = !string.IsNullOrEmpty(profile.position)
                && profile.position.Equals("Goalie", StringComparison.OrdinalIgnoreCase)
                    ? profile.goalieValue : profile.skaterValue;
            AddBannerText(bannerCanvas, FormatWebsiteBannerValue(value),
                "value", defaults.playerValueTransform, unit, 100, false);

            for (int i = 0; i < 3; i++)
            {
                var badgeTransform = defaults.badgeTransforms != null && i < defaults.badgeTransforms.Length
                    ? defaults.badgeTransforms[i] : null;
                if (badgeTransform == null)
                    badgeTransform = new TinyBarnMHL.MHLBannerTransform { x = new[] { 50f, 332f, 614f }[i], y = 180f, scale = 1f };
                if (defaults.canvasVersion < 6)
                {
                    float migratedScale = badgeTransform.scale * 184f / 400f;
                    float inset = (500f - 400f) * migratedScale / 2f;
                    badgeTransform = new TinyBarnMHL.MHLBannerTransform
                    {
                        x = badgeTransform.x - inset,
                        y = badgeTransform.y - inset,
                        scale = migratedScale
                    };
                }
                var badgeAsset = i < profile.badges.Length
                    ? profile.badges[i] : null;
                string badgePath = string.Empty;
                if (i < (profile.badgeSlots ?? new string[3]).Length)
                {
                    string badgeId = profile.badgeSlots[i];
                    badgeAsset = Array.Find(profile.badges, b => b != null && b.unlocked && b.id == badgeId);
                }
                if (badgeAsset == null && i == 0 && !config.defaultBadgeCleared)
                {
                    badgeAsset = profile.badges == null ? null : Array.Find(profile.badges,
                        b => b != null && b.id == defaults.badge && b.unlocked);
                }
                if (badgeAsset != null)
                {
                    badgePath = badgeAsset.image;
                }
                if (badgeAsset != null && badgeAsset.isLevelBadge)
                {
                    const float badgeFrameSize = 500f;
                    const float badgeImageSize = 400f;
                    float frameScale = Mathf.Clamp(badgeTransform.scale, 0.02f, 5f);
                    float imageScale = frameScale;
                    float frameSize = badgeFrameSize * frameScale;
                    float imageSize = badgeImageSize * imageScale;
                    float left = badgeTransform.x + (frameSize - imageSize) / 2f;
                    float top = badgeTransform.y + (frameSize - imageSize) / 2f;
                    AddLevelBadgeBackground(
                        bannerCanvas, left, top, imageSize, unit);
                    if (!string.IsNullOrEmpty(badgePath))
                    {
                        AddBannerAssetImage(bannerCanvas, badgePath, 400, 400,
                            new TinyBarnMHL.MHLBannerTransform
                            {
                                x = left,
                                y = top,
                                scale = imageScale
                            },
                            unit, 201, profile);
                    }
                    AddLevelBadgeNumber(
                        bannerCanvas, badgeAsset.level, badgeAsset.levelTier,
                        left, top, imageSize, unit);
                }
                else if (!string.IsNullOrEmpty(badgePath))
                {
                    const float badgeFrameSize = 500f;
                    const float badgeImageSize = 400f;
                    const float badgeScaleRatio = 184f / badgeImageSize;
                    float frameScale = Mathf.Clamp(badgeTransform.scale, 0.02f, 5f);
                    float assetScale = badgeAsset.scale != 0f ? badgeAsset.scale : 1f;
                    float imageScale = badgeScaleRatio * Mathf.Clamp(
                        assetScale * (frameScale / badgeScaleRatio), 0.1f, 5f);
                    float frameSize = badgeFrameSize * frameScale;
                    float imageSize = badgeImageSize * imageScale;
                    float left = badgeTransform.x + (frameSize - imageSize) / 2f;
                    float top = badgeTransform.y + (frameSize - imageSize) / 2f;
                    AddBannerAssetImage(bannerCanvas, badgePath, 400, 400,
                        new TinyBarnMHL.MHLBannerTransform { x = left, y = top, scale = imageScale },
                        unit, 200, profile,
                        (image, texture) =>
                        {
                            float imageWidth = texture.width * imageScale;
                            float imageHeight = texture.height * imageScale;
                            image.style.width = imageWidth * unit;
                            image.style.height = imageHeight * unit;
                            image.style.left = (badgeTransform.x + (frameSize - imageWidth) / 2f) * unit;
                            image.style.top = (badgeTransform.y + (frameSize - imageHeight) / 2f) * unit;
                        });
                }
            }

            var equippedStats = profile.equippedStats != null && profile.equippedStats.Length > 0
                ? profile.equippedStats : new[] { "Goals", "Assists", "Saves" };
            for (int i = 0; i < Math.Min(3, equippedStats.Length); i++)
            {
                var labelTransform = defaults.statTransforms != null && i < defaults.statTransforms.Length
                    ? defaults.statTransforms[i] : new TinyBarnMHL.MHLBannerTransform { x = 50f, y = new[] { 760f, 900f, 1040f }[i], scale = 1f };
                var valueTransform = defaults.statValueTransforms != null && i < defaults.statValueTransforms.Length
                    ? defaults.statValueTransforms[i] : new TinyBarnMHL.MHLBannerTransform { x = 50f, y = new[] { 803f, 943f, 1083f }[i], scale = 1f };
                int rank = 0;
                if (profile.statRanks != null)
                    profile.statRanks.TryGetValue(equippedStats[i], out rank);
                if (rank >= 1 && rank <= 3)
                {
                    var rankTransform = new TinyBarnMHL.MHLBannerTransform
                    {
                        x = valueTransform.x,
                        y = valueTransform.y,
                        scale = valueTransform.scale
                    };
                    AddBannerText(bannerCanvas, rank + (rank == 1 ? "st" : rank == 2 ? "nd" : "rd"),
                        rank == 1 ? "rankGold" : rank == 2 ? "rankSilver" : "rankBronze",
                        rankTransform, unit, 302, false);
                    valueTransform = new TinyBarnMHL.MHLBannerTransform
                    {
                        x = valueTransform.x + 50f * valueTransform.scale,
                        y = valueTransform.y,
                        scale = valueTransform.scale
                    };
                }
                AddBannerText(bannerCanvas, equippedStats[i], "statLabel", labelTransform, unit, 300, false);
                string statValue = GetWebsiteBannerStatText(profile, equippedStats[i]);
                AddBannerText(bannerCanvas, statValue, "statValue", valueTransform, unit, 301, false);
            }

            return frame;
        }

        private static TinyBarnMHL.MHLBannerAsset FindBannerAsset(
            TinyBarnMHL.MHLBannerAsset[] assets,
            string poseId,
            string selectedId,
            string defaultId)
        {
            if (assets == null) return null;
            TinyBarnMHL.MHLBannerAsset first = null;
            foreach (var asset in assets)
            {
                if (asset == null || string.IsNullOrEmpty(asset.image) || !asset.unlocked)
                    continue;
                if (!string.IsNullOrEmpty(poseId)
                    && !string.IsNullOrEmpty(asset.poseId)
                    && !string.Equals(asset.poseId, poseId, StringComparison.Ordinal))
                    continue;
                if (first == null) first = asset;
                if (string.Equals(asset.id, selectedId, StringComparison.Ordinal))
                    return asset;
            }
            if (!string.IsNullOrEmpty(defaultId))
            {
                foreach (var asset in assets)
                    if (asset != null && asset.unlocked
                        && string.Equals(asset.id, defaultId, StringComparison.Ordinal)
                        && (string.IsNullOrEmpty(poseId) || string.IsNullOrEmpty(asset.poseId)
                            || string.Equals(asset.poseId, poseId, StringComparison.Ordinal)))
                        return asset;
            }
            return first;
        }

        private static int CountBannerAssets(params TinyBarnMHL.MHLBannerAsset[][] collections)
        {
            int count = 0;
            if (collections == null) return count;
            foreach (var collection in collections)
                if (collection != null)
                    count += collection.Length;
            return count;
        }

        private static TinyBarnMHL.MHLBannerAsset FindPairedBackground(
            TinyBarnMHL.MHLBannerAsset[] assets, string poseId, string torsoName)
        {
            if (assets == null) return null;
            string name = (torsoName ?? string.Empty).Trim().ToLowerInvariant();
            foreach (var asset in assets)
                if (asset != null && asset.unlocked
                    && !string.IsNullOrEmpty(asset.image)
                    && (string.IsNullOrEmpty(poseId) || string.Equals(asset.poseId, poseId, StringComparison.Ordinal))
                    && string.Equals((asset.name ?? string.Empty).Trim(), name, StringComparison.OrdinalIgnoreCase))
                    return asset;
            return null;
        }

        private static string GetBannerVersionedImagePath(
            string imagePath,
            TinyBarnMHL.MHLRosterPlayer profile)
        {
            if (string.IsNullOrEmpty(imagePath) || profile == null)
                return imagePath;
            string signature = GetBannerAssetSignature(profile);
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                foreach (char value in signature)
                {
                    hash ^= value;
                    hash *= 1099511628211UL;
                }
                return imagePath + (imagePath.IndexOf('?') >= 0 ? "&" : "?")
                    + "mhl=" + hash.ToString("x16", CultureInfo.InvariantCulture);
            }
        }

        private static string GetBannerProfileSignature(TinyBarnMHL.MHLRosterPlayer profile)
        {
            var signature = new StringBuilder();
            AppendBannerSignature(signature, profile.name);
            AppendBannerSignature(signature, profile.position);
            AppendBannerSignature(signature, profile.skaterValue);
            AppendBannerSignature(signature, profile.goalieValue);
            AppendBannerSignature(signature, profile.goals);
            AppendBannerSignature(signature, profile.volleyGoals);
            AppendBannerSignature(signature, profile.assists);
            AppendBannerSignature(signature, profile.saves);
            AppendBannerSignature(signature, profile.wins);
            AppendBannerSignature(signature, profile.losses);
            AppendBannerSignature(signature, profile.stickSaves);
            AppendBannerSignature(signature, profile.bodySaves);
            AppendBannerSignature(signature, profile.passes);
            AppendBannerSignature(signature, profile.gamesPlayed);
            AppendBannerSignature(signature, profile.savePercentageTotalBasisPoints);
            AppendBannerSignature(signature, profile.savePercentageGames);
            AppendBannerSignature(signature, profile.gamesScoredIn);
            AppendBannerSignature(signature, profile.gamesWith3Goals);
            AppendBannerSignature(signature, profile.gamesWith5Goals);
            AppendBannerSignature(signature, profile.gamesWith10Goals);
            AppendBannerSignature(signature, profile.gamesWith100PercentSavePercentage);
            AppendBannerSignature(signature, profile.gamesWith10Saves);
            AppendBannerSignature(signature, profile.gamesWith20Saves);
            AppendBannerSignature(signature, profile.gamesWith30Saves);
            AppendBannerSignature(signature, profile.statsAvailable);
            AppendBannerSignature(signature, profile.bannerImage);
            AppendBannerSignature(signature, profile.borderImage);
            AppendBannerSignature(signature, profile.helmetImage);
            AppendBannerSignature(signature, profile.torsoImage);
            AppendBannerSignature(signature, profile.stickImage);
            AppendBannerSignature(signature, profile.puckImage);
            AppendBannerSignature(signature, profile.defaultBannerImage);
            AppendBannerSignature(signature, profile.defaultBorderImage);
            AppendBannerSignature(signature, profile.defaultHelmetImage);
            AppendBannerSignature(signature, profile.defaultTorsoImage);
            AppendBannerSignature(signature, profile.defaultStickImage);
            AppendBannerSignature(signature, profile.defaultPuckImage);
            AppendBannerSignature(signature, profile.badgeImages);
            AppendBannerSignature(signature, profile.defaultBadgeImages);
            AppendBannerSignature(signature, profile.badgeSlots);
            AppendBannerSignature(signature, profile.equippedStats);
            AppendBannerSignature(signature, profile.badgeTransforms);
            AppendBannerTransformSignature(signature, profile.bannerTransform);
            AppendBannerTransformSignature(signature, profile.helmetTransform);
            AppendBannerTransformSignature(signature, profile.torsoTransform);
            AppendBannerTransformSignature(signature, profile.stickTransform);
            AppendBannerTransformSignature(signature, profile.puckTransform);
            AppendBannerConfigSignature(signature, profile.bannerConfig);
            AppendBannerDefaultsSignature(signature, profile.bannerDefaults);
            AppendBannerLayersSignature(signature, profile.bannerLayers);
            AppendBannerAssetsSignature(signature, profile.badges);
            AppendBannerAssetsSignature(signature, profile.bannerSprites);
            AppendBannerAssetsSignature(signature, profile.borderSprites);
            AppendBannerAssetsSignature(signature, profile.backgroundSprites);
            AppendBannerAssetsSignature(signature, profile.helmetSprites);
            AppendBannerAssetsSignature(signature, profile.torsoSprites);
            AppendBannerAssetsSignature(signature, profile.stickSprites);
            AppendBannerAssetsSignature(signature, profile.puckSprites);

            if (profile.statRanks == null)
            {
                AppendBannerSignature(signature, "null");
            }
            else
            {
                var keys = new List<string>(profile.statRanks.Keys);
                keys.Sort(StringComparer.Ordinal);
                AppendBannerSignature(signature, keys.Count);
                foreach (string key in keys)
                {
                    AppendBannerSignature(signature, key);
                    AppendBannerSignature(signature, profile.statRanks[key]);
                }
            }

            return signature.ToString();
        }

        private static string GetBannerAssetSignature(TinyBarnMHL.MHLRosterPlayer profile)
        {
            var signature = new StringBuilder();
            AppendBannerSignature(signature, profile.bannerImage);
            AppendBannerSignature(signature, profile.borderImage);
            AppendBannerSignature(signature, profile.helmetImage);
            AppendBannerSignature(signature, profile.torsoImage);
            AppendBannerSignature(signature, profile.stickImage);
            AppendBannerSignature(signature, profile.puckImage);
            AppendBannerSignature(signature, profile.defaultBannerImage);
            AppendBannerSignature(signature, profile.defaultBorderImage);
            AppendBannerSignature(signature, profile.defaultHelmetImage);
            AppendBannerSignature(signature, profile.defaultTorsoImage);
            AppendBannerSignature(signature, profile.defaultStickImage);
            AppendBannerSignature(signature, profile.defaultPuckImage);
            AppendBannerSignature(signature, profile.badgeImages);
            AppendBannerSignature(signature, profile.defaultBadgeImages);
            AppendBannerSignature(signature, profile.badgeSlots);
            AppendBannerSignature(signature, profile.badgeTransforms);
            AppendBannerTransformSignature(signature, profile.bannerTransform);
            AppendBannerTransformSignature(signature, profile.helmetTransform);
            AppendBannerTransformSignature(signature, profile.torsoTransform);
            AppendBannerTransformSignature(signature, profile.stickTransform);
            AppendBannerTransformSignature(signature, profile.puckTransform);
            AppendBannerAssetConfigSignature(signature, profile.bannerConfig);
            AppendBannerAssetDefaultsSignature(signature, profile.bannerDefaults);
            AppendBannerLayersSignature(signature, profile.bannerLayers);
            AppendBannerAssetsSignature(signature, profile.badges);
            AppendBannerAssetsSignature(signature, profile.bannerSprites);
            AppendBannerAssetsSignature(signature, profile.borderSprites);
            AppendBannerAssetsSignature(signature, profile.backgroundSprites);
            AppendBannerAssetsSignature(signature, profile.helmetSprites);
            AppendBannerAssetsSignature(signature, profile.torsoSprites);
            AppendBannerAssetsSignature(signature, profile.stickSprites);
            AppendBannerAssetsSignature(signature, profile.puckSprites);
            return signature.ToString();
        }

        private static void AppendBannerSignature(StringBuilder signature, string value)
        {
            value = value ?? string.Empty;
            signature.Append(value.Length).Append(':').Append(value).Append('|');
        }

        private static void AppendBannerSignature(StringBuilder signature, long value)
        {
            signature.Append(value.ToString(CultureInfo.InvariantCulture)).Append('|');
        }

        private static void AppendBannerSignature(StringBuilder signature, int value)
        {
            signature.Append(value.ToString(CultureInfo.InvariantCulture)).Append('|');
        }

        private static void AppendBannerSignature(StringBuilder signature, bool value)
        {
            signature.Append(value ? '1' : '0').Append('|');
        }

        private static void AppendBannerSignature(StringBuilder signature, string[] values)
        {
            if (values == null)
            {
                AppendBannerSignature(signature, "null");
                return;
            }
            AppendBannerSignature(signature, values.Length);
            foreach (string value in values)
                AppendBannerSignature(signature, value);
        }

        private static void AppendBannerTransformSignature(
            StringBuilder signature, TinyBarnMHL.MHLBannerTransform transform)
        {
            if (transform == null)
            {
                AppendBannerSignature(signature, "null");
                return;
            }
            AppendBannerSignature(signature, transform.x.ToString("R", CultureInfo.InvariantCulture));
            AppendBannerSignature(signature, transform.y.ToString("R", CultureInfo.InvariantCulture));
            AppendBannerSignature(signature, transform.scale.ToString("R", CultureInfo.InvariantCulture));
            AppendBannerSignature(signature, transform.rotation.ToString("R", CultureInfo.InvariantCulture));
            AppendBannerSignature(signature, transform.equipped);
        }

        private static void AppendBannerSignature(
            StringBuilder signature, TinyBarnMHL.MHLBannerTransform[] transforms)
        {
            if (transforms == null)
            {
                AppendBannerSignature(signature, "null");
                return;
            }
            AppendBannerSignature(signature, transforms.Length);
            foreach (var transform in transforms)
                AppendBannerTransformSignature(signature, transform);
        }

        private static void AppendBannerAssetsSignature(
            StringBuilder signature, TinyBarnMHL.MHLBannerAsset[] assets)
        {
            if (assets == null)
            {
                AppendBannerSignature(signature, "null");
                return;
            }
            AppendBannerSignature(signature, assets.Length);
            foreach (var asset in assets)
            {
                if (asset == null)
                {
                    AppendBannerSignature(signature, "null");
                    continue;
                }
                AppendBannerSignature(signature, asset.id);
                AppendBannerSignature(signature, asset.name);
                AppendBannerSignature(signature, asset.poseId);
                AppendBannerSignature(signature, asset.image);
                AppendBannerSignature(signature, asset.naturalWidth);
                AppendBannerSignature(signature, asset.naturalHeight);
                AppendBannerSignature(signature, asset.scale.ToString("R", CultureInfo.InvariantCulture));
                AppendBannerSignature(signature, asset.unlocked);
                AppendBannerTransformSignature(signature, asset.transform);
            }
        }

        private static void AppendBannerLayersSignature(
            StringBuilder signature, TinyBarnMHL.MHLBannerLayer[] layers)
        {
            if (layers == null)
            {
                AppendBannerSignature(signature, "null");
                return;
            }
            AppendBannerSignature(signature, layers.Length);
            foreach (var layer in layers)
            {
                if (layer == null)
                {
                    AppendBannerSignature(signature, "null");
                    continue;
                }
                AppendBannerSignature(signature, layer.id);
                AppendBannerSignature(signature, layer.name);
                AppendBannerSignature(signature, layer.image);
                AppendBannerSignature(signature, layer.naturalWidth);
                AppendBannerSignature(signature, layer.naturalHeight);
                AppendBannerTransformSignature(signature, layer.transform);
            }
        }

        private static void AppendBannerAssetConfigSignature(
            StringBuilder signature, TinyBarnMHL.MHLBannerConfig config)
        {
            if (config == null)
            {
                AppendBannerSignature(signature, "null");
                return;
            }
            AppendBannerSignature(signature, config.poseId);
            AppendBannerSignature(signature, config.bannerSpriteId);
            AppendBannerSignature(signature, config.borderSpriteId);
            AppendBannerSignature(signature, config.backgroundSpriteId);
            AppendBannerSignature(signature, config.helmetSpriteId);
            AppendBannerSignature(signature, config.torsoSpriteId);
            AppendBannerSignature(signature, config.stickSpriteId);
            AppendBannerSignature(signature, config.puckSpriteId);
            AppendBannerSignature(signature, config.defaultBadgeCleared);
            AppendBannerSignature(signature, config.badgeTransforms);
            AppendBannerTransformSignature(signature, config.bannerTransform);
            AppendBannerTransformSignature(signature, config.helmetTransform);
            AppendBannerTransformSignature(signature, config.torsoTransform);
            AppendBannerTransformSignature(signature, config.stickTransform);
            AppendBannerTransformSignature(signature, config.puckTransform);
        }

        private static void AppendBannerAssetDefaultsSignature(
            StringBuilder signature, TinyBarnMHL.MHLBannerDefaults defaults)
        {
            if (defaults == null)
            {
                AppendBannerSignature(signature, "null");
                return;
            }
            AppendBannerSignature(signature, defaults.badge);
            AppendBannerSignature(signature, defaults.banner);
            AppendBannerSignature(signature, defaults.border);
            AppendBannerSignature(signature, defaults.poseId);
            AppendBannerSignature(signature, defaults.background);
            AppendBannerSignature(signature, defaults.helmet);
            AppendBannerSignature(signature, defaults.torso);
            AppendBannerSignature(signature, defaults.stick);
            AppendBannerSignature(signature, defaults.puck);
            AppendBannerSignature(signature, defaults.badgeTransforms);
            AppendBannerSignature(signature, defaults.layerOrder);
            AppendBannerSignature(signature, defaults.canvasVersion);
        }

        private static void AppendBannerConfigSignature(
            StringBuilder signature, TinyBarnMHL.MHLBannerConfig config)
        {
            if (config == null)
            {
                AppendBannerSignature(signature, "null");
                return;
            }
            AppendBannerSignature(signature, config.poseId);
            AppendBannerSignature(signature, config.bannerSpriteId);
            AppendBannerSignature(signature, config.borderSpriteId);
            AppendBannerSignature(signature, config.backgroundSpriteId);
            AppendBannerSignature(signature, config.helmetSpriteId);
            AppendBannerSignature(signature, config.torsoSpriteId);
            AppendBannerSignature(signature, config.stickSpriteId);
            AppendBannerSignature(signature, config.puckSpriteId);
            AppendBannerSignature(signature, config.defaultBadgeCleared);
            AppendBannerSignature(signature, config.equippedStats);
            AppendBannerSignature(signature, config.badgeTransforms);
            AppendBannerTransformSignature(signature, config.bannerTransform);
            AppendBannerTransformSignature(signature, config.helmetTransform);
            AppendBannerTransformSignature(signature, config.torsoTransform);
            AppendBannerTransformSignature(signature, config.stickTransform);
            AppendBannerTransformSignature(signature, config.puckTransform);
        }

        private static void AppendBannerDefaultsSignature(
            StringBuilder signature, TinyBarnMHL.MHLBannerDefaults defaults)
        {
            if (defaults == null)
            {
                AppendBannerSignature(signature, "null");
                return;
            }
            AppendBannerSignature(signature, defaults.badge);
            AppendBannerSignature(signature, defaults.banner);
            AppendBannerSignature(signature, defaults.border);
            AppendBannerSignature(signature, defaults.poseId);
            AppendBannerSignature(signature, defaults.background);
            AppendBannerSignature(signature, defaults.helmet);
            AppendBannerSignature(signature, defaults.torso);
            AppendBannerSignature(signature, defaults.stick);
            AppendBannerSignature(signature, defaults.puck);
            AppendBannerSignature(signature, defaults.badgeTransforms);
            AppendBannerSignature(signature, defaults.statTransforms);
            AppendBannerSignature(signature, defaults.statValueTransforms);
            AppendBannerTransformSignature(signature, defaults.playerNameTransform);
            AppendBannerTransformSignature(signature, defaults.playerValueTransform);
            AppendBannerSignature(signature, defaults.layerOrder);
            AppendBannerSignature(signature, defaults.canvasVersion);
        }

        private void AddBannerAssetImage(
            UITK.VisualElement frame,
            string path,
            int naturalWidth,
            int naturalHeight,
            TinyBarnMHL.MHLBannerTransform transform,
            float unit,
            int zIndex,
            TinyBarnMHL.MHLRosterPlayer profile,
            Action<UITK.Image, Texture2D> onImageLoaded = null)
        {
            if (string.IsNullOrEmpty(path)) return;
            transform = transform ?? new TinyBarnMHL.MHLBannerTransform();
            float scale = Mathf.Clamp(transform.scale, 0.02f, 5f);
            int width = naturalWidth > 0 ? naturalWidth : 260;
            int height = naturalHeight > 0 ? naturalHeight : 260;
            var image = new UITK.Image();
            image.pickingMode = UITK.PickingMode.Ignore;
            image.style.position = UITK.Position.Absolute;
            image.style.width = width * scale * unit;
            image.style.height = height * scale * unit;
            image.style.left = transform.x * unit;
            image.style.top = transform.y * unit;
            frame.Add(image);
            Action<Texture2D> imageLoaded = null;
            if (onImageLoaded != null)
                imageLoaded = texture => onImageLoaded(image, texture);
            LoadPlayerCardImage(GetBannerVersionedImagePath(path, profile), image, null, imageLoaded);
        }

        private static void AddLevelBadgeBackground(
            UITK.VisualElement frame,
            float x,
            float y,
            float size,
            float unit)
        {
            var circle = new UITK.VisualElement();
            circle.pickingMode = UITK.PickingMode.Ignore;
            circle.style.position = UITK.Position.Absolute;
            circle.style.left = x * unit;
            circle.style.top = y * unit;
            circle.style.width = size * unit;
            circle.style.height = size * unit;
            circle.style.borderTopWidth = Mathf.Max(1f, 6f * unit);
            circle.style.borderBottomWidth = Mathf.Max(1f, 6f * unit);
            circle.style.borderLeftWidth = Mathf.Max(1f, 6f * unit);
            circle.style.borderRightWidth = Mathf.Max(1f, 6f * unit);
            circle.style.borderTopColor = new UITK.StyleColor(Accent);
            circle.style.borderBottomColor = new UITK.StyleColor(Accent);
            circle.style.borderLeftColor = new UITK.StyleColor(Accent);
            circle.style.borderRightColor = new UITK.StyleColor(Accent);
            circle.style.borderTopLeftRadius = size * unit * 0.5f;
            circle.style.borderTopRightRadius = size * unit * 0.5f;
            circle.style.borderBottomLeftRadius = size * unit * 0.5f;
            circle.style.borderBottomRightRadius = size * unit * 0.5f;
            frame.Add(circle);
        }

        private static void AddLevelBadgeNumber(
            UITK.VisualElement frame,
            int level,
            string tier,
            float x,
            float y,
            float size,
            float unit)
        {
            var label = new UITK.Label(Math.Max(1, level).ToString(CultureInfo.InvariantCulture));
            label.pickingMode = UITK.PickingMode.Ignore;
            label.style.position = UITK.Position.Absolute;
            label.style.left = (x + size * 0.1f) * unit;
            label.style.top = (y + size * 0.1f) * unit;
            label.style.width = size * 0.8f * unit;
            label.style.height = size * 0.8f * unit;
            label.style.fontSize = Mathf.Max(8f, size * unit * 0.42f);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            label.style.color = string.Equals(tier, "white", StringComparison.Ordinal)
                ? new UITK.StyleColor(new Color32(37, 39, 43, 255))
                : new UITK.StyleColor(Color.white);
            frame.Add(label);
        }

        private void AddBannerText(
            UITK.VisualElement frame,
            string text,
            string kind,
            TinyBarnMHL.MHLBannerTransform transform,
            float unit,
            int zIndex,
            bool centered)
        {
            if (string.IsNullOrEmpty(text)) return;
            transform = transform ?? new TinyBarnMHL.MHLBannerTransform();
            float scale = Mathf.Clamp(transform.scale, 0.02f, 5f);
            float nameFitScale = kind == "name" ? GetWebsiteNameFitScale(text) : 1f;
            var label = new UITK.Label(text);
            label.pickingMode = UITK.PickingMode.Ignore;
            label.style.unityFont = kind == "rankGold"
                || kind == "rankSilver"
                || kind == "rankBronze"
                    ? GetBannerBodyFont()
                    : GetBannerDisplayFont();
            label.style.position = UITK.Position.Absolute;
            label.style.left = transform.x * unit;
            label.style.top = transform.y * unit;
            label.style.unityTextAlign = TextAnchor.UpperLeft;
            label.style.whiteSpace = UITK.WhiteSpace.NoWrap;
            if (centered)
            {
                label.style.width = 849f * unit;
                label.style.left = (transform.x - 424.5f) * unit;
                label.style.top = transform.y * unit;
                label.style.unityTextAlign = TextAnchor.UpperCenter;
                label.style.fontSize = Mathf.Max(8f, 34f * scale * nameFitScale * unit);
            }
            if (kind == "name")
            {
                label.style.color = new UITK.StyleColor(new Color32(242, 238, 229, 255));
                label.style.fontSize = Mathf.Max(8f, 34f * scale * nameFitScale * unit);
            }
            else if (kind == "value")
            {
                label.style.color = new UITK.StyleColor(new Color32(201, 163, 92, 255));
                label.style.fontSize = Mathf.Max(8f, 28f * scale * unit);
            }
            else if (kind == "statLabel")
            {
                label.style.color = new UITK.StyleColor(TextPrimary);
                label.style.fontSize = Mathf.Max(7f, 15f * scale * unit);
            }
            else if (kind == "rankGold")
            {
                label.style.color = new UITK.StyleColor(new Color32(214, 173, 96, 255));
                label.style.fontSize = Mathf.Max(8f, 22f * scale * unit);
            }
            else if (kind == "rankSilver")
            {
                label.style.color = new UITK.StyleColor(new Color32(191, 195, 200, 255));
                label.style.fontSize = Mathf.Max(8f, 22f * scale * unit);
            }
            else if (kind == "rankBronze")
            {
                label.style.color = new UITK.StyleColor(new Color32(184, 121, 69, 255));
                label.style.fontSize = Mathf.Max(8f, 22f * scale * unit);
            }
            else
            {
                label.style.color = new UITK.StyleColor(new Color32(201, 163, 92, 255));
                label.style.fontSize = Mathf.Max(10f, 64f * scale * unit);
            }
            frame.Add(label);
        }

        private static float GetWebsiteNameFitScale(string text)
        {
            int characterCount = 0;
            int firstNineCharacterLength = 0;
            for (int index = 0; index < text.Length;)
            {
                int characterLength = char.IsHighSurrogate(text[index])
                    && index + 1 < text.Length
                    && char.IsLowSurrogate(text[index + 1]) ? 2 : 1;
                characterCount++;
                index += characterLength;
                if (characterCount == 9)
                    firstNineCharacterLength = index;
            }
            if (characterCount <= 9)
                return 1f;

            float scale = Mathf.Min(1f, 9f / characterCount);
            Font font = GetBannerDisplayFont();
            if (font == null)
                return scale;

            const int measurementFontSize = 34;
            font.RequestCharactersInTexture(text, measurementFontSize, FontStyle.Normal);
            string firstNineCharacters = text.Substring(0, firstNineCharacterLength);
            font.RequestCharactersInTexture(
                firstNineCharacters, measurementFontSize, FontStyle.Normal);
            if (TryMeasureBannerTextWidth(font, text, measurementFontSize, out float fullWidth)
                && TryMeasureBannerTextWidth(
                    font, firstNineCharacters, measurementFontSize, out float fitWidth)
                && fullWidth > fitWidth
                && fullWidth > 0f)
            {
                scale = fitWidth / fullWidth;
            }

            return Mathf.Clamp01(scale);
        }

        private static bool TryMeasureBannerTextWidth(
            Font font, string text, int fontSize, out float width)
        {
            width = 0f;
            foreach (char character in text)
            {
                if (!font.GetCharacterInfo(
                        character, out CharacterInfo characterInfo, fontSize, FontStyle.Normal))
                {
                    width = 0f;
                    return false;
                }
                width += characterInfo.advance;
            }
            return true;
        }

        private static Font GetBannerDisplayFont()
        {
            if (_bannerDisplayFont == null)
                _bannerDisplayFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Montserrat", "Arial", "Segoe UI", "Cambria" }, 32);
            return _bannerDisplayFont;
        }

        private static Font GetBannerBodyFont()
        {
            if (_bannerBodyFont != null)
                return _bannerBodyFont;

            var fonts = Resources.FindObjectsOfTypeAll<Font>();
            foreach (var font in fonts)
                if (font != null && font.name.IndexOf("Montserrat", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _bannerBodyFont = font;
                    return _bannerBodyFont;
                }
            foreach (var font in fonts)
                if (font != null && font.name.IndexOf("Puck", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _bannerBodyFont = font;
                    return _bannerBodyFont;
                }

            _bannerBodyFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Arial", "Segoe UI" }, 22);
            return _bannerBodyFont;
        }

        private static string FormatWebsiteBannerValue(long value)
        {
            if (value <= 0)
                return "—";
            if (value >= 1000000000000L)
                return "€" + (value / 1000000000000d).ToString("0.#", CultureInfo.InvariantCulture) + "t";
            if (value >= 1000000000L)
                return "€" + (value / 1000000000d).ToString("0.#", CultureInfo.InvariantCulture) + "b";
            if (value >= 1000000L)
                return "€" + (value / 1000000d).ToString("0.#", CultureInfo.InvariantCulture) + "m";
            return "€" + value.ToString("N0", CultureInfo.InvariantCulture);
        }

        private static string GetWebsiteBannerStatText(
            TinyBarnMHL.MHLRosterPlayer profile, string stat)
        {
            switch (stat)
            {
                case "Goals": return profile.goals.ToString(CultureInfo.InvariantCulture);
                case "Volley Goals": return profile.volleyGoals.ToString(CultureInfo.InvariantCulture);
                case "Assists": return profile.assists.ToString(CultureInfo.InvariantCulture);
                case "Saves": return profile.saves.ToString(CultureInfo.InvariantCulture);
                case "Wins": return profile.wins.ToString(CultureInfo.InvariantCulture);
                case "Losses": return profile.losses.ToString(CultureInfo.InvariantCulture);
                case "Stick Saves": return profile.stickSaves.ToString(CultureInfo.InvariantCulture);
                case "Body Saves": return profile.bodySaves.ToString(CultureInfo.InvariantCulture);
                case "Passes": return profile.passes.ToString(CultureInfo.InvariantCulture);
                case "Games Played": return profile.gamesPlayed.ToString(CultureInfo.InvariantCulture);
                case "Shots": return profile.shots.ToString(CultureInfo.InvariantCulture);
                case "Goalie Games": return profile.goalieGames.ToString(CultureInfo.InvariantCulture);
                case "Skater Games": return profile.skaterGames.ToString(CultureInfo.InvariantCulture);
                case "Games With 100% Goal Percentage":
                    return profile.gamesWith100PercentGoalPercentage.ToString(CultureInfo.InvariantCulture);
                case "Games Scored In": return profile.gamesScoredIn.ToString(CultureInfo.InvariantCulture);
                case "3-Goal Games": return profile.gamesWith3Goals.ToString(CultureInfo.InvariantCulture);
                case "5-Goal Games": return profile.gamesWith5Goals.ToString(CultureInfo.InvariantCulture);
                case "10-Goal Games": return profile.gamesWith10Goals.ToString(CultureInfo.InvariantCulture);
                case "100% Save Percentage Games": return profile.gamesWith100PercentSavePercentage.ToString(CultureInfo.InvariantCulture);
                case "10-Save Games": return profile.gamesWith10Saves.ToString(CultureInfo.InvariantCulture);
                case "20-Save Games": return profile.gamesWith20Saves.ToString(CultureInfo.InvariantCulture);
                case "30-Save Games": return profile.gamesWith30Saves.ToString(CultureInfo.InvariantCulture);
                case "Skater Value": return profile.skaterValue.ToString(CultureInfo.InvariantCulture);
                case "Goalie Value": return profile.goalieValue.ToString(CultureInfo.InvariantCulture);
                case "Save Percentage":
                    return profile.savePercentageGames > 0
                        ? (profile.savePercentageTotalBasisPoints / (double)profile.savePercentageGames / 100d).ToString("F1", CultureInfo.InvariantCulture)
                        : "0.0";
                case "Goal Percentage":
                    return profile.shots > 0
                        ? (profile.goals / (double)profile.shots * 100d).ToString("F1", CultureInfo.InvariantCulture)
                        : "0.0";
                default: return "0";
            }
        }

        private void AddBannerSpriteLayer(
            UITK.VisualElement frame,
            string path,
            TinyBarnMHL.MHLBannerTransform serverTransform,
            TinyBarnMHL.MHLBannerTransform localTransform,
            float unit)
        {
            if (string.IsNullOrEmpty(path))
                return;
            TinyBarnMHL.MHLBannerTransform transform =
                localTransform != null ? localTransform : serverTransform;
            if (transform == null)
                transform = new TinyBarnMHL.MHLBannerTransform();

            float baseSize = 180f * unit;
            float size = baseSize * Mathf.Clamp(transform.scale, 0.25f, 3f);
            float centerX = (250f + transform.x * 500f) * unit;
            float centerY = (250f + transform.y * 500f) * unit;
            var image = new UITK.Image();
            image.style.position = UITK.Position.Absolute;
            image.style.width = size;
            image.style.height = size;
            image.style.left = centerX - size * 0.5f;
            image.style.top = centerY - size * 0.5f;
            image.pickingMode = UITK.PickingMode.Ignore;
            frame.Add(image);
            LoadPlayerCardImage(path, image, null);
        }

        private UITK.VisualElement CreatePlayerCardImageFrame(
            float width,
            float height,
            string fallbackText,
            bool circular,
            float fallbackFontSize,
            out UITK.Image image,
            out UITK.Label fallback,
            Action onFallbackClick = null)
        {
            var frame = new UITK.VisualElement();
            if (width > 0) frame.style.width = width;
            frame.style.height = height;
            frame.style.flexShrink = 0;
            frame.style.backgroundColor = new UITK.StyleColor(RowBgHover);
            frame.style.borderTopWidth = 1;
            frame.style.borderBottomWidth = 1;
            frame.style.borderLeftWidth = 1;
            frame.style.borderRightWidth = 1;
            frame.style.borderTopColor = new UITK.StyleColor(PanelBorder);
            frame.style.borderBottomColor = new UITK.StyleColor(PanelBorder);
            frame.style.borderLeftColor = new UITK.StyleColor(PanelBorder);
            frame.style.borderRightColor = new UITK.StyleColor(PanelBorder);
            if (circular)
            {
                float radius = height / 2;
                frame.style.borderTopLeftRadius = radius;
                frame.style.borderTopRightRadius = radius;
                frame.style.borderBottomLeftRadius = radius;
                frame.style.borderBottomRightRadius = radius;
            }

            fallback = new UITK.Label(fallbackText);
            fallback.style.color = TextDim;
            fallback.style.fontSize = fallbackFontSize;
            fallback.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            fallback.style.whiteSpace = UITK.WhiteSpace.Normal;
            if (width > 0)
                fallback.style.width = width;
            else
                fallback.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
            fallback.style.height = height;
            frame.Add(fallback);

            image = new UITK.Image();
            image.scaleMode = ScaleMode.ScaleAndCrop;
            image.style.position = Position.Absolute;
            image.style.left = 0;
            image.style.top = 0;
            if (width > 0)
                image.style.width = width;
            else
                image.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
            image.style.height = height;
            if (circular)
            {
                float radius = height / 2;
                image.style.borderTopLeftRadius = radius;
                image.style.borderTopRightRadius = radius;
                image.style.borderBottomLeftRadius = radius;
                image.style.borderBottomRightRadius = radius;
            }
            frame.Add(image);
            if (onFallbackClick != null)
            {
                frame.tooltip = "Open Player Login in Steam to add a player-card image.";
                fallback.style.color = Accent;
                fallback.style.unityFontStyleAndWeight = FontStyle.Bold;
                image.pickingMode = UITK.PickingMode.Ignore;
                frame.RegisterCallback<UITK.ClickEvent>(_ => onFallbackClick());
            }
            return frame;
        }

        private sealed class PlayerCardImageTarget
        {
            public UITK.Image image;
            public UITK.Label fallback;
            public Action<Texture2D> onLoaded;
        }

        private void LoadPlayerCardImage(
            string imagePath,
            UITK.Image image,
            UITK.Label fallback,
            Action<Texture2D> onLoaded = null)
        {
            if (string.IsNullOrEmpty(imagePath) || image == null)
                return;
            if (_onlinePlayerCardImageTextures.TryGetValue(imagePath, out var cachedTexture)
                && cachedTexture != null)
            {
                image.image = cachedTexture;
                if (fallback != null)
                    fallback.style.display = DisplayStyle.None;
                onLoaded?.Invoke(cachedTexture);
            }
            else
            {
                if (!_pendingPlayerCardImages.TryGetValue(imagePath, out var pendingTargets))
                {
                    pendingTargets = new List<PlayerCardImageTarget>();
                    _pendingPlayerCardImages.Add(imagePath, pendingTargets);
                }
                pendingTargets.Add(new PlayerCardImageTarget
                {
                    image = image,
                    fallback = fallback,
                    onLoaded = onLoaded
                });
                if (_requestedOnlinePlayerCardImages.Add(imagePath))
                    StartCoroutine(DownloadOnlinePlayerCardImage(imagePath));
            }
        }

        private UITK.VisualElement CreatePlayerCardMetric(
            string label,
            string value,
            float scale,
            bool addRightGap)
        {
            var metric = new UITK.VisualElement();
            metric.style.flexGrow = 1;
            metric.style.minWidth = 0;
            metric.style.marginRight = addRightGap ? 12f * scale : 0;
            metric.style.paddingTop = 7f * scale;
            metric.style.borderTopWidth = scale;
            metric.style.borderTopColor = new UITK.StyleColor(PanelBorder);

            var metricLabel = new UITK.Label(label);
            metricLabel.style.color = TextMuted;
            metricLabel.style.fontSize = 10f * scale;
            metricLabel.style.letterSpacing = 1.2f * scale;
            metric.Add(metricLabel);

            var metricValue = new UITK.Label(value);
            metricValue.style.color = Accent;
            metricValue.style.fontSize = 20f * scale;
            metricValue.style.unityFontStyleAndWeight = FontStyle.Bold;
            metricValue.style.whiteSpace = UITK.WhiteSpace.Normal;
            metric.Add(metricValue);
            return metric;
        }

        private UITK.VisualElement CreatePlayerCardStat(string label, string value, float scale)
        {
            var row = new UITK.VisualElement();
            row.style.flexDirection = UITK.FlexDirection.Row;
            row.style.justifyContent = UITK.Justify.SpaceBetween;
            row.style.alignItems = UITK.Align.Center;
            row.style.paddingTop = 5f * scale;
            row.style.paddingBottom = 5f * scale;
            row.style.borderTopWidth = scale;
            row.style.borderTopColor = new UITK.StyleColor(PanelBorder);

            var statLabel = new UITK.Label(label);
            statLabel.style.color = TextMuted;
            statLabel.style.fontSize = 10f * scale;
            statLabel.style.letterSpacing = 1.2f * scale;
            row.Add(statLabel);

            var statValue = new UITK.Label(value);
            statValue.style.color = Accent;
            statValue.style.fontSize = 20f * scale;
            statValue.style.unityFontStyleAndWeight = FontStyle.Bold;
            row.Add(statValue);
            return row;
        }

        private System.Collections.IEnumerator DownloadOnlinePlayerAvatar(
            string photoPath,
            UITK.Image avatarImage,
            UITK.Label avatarFallback)
        {
            string photoUrl = "https://mhlwebsite.rtstudios.uk" + photoPath;
            using (var request = UnityWebRequestTexture.GetTexture(photoUrl))
            {
                request.timeout = 12;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    var texture = DownloadHandlerTexture.GetContent(request);
                    if (texture != null)
                    {
                        _onlinePlayerAvatarTextures[photoPath] = texture;
                        if (avatarImage != null)
                            avatarImage.image = texture;
                        if (avatarFallback != null)
                            avatarFallback.style.display = DisplayStyle.None;
                    }
                }
                else
                {
                    Debug.LogWarning("[MHL] Could not load a player profile picture: " + request.error);
                }
            }
        }

        private System.Collections.IEnumerator DownloadOnlinePlayerCardImage(string imagePath)
        {
            string imageUrl = "https://mhlwebsite.rtstudios.uk" + imagePath;
            using (var request = UnityWebRequestTexture.GetTexture(imageUrl))
            {
                request.timeout = 12;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    var texture = DownloadHandlerTexture.GetContent(request);
                    if (texture != null)
                    {
                        _onlinePlayerCardImageTextures[imagePath] = texture;
                        if (_pendingPlayerCardImages.TryGetValue(imagePath, out var pendingTargets))
                            foreach (var target in pendingTargets)
                            {
                                if (target.image != null)
                                    target.image.image = texture;
                                if (target.fallback != null)
                                    target.fallback.style.display = DisplayStyle.None;
                                target.onLoaded?.Invoke(texture);
                            }
                    }
                    else
                    {
                        Debug.LogWarning("[MHL:UI] Could not decode player-card image " + imageUrl);
                    }
                    _pendingPlayerCardImages.Remove(imagePath);
                    _requestedOnlinePlayerCardImages.Remove(imagePath);
                }
                else
                {
                    _pendingPlayerCardImages.Remove(imagePath);
                    _requestedOnlinePlayerCardImages.Remove(imagePath);
                    Debug.LogWarning("[MHL:UI] Could not load player-card image "
                        + imageUrl + ": " + request.error);
                }
            }
        }

        [Serializable]
        private sealed class GameBannerApiResponse
        {
            public string error = string.Empty;
            public bool ok = false;
            public TinyBarnMHL.MHLRosterPlayer signup = null;
            public TinyBarnMHL.MHLBannerConfig bannerConfig = null;
            public string[] badgeSlots = null;
        }

        [Serializable]
        private sealed class GameAchievementsApiResponse
        {
            public string error = string.Empty;
            public long xp = 0;
            public int level = 1;
            public long xpIntoLevel = 0;
            public long xpToNextLevel = 0;
            public string levelTier = "blue-gold";
            public string levelBadgeImage = string.Empty;
            public GameAchievementItem[] achievements = new GameAchievementItem[0];
        }

        [Serializable]
        private sealed class GameAchievementItem
        {
            public string id = string.Empty;
            public string name = string.Empty;
            public string description = string.Empty;
            public string category = string.Empty;
            public long xp = 0;
            public double current = 0;
            public double target = 0;
            public double ratio = 0;
            public int stage = 0;
            public int stages = 0;
            public int currentStage = 0;
            public int totalStages = 0;
            public bool completed = false;
            public bool requireAllStats = true;
            public Dictionary<string, double> requirements = new Dictionary<string, double>();
            public Dictionary<string, double> progressStats = new Dictionary<string, double>();
            public string rewardImage = string.Empty;
            public string rewardComponentName = string.Empty;
        }

        [Serializable]
        private sealed class LocalBannerConfig
        {
            public int badgeSlot;
            public string selectedCategory = "Badges";
            public string[] selectedBadges = new string[3];
            public string selectedBanner = string.Empty;
            public string selectedHelmet = string.Empty;
            public string selectedTorso = string.Empty;
            public string selectedStick = string.Empty;
            public string selectedPuck = string.Empty;
            public TinyBarnMHL.MHLBannerTransform[] badgeTransforms =
                new TinyBarnMHL.MHLBannerTransform[3];
            public TinyBarnMHL.MHLBannerTransform helmetTransform = new TinyBarnMHL.MHLBannerTransform();
            public TinyBarnMHL.MHLBannerTransform torsoTransform = new TinyBarnMHL.MHLBannerTransform();
            public TinyBarnMHL.MHLBannerTransform stickTransform = new TinyBarnMHL.MHLBannerTransform();
            public TinyBarnMHL.MHLBannerTransform puckTransform = new TinyBarnMHL.MHLBannerTransform();
            public TinyBarnMHL.MHLBannerTransform bannerTransform = new TinyBarnMHL.MHLBannerTransform();
            public List<string> equippedStats = new List<string>();
        }

        private void BuildNativeBannerEditor(UITK.VisualElement root)
        {
            _bannerEditorPanel = new UITK.VisualElement { name = "MHL_NativeBannerEditor" };
            _bannerEditorPanel.style.width = new UITK.Length(50, UITK.LengthUnit.Percent);
            _bannerEditorPanel.style.height = new UITK.Length(100, UITK.LengthUnit.Percent);
            _bannerEditorPanel.style.flexGrow = 1;
            _bannerEditorPanel.style.flexShrink = 1;
            _bannerEditorPanel.style.minWidth = 0;
            _bannerEditorPanel.style.flexDirection = UITK.FlexDirection.Column;
            _bannerEditorPanel.style.backgroundColor = new UITK.StyleColor(PanelBg);
            _bannerEditorPanel.style.paddingLeft = 22;
            _bannerEditorPanel.style.paddingRight = 22;
            _bannerEditorPanel.style.paddingTop = 22;
            _bannerEditorPanel.style.paddingBottom = 18;
            _bannerEditorPanel.style.borderLeftWidth = 1;
            _bannerEditorPanel.style.borderLeftColor = new UITK.StyleColor(PanelBorder);
            _bannerEditorPanel.RegisterCallback<UITK.PointerUpEvent>(evt => evt.StopPropagation());
            root.Add(_bannerEditorPanel);

            var heading = new UITK.VisualElement();
            heading.style.flexDirection = UITK.FlexDirection.Row;
            heading.style.alignItems = UITK.Align.Center;
            heading.style.flexShrink = 0;
            heading.style.marginBottom = 8;

            _bannerEditorHeading = new UITK.Label("ACHIEVEMENTS");
            _bannerEditorHeading.style.flexGrow = 1;
            _bannerEditorHeading.style.color = TextPrimary;
            _bannerEditorHeading.style.fontSize = 20;
            _bannerEditorHeading.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bannerEditorHeading.style.letterSpacing = 1;
            heading.Add(_bannerEditorHeading);
            CreateLevelIndicator(heading);
            _bannerEditorPanel.Add(heading);

            var viewTabs = new UITK.VisualElement();
            viewTabs.style.flexDirection = UITK.FlexDirection.Row;
            viewTabs.style.flexShrink = 0;
            viewTabs.style.marginBottom = 8;
            _nativeAchievementsTab = new UITK.Button(() => SetNativeProgressView("achievements"))
                { text = "ACHIEVEMENTS" };
            StyleNativeBannerActionButton(_nativeAchievementsTab);
            _nativeAchievementsTab.style.height = 36;
            _nativeAchievementsTab.style.fontSize = 10;
            _nativeAchievementsTab.style.marginRight = 4;
            _nativeBannerEditorTab = new UITK.Button(() => SetNativeProgressView("editor"))
                { text = "PLAYER BANNER EDITOR" };
            StyleNativeBannerActionButton(_nativeBannerEditorTab);
            _nativeBannerEditorTab.style.height = 36;
            _nativeBannerEditorTab.style.fontSize = 10;
            _nativeBannerEditorTab.style.marginLeft = 4;
            viewTabs.Add(_nativeAchievementsTab);
            viewTabs.Add(_nativeBannerEditorTab);
            _bannerEditorPanel.Add(viewTabs);

            _nativeAchievementsView = new UITK.VisualElement { name = "MHL_NativeAchievementsView" };
            _nativeAchievementsView.style.flexGrow = 1;
            _nativeAchievementsView.style.minHeight = 0;
            _nativeAchievementsView.style.flexDirection = UITK.FlexDirection.Column;

            _nativeAchievementFilterRow = new UITK.VisualElement();
            _nativeAchievementFilterRow.style.flexDirection = UITK.FlexDirection.Row;
            _nativeAchievementFilterRow.style.flexShrink = 0;
            _nativeAchievementFilterRow.style.flexGrow = 0;
            _nativeAchievementFilterRow.style.height = 42;
            _nativeAchievementFilterRow.style.borderBottomWidth = 1;
            _nativeAchievementFilterRow.style.borderBottomColor =
                new UITK.StyleColor(PanelBorder);
            _nativeAchievementFilterRow.style.marginBottom = 6;
            foreach (string filter in new[] { "all", "daily", "weekly", "base" })
            {
                string label = filter.Substring(0, 1).ToUpperInvariant() + filter.Substring(1);
                var button = MakeTab(label, () =>
                {
                    _nativeAchievementFilter = filter;
                    RenderNativeAchievements();
                });
                button.name = "MHL_AchievementFilter_" + filter;
                StyleTabSelection(button, filter == "all");
                _nativeAchievementFilterRow.Add(button);
            }
            _nativeAchievementsView.Add(_nativeAchievementFilterRow);
            var achievementActionsRow = new UITK.VisualElement();
            achievementActionsRow.style.flexDirection = UITK.FlexDirection.Row;
            achievementActionsRow.style.justifyContent = UITK.Justify.FlexEnd;
            achievementActionsRow.style.flexShrink = 0;
            achievementActionsRow.style.marginTop = 2;
            achievementActionsRow.style.marginBottom = 4;
            var refresh = new UITK.Button(() => LoadNativeAchievements(true))
                { text = "REFRESH" };
            refresh.style.width = 68;
            refresh.style.height = 26;
            refresh.style.fontSize = 9;
            refresh.style.unityTextAlign =
                new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            refresh.style.backgroundColor = new UITK.StyleColor(ButtonBg);
            refresh.style.color = Accent;
            SetBorderWidth(refresh, 1f);
            SetBorderColor(refresh, PanelBorder);
            achievementActionsRow.Add(refresh);
            _nativeAchievementsView.Add(achievementActionsRow);
            _nativeAchievementStatus = CreateBannerEditorMessage("Loading achievements...");
            _nativeAchievementStatus.style.marginTop = 4;
            _nativeAchievementStatus.style.marginBottom = 4;
            _nativeAchievementsView.Add(_nativeAchievementStatus);
            var achievementScroll = new UITK.ScrollView
            {
                verticalScrollerVisibility = UITK.ScrollerVisibility.Auto,
                horizontalScrollerVisibility = UITK.ScrollerVisibility.Hidden
            };
            achievementScroll.style.flexGrow = 1;
            achievementScroll.style.minHeight = 0;
            _nativeAchievementList = new UITK.VisualElement();
            _nativeAchievementList.style.flexDirection = UITK.FlexDirection.Column;
            achievementScroll.Add(_nativeAchievementList);
            _nativeAchievementsView.Add(achievementScroll);
            _bannerEditorPanel.Add(_nativeAchievementsView);

            _nativeBannerEditorView = new UITK.VisualElement { name = "MHL_NativeBannerEditorView" };
            _nativeBannerEditorView.style.flexGrow = 1;
            _nativeBannerEditorView.style.minHeight = 0;
            _nativeBannerEditorView.style.flexDirection = UITK.FlexDirection.Column;
            _bannerEditorPanel.Add(_nativeBannerEditorView);

            var editorBody = new UITK.VisualElement();
            editorBody.style.flexDirection = UITK.FlexDirection.Row;
            editorBody.style.flexGrow = 1;
            editorBody.style.minHeight = 0;
            editorBody.style.marginTop = 8;
            editorBody.style.marginBottom = 8;
            _nativeBannerEditorView.Add(editorBody);

            var previewColumn = new UITK.VisualElement();
            previewColumn.style.width = new UITK.Length(43, UITK.LengthUnit.Percent);
            previewColumn.style.flexShrink = 0;
            previewColumn.style.flexDirection = UITK.FlexDirection.Column;
            previewColumn.style.alignItems = UITK.Align.Center;
            previewColumn.style.marginRight = 14;
            editorBody.Add(previewColumn);

            _bannerEditorTargetNotice = new UITK.Label(string.Empty);
            _bannerEditorTargetNotice.style.color = Accent;
            _bannerEditorTargetNotice.style.fontSize = 11;
            _bannerEditorTargetNotice.style.whiteSpace = UITK.WhiteSpace.Normal;
            _bannerEditorTargetNotice.style.marginBottom = 3;
            previewColumn.Add(_bannerEditorTargetNotice);

            _bannerEditorPreview = new UITK.VisualElement { name = "MHL_BannerEditorPreview" };
            _bannerEditorPreview.style.flexGrow = 1;
            _bannerEditorPreview.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
            _bannerEditorPreview.style.alignItems = UITK.Align.Center;
            _bannerEditorPreview.style.justifyContent = UITK.Justify.FlexStart;
            _bannerEditorPreview.style.overflow = UITK.Overflow.Visible;
            previewColumn.Add(_bannerEditorPreview);

            _bannerEditorInventory = new UITK.VisualElement();
            _bannerEditorInventory.style.flexGrow = 1;
            _bannerEditorInventory.style.minWidth = 0;
            _bannerEditorInventory.style.flexDirection = UITK.FlexDirection.Column;
            editorBody.Add(_bannerEditorInventory);

            _bannerEditorPoseButton = new UITK.Button(() =>
            {
                _bannerEditorCategory = "Poses";
                ClearBannerEditorTarget();
                RenderNativeBannerEditor();
            }) { text = "POSES" };
            StyleNativeBannerActionButton(_bannerEditorPoseButton);
            _bannerEditorPoseButton.style.marginBottom = 8;
            SetNativeBannerPoseCategoryButtonState(false);
            _bannerEditorPoseButton.RegisterCallback<UITK.PointerEnterEvent>(_ =>
                SetNativeBannerPoseCategoryButtonState(true));
            _bannerEditorPoseButton.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
                SetNativeBannerPoseCategoryButtonState(false));
            _bannerEditorInventory.Add(_bannerEditorPoseButton);

            _bannerEditorCategoryRow = new UITK.VisualElement();
            _bannerEditorCategoryRow.style.flexDirection = UITK.FlexDirection.Column;
            _bannerEditorCategoryRow.style.flexShrink = 0;
            _bannerEditorCategoryRow.style.marginBottom = 8;
            _bannerEditorInventory.Add(_bannerEditorCategoryRow);

            var inventoryScroll = new UITK.ScrollView
            {
                verticalScrollerVisibility = UITK.ScrollerVisibility.Auto,
                horizontalScrollerVisibility = UITK.ScrollerVisibility.Hidden
            };
            inventoryScroll.style.flexGrow = 1;
            inventoryScroll.style.minHeight = 0;
            _bannerEditorInventory.Add(inventoryScroll);

            _bannerEditorInventoryGrid = new UITK.VisualElement();
            _bannerEditorInventoryGrid.style.flexDirection = UITK.FlexDirection.Row;
            _bannerEditorInventoryGrid.style.flexWrap = UITK.Wrap.Wrap;
            inventoryScroll.Add(_bannerEditorInventoryGrid);

            var actions = new UITK.VisualElement();
            actions.style.flexDirection = UITK.FlexDirection.Row;
            actions.style.alignItems = UITK.Align.FlexEnd;
            actions.style.flexShrink = 0;
            actions.style.marginTop = 8;

            _editBannerButton = new UITK.Button(OpenBannerEditorWebsite) { text = "EDIT IN WEBSITE" };
            StyleNativeBannerActionButton(_editBannerButton);
            _editBannerButton.style.marginRight = 5;
            _editBannerButton.RegisterCallback<UITK.PointerEnterEvent>(_ =>
                SetEditBannerButtonHoverState(true));
            _editBannerButton.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
                SetEditBannerButtonHoverState(false));
            actions.Add(_editBannerButton);

            var saveActionColumn = new UITK.VisualElement();
            saveActionColumn.style.flexGrow = 1;
            saveActionColumn.style.flexShrink = 1;
            saveActionColumn.style.minWidth = 0;
            saveActionColumn.style.flexDirection = UITK.FlexDirection.Column;
            saveActionColumn.style.marginLeft = 5;

            _bannerEditorSaveStatus = new UITK.Label();
            _bannerEditorSaveStatus.style.height = 16;
            _bannerEditorSaveStatus.style.marginBottom = 2;
            _bannerEditorSaveStatus.style.color = Accent;
            _bannerEditorSaveStatus.style.fontSize = 10;
            _bannerEditorSaveStatus.style.unityFontStyleAndWeight = FontStyle.Bold;
            _bannerEditorSaveStatus.style.unityTextAlign =
                new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            _bannerEditorSaveStatus.style.display = DisplayStyle.None;
            saveActionColumn.Add(_bannerEditorSaveStatus);

            _bannerEditorSaveButton = new UITK.Button(SaveNativeBannerEditor) { text = "SAVE BANNER" };
            StyleNativeBannerActionButton(_bannerEditorSaveButton);
            _bannerEditorSaveButton.SetEnabled(false);
            _bannerEditorSaveButton.RegisterCallback<UITK.PointerEnterEvent>(_ =>
                SetNativeBannerActionButtonHoverState(_bannerEditorSaveButton, true));
            _bannerEditorSaveButton.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
                SetNativeBannerActionButtonHoverState(_bannerEditorSaveButton, false));
            saveActionColumn.Add(_bannerEditorSaveButton);
            actions.Add(saveActionColumn);
            _nativeBannerEditorView.Add(actions);

            _bannerEditorSaveError = new UITK.Label();
            _bannerEditorSaveError.style.color = NotificationRed;
            _bannerEditorSaveError.style.fontSize = 11;
            _bannerEditorSaveError.style.whiteSpace = UITK.WhiteSpace.Normal;
            _bannerEditorSaveError.style.marginTop = 6;
            _bannerEditorSaveError.style.display = DisplayStyle.None;
            _nativeBannerEditorView.Add(_bannerEditorSaveError);
            SetNativeProgressView("achievements", false);
        }

        private void SetNativeProgressView(string view, bool loadData = true)
        {
            bool showAchievements = string.Equals(
                view, "achievements", StringComparison.Ordinal);
            if (_nativeAchievementsView == null || _nativeBannerEditorView == null)
                return;

            _nativeAchievementsView.style.display = showAchievements
                ? DisplayStyle.Flex : DisplayStyle.None;
            _nativeBannerEditorView.style.display = showAchievements
                ? DisplayStyle.None : DisplayStyle.Flex;
            if (_bannerEditorHeading != null)
                _bannerEditorHeading.text = showAchievements
                    ? "ACHIEVEMENTS" : "EDIT PLAYER BANNER";
            StyleNativeProgressTab(_nativeAchievementsTab, showAchievements);
            StyleNativeProgressTab(_nativeBannerEditorTab, !showAchievements);

            if (showAchievements && loadData)
            {
                if (_nativeAchievements == null)
                    LoadNativeAchievements();
                else
                    RenderNativeAchievements();
            }
            else if (_bannerEditorProfile == null)
            {
                LoadNativeBannerEditor();
            }
        }

        private static void StyleNativeProgressTab(UITK.Button button, bool selected)
        {
            if (button == null) return;
            button.style.backgroundColor = new UITK.StyleColor(selected ? Accent : ButtonBg);
            button.style.color = new UITK.StyleColor(selected ? PanelBg : Accent);
            SetBorderColor(button, Accent);
        }

        private void LoadNativeAchievements(bool forceRefresh = false)
        {
            if (_nativeAchievementLoading
                || (!forceRefresh && _nativeAchievements != null))
                return;

            _nativeAchievementLoading = true;
            if (_nativeAchievementStatus != null)
            {
                _nativeAchievementStatus.text = "Verifying Steam account…";
                _nativeAchievementStatus.style.display = DisplayStyle.Flex;
            }
            if (_nativeAchievementList != null)
                _nativeAchievementList.Clear();

            TinyBarnMHL.MHLWebsiteLoginRunner.RequestTicket((ticket, error) =>
            {
                if (!string.IsNullOrEmpty(error))
                {
                    SetNativeAchievementError(error);
                    CompleteNativeAchievementsRequest(false);
                    return;
                }
                StartCoroutine(SendGameAchievementsRequest(ticket));
            });
        }

        private System.Collections.IEnumerator SendGameAchievementsRequest(string ticket)
        {
            var payload = new Dictionary<string, object>
            {
                { "ticket", ticket },
                { "action", "achievements" },
            };
            byte[] body = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(payload));
            string responseText;
            long responseCode;
            string requestError;
            using (var request = new UnityWebRequest(
                TinyBarnMHL.MHLWebsiteLauncher.WebsiteUrl + "api/player/game-banner", "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(body);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 25;
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Cache-Control", "no-cache");
                yield return request.SendWebRequest();
                responseText = request.downloadHandler != null
                    ? request.downloadHandler.text : string.Empty;
                responseCode = request.responseCode;
                requestError = request.error;
            }
            TinyBarnMHL.MHLWebsiteLoginRunner.CompleteTicketRequest();

            GameAchievementsApiResponse response = null;
            try
            {
                response = JsonConvert.DeserializeObject<GameAchievementsApiResponse>(responseText);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MHL:UI] Could not parse in-game achievements: "
                    + ex.GetBaseException().Message);
            }

            if (responseCode < 200 || responseCode >= 300 || response == null)
            {
                SetNativeAchievementError(response != null && !string.IsNullOrEmpty(response.error)
                    ? response.error
                    : "Could not load achievements (HTTP " + responseCode + "): " + requestError);
                CompleteNativeAchievementsRequest(false);
                yield break;
            }

            _nativeAchievements = response;
            RefreshLevelIndicator();
            RenderNativeAchievements();
            CompleteNativeAchievementsRequest(true);
        }

        internal bool TryGetLevelProgress(
            out int level,
            out long xp,
            out long xpIntoLevel,
            out string tier,
            out string badgeImage)
        {
            level = 1;
            xp = 0;
            xpIntoLevel = 0;
            tier = "blue-gold";
            badgeImage = string.Empty;

            if (_nativeAchievements != null)
            {
                level = Math.Max(1, _nativeAchievements.level);
                xp = Math.Max(0L, _nativeAchievements.xp);
                xpIntoLevel = Math.Max(0L, _nativeAchievements.xpIntoLevel);
                if (xpIntoLevel == 0L && xp % 10000L != 0L)
                    xpIntoLevel = xp % 10000L;
                tier = _nativeAchievements.levelTier;
                badgeImage = _nativeAchievements.levelBadgeImage;
                return true;
            }

            string steamId = TinyBarnMHL.MHLWebsiteLauncher.GetCurrentSteamId();
            if (!TinyBarnMHL.MHLRosterData.TryGetProfileStats(steamId, out var profile))
                return false;

            level = Math.Max(1, profile.level);
            xp = Math.Max(0L, profile.xp);
            xpIntoLevel = xp % 10000L;
            tier = profile.levelTier;
            return true;
        }

        internal void RequestNativeAchievementsForMatchStart(Action<bool> completed)
        {
            if (completed == null)
                return;

            if (_nativeAchievements != null)
            {
                completed(true);
                return;
            }

            _nativeAchievementLoadCallbacks.Add(completed);
            LoadNativeAchievements();
        }

        internal void RefreshNativeAchievementsForPostGame(Action<bool> completed)
        {
            if (completed != null)
                _postGameAchievementRefreshCallbacks.Add(completed);

            if (_nativeAchievementLoading)
            {
                _refreshNativeAchievementsAfterCurrentLoad = true;
                return;
            }

            LoadNativeAchievements(true);
        }

        private void CompleteNativeAchievementsRequest(bool succeeded)
        {
            _nativeAchievementLoading = false;

            Action<bool>[] loadCallbacks = _nativeAchievementLoadCallbacks.ToArray();
            _nativeAchievementLoadCallbacks.Clear();
            foreach (Action<bool> callback in loadCallbacks)
                callback(succeeded);

            if (_refreshNativeAchievementsAfterCurrentLoad)
            {
                _refreshNativeAchievementsAfterCurrentLoad = false;
                LoadNativeAchievements(true);
                return;
            }

            Action<bool>[] refreshCallbacks = _postGameAchievementRefreshCallbacks.ToArray();
            _postGameAchievementRefreshCallbacks.Clear();
            foreach (Action<bool> callback in refreshCallbacks)
                callback(succeeded);
        }

        private void SetNativeAchievementError(string message)
        {
            Debug.LogWarning("[MHL:UI] In-game achievements could not be loaded: " + message);
            if (_nativeAchievementStatus == null)
                return;
            _nativeAchievementStatus.text = message;
            _nativeAchievementStatus.style.color = NotificationRed;
            _nativeAchievementStatus.style.display = DisplayStyle.Flex;
        }

        private void RenderNativeAchievements()
        {
            if (_nativeAchievements == null
                || _nativeAchievementList == null)
                return;

            _nativeAchievementList.Clear();
            _nativeAchievementStatus.style.color = TextMuted;
            _nativeAchievementStatus.text = _nativeAchievements.achievements == null
                || _nativeAchievements.achievements.Length == 0
                    ? "No achievements are configured yet."
                    : string.Empty;
            _nativeAchievementStatus.style.display = string.IsNullOrEmpty(
                _nativeAchievementStatus.text) ? DisplayStyle.None : DisplayStyle.Flex;

            foreach (var child in _nativeAchievementFilterRow.Children())
            {
                var button = child as UITK.Button;
                if (button == null) continue;
                bool selected = button.name == "MHL_AchievementFilter_" + _nativeAchievementFilter;
                StyleTabSelection(button, selected);
            }

            var achievements = _nativeAchievements.achievements
                ?? new GameAchievementItem[0];
            TinyBarnMHL.MHLRosterPlayer statsProfile = null;
            if (!TinyBarnMHL.MHLRosterData.TryGetProfileStats(
                TinyBarnMHL.MHLWebsiteLauncher.GetCurrentSteamId(), out statsProfile))
                statsProfile = null;
            int visibleCount = 0;
            if (_nativeAchievementFilter == "all")
            {
                var categories = new List<string>();
                foreach (GameAchievementItem achievement in achievements)
                {
                    if (achievement == null)
                        continue;
                    string category = NormalizeAchievementCategory(achievement.category);
                    if (!categories.Contains(category))
                        categories.Add(category);
                }
                categories.Sort((left, right) =>
                    AchievementCategoryOrder(left).CompareTo(AchievementCategoryOrder(right)));
                foreach (string category in categories)
                {
                    var heading = new UITK.Label(AchievementCategoryLabel(category));
                    heading.style.marginTop = 8;
                    heading.style.marginBottom = 5;
                    heading.style.color = Accent;
                    heading.style.fontSize = 13;
                    heading.style.unityFontStyleAndWeight = FontStyle.Bold;
                    _nativeAchievementList.Add(heading);
                    foreach (GameAchievementItem achievement in achievements)
                    {
                        if (achievement == null
                            || NormalizeAchievementCategory(achievement.category) != category)
                            continue;
                        _nativeAchievementList.Add(
                            CreateNativeAchievementCard(achievement, statsProfile));
                        visibleCount++;
                    }
                }
            }
            else
            {
                foreach (GameAchievementItem achievement in achievements)
                {
                    if (achievement == null
                        || NormalizeAchievementCategory(achievement.category) != _nativeAchievementFilter)
                        continue;
                    _nativeAchievementList.Add(
                        CreateNativeAchievementCard(achievement, statsProfile));
                    visibleCount++;
                }
            }
            if (visibleCount == 0 && achievements.Length > 0)
                _nativeAchievementList.Add(CreateBannerEditorMessage("No achievements in this category."));
        }

        private static string NormalizeAchievementCategory(string category)
        {
            return string.IsNullOrEmpty(category) ? "other" : category.Trim().ToLowerInvariant();
        }

        private static int AchievementCategoryOrder(string category)
        {
            switch (category)
            {
                case "base": return 0;
                case "daily": return 1;
                case "weekly": return 2;
                default: return 3;
            }
        }

        private static string AchievementCategoryLabel(string category)
        {
            return string.IsNullOrEmpty(category)
                ? "OTHER" : category.ToUpperInvariant() + " ACHIEVEMENTS";
        }

        private UITK.VisualElement CreateNativeAchievementCard(
            GameAchievementItem achievement,
            TinyBarnMHL.MHLRosterPlayer statsProfile)
        {
            var card = new UITK.VisualElement();
            card.style.flexDirection = UITK.FlexDirection.Row;
            card.style.alignItems = UITK.Align.FlexStart;
            card.style.minHeight = 140;
            card.style.marginBottom = 10;
            card.style.paddingLeft = 16;
            card.style.paddingRight = 16;
            card.style.paddingTop = 14;
            card.style.paddingBottom = 14;
            card.style.backgroundColor = new UITK.StyleColor(RowBg);
            SetBorderWidth(card, 1f);
            SetBorderColor(card, achievement.completed ? AccentDim : PanelBorder);

            var content = new UITK.VisualElement();
            content.style.flexGrow = 1;
            content.style.minWidth = 0;
            content.style.flexDirection = UITK.FlexDirection.Column;
            content.style.marginRight = string.IsNullOrEmpty(achievement.rewardImage) ? 0 : 14;
            card.Add(content);

            var titleRow = new UITK.VisualElement();
            titleRow.style.flexDirection = UITK.FlexDirection.Row;
            titleRow.style.alignItems = UITK.Align.Center;
            var title = new UITK.Label(achievement.name ?? "Achievement");
            title.style.flexGrow = 1;
            title.style.minWidth = 0;
            title.style.color = TextPrimary;
            title.style.fontSize = 16;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.whiteSpace = UITK.WhiteSpace.Normal;
            titleRow.Add(title);
            var reward = new UITK.Label("+" + achievement.xp.ToString("N0", CultureInfo.InvariantCulture) + " XP");
            reward.style.flexShrink = 0;
            reward.style.marginLeft = 6;
            reward.style.color = Accent;
            reward.style.fontSize = 13;
            reward.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleRow.Add(reward);
            content.Add(titleRow);

            if (!achievement.completed && !string.IsNullOrEmpty(achievement.description))
            {
                var description = new UITK.Label(achievement.description);
                description.style.marginTop = 2;
                description.style.color = TextMuted;
                description.style.fontSize = 12;
                description.style.whiteSpace = UITK.WhiteSpace.Normal;
                content.Add(description);
            }
            if (!achievement.completed && !string.IsNullOrEmpty(achievement.rewardComponentName))
            {
                var unlock = new UITK.Label("Reward: " + achievement.rewardComponentName);
                unlock.style.marginTop = 2;
                unlock.style.color = AccentDim;
                unlock.style.fontSize = 12;
                unlock.style.whiteSpace = UITK.WhiteSpace.Normal;
                content.Add(unlock);
            }

            string requirementsText = achievement.completed
                ? string.Empty : NativeAchievementRequirementsText(achievement, statsProfile);
            if (!string.IsNullOrEmpty(requirementsText))
            {
                var requirements = new UITK.Label(requirementsText);
                requirements.style.marginTop = 4;
                requirements.style.color = TextMuted;
                requirements.style.fontSize = 12;
                requirements.style.whiteSpace = UITK.WhiteSpace.Normal;
                content.Add(requirements);
            }

            var progressTrack = new UITK.VisualElement();
            progressTrack.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
            progressTrack.style.height = 12;
            progressTrack.style.minHeight = 12;
            progressTrack.style.flexShrink = 0;
            progressTrack.style.marginTop = 6;
            progressTrack.style.backgroundColor = new UITK.StyleColor(ButtonBg);
            progressTrack.style.overflow = UITK.Overflow.Hidden;
            var progressFill = new UITK.VisualElement();
            progressFill.style.height = new UITK.Length(100, UITK.LengthUnit.Percent);
            progressFill.style.flexShrink = 0;
            progressFill.style.width = new UITK.Length(
                (achievement.completed ? 1f : Mathf.Clamp01((float)achievement.ratio)) * 100,
                UITK.LengthUnit.Percent);
            progressFill.style.backgroundColor = new UITK.StyleColor(
                achievement.completed ? Accent : (Color)new Color32(75, 145, 190, 255));
            progressTrack.Add(progressFill);
            content.Add(progressTrack);

            string stageText = NativeAchievementStageText(achievement);
            string progressText = achievement.completed
                ? "COMPLETED"
                : !string.IsNullOrEmpty(stageText)
                    ? stageText
                    : string.IsNullOrEmpty(requirementsText)
                        ? NativeAchievementProgressText(achievement) : string.Empty;
            if (!string.IsNullOrEmpty(progressText))
            {
                var progressLabel = new UITK.Label(progressText);
                progressLabel.style.marginTop = 3;
                progressLabel.style.color = achievement.completed ? Accent : TextMuted;
                progressLabel.style.fontSize = 12;
                progressLabel.style.unityFontStyleAndWeight = achievement.completed
                    ? FontStyle.Bold : FontStyle.Normal;
                content.Add(progressLabel);
            }

            if (!string.IsNullOrEmpty(achievement.rewardImage))
            {
                var previewWrap = new UITK.VisualElement();
                previewWrap.style.width = 92;
                previewWrap.style.height = 92;
                previewWrap.style.flexShrink = 0;
                previewWrap.style.marginLeft = 12;
                previewWrap.style.backgroundColor = new UITK.StyleColor(ButtonBg);
                var image = new UITK.Image();
                image.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
                image.style.height = new UITK.Length(100, UITK.LengthUnit.Percent);
                image.scaleMode = ScaleMode.ScaleToFit;
                previewWrap.Add(image);
                card.Add(previewWrap);
                LoadPlayerCardImage(achievement.rewardImage, image, null);
            }
            return card;
        }

        private static string NativeAchievementRequirementsText(
            GameAchievementItem achievement,
            TinyBarnMHL.MHLRosterPlayer statsProfile)
        {
            var values = new List<string>();
            if (achievement.requirements != null)
            {
                foreach (KeyValuePair<string, double> requirement in achievement.requirements)
                {
                    if (requirement.Value <= 0) continue;
                    double current = 0;
                    bool isBaseAchievement = string.Equals(
                        NormalizeAchievementCategory(achievement.category), "base",
                        StringComparison.Ordinal);
                    bool hasCurrent = isBaseAchievement
                        ? TryGetBaseAchievementStatTotal(statsProfile, requirement.Key, out current)
                        : achievement.progressStats != null
                            && achievement.progressStats.TryGetValue(requirement.Key, out current);
                    if (!hasCurrent && !isBaseAchievement && achievement.requirements.Count == 1)
                        current = achievement.current;
                    string currentText = isBaseAchievement && !hasCurrent
                        ? "Total unavailable" : FormatAchievementStat(current);
                    values.Add(currentText + " / "
                        + FormatAchievementStat(requirement.Value) + " "
                        + AchievementStatLabel(requirement.Key));
                }
            }
            if (values.Count == 0)
            {
                if (string.Equals(
                    NormalizeAchievementCategory(achievement.category), "base",
                    StringComparison.Ordinal))
                    return "Total stat unavailable";
                return achievement.target > 0
                    ? FormatAchievementStat(achievement.current) + " / "
                        + FormatAchievementStat(achievement.target)
                    : "No stat requirements";
            }
            return string.Join("  |  ", values);
        }

        private static bool TryGetBaseAchievementStatTotal(
            TinyBarnMHL.MHLRosterPlayer profile,
            string key,
            out double total)
        {
            total = 0;
            if (profile == null)
                return false;

            switch (key)
            {
                case "goals": total = profile.goals; return true;
                case "volleyGoals": total = profile.volleyGoals; return true;
                case "assists": total = profile.assists; return true;
                case "saves": total = profile.saves; return true;
                case "wins": total = profile.wins; return true;
                case "losses": total = profile.losses; return true;
                case "stickSaves": total = profile.stickSaves; return true;
                case "bodySaves": total = profile.bodySaves; return true;
                case "passes": total = profile.passes; return true;
                case "gamesPlayed": total = profile.gamesPlayed; return true;
                case "shots": total = profile.shots; return true;
                case "goalieGames": total = profile.goalieGames; return true;
                case "skaterGames": total = profile.skaterGames; return true;
                case "gamesWith100PercentGoalPercentage":
                    total = profile.gamesWith100PercentGoalPercentage;
                    return true;
                case "gamesScoredIn": total = profile.gamesScoredIn; return true;
                case "gamesWith3Goals": total = profile.gamesWith3Goals; return true;
                case "gamesWith5Goals": total = profile.gamesWith5Goals; return true;
                case "gamesWith10Goals": total = profile.gamesWith10Goals; return true;
                case "gamesWith100PercentSavePercentage":
                    total = profile.gamesWith100PercentSavePercentage;
                    return true;
                case "gamesWith10Saves": total = profile.gamesWith10Saves; return true;
                case "gamesWith20Saves": total = profile.gamesWith20Saves; return true;
                case "gamesWith30Saves": total = profile.gamesWith30Saves; return true;
                case "points": total = profile.goals + profile.assists; return true;
                case "goalPercentage":
                    total = profile.shots > 0
                        ? profile.goals / (double)profile.shots * 100d : 0d;
                    return true;
                case "savePercentage":
                    total = profile.savePercentageGames > 0
                        ? profile.savePercentageTotalBasisPoints
                            / (double)profile.savePercentageGames / 100d
                        : 0d;
                    return true;
                default: return false;
            }
        }

        private static string NativeAchievementStageText(GameAchievementItem achievement)
        {
            int currentStage = achievement.stage > 0
                ? achievement.stage : achievement.currentStage;
            int totalStages = achievement.stages > 0
                ? achievement.stages : achievement.totalStages;
            return currentStage > 0 && totalStages > 0
                ? "Stage " + currentStage.ToString(CultureInfo.InvariantCulture)
                    + "/" + totalStages.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
        }

        private static string NativeAchievementProgressText(GameAchievementItem achievement)
        {
            if (achievement.target <= 0)
                return "Progress saved";
            string stat = string.Empty;
            if (achievement.requirements != null)
            {
                foreach (KeyValuePair<string, double> requirement in achievement.requirements)
                {
                    if (requirement.Value <= 0) continue;
                    stat = AchievementStatLabel(requirement.Key);
                    break;
                }
            }
            return FormatAchievementStat(achievement.current) + " / "
                + FormatAchievementStat(achievement.target)
                + (string.IsNullOrEmpty(stat) ? string.Empty : " " + stat);
        }

        private static string FormatAchievementStat(double value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string AchievementStatLabel(string key)
        {
            switch (key)
            {
                case "goals": return "goals";
                case "volleyGoals": return "volley goals";
                case "assists": return "assists";
                case "saves": return "saves";
                case "wins": return "wins";
                case "losses": return "losses";
                case "gamesPlayed": return "games played";
                case "shots": return "shots";
                case "goalPercentage": return "goal percentage";
                case "savePercentage": return "save percentage";
                case "points": return "points";
                case "timeOnIce": return "time on ice";
                case "distanceSkated": return "distance skated";
                default: return key;
            }
        }

        private void LoadNativeBannerEditor()
        {
            if (_bannerEditorPanel == null || _bannerEditorLoading)
                return;
            if (_bannerEditorDirty && _bannerEditorProfile != null)
                return;

            _bannerEditorSteamId = TinyBarnMHL.MHLWebsiteLauncher.GetCurrentSteamId();
            if (string.IsNullOrEmpty(_bannerEditorSteamId)
                || !TinyBarnMHL.MHLRosterData.TryGetPlayer(_bannerEditorSteamId, out var rosterProfile))
            {
                _bannerEditorProfile = null;
                _bannerEditorPoseSpriteSelections.Clear();
                _bannerEditorDirty = false;
                _bannerEditorSaveButton?.SetEnabled(false);
                ClearBannerEditorSaveStatus();
                RenderNativeBannerEditor();
                return;
            }

            _bannerEditorProfile = JsonConvert.DeserializeObject<TinyBarnMHL.MHLRosterPlayer>(
                JsonConvert.SerializeObject(rosterProfile));
            _bannerEditorProfile.steamId = _bannerEditorSteamId;
            PrepareNativeBannerProfile(_bannerEditorProfile);
            _bannerEditorPoseSpriteSelections.Clear();
            RememberNativeBannerPoseSprites();
            _bannerEditorDirty = false;
            _bannerEditorCategory = "Badges";
            ClearBannerEditorTarget();
            ClearBannerEditorSaveError();
            ClearBannerEditorSaveStatus();
            RenderNativeBannerEditor();
        }

        private void SaveNativeBannerEditor()
        {
            if (_bannerEditorProfile == null || _bannerEditorLoading)
                return;
            if (!_bannerEditorDirty)
                return;

            _bannerEditorLoading = true;
            _bannerEditorSaveButton?.SetEnabled(false);
            if (_bannerEditorSaveButton != null)
            {
                _bannerEditorSaveButton.text = "SAVING...";
                _bannerEditorSaveButton.style.backgroundColor = new UITK.StyleColor(Accent);
                _bannerEditorSaveButton.style.color = new UITK.StyleColor(PanelBg);
            }
            ClearBannerEditorSaveError();
            ClearBannerEditorSaveStatus();
            TinyBarnMHL.MHLWebsiteLoginRunner.RequestTicket((ticket, error) =>
            {
                if (!string.IsNullOrEmpty(error))
                {
                    FinishNativeBannerSaveFailure(error);
                    return;
                }
                StartCoroutine(SendGameBannerSaveRequest(ticket));
            });
        }

        private void OpenBannerEditorWebsite()
        {
            TinyBarnMHL.MHLWebsiteLauncher.OpenInSteamOverlayOrBrowser(
                TinyBarnMHL.MHLWebsiteLauncher.PlayerBannerUrl);
        }

        private System.Collections.IEnumerator SendGameBannerSaveRequest(string ticket)
        {
            var payload = new Dictionary<string, object>
            {
                { "ticket", ticket },
                { "action", "save" },
                { "bannerConfig", _bannerEditorProfile.bannerConfig },
                { "badgeSlots", _bannerEditorProfile.badgeSlots }
            };

            byte[] body = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(payload));
            string responseText = string.Empty;
            long responseCode;
            string requestError;
            using (var request = new UnityWebRequest(
                TinyBarnMHL.MHLWebsiteLauncher.WebsiteUrl + "api/player/game-banner", "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(body);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.timeout = 25;
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Cache-Control", "no-cache");
                yield return request.SendWebRequest();
                responseText = request.downloadHandler != null
                    ? request.downloadHandler.text : string.Empty;
                responseCode = request.responseCode;
                requestError = request.error;
            }
            TinyBarnMHL.MHLWebsiteLoginRunner.CompleteTicketRequest();

            GameBannerApiResponse response = null;
            try
            {
                response = JsonConvert.DeserializeObject<GameBannerApiResponse>(responseText);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MHL:UI] Could not parse the in-game banner response: "
                    + ex.GetBaseException().Message);
            }

            if (responseCode < 200 || responseCode >= 300 || response == null)
            {
                string message = response != null && !string.IsNullOrEmpty(response.error)
                    ? response.error
                    : "Could not save your player banner (HTTP "
                        + responseCode + "): " + requestError;
                Debug.LogWarning("[MHL:UI] In-game banner save failed: " + message);
                FinishNativeBannerSaveFailure(message);
                yield break;
            }

            if (response.bannerConfig == null)
            {
                const string message = "The website did not confirm the saved banner configuration.";
                Debug.LogWarning("[MHL:UI] In-game banner save failed: " + message);
                FinishNativeBannerSaveFailure(message);
                yield break;
            }

            _bannerEditorLoading = false;
            if (_bannerEditorSaveButton != null)
            {
                _bannerEditorSaveButton.text = "SAVE BANNER";
                SetNativeBannerActionButtonHoverState(_bannerEditorSaveButton, false);
            }
            _bannerEditorProfile.bannerConfig = response.bannerConfig;
            if (response.badgeSlots != null)
                _bannerEditorProfile.badgeSlots = response.badgeSlots;
            PrepareNativeBannerProfile(_bannerEditorProfile);
            RememberNativeBannerPoseSprites();
            _bannerEditorDirty = false;
            ClearBannerEditorTarget();
            ClearBannerEditorSaveError();
            RenderNativeBannerEditor();
            _bannerEditorSaveStatus.text = "Saved.";
            _bannerEditorSaveStatus.style.display = DisplayStyle.Flex;
            TinyBarnMHL.MHLIceCapSync.RequestPlayerBannerRefresh();
        }

        private void FinishNativeBannerSaveFailure(string message)
        {
            _bannerEditorLoading = false;
            if (_bannerEditorSaveButton != null)
            {
                _bannerEditorSaveButton.text = "SAVE BANNER";
                SetNativeBannerActionButtonHoverState(_bannerEditorSaveButton, false);
            }
            _bannerEditorSaveButton?.SetEnabled(_bannerEditorProfile != null);
            if (_bannerEditorSaveError == null)
                return;
            _bannerEditorSaveError.text = message ?? string.Empty;
            _bannerEditorSaveError.style.display = DisplayStyle.Flex;
        }

        private void ClearBannerEditorSaveError()
        {
            if (_bannerEditorSaveError == null)
                return;
            _bannerEditorSaveError.text = string.Empty;
            _bannerEditorSaveError.style.display = DisplayStyle.None;
        }

        private void ClearBannerEditorSaveStatus()
        {
            if (_bannerEditorSaveStatus == null)
                return;
            _bannerEditorSaveStatus.text = string.Empty;
            _bannerEditorSaveStatus.style.display = DisplayStyle.None;
        }

        private static void PrepareNativeBannerProfile(TinyBarnMHL.MHLRosterPlayer profile)
        {
            if (profile.bannerConfig == null)
                profile.bannerConfig = new TinyBarnMHL.MHLBannerConfig();
            if (profile.bannerDefaults == null)
                profile.bannerDefaults = new TinyBarnMHL.MHLBannerDefaults();
            if (profile.badges == null) profile.badges = new TinyBarnMHL.MHLBannerAsset[0];
            if (profile.bannerSprites == null) profile.bannerSprites = new TinyBarnMHL.MHLBannerAsset[0];
            if (profile.borderSprites == null) profile.borderSprites = new TinyBarnMHL.MHLBannerAsset[0];
            if (profile.backgroundSprites == null) profile.backgroundSprites = new TinyBarnMHL.MHLBannerAsset[0];
            if (profile.helmetSprites == null) profile.helmetSprites = new TinyBarnMHL.MHLBannerAsset[0];
            if (profile.torsoSprites == null) profile.torsoSprites = new TinyBarnMHL.MHLBannerAsset[0];
            if (profile.stickSprites == null) profile.stickSprites = new TinyBarnMHL.MHLBannerAsset[0];
            if (profile.puckSprites == null) profile.puckSprites = new TinyBarnMHL.MHLBannerAsset[0];
            if (profile.bannerLayers == null) profile.bannerLayers = new TinyBarnMHL.MHLBannerLayer[0];
            if (profile.bannerPoses == null) profile.bannerPoses = new TinyBarnMHL.MHLBannerPose[0];
            if (profile.statRanks == null)
                profile.statRanks = new Dictionary<string, int>(StringComparer.Ordinal);
            if (profile.badgeSlots == null || profile.badgeSlots.Length != 3)
                profile.badgeSlots = new string[3];
            if (profile.bannerConfig.equippedStats == null
                || profile.bannerConfig.equippedStats.Length == 0)
                profile.bannerConfig.equippedStats = new[] { "Goals", "Assists", "Saves" };
            else
            {
                var uniqueStats = new List<string>();
                foreach (string stat in profile.bannerConfig.equippedStats)
                    if (!string.IsNullOrEmpty(stat)
                        && !uniqueStats.Contains(stat)
                        && uniqueStats.Count < 3)
                        uniqueStats.Add(stat);
                profile.bannerConfig.equippedStats = uniqueStats.Count > 0
                    ? uniqueStats.ToArray()
                    : new[] { "Goals", "Assists", "Saves" };
            }
            profile.equippedStats = profile.bannerConfig.equippedStats;
            foreach (var torso in profile.torsoSprites)
            {
                if (torso == null || string.IsNullOrEmpty(torso.name))
                    continue;
                string torsoName = torso.name.Trim();
                foreach (var background in profile.backgroundSprites)
                    if (background != null && background.poseId == torso.poseId
                        && string.Equals(background.name?.Trim(), torsoName, StringComparison.OrdinalIgnoreCase)
                        && !background.unlocked)
                    {
                        torso.unlocked = false;
                        break;
                    }
            }

            var stats = profile.trackedStats;
            if (stats == null)
                return;
            profile.goals = stats.goals;
            profile.volleyGoals = stats.volleyGoals;
            profile.assists = stats.assists;
            profile.saves = stats.saves;
            profile.wins = stats.wins;
            profile.losses = stats.losses;
            profile.stickSaves = stats.stickSaves;
            profile.bodySaves = stats.bodySaves;
            profile.passes = stats.passes;
            profile.gamesPlayed = stats.gamesPlayed;
            profile.shots = stats.shots;
            profile.goalieGames = stats.goalieGames;
            profile.skaterGames = stats.skaterGames;
            profile.gamesWith100PercentGoalPercentage = stats.gamesWith100PercentGoalPercentage;
            profile.savePercentageTotalBasisPoints = stats.savePercentageTotalBasisPoints;
            profile.savePercentageGames = stats.savePercentageGames;
            profile.gamesScoredIn = stats.gamesScoredIn;
            profile.gamesWith3Goals = stats.gamesWith3Goals;
            profile.gamesWith5Goals = stats.gamesWith5Goals;
            profile.gamesWith10Goals = stats.gamesWith10Goals;
            profile.gamesWith100PercentSavePercentage = stats.gamesWith100PercentSavePercentage;
            profile.gamesWith10Saves = stats.gamesWith10Saves;
            profile.gamesWith20Saves = stats.gamesWith20Saves;
            profile.gamesWith30Saves = stats.gamesWith30Saves;
            profile.statsAvailable = true;
        }

        private void RenderNativeBannerEditor()
        {
            if (_bannerEditorProfile == null)
            {
                if (_bannerEditorPreview != null)
                {
                    _bannerEditorPreview.Clear();
                    _bannerEditorPreview.Add(CreateBannerEditorMessage(
                        "PLAYER BANNER"));
                }
                if (_bannerEditorCategoryRow != null)
                    _bannerEditorCategoryRow.Clear();
                if (_bannerEditorInventoryGrid != null)
                    _bannerEditorInventoryGrid.Clear();
                return;
            }

            RenderNativeBannerPreview();
            RenderNativeBannerInventory();
            _bannerEditorSaveButton?.SetEnabled(!_bannerEditorLoading && _bannerEditorDirty);
        }

        private void RenderNativeBannerPosePicker()
        {
            _bannerEditorInventoryGrid.Clear();
            var poses = _bannerEditorProfile.bannerPoses ?? new TinyBarnMHL.MHLBannerPose[0];
            bool hasPoses = false;
            foreach (var pose in poses)
            {
                if (pose == null)
                    continue;
                hasPoses = true;
                string poseId = pose.id;
                bool selected = string.Equals(
                    _bannerEditorProfile.bannerConfig.poseId, poseId, StringComparison.Ordinal);
                string description = selected
                    ? "Currently selected pose."
                    : pose.unlocked ? string.Empty
                    : BannerRequirementsText(pose.requirements, pose.requireAllStats);
                if (!pose.unlocked)
                {
                    if (string.IsNullOrEmpty(description))
                        description = "Contact league staff.";
                }
                AddNativeBannerItemCard(
                    pose.unlocked ? pose.name : (pose.name ?? "Pose") + " — Locked",
                    pose.previewImage,
                    description,
                    selected,
                    !pose.unlocked,
                    () => SelectNativeBannerPose(poseId));
            }
            if (!hasPoses)
                _bannerEditorInventoryGrid.Add(CreateBannerEditorMessage("No poses are available."));
        }

        private void SelectNativeBannerPose(string poseId)
        {
            var pose = Array.Find(_bannerEditorProfile.bannerPoses ?? new TinyBarnMHL.MHLBannerPose[0],
                item => item != null && string.Equals(item.id, poseId, StringComparison.Ordinal));
            if (pose == null || !pose.unlocked
                || string.Equals(_bannerEditorProfile.bannerConfig.poseId, poseId, StringComparison.Ordinal))
                return;

            RememberNativeBannerPoseSprites();
            var config = _bannerEditorProfile.bannerConfig;
            config.poseId = poseId;
            RestoreNativeBannerPoseSprites(poseId);
            _bannerEditorProfile.equippedStats = config.equippedStats;
            MarkNativeBannerEditorDirty();
            ClearBannerEditorTarget();
            RenderNativeBannerEditor();
        }

        private void RememberNativeBannerPoseSprites()
        {
            if (_bannerEditorProfile == null || _bannerEditorProfile.bannerConfig == null)
                return;
            var config = _bannerEditorProfile.bannerConfig;
            if (string.IsNullOrEmpty(config.poseId))
                return;
            _bannerEditorPoseSpriteSelections[config.poseId] = new[]
            {
                config.bannerSpriteId,
                config.helmetSpriteId,
                config.torsoSpriteId,
                config.stickSpriteId,
                config.backgroundSpriteId,
                config.puckSpriteId
            };
        }

        private void RestoreNativeBannerPoseSprites(string poseId)
        {
            var config = _bannerEditorProfile.bannerConfig;
            if (_bannerEditorPoseSpriteSelections.TryGetValue(poseId, out string[] selections)
                && selections != null && selections.Length == 6)
            {
                config.bannerSpriteId = selections[0];
                config.helmetSpriteId = selections[1];
                config.torsoSpriteId = selections[2];
                config.stickSpriteId = selections[3];
                config.backgroundSpriteId = selections[4];
                config.puckSpriteId = selections[5];
            }
            else
            {
                config.bannerSpriteId = string.Empty;
                config.helmetSpriteId = string.Empty;
                config.torsoSpriteId = string.Empty;
                config.stickSpriteId = string.Empty;
                config.backgroundSpriteId = string.Empty;
                config.puckSpriteId = string.Empty;
            }

            if (!HasNativeBannerSprite(_bannerEditorProfile.bannerSprites, config.bannerSpriteId, poseId))
                config.bannerSpriteId = string.Empty;
            if (!HasNativeBannerSprite(_bannerEditorProfile.helmetSprites, config.helmetSpriteId, poseId))
                config.helmetSpriteId = string.Empty;
            if (!HasNativeBannerSprite(_bannerEditorProfile.torsoSprites, config.torsoSpriteId, poseId))
                config.torsoSpriteId = string.Empty;
            if (!HasNativeBannerSprite(_bannerEditorProfile.stickSprites, config.stickSpriteId, poseId))
                config.stickSpriteId = string.Empty;
            if (!HasNativeBannerSprite(_bannerEditorProfile.backgroundSprites, config.backgroundSpriteId, poseId))
                config.backgroundSpriteId = string.Empty;
            if (!HasNativeBannerSprite(_bannerEditorProfile.puckSprites, config.puckSpriteId, poseId))
                config.puckSpriteId = string.Empty;
            if (!HasNativeBannerSprite(_bannerEditorProfile.borderSprites, config.borderSpriteId,
                    string.Empty, false))
                config.borderSpriteId = string.Empty;
            RememberNativeBannerPoseSprites();
        }

        private void SetNativeBannerPoseCategoryButtonState(bool hovered)
        {
            if (_bannerEditorPoseButton == null)
                return;
            bool selected = string.Equals(_bannerEditorCategory, "Poses", StringComparison.Ordinal);
            bool highlighted = selected || hovered;
            _bannerEditorPoseButton.style.backgroundColor =
                new UITK.StyleColor(highlighted ? Accent : ButtonBg);
            _bannerEditorPoseButton.style.color =
                new UITK.StyleColor(highlighted ? PanelBg : Accent);
            SetBorderColor(_bannerEditorPoseButton, Accent);
        }

        private static bool HasNativeBannerSprite(
            TinyBarnMHL.MHLBannerAsset[] assets, string selectedId, string poseId,
            bool poseBound = true)
        {
            if (string.IsNullOrEmpty(selectedId) || assets == null)
                return string.IsNullOrEmpty(selectedId);
            foreach (var asset in assets)
                if (asset != null && string.Equals(asset.id, selectedId, StringComparison.Ordinal)
                    && asset.unlocked && !string.IsNullOrEmpty(asset.image)
                    && (poseBound
                        ? string.Equals(asset.poseId, poseId, StringComparison.Ordinal)
                        : string.IsNullOrEmpty(asset.poseId)))
                    return true;
            return false;
        }

        private void RenderNativeBannerPreview()
        {
            _bannerEditorBadgeTargetButtons.Clear();
            _bannerEditorPreview.Clear();
            float availableHeight = _bannerEditorPreview.resolvedStyle.height;
            if (availableHeight <= 0f)
                availableHeight = Mathf.Max(300f, Screen.height * 0.55f);
            float bannerHeight = Mathf.Clamp(Mathf.Min(440f, availableHeight - 8f), 250f, 440f);
            float bannerWidth = bannerHeight * 849f / 1200f;
            float unit = bannerWidth / 849f;
            var frame = CreatePlayerBannerFrame(
                bannerHeight,
                _bannerEditorSteamId,
                _bannerEditorProfile,
                bannerWidth / 430f,
                false);
            frame.style.alignSelf = UITK.Align.Center;
            _bannerEditorPreview.Add(frame);
            AddNativeBannerTargetOverlays(frame, unit);
            _bannerEditorTargetNotice.text = string.IsNullOrEmpty(_bannerEditorTargetCategory)
                ? "Preview"
                : _bannerEditorTargetCategory == "Badges"
                    ? "Select one of the highlighted badge slots."
                    : "Select a highlighted stat position to replace.";
        }

        private void AddNativeBannerTargetOverlays(UITK.VisualElement frame, float unit)
        {
            if (string.Equals(_bannerEditorTargetCategory, "Badges", StringComparison.Ordinal))
            {
                var defaults = _bannerEditorProfile.bannerDefaults;
                for (int i = 0; i < 3; i++)
                {
                    int slot = i;
                    var transform = defaults.badgeTransforms != null && i < defaults.badgeTransforms.Length
                        ? defaults.badgeTransforms[i] : null;
                    if (transform == null)
                        transform = new TinyBarnMHL.MHLBannerTransform
                        {
                            x = new[] { 50f, 332f, 614f }[i],
                            y = 180f,
                            scale = 1f
                        };
                    float scale = Mathf.Clamp(transform.scale, 0.02f, 5f);
                    if (defaults.canvasVersion < 6)
                    {
                        float migratedScale = scale * 184f / 400f;
                        float inset = (500f - 400f) * migratedScale / 2f;
                        transform = new TinyBarnMHL.MHLBannerTransform
                        {
                            x = transform.x - inset,
                            y = transform.y - inset,
                            scale = migratedScale
                        };
                        scale = migratedScale;
                    }
                    int resolvedSlot = slot;
                    var target = new UITK.Button(() => SelectNativeBannerTarget(resolvedSlot));
                    target.userData = slot;
                    target.RegisterCallback<UITK.PointerDownEvent>(evt =>
                        resolvedSlot = ResolveNativeBannerBadgeTargetSlot(slot, evt.position));
                    _bannerEditorBadgeTargetButtons.Add(target);
                    target.text = "BADGE " + (slot + 1);
                    StyleNativeBannerTarget(target, unit, transform.x, transform.y,
                        500f * scale, 500f * scale);
                    frame.Add(target);
                }
            }
            else if (string.Equals(_bannerEditorTargetCategory, "Stats", StringComparison.Ordinal))
            {
                var defaults = _bannerEditorProfile.bannerDefaults;
                for (int i = 0; i < Math.Min(3, _bannerEditorProfile.bannerConfig.equippedStats.Length); i++)
                {
                    int slot = i;
                    var transform = defaults.statTransforms != null && i < defaults.statTransforms.Length
                        ? defaults.statTransforms[i] : null;
                    if (transform == null)
                        transform = new TinyBarnMHL.MHLBannerTransform
                        {
                            x = 50f,
                            y = new[] { 760f, 900f, 1040f }[i],
                            scale = 1f
                        };
                    var target = new UITK.Button(() => SelectNativeBannerTarget(slot));
                    target.text = "STAT " + (slot + 1);
                    StyleNativeBannerTarget(target, unit, transform.x, transform.y,
                        320f * Mathf.Clamp(transform.scale, 0.1f, 5f), 46f * transform.scale);
                    frame.Add(target);
                }
            }
        }

        private static void StyleNativeBannerTarget(
            UITK.Button target, float unit, float x, float y, float width, float height)
        {
            target.style.position = UITK.Position.Absolute;
            target.style.left = x * unit;
            target.style.top = y * unit;
            target.style.width = Mathf.Max(24f, width * unit);
            target.style.height = Mathf.Max(20f, height * unit);
            target.style.paddingLeft = 2;
            target.style.paddingRight = 2;
            target.style.paddingTop = 0;
            target.style.paddingBottom = 0;
            target.style.backgroundColor = new UITK.StyleColor(new Color32(216, 177, 93, 48));
            target.style.color = new UITK.StyleColor(TextPrimary);
            target.style.fontSize = Mathf.Clamp(11f * unit, 6f, 11f);
            target.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            SetBorderWidth(target, 1f);
            SetBorderColor(target, Accent);
        }

        private void SelectNativeBannerTarget(int slot)
        {
            if (string.Equals(_bannerEditorTargetCategory, "Badges", StringComparison.Ordinal))
            {
                var slots = _bannerEditorProfile.badgeSlots;
                if (slots == null || slot < 0 || slot >= slots.Length)
                    return;
                var updatedSlots = (string[])slots.Clone();
                updatedSlots[slot] = _bannerEditorTargetItemId;
                _bannerEditorProfile.badgeSlots = updatedSlots;
                if (slot == 0)
                    _bannerEditorProfile.bannerConfig.defaultBadgeCleared =
                        string.IsNullOrEmpty(_bannerEditorTargetItemId);
                MarkNativeBannerEditorDirty();
            }
            else if (string.Equals(_bannerEditorTargetCategory, "Stats", StringComparison.Ordinal))
            {
                var stats = _bannerEditorProfile.bannerConfig.equippedStats;
                if (stats != null && slot >= 0 && slot < stats.Length)
                {
                    var updatedStats = (string[])stats.Clone();
                    updatedStats[slot] = _bannerEditorTargetStat;
                    _bannerEditorProfile.bannerConfig.equippedStats = updatedStats;
                    _bannerEditorProfile.equippedStats = updatedStats;
                    MarkNativeBannerEditorDirty();
                }
            }
            ClearBannerEditorTarget();
            RenderNativeBannerEditor();
        }

        private int ResolveNativeBannerBadgeTargetSlot(int fallbackSlot, Vector2 position)
        {
            int resolvedSlot = fallbackSlot;
            float nearestDistance = float.MaxValue;
            foreach (var target in _bannerEditorBadgeTargetButtons)
            {
                var bounds = target.worldBound;
                if (!bounds.Contains(position))
                    continue;

                float distance = (bounds.center - position).sqrMagnitude;
                if (distance < nearestDistance && target.userData is int slot)
                {
                    resolvedSlot = slot;
                    nearestDistance = distance;
                }
            }
            return resolvedSlot;
        }

        private void RenderNativeBannerInventory()
        {
            _bannerEditorCategoryRow.Clear();
            _bannerEditorInventoryGrid.Clear();
            SetNativeBannerPoseCategoryButtonState(false);
            for (int rowIndex = 0; rowIndex < 2; rowIndex++)
            {
                var row = new UITK.VisualElement();
                row.style.flexDirection = UITK.FlexDirection.Row;
                row.style.flexWrap = UITK.Wrap.NoWrap;
                row.style.justifyContent = UITK.Justify.SpaceBetween;
                row.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
                row.style.flexShrink = 0;
                row.style.marginBottom = 4;
                _bannerEditorCategoryRow.Add(row);

                for (int columnIndex = 0; columnIndex < 3; columnIndex++)
                {
                    int categoryIndex = rowIndex * 3 + columnIndex;
                    string category = BannerEditorCategories[categoryIndex];
                    var button = new UITK.Button(() =>
                    {
                        _bannerEditorCategory = category;
                        ClearBannerEditorTarget();
                        RenderNativeBannerEditor();
                    }) { text = category.ToUpperInvariant() };
                    StyleNativeBannerActionButton(button);
                    button.style.width = new UITK.Length(32, UITK.LengthUnit.Percent);
                    button.style.height = 46;
                    button.style.flexGrow = 0;
                    button.style.flexShrink = 0;
                    button.style.marginRight = 0;
                    SetNativeBannerCategoryButtonState(button, category, false);
                    button.RegisterCallback<UITK.PointerEnterEvent>(_ =>
                        SetNativeBannerCategoryButtonState(button, category, true));
                    button.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
                        SetNativeBannerCategoryButtonState(button, category, false));
                    row.Add(button);
                }
            }

            if (string.Equals(_bannerEditorCategory, "Poses", StringComparison.Ordinal))
            {
                RenderNativeBannerPosePicker();
                return;
            }
            if (string.Equals(_bannerEditorCategory, "Stats", StringComparison.Ordinal))
            {
                RenderNativeBannerStats();
                return;
            }
            if (string.Equals(_bannerEditorCategory, "Badges", StringComparison.Ordinal))
            {
                RenderNativeBannerBadges();
                return;
            }
            RenderNativeBannerSprites(_bannerEditorCategory);
        }

        private void SetNativeBannerCategoryButtonState(
            UITK.Button button, string category, bool hovered)
        {
            if (button == null)
                return;
            bool selected = string.Equals(_bannerEditorCategory, category, StringComparison.Ordinal);
            bool highlighted = selected || hovered;
            button.style.backgroundColor = new UITK.StyleColor(highlighted ? Accent : ButtonBg);
            button.style.color = new UITK.StyleColor(highlighted ? PanelBg : Accent);
            SetBorderColor(button, Accent);
        }

        private TinyBarnMHL.MHLBannerAsset[] GetNativeBannerAssets(string category)
        {
            switch (category)
            {
                case "Helmets": return _bannerEditorProfile.helmetSprites;
                case "Torso": return _bannerEditorProfile.torsoSprites;
                case "Stick": return _bannerEditorProfile.stickSprites;
                case "Borders": return _bannerEditorProfile.borderSprites;
                default: return new TinyBarnMHL.MHLBannerAsset[0];
            }
        }

        private void RenderNativeBannerBadges()
        {
            AddNativeBannerItemCard(
                "Clear badge slot", string.Empty, "Remove a badge from a selected slot.",
                !Array.Exists(_bannerEditorProfile.badgeSlots, id => !string.IsNullOrEmpty(id)),
                false, () => BeginNativeBannerTarget("Badges", string.Empty, string.Empty));

            var badges = _bannerEditorProfile.badges ?? new TinyBarnMHL.MHLBannerAsset[0];
            bool hasBadges = false;
            for (int unlockedPass = 0; unlockedPass < 2; unlockedPass++)
            {
                foreach (var badge in badges)
                {
                    if (badge == null || badge.unlocked == (unlockedPass == 1))
                        continue;
                    hasBadges = true;
                    bool equipped = Array.Exists(_bannerEditorProfile.badgeSlots,
                        id => string.Equals(id, badge.id, StringComparison.Ordinal));
                    string description = badge.unlocked
                        ? (!string.IsNullOrEmpty(badge.description)
                            ? badge.description : BannerRequirementsText(badge.requirements, badge.requireAllStats))
                        : (!string.IsNullOrEmpty(badge.description)
                            ? badge.description
                            : BannerRequirementsText(badge.requirements, badge.requireAllStats));
                    if (!badge.unlocked && string.IsNullOrEmpty(description))
                        description = "Contact league staff.";
                    AddNativeBannerItemCard(
                        badge.unlocked ? badge.name : (badge.name ?? "Badge") + " — Locked",
                        badge.image, description, equipped, !badge.unlocked,
                        () => BeginNativeBannerTarget("Badges", badge.id, string.Empty));
                }
            }
            if (!hasBadges)
                _bannerEditorInventoryGrid.Add(CreateBannerEditorMessage(
                    "No collectible badges have been added yet."));
        }

        private void RenderNativeBannerSprites(string category)
        {
            var config = _bannerEditorProfile.bannerConfig;
            string field = category == "Helmets" ? config.helmetSpriteId
                : category == "Torso" ? config.torsoSpriteId
                : category == "Stick" ? config.stickSpriteId : config.borderSpriteId;
            string defaultId = category == "Helmets" ? _bannerEditorProfile.bannerDefaults.helmet
                : category == "Torso" ? _bannerEditorProfile.bannerDefaults.torso
                : category == "Stick" ? _bannerEditorProfile.bannerDefaults.stick
                : _bannerEditorProfile.bannerDefaults.border;
            var assets = GetNativeBannerAssets(category) ?? new TinyBarnMHL.MHLBannerAsset[0];
            string poseId = config.poseId;
            TinyBarnMHL.MHLBannerAsset defaultAsset = null;
            foreach (var asset in assets)
            {
                if (asset == null || !asset.unlocked || string.IsNullOrEmpty(asset.image)
                    || (category != "Borders" && !string.Equals(asset.poseId, poseId, StringComparison.Ordinal)))
                    continue;
                if (string.Equals(asset.id, defaultId, StringComparison.Ordinal))
                {
                    defaultAsset = asset;
                    break;
                }
                if (defaultAsset == null)
                    defaultAsset = asset;
            }
            AddNativeBannerItemCard("Use default",
                defaultAsset != null ? defaultAsset.image : string.Empty,
                "Use the administrator’s default sprite.",
                string.IsNullOrEmpty(field), false,
                () => SelectNativeBannerSprite(category, string.Empty));

            for (int unlockedPass = 0; unlockedPass < 2; unlockedPass++)
            {
                foreach (var asset in assets)
                {
                    if (asset == null || string.IsNullOrEmpty(asset.image)
                        || asset.unlocked == (unlockedPass == 1)
                        || (category != "Borders" && !string.Equals(asset.poseId, poseId, StringComparison.Ordinal))
                        || (asset.unlocked && (string.Equals(asset.id, defaultId, StringComparison.Ordinal)
                            || (defaultAsset != null && string.Equals(asset.id, defaultAsset.id, StringComparison.Ordinal)))))
                        continue;
                    bool selected = string.Equals(field, asset.id, StringComparison.Ordinal);
                    string description = asset.unlocked
                        ? category == "Borders" ? asset.description
                            : selected ? "Currently equipped." : string.Empty
                        : NativeBannerSpriteRequirements(category, asset);
                    if (!asset.unlocked && string.IsNullOrEmpty(description))
                        description = "Contact league staff.";
                    AddNativeBannerItemCard(
                        asset.unlocked ? asset.name : (asset.name ?? "Banner sprite") + " — Locked",
                        asset.image, description, selected, !asset.unlocked,
                        () => SelectNativeBannerSprite(category, asset.id));
                }
            }
        }

        private void RenderNativeBannerStats()
        {
            var selected = _bannerEditorProfile.bannerConfig.equippedStats;
            foreach (string stat in BannerEditorStats)
            {
                bool equipped = Array.Exists(selected, value =>
                    string.Equals(value, stat, StringComparison.Ordinal));
                var button = new UITK.Button(() =>
                {
                    var current = _bannerEditorProfile.bannerConfig.equippedStats;
                    int existing = Array.IndexOf(current, stat);
                    if (existing >= 0)
                    {
                        var updated = new List<string>(current);
                        updated.RemoveAt(existing);
                        _bannerEditorProfile.bannerConfig.equippedStats = updated.ToArray();
                        _bannerEditorProfile.equippedStats = updated.ToArray();
                        MarkNativeBannerEditorDirty();
                    }
                    else if (current.Length < 3)
                    {
                        var updated = new List<string>(current) { stat };
                        _bannerEditorProfile.bannerConfig.equippedStats = updated.ToArray();
                        _bannerEditorProfile.equippedStats = updated.ToArray();
                        MarkNativeBannerEditorDirty();
                    }
                    else
                    {
                        BeginNativeBannerTarget("Stats", string.Empty, stat);
                        return;
                    }
                    RenderNativeBannerEditor();
                }) { text = (equipped ? "✓  " : string.Empty) + stat };
                button.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
                button.style.height = 34;
                button.style.marginBottom = 4;
                button.style.backgroundColor = new UITK.StyleColor(
                    equipped ? Accent : TabInactiveBg);
                button.style.color = new UITK.StyleColor(equipped ? PanelBg : TextPrimary);
                button.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleLeft);
                SetBorderWidth(button, equipped ? 1f : 0f);
                SetBorderColor(button, Accent);
                _bannerEditorInventoryGrid.Add(button);
            }
        }

        private void AddNativeBannerItemCard(
            string title, string imagePath, string description, bool selected, bool locked, Action equip)
        {
            var card = new UITK.VisualElement();
            card.style.width = new UITK.Length(48, UITK.LengthUnit.Percent);
            card.style.minHeight = 154;
            card.style.flexShrink = 0;
            card.style.marginRight = 6;
            card.style.marginBottom = 8;
            card.style.paddingLeft = 8;
            card.style.paddingRight = 8;
            card.style.paddingTop = 8;
            card.style.paddingBottom = 8;
            card.style.flexDirection = UITK.FlexDirection.Column;
            card.style.backgroundColor = new UITK.StyleColor(selected ? RowBgHover : RowBg);
            SetBorderWidth(card, selected ? 1f : 0f);
            SetBorderColor(card, selected ? Accent : PanelBorder);

            if (!string.IsNullOrEmpty(imagePath))
            {
                var image = new UITK.Image();
                image.style.width = 76;
                image.style.height = 76;
                image.style.alignSelf = UITK.Align.Center;
                image.style.marginBottom = 5;
                card.Add(image);
                LoadPlayerCardImage(imagePath, image, null);
            }
            else
            {
                var placeholder = new UITK.Label(string.IsNullOrEmpty(title) ? "?" : title.Substring(0, 1));
                placeholder.style.width = 76;
                placeholder.style.height = 76;
                placeholder.style.alignSelf = UITK.Align.Center;
                placeholder.style.color = Accent;
                placeholder.style.fontSize = 24;
                placeholder.style.unityTextAlign =
                    new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
                card.Add(placeholder);
            }

            var name = new UITK.Label(title);
            name.style.color = TextPrimary;
            name.style.fontSize = 11;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            name.style.whiteSpace = UITK.WhiteSpace.Normal;
            name.style.marginBottom = 3;
            card.Add(name);
            if (!string.IsNullOrEmpty(description))
            {
                var detail = new UITK.Label(description);
                detail.style.color = TextMuted;
                detail.style.fontSize = 9;
                detail.style.whiteSpace = UITK.WhiteSpace.Normal;
                detail.style.marginBottom = 5;
                card.Add(detail);
            }

            var button = new UITK.Button(equip)
            {
                text = locked ? "LOCKED" : selected ? "EQUIPPED" : "EQUIP"
            };
            button.style.height = 28;
            button.style.marginTop = 4;
            button.SetEnabled(!locked);
            StyleActionButton(button);
            card.Add(button);
            _bannerEditorInventoryGrid.Add(card);
        }

        private void SelectNativeBannerSprite(string category, string spriteId)
        {
            var config = _bannerEditorProfile.bannerConfig;
            if (category == "Helmets") config.helmetSpriteId = spriteId;
            else if (category == "Torso") config.torsoSpriteId = spriteId;
            else if (category == "Stick") config.stickSpriteId = spriteId;
            else config.borderSpriteId = spriteId;
            MarkNativeBannerEditorDirty();
            RenderNativeBannerEditor();
        }

        private void BeginNativeBannerTarget(string category, string itemId, string stat)
        {
            _bannerEditorTargetCategory = category;
            _bannerEditorTargetItemId = itemId ?? string.Empty;
            _bannerEditorTargetStat = stat ?? string.Empty;
            RenderNativeBannerPreview();
            _bannerEditorTargetNotice.text = category == "Badges"
                ? string.IsNullOrEmpty(itemId)
                    ? "Select the badge slot you want to clear."
                    : "Select a badge slot for this item."
                : "Select a stat position to replace with " + stat + ".";
        }

        private void ClearBannerEditorTarget()
        {
            _bannerEditorTargetCategory = string.Empty;
            _bannerEditorTargetItemId = string.Empty;
            _bannerEditorTargetStat = string.Empty;
        }

        private void MarkNativeBannerEditorDirty()
        {
            _bannerEditorDirty = true;
            ClearBannerEditorSaveError();
            ClearBannerEditorSaveStatus();
            if (!_bannerEditorLoading && _bannerEditorSaveButton != null)
            {
                _bannerEditorSaveButton.text = "SAVE BANNER";
                SetNativeBannerActionButtonHoverState(_bannerEditorSaveButton, false);
            }
            _bannerEditorSaveButton?.SetEnabled(!_bannerEditorLoading);
        }

        private static UITK.Label CreateBannerEditorMessage(string text)
        {
            var message = new UITK.Label(text);
            message.style.color = TextMuted;
            message.style.fontSize = 11;
            message.style.whiteSpace = UITK.WhiteSpace.Normal;
            message.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            return message;
        }

        private static string BannerRequirementsText(
            TinyBarnMHL.MHLBannerRequirements requirements, bool requireAllStats)
        {
            if (requirements == null)
                return string.Empty;
            var values = new List<string>();
            if (requirements.goals > 0) values.Add(requirements.goals + " goals");
            if (requirements.volleyGoals > 0) values.Add(requirements.volleyGoals + " volley goals");
            if (requirements.assists > 0) values.Add(requirements.assists + " assists");
            if (requirements.saves > 0) values.Add(requirements.saves + " saves");
            if (requirements.shots > 0) values.Add(requirements.shots + " shots");
            if (requirements.goalPercentage > 0)
                values.Add(requirements.goalPercentage.ToString("0.#", CultureInfo.InvariantCulture) + "% goal percentage");
            if (requirements.goalieGames > 0) values.Add(requirements.goalieGames + " goalie games");
            if (requirements.skaterGames > 0) values.Add(requirements.skaterGames + " skater games");
            if (requirements.gamesScoredIn > 0) values.Add(requirements.gamesScoredIn + " games with a goal");
            if (requirements.gamesWith3Goals > 0) values.Add(requirements.gamesWith3Goals + " games with 3+ goals");
            if (requirements.gamesWith5Goals > 0) values.Add(requirements.gamesWith5Goals + " games with 5+ goals");
            if (requirements.gamesWith10Goals > 0) values.Add(requirements.gamesWith10Goals + " games with 10+ goals");
            if (requirements.gamesWith100PercentGoalPercentage > 0)
                values.Add(requirements.gamesWith100PercentGoalPercentage + " games with 100% goal percentage");
            if (requirements.gamesWith100PercentSavePercentage > 0)
                values.Add(requirements.gamesWith100PercentSavePercentage + " games with 100% save percentage");
            if (requirements.gamesWith10Saves > 0) values.Add(requirements.gamesWith10Saves + " games with 10+ saves");
            if (requirements.gamesWith20Saves > 0) values.Add(requirements.gamesWith20Saves + " games with 20+ saves");
            if (requirements.gamesWith30Saves > 0) values.Add(requirements.gamesWith30Saves + " games with 30+ saves");
            if (requirements.points > 0) values.Add(requirements.points + " points");
            return values.Count == 0
                ? string.Empty
                : string.Join(requireAllStats ? " and " : " or ", values);
        }

        private string GetBannerConfigKey(string steamId)
        {
            return "MHL.PlayerBanner." + steamId;
        }

        private LocalBannerConfig LoadBannerConfig(string steamId)
        {
            string json = PlayerPrefs.GetString(GetBannerConfigKey(steamId), string.Empty);
            LocalBannerConfig config;
            try
            {
                config = string.IsNullOrEmpty(json)
                    ? new LocalBannerConfig()
                    : JsonConvert.DeserializeObject<LocalBannerConfig>(json);
            }
            catch
            {
                config = new LocalBannerConfig();
            }

            if (config == null)
                config = new LocalBannerConfig();
            if (config.badgeTransforms == null || config.badgeTransforms.Length != 3)
                config.badgeTransforms = new TinyBarnMHL.MHLBannerTransform[3];
            if (config.selectedBadges == null || config.selectedBadges.Length != 3)
                config.selectedBadges = new string[3];
            for (int i = 0; i < 3; i++)
            {
                if (config.badgeTransforms[i] == null)
                    config.badgeTransforms[i] = new TinyBarnMHL.MHLBannerTransform();
            }
            if (config.helmetTransform == null) config.helmetTransform = new TinyBarnMHL.MHLBannerTransform();
            if (config.torsoTransform == null) config.torsoTransform = new TinyBarnMHL.MHLBannerTransform();
            if (config.stickTransform == null) config.stickTransform = new TinyBarnMHL.MHLBannerTransform();
            if (config.puckTransform == null) config.puckTransform = new TinyBarnMHL.MHLBannerTransform();
            if (config.bannerTransform == null) config.bannerTransform = new TinyBarnMHL.MHLBannerTransform();
            if (config.equippedStats == null) config.equippedStats = new List<string>();
            return config;
        }

        private void SaveBannerConfig(string steamId, LocalBannerConfig config)
        {
            PlayerPrefs.SetString(GetBannerConfigKey(steamId), JsonConvert.SerializeObject(config));
            PlayerPrefs.Save();
        }

        private string ResolveLocalBadgeImage(
            string steamId, TinyBarnMHL.MHLRosterPlayer profile, int slot)
        {
            if (!string.IsNullOrEmpty(steamId))
            {
                var config = LoadBannerConfig(steamId);
                if (config.selectedBadges != null && slot >= 0 && slot < config.selectedBadges.Length
                    && !string.IsNullOrEmpty(config.selectedBadges[slot]))
                    return config.selectedBadges[slot];
            }
            return TinyBarnMHL.MHLRosterData.ResolveBadgeImage(profile, slot);
        }

        private string ResolveLocalSpriteImage(
            string steamId, TinyBarnMHL.MHLRosterPlayer profile, string category)
        {
            if (!string.IsNullOrEmpty(steamId))
            {
                var config = LoadBannerConfig(steamId);
                string selected =
                    string.Equals(category, "Helmets", StringComparison.Ordinal) ? config.selectedHelmet :
                    string.Equals(category, "Torso", StringComparison.Ordinal) ? config.selectedTorso :
                    string.Equals(category, "Stick", StringComparison.Ordinal) ? config.selectedStick :
                    string.Equals(category, "Puck", StringComparison.Ordinal) ? config.selectedPuck :
                    config.selectedBanner;
                if (!string.IsNullOrEmpty(selected))
                    return selected;
            }
            return string.Equals(category, "Banner", StringComparison.Ordinal)
                ? TinyBarnMHL.MHLRosterData.ResolveBannerImage(profile)
                : TinyBarnMHL.MHLRosterData.ResolveSpriteImage(profile, category);
        }

        private TinyBarnMHL.MHLBannerTransform GetBannerTransform(
            LocalBannerConfig config, string category)
        {
            if (string.Equals(category, "Helmets", StringComparison.Ordinal))
                return config.helmetTransform;
            if (string.Equals(category, "Torso", StringComparison.Ordinal))
                return config.torsoTransform;
            if (string.Equals(category, "Stick", StringComparison.Ordinal))
                return config.stickTransform;
            if (string.Equals(category, "Puck", StringComparison.Ordinal))
                return config.puckTransform;
            return config.badgeTransforms[Mathf.Clamp(config.badgeSlot, 0, 2)];
        }

        private void OpenBannerEditor(string steamId, TinyBarnMHL.MHLRosterPlayer profile)
        {
            if (_panel == null)
                return;

            _editBannerPopup?.RemoveFromHierarchy();
            LocalBannerConfig config = LoadBannerConfig(steamId);

            var popupBackdrop = new UITK.VisualElement();
            popupBackdrop.style.position = UITK.Position.Absolute;
            popupBackdrop.style.left = 0;
            popupBackdrop.style.right = 0;
            popupBackdrop.style.top = 0;
            popupBackdrop.style.bottom = 0;
            popupBackdrop.style.backgroundColor = new UITK.StyleColor(Backdrop);

            var popup = new UITK.VisualElement();
            popup.name = "MHL_BannerEditor";
            popup.style.position = UITK.Position.Absolute;
            popup.style.width = 760;
            popup.style.height = 620;
            popup.style.left = new UITK.Length(50, UITK.LengthUnit.Percent);
            popup.style.top = new UITK.Length(50, UITK.LengthUnit.Percent);
            popup.style.marginLeft = -380;
            popup.style.marginTop = -310;
            popup.style.backgroundColor = new UITK.StyleColor(RowBg);
            popup.style.borderTopWidth = 1;
            popup.style.borderBottomWidth = 1;
            popup.style.borderLeftWidth = 1;
            popup.style.borderRightWidth = 1;
            popup.style.borderTopColor = new UITK.StyleColor(PanelBorder);
            popup.style.borderBottomColor = new UITK.StyleColor(PanelBorder);
            popup.style.borderLeftColor = new UITK.StyleColor(PanelBorder);
            popup.style.borderRightColor = new UITK.StyleColor(PanelBorder);
            popup.style.paddingLeft = 12;
            popup.style.paddingRight = 12;
            popup.style.paddingTop = 12;
            popup.style.paddingBottom = 12;
            popupBackdrop.Add(popup);

            var titleRow = new UITK.VisualElement();
            titleRow.style.flexDirection = UITK.FlexDirection.Row;
            titleRow.style.alignItems = UITK.Align.Center;
            titleRow.style.marginBottom = 8;
            var title = new UITK.Label("EDIT PLAYER BANNER");
            title.style.color = TextPrimary;
            title.style.fontSize = 14;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.flexGrow = 1;
            titleRow.Add(title);
            var close = new UITK.Button(() =>
            {
                popupBackdrop.RemoveFromHierarchy();
                _editBannerPopup = null;
            }) { text = "Close" };
            StyleActionButton(close);
            titleRow.Add(close);
            popup.Add(titleRow);

            var categoryRow = new UITK.VisualElement();
            categoryRow.style.flexDirection = UITK.FlexDirection.Row;
            categoryRow.style.marginBottom = 10;
            popup.Add(categoryRow);

            var content = new UITK.VisualElement();
            content.style.flexGrow = 1;
            content.style.flexDirection = UITK.FlexDirection.Row;
            popup.Add(content);

            _editBannerStatus = new UITK.Label();
            _editBannerStatus.style.color = TextMuted;
            _editBannerStatus.style.fontSize = 10;

            Action<string> selectCategory = null;
            selectCategory = category =>
            {
                config.selectedCategory = category;
                content.Clear();
                BuildBannerEditorCategory(content, steamId, profile, config, category);
                SaveBannerConfig(steamId, config);
            };

            foreach (string category in new[] { "Badges", "Helmets", "Torso", "Stick", "Puck", "Stats" })
            {
                var categoryButton = new UITK.Button(() => selectCategory(category)) { text = category };
                categoryButton.style.height = 34;
                categoryButton.style.flexGrow = 1;
                categoryButton.style.marginRight = 4;
                categoryButton.style.backgroundColor = new UITK.StyleColor(
                    string.Equals(config.selectedCategory, category, StringComparison.Ordinal)
                        ? Accent : TabInactiveBg);
                categoryButton.style.color = new UITK.StyleColor(
                    string.Equals(config.selectedCategory, category, StringComparison.Ordinal)
                        ? PanelBg : TextMuted);
                categoryButton.style.borderTopLeftRadius = 0;
                categoryButton.style.borderTopRightRadius = 0;
                categoryButton.style.borderBottomLeftRadius = 0;
                categoryButton.style.borderBottomRightRadius = 0;
                categoryRow.Add(categoryButton);
            }

            _panel.Add(popupBackdrop);
            _editBannerPopup = popupBackdrop;
            selectCategory(string.IsNullOrEmpty(config.selectedCategory)
                ? "Badges" : config.selectedCategory);
        }

        private void BuildBannerEditorCategory(
            UITK.VisualElement content,
            string steamId,
            TinyBarnMHL.MHLRosterPlayer profile,
            LocalBannerConfig config,
            string category)
        {
            if (string.Equals(category, "Stats", StringComparison.Ordinal))
            {
                var statsList = new UITK.VisualElement();
                statsList.style.flexGrow = 1;
                statsList.style.flexDirection = UITK.FlexDirection.Column;
                content.Add(statsList);

                var stats = new[]
                {
                    "Goals", "Volley Goals", "Assists", "Saves", "Wins", "Losses", "Stick Saves",
                    "Body Saves", "Passes", "Games Played", "Shots", "Goal Percentage",
                    "Goalie Games", "Skater Games", "Save Percentage",
                    "Games Scored In", "3-Goal Games", "5-Goal Games", "10-Goal Games",
                    "Games With 100% Goal Percentage",
                    "100% Save Percentage Games", "10-Save Games", "20-Save Games",
                    "30-Save Games", "Skater Value", "Goalie Value"
                };

                foreach (string stat in stats)
                {
                    var row = new UITK.VisualElement();
                    row.style.flexDirection = UITK.FlexDirection.Row;
                    row.style.alignItems = UITK.Align.Center;
                    row.style.height = 34;
                    row.style.borderBottomWidth = 1;
                    row.style.borderBottomColor = new UITK.StyleColor(PanelBorder);
                    var label = new UITK.Label(stat);
                    label.style.flexGrow = 1;
                    label.style.color = TextPrimary;
                    row.Add(label);
                    bool equipped = config.equippedStats.Contains(stat);
                    var toggle = new UITK.Toggle { value = equipped };
                    toggle.RegisterValueChangedCallback(evt =>
                    {
                        if (evt.newValue)
                        {
                            if (!config.equippedStats.Contains(stat))
                                config.equippedStats.Add(stat);
                        }
                        else
                            config.equippedStats.Remove(stat);
                        SaveBannerConfig(steamId, config);
                    });
                    row.Add(toggle);
                    statsList.Add(row);
                }
                return;
            }

            var left = new UITK.VisualElement();
            left.style.width = 230;
            left.style.flexShrink = 0;
            left.style.marginRight = 12;
            content.Add(left);

            if (string.Equals(category, "Badges", StringComparison.Ordinal))
            {
                for (int i = 0; i < 3; i++)
                {
                    int slot = i;
                    string path = profile.badgeImages != null && i < profile.badgeImages.Length
                        ? profile.badgeImages[i] : string.Empty;
                    var slotButton = new UITK.Button(() =>
                    {
                        config.badgeSlot = slot;
                        SaveBannerConfig(steamId, config);
                        UpdateBannerPositioner(profile, config, category);
                    }) { text = string.IsNullOrEmpty(path) ? "Badge " + (i + 1) : "Badge " + (i + 1) };
                    slotButton.style.height = 54;
                    slotButton.style.marginBottom = 6;
                    slotButton.style.backgroundColor = new UITK.StyleColor(
                        config.badgeSlot == i ? Accent : TabInactiveBg);
                    slotButton.style.color = new UITK.StyleColor(
                        config.badgeSlot == i ? PanelBg : TextPrimary);
                    left.Add(slotButton);
                }
            }
            else
            {
                string path = GetProfileSpritePath(profile, category);
                var uploadButton = new UITK.Button(() =>
                    TinyBarnMHL.MHLWebsiteLauncher.OpenInSteamOverlayOrBrowser(
                        TinyBarnMHL.MHLWebsiteLauncher.PlayerLoginUrl))
                {
                    text = string.IsNullOrEmpty(path) ? "Add " + category + " PNG" : "Change " + category + " PNG"
                };
                uploadButton.style.height = 54;
                uploadButton.style.marginBottom = 6;
                StyleActionButton(uploadButton);
                left.Add(uploadButton);
            }

            _editBannerScaleSlider = new UITK.Slider(25f, 300f)
            {
                value = GetBannerTransform(config, category).scale * 100f
            };
            _editBannerScaleSlider.style.marginTop = 12;
            _editBannerScaleSlider.RegisterValueChangedCallback(evt =>
            {
                GetBannerTransform(config, category).scale = evt.newValue / 100f;
                ApplyBannerPositionerTransform(config, category);
                SaveBannerConfig(steamId, config);
            });
            left.Add(new UITK.Label("Scale"));
            left.Add(_editBannerScaleSlider);
            left.Add(_editBannerStatus);

            var positionerWrap = new UITK.VisualElement();
            positionerWrap.style.flexGrow = 1;
            positionerWrap.style.alignItems = UITK.Align.Center;
            positionerWrap.style.justifyContent = UITK.Justify.Center;
            content.Add(positionerWrap);

            _editBannerPositioner = new UITK.VisualElement();
            _editBannerPositioner.style.width = 500;
            _editBannerPositioner.style.height = 500;
            _editBannerPositioner.style.backgroundColor = new UITK.StyleColor(Color.black);
            _editBannerPositioner.style.borderTopWidth = 1;
            _editBannerPositioner.style.borderBottomWidth = 1;
            _editBannerPositioner.style.borderLeftWidth = 1;
            _editBannerPositioner.style.borderRightWidth = 1;
            _editBannerPositioner.style.borderTopColor = new UITK.StyleColor(PanelBorder);
            _editBannerPositioner.style.borderBottomColor = new UITK.StyleColor(PanelBorder);
            _editBannerPositioner.style.borderLeftColor = new UITK.StyleColor(PanelBorder);
            _editBannerPositioner.style.borderRightColor = new UITK.StyleColor(PanelBorder);
            positionerWrap.Add(_editBannerPositioner);

            var circleGuide = new UITK.VisualElement();
            circleGuide.style.position = UITK.Position.Absolute;
            circleGuide.style.width = 400;
            circleGuide.style.height = 400;
            circleGuide.style.left = 50;
            circleGuide.style.top = 50;
            circleGuide.style.borderTopWidth = 2;
            circleGuide.style.borderBottomWidth = 2;
            circleGuide.style.borderLeftWidth = 2;
            circleGuide.style.borderRightWidth = 2;
            circleGuide.style.borderTopColor = new UITK.StyleColor(Accent);
            circleGuide.style.borderBottomColor = new UITK.StyleColor(Accent);
            circleGuide.style.borderLeftColor = new UITK.StyleColor(Accent);
            circleGuide.style.borderRightColor = new UITK.StyleColor(Accent);
            circleGuide.style.borderTopLeftRadius = 200;
            circleGuide.style.borderTopRightRadius = 200;
            circleGuide.style.borderBottomLeftRadius = 200;
            circleGuide.style.borderBottomRightRadius = 200;
            circleGuide.pickingMode = UITK.PickingMode.Ignore;
            _editBannerPositioner.Add(circleGuide);

            _editBannerSprite = new UITK.Image();
            _editBannerSprite.style.position = UITK.Position.Absolute;
            _editBannerSprite.style.width = 200;
            _editBannerSprite.style.height = 200;
            _editBannerSprite.style.left = 150;
            _editBannerSprite.style.top = 150;
            _editBannerSprite.pickingMode = UITK.PickingMode.Position;
            _editBannerPositioner.Add(_editBannerSprite);

            bool dragging = false;
            _editBannerSprite.RegisterCallback<UITK.PointerDownEvent>(evt =>
            {
                dragging = true;
                evt.StopPropagation();
            });
            _editBannerSprite.RegisterCallback<UITK.PointerMoveEvent>(evt =>
            {
                if (!dragging)
                    return;
                var rect = _editBannerPositioner.worldBound;
                TinyBarnMHL.MHLBannerTransform transform = GetBannerTransform(config, category);
                transform.x = Mathf.Clamp((evt.position.x - rect.x) / 500f, -0.5f, 0.5f);
                transform.y = Mathf.Clamp((evt.position.y - rect.y) / 500f, -0.5f, 0.5f);
                ApplyBannerPositionerTransform(config, category);
                SaveBannerConfig(steamId, config);
                evt.StopPropagation();
            });
            _editBannerSprite.RegisterCallback<UITK.PointerUpEvent>(evt =>
            {
                dragging = false;
            });

            UpdateBannerPositioner(profile, config, category);
        }

        private string GetProfileSpritePath(
            TinyBarnMHL.MHLRosterPlayer profile, string category)
        {
            if (string.Equals(category, "Helmets", StringComparison.Ordinal))
                return profile.helmetImage;
            if (string.Equals(category, "Torso", StringComparison.Ordinal))
                return profile.torsoImage;
            if (string.Equals(category, "Stick", StringComparison.Ordinal))
                return profile.stickImage;
            if (string.Equals(category, "Puck", StringComparison.Ordinal))
                return profile.puckImage;
            return profile.bannerImage;
        }

        private void UpdateBannerPositioner(
            TinyBarnMHL.MHLRosterPlayer profile,
            LocalBannerConfig config,
            string category)
        {
            if (_editBannerSprite == null)
                return;

            string path = string.Equals(category, "Badges", StringComparison.Ordinal)
                ? (profile.badgeImages != null
                    && config.badgeSlot < profile.badgeImages.Length
                    ? profile.badgeImages[config.badgeSlot]
                    : string.Empty)
                : GetProfileSpritePath(profile, category);

            if (!string.IsNullOrEmpty(path))
                LoadPlayerCardImage(path, _editBannerSprite, null);
            else
                _editBannerSprite.image = null;

            if (_editBannerScaleSlider != null)
                _editBannerScaleSlider.value = GetBannerTransform(config, category).scale * 100f;
            ApplyBannerPositionerTransform(config, category);
        }

        private void ApplyBannerPositionerTransform(LocalBannerConfig config, string category)
        {
            if (_editBannerSprite == null)
                return;

            TinyBarnMHL.MHLBannerTransform transform = GetBannerTransform(config, category);
            float size = 200f * Mathf.Clamp(transform.scale, 0.25f, 3f);
            float centerX = 250f + transform.x * 500f;
            float centerY = 250f + transform.y * 500f;
            _editBannerSprite.style.width = size;
            _editBannerSprite.style.height = size;
            _editBannerSprite.style.left = centerX - size * 0.5f;
            _editBannerSprite.style.top = centerY - size * 0.5f;
            if (_editBannerStatus != null)
                _editBannerStatus.text =
                    "X " + transform.x.ToString("0.###", CultureInfo.InvariantCulture)
                    + "  Y " + transform.y.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private void CreateMenuPrompt(UITK.VisualElement root)
        {
            _menuPrompt = new UITK.Button(ToggleUI)
            {
                name = "MyMod_MenuPrompt"
            };
            const float tabWidth = 28f;
            const float tabHeight = 240f;
            const float textWidth = 220f;
            const float textHeight = 26f;
            const float taperSize = 30f;
            _menuPrompt.tooltip = "Press F2 to open the UI menu";
            _menuPrompt.style.position = UITK.Position.Absolute;
            _menuPrompt.style.left = 0;
            _menuPrompt.style.top = new UITK.Length(50, UITK.LengthUnit.Percent);
            _menuPrompt.style.translate = new UITK.Translate(
                new UITK.Length(0, UITK.LengthUnit.Pixel),
                new UITK.Length(-50, UITK.LengthUnit.Percent),
                0f);
            _menuPrompt.style.width = tabWidth;
            _menuPrompt.style.height = tabHeight;
            _menuPrompt.style.paddingLeft = 0;
            _menuPrompt.style.paddingRight = 0;
            _menuPrompt.style.paddingTop = 0;
            _menuPrompt.style.paddingBottom = 0;
            _menuPrompt.style.backgroundColor = new UITK.StyleColor(Color.clear);
            _menuPrompt.style.color = TextPrimary;
            SetBorderWidth(_menuPrompt, 0f);
            _menuPrompt.pickingMode = UITK.PickingMode.Position;

            var tabShape = new UITK.VisualElement();
            tabShape.style.position = UITK.Position.Absolute;
            tabShape.style.left = 0;
            tabShape.style.right = 0;
            tabShape.style.top = 0;
            tabShape.style.bottom = 0;
            tabShape.pickingMode = UITK.PickingMode.Ignore;
            tabShape.generateVisualContent += context =>
            {
                var painter = context.painter2D;
                painter.fillColor = PanelBg;
                painter.BeginPath();
                painter.MoveTo(new Vector2(0, 0));
                painter.LineTo(new Vector2(tabWidth, taperSize));
                painter.LineTo(new Vector2(tabWidth, tabHeight - taperSize));
                painter.LineTo(new Vector2(0, tabHeight));
                painter.ClosePath();
                painter.Fill();
            };
            _menuPrompt.Add(tabShape);

            var promptText = new UITK.Label("Press F2 to open UI menu");
            promptText.style.position = UITK.Position.Absolute;
            promptText.style.left = (tabWidth - textWidth) / 2f;
            promptText.style.top = (tabHeight - textHeight) / 2f;
            promptText.style.width = textWidth;
            promptText.style.height = textHeight;
            promptText.style.rotate = new UITK.Rotate(
                new UITK.Angle(-90f, UITK.AngleUnit.Degree));
            promptText.style.color = TextPrimary;
            promptText.style.fontSize = 12;
            promptText.style.letterSpacing = 1;
            promptText.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            promptText.pickingMode = UITK.PickingMode.Ignore;
            _menuPrompt.Add(promptText);

            _menuPrompt.style.display = DisplayStyle.None;
            root.Add(_menuPrompt);

            // Keep link watermarks low and separate from the centered side tab.
            _linkWatermarks = SocialLogos.CreateLinkWatermarks(
                DiscordNaInviteUrl, DiscordEuInviteUrl, RtStudiosUrl, 18f);
            _linkWatermarks.style.display = DisplayStyle.None;
            root.Add(_linkWatermarks);
            UpdateConnectionOverlayVisibility();

            _wmDarkText = false;
            SocialLogos.SetWatermarkTextColor(_linkWatermarks, _wmDarkText);
            if (_wmContrastRoutine == null)
                _wmContrastRoutine = StartCoroutine(WatermarkContrastLoop());
        }

        private void UpdateConnectionOverlayVisibility()
        {
            var settings = TinyBarnMHL.SettingsSave.Instance;
            bool shouldShow = TinyBarnMHL.MHLScoreboardIntegration.IsActiveNetworkSession()
                && (settings == null || settings.MenuPromptEnabled);
            if (_menuPrompt != null)
                _menuPrompt.style.display = shouldShow && !_isVisible
                    ? DisplayStyle.Flex : DisplayStyle.None;
            if (_linkWatermarks != null)
                _linkWatermarks.style.display = shouldShow ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // Every ~0.3s: read the pixels behind the watermark stack and flip the text
        // white (dark background) or black (light background). Hysteresis stops flicker.
        private System.Collections.IEnumerator WatermarkContrastLoop()
        {
            var wait = new WaitForSeconds(0.3f);
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                yield return wait;

                var wm = _linkWatermarks;
                if (wm == null || wm.panel == null || wm.resolvedStyle.display == DisplayStyle.None) continue;

                var wb = wm.worldBound;
                var rb = wm.panel.visualTree.worldBound;
                if (wb.width <= 0f || wb.height <= 0f || rb.width <= 0f || rb.height <= 0f) continue;

                yield return endOfFrame; // screen contents are only readable once the frame is drawn

                float sx = Screen.width / rb.width;
                float sy = Screen.height / rb.height;
                int x0 = Mathf.Clamp(Mathf.FloorToInt((wb.xMin - 6f) * sx), 0, Screen.width - 1);
                int x1 = Mathf.Clamp(Mathf.CeilToInt((wb.xMax + 6f) * sx), x0 + 1, Screen.width);
                int yTop = Mathf.Clamp(Mathf.FloorToInt((wb.yMin - 6f) * sy), 0, Screen.height - 1);
                int yBot = Mathf.Clamp(Mathf.CeilToInt((wb.yMax + 6f) * sy), yTop + 1, Screen.height);
                int w = x1 - x0, h = yBot - yTop;
                if (w < 2 || h < 2) continue;
                int readY = Screen.height - yBot; // ReadPixels origin is bottom-left

                float avg;
                try
                {
                    if (_wmSampleTex == null || _wmSampleTex.width != w || _wmSampleTex.height != h)
                    {
                        if (_wmSampleTex != null) Destroy(_wmSampleTex);
                        _wmSampleTex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    }
                    _wmSampleTex.ReadPixels(new Rect(x0, readY, w, h), 0, 0, false);
                    var px = _wmSampleTex.GetPixels32();
                    double sum = 0;
                    for (int i = 0; i < px.Length; i++)
                        sum += (0.2126 * px[i].r + 0.7152 * px[i].g + 0.0722 * px[i].b) / 255.0;
                    avg = (float)(sum / px.Length);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MyMod] Watermark contrast sampling failed: " + ex.Message);
                    continue;
                }

                bool wantDark = _wmDarkText ? avg > 0.45f : avg > 0.60f;
                if (wantDark != _wmDarkText)
                {
                    _wmDarkText = wantDark;
                    SocialLogos.SetWatermarkTextColor(_linkWatermarks, _wmDarkText);
                }
            }
        }

        private void CloseJoinPopup()
        {
            if (_joinPopup != null)
                _joinPopup.style.display = DisplayStyle.None;
            if (_joinPopupBackdrop != null)
                _joinPopupBackdrop.style.display = DisplayStyle.None;
        }

        // ── Tab selection ──────────────────────────────────────────────
        private void SelectTab(int tabIndex)
        {
            if (tabIndex == 5 && !MyModUISettings.MhlClientFeaturesEnabled)
                tabIndex = 2;

            _currentTab = tabIndex;
            Debug.Log("[MHL:UI] Selecting tab " + tabIndex
                + "; panel=" + (_panel != null)
                + ", scrollChildren=" + (_panel != null ? _panel.childCount : -1));
            _tabOneSection.style.display = (tabIndex == 1) ? DisplayStyle.Flex : DisplayStyle.None;
            _tabTwoSection.style.display = (tabIndex == 2) ? DisplayStyle.Flex : DisplayStyle.None;
            _tabThreeSection.style.display = (tabIndex == 3) ? DisplayStyle.Flex : DisplayStyle.None;
            _tabFourSection.style.display = (tabIndex == 4) ? DisplayStyle.Flex : DisplayStyle.None;
            if (_tabFiveSection != null)
                _tabFiveSection.style.display = (tabIndex == 5) ? DisplayStyle.Flex : DisplayStyle.None;
            if (_tabSixSection != null)
                _tabSixSection.style.display = (tabIndex == 6) ? DisplayStyle.Flex : DisplayStyle.None;

            if (tabIndex == 5)
                RefreshOnlinePlayerStats(force: true);

            // Update tab button styles.
            StyleTabSelection(_tabOneBtn, tabIndex == 1);

            StyleTabSelection(_tabTwoBtn, tabIndex == 2);

            StyleTabSelection(_tabThreeBtn, tabIndex == 3);

            StyleTabSelection(_tabFourBtn, tabIndex == 4);

            if (_tabFiveBtn != null)
                StyleTabSelection(_tabFiveBtn, tabIndex == 5);
            if (_tabSixBtn != null)
                StyleTabSelection(_tabSixBtn, tabIndex == 6);
        }

        private void StyleTabSelection(UITK.Button button, bool isActive)
        {
            button.style.color = isActive ? Accent : TextMuted;
            button.style.borderBottomWidth = isActive ? 2 : 0;
            var borderColor = new UITK.StyleColor(Accent);
            button.style.borderBottomColor = borderColor;
        }

        // ── Rink spawn buttons ──────────────────────────────────────────
        private void BuildTabOne()
        {
            _tabOneSection.Clear();
            _rinkVoteButtons.Clear();
            _rinkVoteButtonOverlays.Clear();

            foreach (var option in RinkOptions)
            {
                var opt = option; // capture for the closure
                var row = MakeRow(opt.Label, $"Spawns \"{opt.Label}\".");
                var btn = new UITK.Button(() => SpawnRink(opt))
                {
                    text = "START VOTE"
                };
                StyleActionButton(btn);

                var buttonContainer = new UITK.VisualElement();
                buttonContainer.style.position = UITK.Position.Relative;
                buttonContainer.style.marginLeft = 6;
                buttonContainer.Add(btn);

                var overlay = new UITK.VisualElement();
                overlay.style.position = UITK.Position.Absolute;
                overlay.style.left = 0;
                overlay.style.right = 0;
                overlay.style.top = 0;
                overlay.style.bottom = 0;
                overlay.style.alignItems = UITK.Align.Center;
                overlay.style.justifyContent = UITK.Justify.Center;
                overlay.style.backgroundColor = new UITK.StyleColor(Backdrop);
                overlay.style.borderTopLeftRadius = 6;
                overlay.style.borderTopRightRadius = 6;
                overlay.style.borderBottomLeftRadius = 6;
                overlay.style.borderBottomRightRadius = 6;

                var overlayLabel = new UITK.Label("Use In Warmup");
                overlayLabel.style.color = TextPrimary;
                overlayLabel.style.fontSize = 10;
                overlayLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
                overlayLabel.pickingMode = UITK.PickingMode.Ignore;
                overlay.Add(overlayLabel);
                buttonContainer.Add(overlay);

                _rinkVoteButtons.Add(btn);
                _rinkVoteButtonOverlays.Add(overlay);
                row.Add(buttonContainer);
                _tabOneSection.Add(row);
            }

            UpdateRinkVoteButtonAvailability();
        }

        private void UpdateRinkVoteButtonAvailability()
        {
            bool canStartVote = TinyBarnMHL.RinkVoteManager.IsWarmupNow();
            for (int i = 0; i < _rinkVoteButtons.Count; i++)
            {
                var button = _rinkVoteButtons[i];
                var overlay = _rinkVoteButtonOverlays[i];
                button.text = "START VOTE";
                StyleActionButton(button);
                button.SetEnabled(canStartVote);
                overlay.style.display = canStartVote
                    ? DisplayStyle.None
                    : DisplayStyle.Flex;
            }
        }

        // ── Settings tab ───────────────────────────────────────────────
        // Track sizing for the toggle switch — tweak these to resize it.
        private const float ToggleTrackWidth  = 44f;
        private const float ToggleTrackHeight = 24f;
        private const float ToggleKnobSize    = 18f;
        private const float ToggleKnobInset   = 3f; // gap between knob and track edge

        private void BuildTabThree()
        {
            _tabThreeSection.Clear();

            BuildTreeDensityControls(_tabThreeSection);

            var sceneryHiddenRow = MakeRow("Hide Scenery", "Hide all scenery. Improves performance.");
            _sceneryHiddenToggle = new UITK.Toggle();
            _sceneryHiddenToggle.value = TinyBarnMHL.SettingsSave.Instance != null
                ? TinyBarnMHL.SettingsSave.Instance.SceneryHidden : false;
            StyleToggleSwitch(_sceneryHiddenToggle, out var applySceneryHiddenVisual);
            applySceneryHiddenVisual(_sceneryHiddenToggle.value);
            _sceneryHiddenToggle.RegisterCallback<ChangeEvent<bool>>(e =>
            {
                applySceneryHiddenVisual(e.newValue);
                SceneryRowCreator.Instance?.SetSceneryHidden(e.newValue);
                TinyBarnMHL.SettingsSave.Instance?.SetSceneryHidden(e.newValue);
            });

            sceneryHiddenRow.Add(_sceneryHiddenToggle);
            _tabThreeSection.Add(sceneryHiddenRow);

            var nightSkyboxRow = MakeRow("Night Skybox", "Use the Halloween night skybox.");
            var nightSkyboxToggle = new UITK.Toggle();
            nightSkyboxToggle.value = TinyBarnMHL.SettingsSave.Instance == null
                || TinyBarnMHL.SettingsSave.Instance.NightSkyboxEnabled;
            StyleToggleSwitch(nightSkyboxToggle, out var applyNightSkyboxVisual);
            applyNightSkyboxVisual(nightSkyboxToggle.value);
            nightSkyboxToggle.RegisterCallback<ChangeEvent<bool>>(e =>
            {
                applyNightSkyboxVisual(e.newValue);
                TinyBarnMHL.SettingsSave.Instance?.SetNightSkyboxEnabled(e.newValue);
            });
            nightSkyboxRow.Add(nightSkyboxToggle);
            _tabThreeSection.Add(nightSkyboxRow);

            var destroySceneryRow = MakeRow("Destroy Scenery", "Game Restart Required To Undo");
            var destroySceneryButton = new UITK.Button(() => SceneryRowCreator.Instance?.DestroyScenery())
            {
                text = "DESTROY"
            };
            StyleActionButton(destroySceneryButton);
            destroySceneryButton.style.backgroundColor = new UITK.StyleColor((Color)new Color32(170, 48, 48, 255));
            destroySceneryButton.style.color = TextPrimary;
            destroySceneryRow.Add(destroySceneryButton);
            _tabThreeSection.Add(destroySceneryRow);

            SceneryRowCreator.Instance?.OnSceneryTabRebuilt();
        }

        private void BuildTreeDensityControls(UITK.VisualElement targetSection)
        {
            var densityRow = MakeRow("Tree Density", "Adjust tree density.");

            var densityButtonsContainer = new UITK.VisualElement();
            densityButtonsContainer.style.flexDirection = UITK.FlexDirection.Row;
            densityButtonsContainer.style.width = new UITK.Length(40, UITK.LengthUnit.Percent);

            _densityButtons.Clear();

            string[] densityLevels = { "Low", "Medium", "High", "Very High" };
            if (TinyBarnMHL.SettingsSave.Instance != null)
                _selectedDensityIndex = Mathf.Clamp(TinyBarnMHL.SettingsSave.Instance.TreeDensityIndex, 0, densityLevels.Length - 1);

            for (int i = 0; i < densityLevels.Length; i++)
            {
                int index = i;
                var btn = new UITK.Button() { text = densityLevels[i] };
                btn.style.flexGrow = 1;
                btn.style.height = 28;
                btn.style.fontSize = 10;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                btn.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
                btn.style.paddingLeft = 0; btn.style.paddingRight = 0;
                btn.style.paddingTop = 0; btn.style.paddingBottom = 0;
                btn.style.borderTopLeftRadius = 14;
                btn.style.borderTopRightRadius = 14;
                btn.style.borderBottomLeftRadius = 14;
                btn.style.borderBottomRightRadius = 14;
                btn.style.marginRight = 6;
                SetBorderWidth(btn, 0f);

                btn.clicked += () => SelectDensityLevel(index, densityLevels[index]);

                _densityButtons.Add(btn);
                densityButtonsContainer.Add(btn);
            }

            densityRow.Add(densityButtonsContainer);
            targetSection.Add(densityRow);
            ApplyDensityButtonVisuals();
        }

        // ── Skeleton team selector ─────────────────────────────────────
        private static readonly string[] SkeletonTeamValues = { "Both", "Red", "Blue", "None" };
        private static readonly string[] SkeletonTeamLabels = { "Both Teams", "Red Team", "Blue Team", "None" };
        private readonly List<UITK.Button> _skeletonTeamButtons = new List<UITK.Button>();
        private string _skeletonTeamMode = "None";

        private void BuildSkeletonTeamButtons(UITK.VisualElement row)
        {
            var container = new UITK.VisualElement();
            container.style.flexDirection = UITK.FlexDirection.Row;
            container.style.width = new UITK.Length(52, UITK.LengthUnit.Percent);

            _skeletonTeamButtons.Clear();
            _skeletonTeamMode = TinyBarnMHL.PlayerBodySwapper.Instance != null
                ? TinyBarnMHL.PlayerBodySwapConfig.NormalizeTeamMode(TinyBarnMHL.PlayerBodySwapper.Instance.TeamMode)
                : TinyBarnMHL.PlayerBodySwapConfig.NormalizeTeamMode(TinyBarnMHL.PlayerBodySwapConfig.LoadOrCreate().SkeletonTeams);

            for (int i = 0; i < SkeletonTeamValues.Length; i++)
            {
                string value = SkeletonTeamValues[i];
                var btn = new UITK.Button() { text = SkeletonTeamLabels[i] };
                btn.style.flexGrow = 1;
                btn.style.height = 28;
                btn.style.fontSize = 10;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                btn.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
                btn.style.paddingLeft = 0; btn.style.paddingRight = 0;
                btn.style.paddingTop = 0; btn.style.paddingBottom = 0;
                btn.style.borderTopLeftRadius = 14;
                btn.style.borderTopRightRadius = 14;
                btn.style.borderBottomLeftRadius = 14;
                btn.style.borderBottomRightRadius = 14;
                btn.style.marginRight = 6;
                SetBorderWidth(btn, 0f);

                btn.clicked += () => SelectSkeletonTeamMode(value);

                _skeletonTeamButtons.Add(btn);
                container.Add(btn);
            }

            row.Add(container);
            ApplySkeletonTeamButtonVisuals();
        }

        private void SelectSkeletonTeamMode(string value)
        {
            _skeletonTeamMode = value;
            ApplySkeletonTeamButtonVisuals();
            TinyBarnMHL.PlayerBodySwapper.Instance?.SetTeamMode(value); // saves to PlayerBodySwapConfig.json
        }

        private void ApplySkeletonTeamButtonVisuals()
        {
            for (int i = 0; i < _skeletonTeamButtons.Count; i++)
            {
                bool isActive = SkeletonTeamValues[i] == _skeletonTeamMode;
                var btn = _skeletonTeamButtons[i];
                btn.style.backgroundColor = new UITK.StyleColor(isActive ? Accent : ButtonBg);
                btn.style.color = isActive ? PanelBg : TextMuted;
            }
        }

        private void BuildTabTwo()
        {
            _tabTwoSection.Clear();

            var customScoreboardRow = MakeRow(
                "Custom HUD Scoreboard",
                "Use the MHL top scoreboard instead of the base game display.");
            var customScoreboardToggle = new UITK.Toggle();
            customScoreboardToggle.value = MyModUISettings.CustomTopScoreboardEnabled;
            StyleToggleSwitch(customScoreboardToggle, out var applyCustomScoreboardVisual);
            applyCustomScoreboardVisual(customScoreboardToggle.value);
            customScoreboardToggle.RegisterCallback<ChangeEvent<bool>>(e =>
            {
                applyCustomScoreboardVisual(e.newValue);
                MyModUISettings.SetCustomTopScoreboardEnabled(e.newValue);
                TinyBarnMHL.MHLTopScoreboardStyle.RefreshAll();
            });
            customScoreboardRow.Add(customScoreboardToggle);
            _tabTwoSection.Add(customScoreboardRow);

            var customLeaderboardRow = MakeRow(
                "Custom Player Leaderboard",
                "Use the MHL player list with Ice Cap and player stats.");
            var customLeaderboardToggle = new UITK.Toggle();
            customLeaderboardToggle.value = MyModUISettings.CustomLeaderboardEnabled;
            StyleToggleSwitch(customLeaderboardToggle, out var applyCustomLeaderboardVisual);
            applyCustomLeaderboardVisual(customLeaderboardToggle.value);
            customLeaderboardToggle.RegisterCallback<ChangeEvent<bool>>(e =>
            {
                applyCustomLeaderboardVisual(e.newValue);
                MyModUISettings.SetCustomLeaderboardEnabled(e.newValue);
                TinyBarnMHL.MHLScoreboardIntegration.RefreshAll();
            });
            customLeaderboardRow.Add(customLeaderboardToggle);
            _tabTwoSection.Add(customLeaderboardRow);

            var scoreboardBackgroundRow = MakeRow(
                "Scoreboard Background",
                "Toggle the scoreboard background; MHL client features are controlled separately.");
            var scoreboardBackgroundToggle = new UITK.Toggle();
            scoreboardBackgroundToggle.value = MyModUISettings.ScoreboardBackgroundEnabled;
            StyleToggleSwitch(scoreboardBackgroundToggle, out var applyScoreboardBackgroundVisual);
            applyScoreboardBackgroundVisual(scoreboardBackgroundToggle.value);
            scoreboardBackgroundToggle.RegisterCallback<ChangeEvent<bool>>(e =>
            {
                applyScoreboardBackgroundVisual(e.newValue);
                MyModUISettings.SetScoreboardBackgroundEnabled(e.newValue);
                TinyBarnMHL.MHLScoreboardIntegration.RefreshAll();
            });
            scoreboardBackgroundRow.Add(scoreboardBackgroundToggle);
            _tabTwoSection.Add(scoreboardBackgroundRow);

            var menuPromptRow = MakeRow("Menu Prompt", "Show the F2 hint at the bottom left.");
            var menuPromptToggle = new UITK.Toggle();
            menuPromptToggle.value = TinyBarnMHL.SettingsSave.Instance == null
                || TinyBarnMHL.SettingsSave.Instance.MenuPromptEnabled;
            StyleToggleSwitch(menuPromptToggle, out var applyMenuPromptVisual);
            applyMenuPromptVisual(menuPromptToggle.value);
            menuPromptToggle.RegisterCallback<ChangeEvent<bool>>(e =>
            {
                applyMenuPromptVisual(e.newValue);
                TinyBarnMHL.SettingsSave.Instance?.SetMenuPromptEnabled(e.newValue);
                UpdateConnectionOverlayVisibility();
            });
            menuPromptRow.Add(menuPromptToggle);
            _tabTwoSection.Add(menuPromptRow);

            var skeletonBodiesRow = MakeRow(
                "Skeleton Player Bodies",
                "Use Skeleton Skater bodies made by Kel");
            BuildSkeletonTeamButtons(skeletonBodiesRow);
            _tabTwoSection.Add(skeletonBodiesRow);

            var stickShadowRow = MakeRow("Stick Shadow", "Enable or disable stick shadows.");
            _stickShadowToggle = new UITK.Toggle();
            _stickShadowToggle.value = TinyBarnMHL.SettingsSave.Instance != null
                ? TinyBarnMHL.SettingsSave.Instance.StickShadowsEnabled : true;
            StyleToggleSwitch(_stickShadowToggle, out var applyStickShadowVisual);
            applyStickShadowVisual(_stickShadowToggle.value);
            _stickShadowToggle.RegisterCallback<ChangeEvent<bool>>(e =>
            {
                applyStickShadowVisual(e.newValue);
                StickShadowToggle.Instance.SetStickShadowsEnabled(e.newValue);
                TinyBarnMHL.SettingsSave.Instance?.SetStickShadowsEnabled(e.newValue);
            });

            stickShadowRow.Add(_stickShadowToggle);
            _tabTwoSection.Add(stickShadowRow);

            var sunIntensityRow = MakeRow("Sun Intensity", "Make intensity 0 to get default stick shadows.");
            var sunIntensitySlider = new UITK.Slider(0f, 1f)
            {
                value = TinyBarnMHL.LightingSetup.Active != null
                    ? TinyBarnMHL.LightingSetup.Active.SunIntensity : 0f
            };
            sunIntensitySlider.style.width = new UITK.Length(40, UITK.LengthUnit.Percent);

            var sunTracker = sunIntensitySlider.Q<UITK.VisualElement>(className: "unity-base-slider__tracker");
            var sunDragger = sunIntensitySlider.Q<UITK.VisualElement>(className: "unity-base-slider__dragger");
            var sunDraggerBorder = sunIntensitySlider.Q<UITK.VisualElement>(className: "unity-base-slider__dragger-border");
            var sunFill = new UITK.VisualElement();
            var sunKnob = new UITK.VisualElement();
            sunFill.pickingMode = UITK.PickingMode.Ignore;
            sunKnob.pickingMode = UITK.PickingMode.Ignore;
            sunFill.style.position = UITK.Position.Absolute;
            sunFill.style.left = 0;
            sunFill.style.top = 0;
            sunFill.style.height = 6;
            sunFill.style.borderTopLeftRadius = 3;
            sunFill.style.borderBottomLeftRadius = 3;
            sunFill.style.backgroundColor = new UITK.StyleColor(Accent);
            sunKnob.style.position = UITK.Position.Absolute;
            sunKnob.style.width = 18;
            sunKnob.style.height = 18;
            sunKnob.style.top = -6;
            sunKnob.style.borderTopLeftRadius = 9;
            sunKnob.style.borderTopRightRadius = 9;
            sunKnob.style.borderBottomLeftRadius = 9;
            sunKnob.style.borderBottomRightRadius = 9;
            sunKnob.style.backgroundColor = new UITK.StyleColor(TextPrimary);

            if (sunTracker != null)
            {
                sunTracker.style.height = 6;
                sunTracker.style.borderTopLeftRadius = 3;
                sunTracker.style.borderTopRightRadius = 3;
                sunTracker.style.borderBottomLeftRadius = 3;
                sunTracker.style.borderBottomRightRadius = 3;
                sunTracker.style.backgroundColor = new UITK.StyleColor(TabInactiveBg);
                sunTracker.Add(sunFill);
                sunTracker.Add(sunKnob);
            }

            if (sunDragger != null)
            {
                sunDragger.style.display = DisplayStyle.None;
            }

            if (sunDraggerBorder != null)
            {
                sunDraggerBorder.style.borderTopWidth = 0;
                sunDraggerBorder.style.borderRightWidth = 0;
                sunDraggerBorder.style.borderBottomWidth = 0;
                sunDraggerBorder.style.borderLeftWidth = 0;
            }

            void UpdateSunFill()
            {
                if (sunTracker == null) return;
                float range = sunIntensitySlider.highValue - sunIntensitySlider.lowValue;
                float fraction = range > 0f
                    ? Mathf.Clamp01((sunIntensitySlider.value - sunIntensitySlider.lowValue) / range)
                    : 0f;
                sunFill.style.width = sunTracker.resolvedStyle.width * fraction;
                sunKnob.style.left = sunTracker.resolvedStyle.width * fraction - 9f;
            }

            UpdateSunFill();
            sunTracker?.RegisterCallback<GeometryChangedEvent>(_ => UpdateSunFill());
            sunIntensitySlider.RegisterCallback<ChangeEvent<float>>(e =>
            {
                TinyBarnMHL.LightingSetup.Active?.SetSunIntensity(e.newValue);
                TinyBarnMHL.SettingsSave.Instance?.SetSunIntensity(e.newValue);
                UpdateSunFill();
            });
            sunIntensityRow.Add(sunIntensitySlider);
            _tabTwoSection.Add(sunIntensityRow);

            BuildPuckRingControls(_tabTwoSection);
        }

        // ── Puck ring: colour box (opens the colour wheel) + opacity ───
        private void BuildPuckRingControls(UITK.VisualElement targetSection)
        {
            // Colour: a box showing the current colour; clicking it opens the picker.
            var colorRow = MakeRow("Puck Ring Color", "Click the box to pick a colour from the wheel.");
            _ringColorSwatch = new UITK.Button(OpenRingColorPicker) { text = "" };
            _ringColorSwatch.style.width = 44;
            _ringColorSwatch.style.height = 24;
            _ringColorSwatch.style.paddingLeft = 0; _ringColorSwatch.style.paddingRight = 0;
            _ringColorSwatch.style.paddingTop = 0; _ringColorSwatch.style.paddingBottom = 0;
            _ringColorSwatch.style.borderTopLeftRadius = 6; _ringColorSwatch.style.borderTopRightRadius = 6;
            _ringColorSwatch.style.borderBottomLeftRadius = 6; _ringColorSwatch.style.borderBottomRightRadius = 6;
            SetBorderColor(_ringColorSwatch, TextMuted);
            SetBorderWidth(_ringColorSwatch, 1f);
            _ringColorSwatch.style.backgroundColor = new UITK.StyleColor(TinyBarnMHL.PuckHeightRing.RingRgb);
            colorRow.Add(_ringColorSwatch);
            targetSection.Add(colorRow);

            // Opacity: 0–100%.
            var opacityRow = MakeRow("Puck Ring Opacity", "How see-through the ring under the puck is.");
            var opacityRight = new UITK.VisualElement();
            opacityRight.style.flexDirection = UITK.FlexDirection.Row;
            opacityRight.style.alignItems = UITK.Align.Center;
            opacityRight.style.width = new UITK.Length(40, UITK.LengthUnit.Percent);

            var opacityReadout = new UITK.Label(Mathf.RoundToInt(TinyBarnMHL.PuckHeightRing.RingOpacity * 100f) + "%");
            opacityReadout.style.color = TextMuted;
            opacityReadout.style.fontSize = 10;
            opacityReadout.style.minWidth = 34;
            opacityReadout.style.marginLeft = 8;
            opacityReadout.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleRight);

            var opacitySlider = CreateStyledValueSlider(0f, 1f, TinyBarnMHL.PuckHeightRing.RingOpacity, value =>
            {
                TinyBarnMHL.PuckHeightRing.SetOpacity(value);
                opacityReadout.text = Mathf.RoundToInt(value * 100f) + "%";
                ScheduleRingSave();
            });
            opacitySlider.style.flexGrow = 1;

            opacityRight.Add(opacitySlider);
            opacityRight.Add(opacityReadout);
            opacityRow.Add(opacityRight);
            targetSection.Add(opacityRow);
        }

        private void OpenRingColorPicker()
        {
            if (_ringPicker == null) return;

            _ringPicker.Open(
                TinyBarnMHL.PuckHeightRing.RingRgb,
                color =>
                {
                    TinyBarnMHL.PuckHeightRing.SetColor(color);
                    if (_ringColorSwatch != null)
                        _ringColorSwatch.style.backgroundColor = new UITK.StyleColor(color);
                    ScheduleRingSave();
                },
                () => TinyBarnMHL.PuckHeightRing.SaveSettings());
        }

        // Ring colour/opacity change many times per second while dragging, so
        // write to disk once the player pauses instead of on every change.
        private void ScheduleRingSave()
        {
            _ringSaveItem?.Pause();
            if (_panel == null)
            {
                TinyBarnMHL.PuckHeightRing.SaveSettings();
                return;
            }
            _ringSaveItem = _panel.schedule.Execute(() => TinyBarnMHL.PuckHeightRing.SaveSettings()).StartingIn(600);
        }

        private void BuildTabFour()
        {
            _tabFourSection.Clear();
            _keybindButtons.Clear();

            AddPassRow(TinyBarnMHL.PassPracticeAbility.CustomPass,
                "Custom Pass 1", "Fully adjustable pass settings.",
                hasHeight: false, isCustom: true);
            AddPassRow(TinyBarnMHL.PassPracticeAbility.CustomPass2,
                "Custom Pass 2", "Fully adjustable pass settings.",
                hasHeight: false, isCustom: true);
            AddPassRow(TinyBarnMHL.PassPracticeAbility.CustomPass3,
                "Custom Pass 3", "Fully adjustable pass settings.",
                hasHeight: false, isCustom: true);
            AddPassRow(TinyBarnMHL.PassPracticeAbility.GroundPassFront,
                "Ground Pass Front", "Warmup only — spawn a puck ahead and pass it toward you.",
                hasHeight: false);
            AddPassRow(TinyBarnMHL.PassPracticeAbility.GroundPassBack,
                "Ground Pass Back", "Warmup only — spawn a puck behind and pass it toward you.",
                hasHeight: false);
            AddPassRow(TinyBarnMHL.PassPracticeAbility.HighPassFront,
                "High Pass Front", "Warmup only — spawn a puck ahead and lob it toward you.",
                hasHeight: true);
            AddPassRow(TinyBarnMHL.PassPracticeAbility.HighPassBack,
                "High Pass Back", "Warmup only — spawn a puck behind and lob it toward you.",
                hasHeight: true);
        }

        private void BuildTabSix()
        {
            if (_tabSixSection == null)
                return;

            _tabSixSection.Clear();

            var description = new UITK.Label(
                "The public roster feed needs no key. Configure the MHL mod API key to upload eligible game stats and use the private roster fallback. Only the authorized MHL Steam account can change this key.");
            description.style.color = TextPrimary;
            description.style.whiteSpace = UITK.WhiteSpace.Normal;
            description.style.marginBottom = 12;
            _tabSixSection.Add(description);

            var keyLabel = new UITK.Label("MHL mod API key");
            keyLabel.style.color = TextPrimary;
            keyLabel.style.marginBottom = 4;
            _tabSixSection.Add(keyLabel);

            var keyRow = new UITK.VisualElement();
            keyRow.style.flexDirection = UITK.FlexDirection.Row;
            keyRow.style.alignItems = UITK.Align.Center;

            var keyInput = new UITK.TextField
            {
                value = TinyBarnMHL.MHLIntegrationSettings.SavedApiKey,
                isPasswordField = true
            };
            keyInput.style.flexGrow = 1;
            keyInput.style.marginRight = 8;
            keyInput.style.color = TextPrimary;
            keyRow.Add(keyInput);

            var keyStatus = new UITK.Label(string.Empty);
            keyStatus.style.color = TextMuted;
            keyStatus.style.whiteSpace = UITK.WhiteSpace.Normal;
            keyStatus.style.marginBottom = 10;

            var saveKeyButton = new UITK.Button(() =>
            {
                if (!TinyBarnMHL.MHLIntegrationSettings.CanEditApiKey)
                {
                    keyStatus.text = "This Steam account is not authorized to change the API key.";
                    return;
                }

                if (TinyBarnMHL.MHLIntegrationSettings.TrySaveApiKey(keyInput.value, out var error))
                {
                    keyStatus.text = TinyBarnMHL.MHLIntegrationSettings.EnvironmentKeyConfigured
                        ? "Saved locally. The key is used for eligible stats uploads and the private roster fallback."
                        : string.IsNullOrEmpty(keyInput.value)
                            ? "Cleared. The public roster still loads; stats uploads require a key."
                            : "Saved locally for eligible stats uploads and the private roster fallback.";
                }
                else
                {
                    keyStatus.text = error;
                }
            })
            {
                text = "SAVE KEY"
            };
            StyleActionButton(saveKeyButton);
            keyRow.Add(saveKeyButton);
            _tabSixSection.Add(keyRow);
            _tabSixSection.Add(keyStatus);

            if (TinyBarnMHL.MHLIntegrationSettings.EnvironmentKeyConfigured)
                keyStatus.text = string.IsNullOrEmpty(TinyBarnMHL.MHLIntegrationSettings.SavedApiKey)
                    ? "MHL_MOD_API_KEY is available as a private fallback. The public feed needs no key."
                    : "A locally saved key is available as a private fallback. The public feed needs no key.";
            else if (!string.IsNullOrEmpty(TinyBarnMHL.MHLIntegrationSettings.SavedApiKey))
                keyStatus.text = "A private fallback key is saved locally. The public feed needs no key.";
        }

        // Builds one pass's row: a header (arrow + name/description + its
        // rebindable keybind button) plus a children container holding one
        // smaller slider row per adjustable value for that pass — always
        // Power, plus Height when hasHeight is true. The children container
        // starts collapsed and sits as a normal sibling right after the
        // header, so toggling its display reflows every row below it.
        private void AddPassRow(TinyBarnMHL.PassPracticeAbility ability, string label, string description,
            bool hasHeight, bool isCustom = false)
        {
            var headerRow = new UITK.VisualElement();
            headerRow.style.flexDirection = UITK.FlexDirection.Row;
            headerRow.style.alignItems = UITK.Align.Center;
            headerRow.style.justifyContent = UITK.Justify.SpaceBetween;
            headerRow.style.backgroundColor = new UITK.StyleColor(RowBg);
            headerRow.style.borderTopLeftRadius = 8; headerRow.style.borderTopRightRadius = 8;
            headerRow.style.borderBottomLeftRadius = 8; headerRow.style.borderBottomRightRadius = 8;
            headerRow.style.paddingLeft = 12; headerRow.style.paddingRight = 12;
            headerRow.style.paddingTop = 10; headerRow.style.paddingBottom = 10;
            headerRow.style.marginBottom = 6;

            headerRow.RegisterCallback<PointerEnterEvent>(_ => headerRow.style.backgroundColor = new UITK.StyleColor(RowBgHover));
            headerRow.RegisterCallback<PointerLeaveEvent>(_ => headerRow.style.backgroundColor = new UITK.StyleColor(RowBg));

            // Left side is the expand/collapse click target: arrow + name/description.
            var leftSide = new UITK.VisualElement();
            leftSide.style.flexDirection = UITK.FlexDirection.Row;
            leftSide.style.alignItems = UITK.Align.Center;
            leftSide.pickingMode = UITK.PickingMode.Position;

            var arrowCircle = new UITK.VisualElement();
            arrowCircle.style.width = 24;
            arrowCircle.style.height = 24;
            arrowCircle.style.flexShrink = 0;
            arrowCircle.style.marginRight = 8;
            arrowCircle.style.backgroundColor = new UITK.StyleColor(Color.black);
            arrowCircle.style.borderTopLeftRadius = 12;
            arrowCircle.style.borderTopRightRadius = 12;
            arrowCircle.style.borderBottomLeftRadius = 12;
            arrowCircle.style.borderBottomRightRadius = 12;
            arrowCircle.style.justifyContent = UITK.Justify.Center;
            arrowCircle.style.alignItems = UITK.Align.Center;

            var arrowLbl = new UITK.Label(">"); // collapsed / expanded (set below)
            arrowLbl.style.color = new UITK.StyleColor(Color.white);
            arrowLbl.style.fontSize = 16;
            arrowLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            arrowLbl.style.flexGrow = 1;
            arrowLbl.style.height = 24;
            arrowLbl.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            arrowLbl.pickingMode = UITK.PickingMode.Ignore;
            arrowCircle.Add(arrowLbl);
            leftSide.Add(arrowCircle);

            var textCol = new UITK.VisualElement();
            var titleLbl = new UITK.Label(label);
            titleLbl.style.color = TextPrimary;
            titleLbl.style.fontSize = 14;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            textCol.Add(titleLbl);

            var descLbl = new UITK.Label(description);
            descLbl.style.color = TextMuted;
            descLbl.style.fontSize = 11;
            textCol.Add(descLbl);
            leftSide.Add(textCol);

            headerRow.Add(leftSide);

            // Right side: the existing rebindable keybind button. It's a
            // sibling of leftSide, not inside it, so clicking it rebinds
            // without also toggling the dropdown below.
            Key initialKey = TinyBarnMHL.PassPractice.Instance != null
                ? TinyBarnMHL.PassPractice.Instance.GetKeybind(ability)
                : TinyBarnMHL.PassPractice.GetDefaultKeybind(ability);

            var keybindButton = new UITK.Button(() => OnKeybindButtonClicked(ability));
            StyleActionButton(keybindButton);
            keybindButton.style.minWidth = 90;
            keybindButton.style.fontSize = 16;
            keybindButton.text = KeyDisplayName(initialKey);
            _keybindButtons[ability] = keybindButton;
            headerRow.Add(keybindButton);

            _tabFourSection.Add(headerRow);

            // Descendant rows: this pass's adjustable values, indented under
            // the arrow and noticeably smaller than the header above them.
            var valuesContainer = new UITK.VisualElement();
            valuesContainer.style.marginLeft = 22;
            valuesContainer.style.marginBottom = 6;
            valuesContainer.style.display = DisplayStyle.None;

            var passPracticeForRow = TinyBarnMHL.PassPractice.Instance;
            if (isCustom)
            {
                AddCustomPassValueRow(valuesContainer, "Distance", "Spawn distance from player (m).",
                    passPracticeForRow != null ? passPracticeForRow.GetCustomDistance(ability) : TinyBarnMHL.PassPractice.DefaultCustomDistance,
                    value =>
                    {
                        TinyBarnMHL.PassPractice.Instance?.SetCustomDistance(ability, value);
                        TinyBarnMHL.SettingsSave.Instance?.SetCustomDistance(ability, value);
                    });
            }

            float initialPower = isCustom
                ? (passPracticeForRow != null ? passPracticeForRow.GetCustomPower(ability) : TinyBarnMHL.PassPractice.DefaultCustomPower)
                : (passPracticeForRow != null ? passPracticeForRow.GetPowerMultiplier(ability) : 1f);
            AddPassValueTextFieldRow(valuesContainer, "Power", "Scales this pass's launch force.",
                isCustom ? float.NegativeInfinity : TinyBarnMHL.PassPractice.MinPowerMultiplier,
                isCustom ? TinyBarnMHL.PassPractice.MaxCustomPassPower : TinyBarnMHL.PassPractice.MaxPowerMultiplier, initialPower,
                value =>
                {
                    if (isCustom)
                    {
                        TinyBarnMHL.PassPractice.Instance?.SetCustomPower(ability, value);
                        TinyBarnMHL.SettingsSave.Instance?.SetCustomPower(ability, value);
                    }
                    else
                    {
                        TinyBarnMHL.PassPractice.Instance?.SetPowerMultiplier(ability, value);
                        TinyBarnMHL.SettingsSave.Instance?.SetPassPower(ability, value);
                    }
                }, clamp: true);

            if (isCustom)
            {
                var passPractice = TinyBarnMHL.PassPractice.Instance;
                AddCustomPassValueRow(valuesContainer, "Random Direction", "Random direction range (degrees).",
                    passPractice != null ? passPractice.GetCustomRandomDirectionRange(ability) : TinyBarnMHL.PassPractice.DefaultCustomRandomDirectionRange,
                    value =>
                    {
                        TinyBarnMHL.PassPractice.Instance?.SetCustomRandomDirectionRange(ability, value);
                        TinyBarnMHL.SettingsSave.Instance?.SetCustomRandomDirectionRange(ability, value);
                    }, TinyBarnMHL.PassPractice.MaxCustomPassDirectionDegrees);
                AddCustomPassValueRow(valuesContainer, "Lift Force", "Vertical lift force.",
                    passPractice != null ? passPractice.GetCustomHeight(ability) : TinyBarnMHL.PassPractice.DefaultCustomHeight,
                    value =>
                    {
                        TinyBarnMHL.PassPractice.Instance?.SetCustomHeight(ability, value);
                        TinyBarnMHL.SettingsSave.Instance?.SetCustomHeight(ability, value);
                    }, TinyBarnMHL.PassPractice.MaxCustomPassValue);
                AddCustomPassValueRow(valuesContainer, "Spawn Height", "Vertical spawn offset (m).",
                    passPractice != null ? passPractice.GetCustomSpawnHeight(ability) : TinyBarnMHL.PassPractice.DefaultCustomSpawnHeight,
                    value =>
                    {
                        TinyBarnMHL.PassPractice.Instance?.SetCustomSpawnHeight(ability, value);
                        TinyBarnMHL.SettingsSave.Instance?.SetCustomSpawnHeight(ability, value);
                    }, TinyBarnMHL.PassPractice.MaxCustomPassValue);
                AddCustomPassValueRow(valuesContainer, "Spawn Direction", "Direction offset from forward (degrees).",
                    passPractice != null ? passPractice.GetCustomSpawnDirection(ability) : TinyBarnMHL.PassPractice.DefaultCustomSpawnDirection,
                    value =>
                    {
                        TinyBarnMHL.PassPractice.Instance?.SetCustomSpawnDirection(ability, value);
                        TinyBarnMHL.SettingsSave.Instance?.SetCustomSpawnDirection(ability, value);
                    }, TinyBarnMHL.PassPractice.MaxCustomPassDirectionDegrees);
                AddCustomPassValueRow(valuesContainer, "Lead Distance", "Distance ahead where the puck aims (m).",
                    passPractice != null ? passPractice.GetCustomLeadDistance(ability) : TinyBarnMHL.PassPractice.DefaultCustomLeadDistance,
                    value =>
                    {
                        TinyBarnMHL.PassPractice.Instance?.SetCustomLeadDistance(ability, value);
                        TinyBarnMHL.SettingsSave.Instance?.SetCustomLeadDistance(ability, value);
                    }, TinyBarnMHL.PassPractice.MaxCustomPassValue);
            }

            float initialSpinForce = TinyBarnMHL.PassPractice.Instance != null
                ? TinyBarnMHL.PassPractice.Instance.GetSpinForce(ability)
                : 1f;
            AddPassValueTextFieldRow(valuesContainer, "Puck Spin Force", "Happens 0.1 seconds after spawn.",
                isCustom ? float.NegativeInfinity : 0f,
                isCustom ? TinyBarnMHL.PassPractice.MaxCustomPassValue : 0f,
                initialSpinForce,
                value =>
                {
                    TinyBarnMHL.PassPractice.Instance?.SetSpinForce(ability, value);
                    TinyBarnMHL.SettingsSave.Instance?.SetPassSpinForce(ability, value);
                }, clamp: isCustom);

            if (hasHeight)
            {
                float initialHeight = TinyBarnMHL.PassPractice.Instance != null
                    ? TinyBarnMHL.PassPractice.Instance.GetHeightMultiplier(ability)
                    : 1f;
                AddPassValueTextFieldRow(valuesContainer, "Height", "Scales this pass's lift/arc.",
                    TinyBarnMHL.PassPractice.MinHeightMultiplier, TinyBarnMHL.PassPractice.MaxHeightMultiplier, initialHeight,
                    value =>
                    {
                        TinyBarnMHL.PassPractice.Instance?.SetHeightMultiplier(ability, value);
                        TinyBarnMHL.SettingsSave.Instance?.SetPassHeight(ability, value);
                    });
            }

            _tabFourSection.Add(valuesContainer);

            bool expanded = false;
            void ApplyExpandedVisual()
            {
                valuesContainer.style.display = expanded ? DisplayStyle.Flex : DisplayStyle.None;
                arrowLbl.text = expanded ? "v" : ">";
            }
            ApplyExpandedVisual();

            // Only leftSide (arrow + name/description) toggles the dropdown,
            // so clicks on the keybind button are never swallowed by it.
            leftSide.RegisterCallback<PointerUpEvent>(e =>
            {
                expanded = !expanded;
                ApplyExpandedVisual();
                e.StopPropagation();
            });
        }

        // One compact text-field row for a numeric pass value such as Power.
        private void AddPassValueTextFieldRow(UITK.VisualElement container, string valueLabel, string description,
            float min, float max, float initialValue, Action<float> onValueChanged, bool clamp = true)
        {
            var row = MakeSmallRow(valueLabel, description);
            var field = new UITK.TextField
            {
                value = initialValue.ToString("0.00", CultureInfo.InvariantCulture)
            };
            field.style.width = 72;
            field.style.height = 26;
            field.style.fontSize = 12;
            field.style.color = TextPrimary;
            field.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            field.style.backgroundColor = new UITK.StyleColor(ButtonBg);
            field.style.borderTopLeftRadius = 5;
            field.style.borderTopRightRadius = 5;
            field.style.borderBottomLeftRadius = 5;
            field.style.borderBottomRightRadius = 5;
            SetBorderWidth(field, 0f);

            float committedValue = initialValue;
            field.RegisterCallback<ChangeEvent<string>>(e =>
            {
                if (string.IsNullOrWhiteSpace(e.newValue))
                    return;

                if (!float.TryParse(e.newValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float value)
                    || float.IsNaN(value) || float.IsInfinity(value))
                {
                    field.SetValueWithoutNotify(committedValue.ToString("0.00", CultureInfo.InvariantCulture));
                    return;
                }

                committedValue = clamp ? Mathf.Clamp(value, min, max) : value;
                field.SetValueWithoutNotify(committedValue.ToString("0.00", CultureInfo.InvariantCulture));
                onValueChanged?.Invoke(committedValue);
            });

            field.RegisterCallback<FocusOutEvent>(_ =>
            {
                field.SetValueWithoutNotify(committedValue.ToString("0.00", CultureInfo.InvariantCulture));
            });

            row.Add(field);
            container.Add(row);
        }

        private void AddCustomPassValueRow(UITK.VisualElement container, string valueLabel, string description,
            float initialValue, Action<float> onValueChanged, float maxValue = 0f)
        {
            bool clamp = maxValue > 0f;
            AddPassValueTextFieldRow(container, valueLabel, description, float.NegativeInfinity,
                clamp ? maxValue : float.PositiveInfinity, initialValue,
                onValueChanged, clamp: clamp);
        }

        // One compact slider row for a single adjustable pass value such as
        // Height. Shows the live value and keeps it updated as the slider moves.
        private void AddPassValueSliderRow(UITK.VisualElement container, string valueLabel, string description,
            float min, float max, float initialValue, Action<float> onValueChanged)
        {
            var row = MakeSmallRow(valueLabel, description);

            var rightSide = new UITK.VisualElement();
            rightSide.style.flexDirection = UITK.FlexDirection.Row;
            rightSide.style.alignItems = UITK.Align.Center;

            var valueReadout = new UITK.Label(initialValue.ToString("0.00") + "x");
            valueReadout.style.color = TextMuted;
            valueReadout.style.fontSize = 10;
            valueReadout.style.minWidth = 34;
            valueReadout.style.marginLeft = 8;
            valueReadout.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleRight);

            var slider = CreateStyledValueSlider(min, max, initialValue, value =>
            {
                valueReadout.text = value.ToString("0.00") + "x";
                onValueChanged?.Invoke(value);
            });
            slider.style.width = new UITK.Length(45, UITK.LengthUnit.Percent);

            rightSide.Add(slider);
            rightSide.Add(valueReadout);
            row.Add(rightSide);
            container.Add(row);
        }

        // Builds a slider with the same pill-track / floating-knob visual
        // treatment used by Sun Intensity above, wired to call
        // onValueChanged live as it moves. Factored out so the pass-value
        // sliders (Power, Height) get the same look without duplicating
        // all of that markup.
        private UITK.Slider CreateStyledValueSlider(float min, float max, float initialValue, Action<float> onValueChanged)
        {
            var slider = new UITK.Slider(min, max) { value = initialValue };

            var tracker = slider.Q<UITK.VisualElement>(className: "unity-base-slider__tracker");
            var dragger = slider.Q<UITK.VisualElement>(className: "unity-base-slider__dragger");
            var draggerBorder = slider.Q<UITK.VisualElement>(className: "unity-base-slider__dragger-border");
            var fill = new UITK.VisualElement();
            var knob = new UITK.VisualElement();
            fill.pickingMode = UITK.PickingMode.Ignore;
            knob.pickingMode = UITK.PickingMode.Ignore;
            fill.style.position = UITK.Position.Absolute;
            fill.style.left = 0; fill.style.top = 0;
            fill.style.height = 5;
            fill.style.borderTopLeftRadius = 2.5f; fill.style.borderBottomLeftRadius = 2.5f;
            fill.style.backgroundColor = new UITK.StyleColor(Accent);
            knob.style.position = UITK.Position.Absolute;
            knob.style.width = 14; knob.style.height = 14;
            knob.style.top = -4.5f;
            knob.style.borderTopLeftRadius = 7; knob.style.borderTopRightRadius = 7;
            knob.style.borderBottomLeftRadius = 7; knob.style.borderBottomRightRadius = 7;
            knob.style.backgroundColor = new UITK.StyleColor(TextPrimary);

            if (tracker != null)
            {
                tracker.style.height = 5;
                tracker.style.borderTopLeftRadius = 2.5f; tracker.style.borderTopRightRadius = 2.5f;
                tracker.style.borderBottomLeftRadius = 2.5f; tracker.style.borderBottomRightRadius = 2.5f;
                tracker.style.backgroundColor = new UITK.StyleColor(TabInactiveBg);
                tracker.Add(fill);
                tracker.Add(knob);
            }
            if (dragger != null) dragger.style.display = DisplayStyle.None;
            if (draggerBorder != null) SetBorderWidth(draggerBorder, 0f);

            void UpdateFill()
            {
                if (tracker == null) return;
                float range = slider.highValue - slider.lowValue;
                float fraction = range > 0f ? Mathf.Clamp01((slider.value - slider.lowValue) / range) : 0f;
                fill.style.width = tracker.resolvedStyle.width * fraction;
                knob.style.left = tracker.resolvedStyle.width * fraction - 7f;
            }

            UpdateFill();
            tracker?.RegisterCallback<GeometryChangedEvent>(_ => UpdateFill());
            slider.RegisterCallback<ChangeEvent<float>>(e =>
            {
                onValueChanged?.Invoke(e.newValue);
                UpdateFill();
            });

            return slider;
        }

        private void OnKeybindButtonClicked(TinyBarnMHL.PassPracticeAbility ability)
        {
            var passPractice = TinyBarnMHL.PassPractice.Instance;
            if (passPractice == null) return;

            if (_keybindButtons.TryGetValue(ability, out var pressedButton))
                pressedButton.text = "Press a key...";

            passPractice.BeginRebind(ability, capturedKey =>
            {
                if (_keybindButtons.TryGetValue(ability, out var button))
                    button.text = KeyDisplayName(capturedKey);

                // Belt-and-braces: persist the new binding here too, in case
                // PassPractice itself doesn't already push it through
                // SettingsSave. SettingsSave.Save() is cheap and idempotent,
                // so this is harmless even if it does.
                TinyBarnMHL.SettingsSave.Instance?.SetPassPracticeKeybind(ability, capturedKey);
            });
        }

        private static string KeyDisplayName(Key key) => key.ToString();

        // Applies the same knob-style visual treatment used by every toggle
        // switch in this menu so new ones
        // automatically match. Returns an action that repaints the knob
        // position/track color for a given on/off state; call it once with
        // the toggle's initial value and again from its ChangeEvent handler.
        private void StyleToggleSwitch(UITK.Toggle toggle, out Action<bool> applyVisual)
        {
            toggle.style.width = ToggleTrackWidth;
            toggle.style.height = ToggleTrackHeight;
            toggle.style.borderTopLeftRadius = ToggleTrackHeight / 2f;
            toggle.style.borderTopRightRadius = ToggleTrackHeight / 2f;
            toggle.style.borderBottomLeftRadius = ToggleTrackHeight / 2f;
            toggle.style.borderBottomRightRadius = ToggleTrackHeight / 2f;
            SetBorderWidth(toggle, 0f);

            var input = toggle.Q<UITK.VisualElement>(className: "unity-toggle__input");
            if (input != null)
            {
                input.style.position = UITK.Position.Relative;
                input.style.width = ToggleTrackWidth;
                input.style.height = ToggleTrackHeight;
                input.style.marginLeft = 0; input.style.marginRight = 0;
                input.style.marginTop = 0; input.style.marginBottom = 0;
                input.style.paddingLeft = 0; input.style.paddingRight = 0;
            }

            var checkmark = toggle.Q<UITK.VisualElement>(className: "unity-toggle__checkmark");
            if (checkmark != null)
                checkmark.style.display = DisplayStyle.None;

            var knob = new UITK.VisualElement();
            knob.style.position = UITK.Position.Absolute;
            knob.style.width = ToggleKnobSize;
            knob.style.height = ToggleKnobSize;
            knob.style.top = ToggleKnobInset;
            knob.style.borderTopLeftRadius = ToggleKnobSize / 2f;
            knob.style.borderTopRightRadius = ToggleKnobSize / 2f;
            knob.style.borderBottomLeftRadius = ToggleKnobSize / 2f;
            knob.style.borderBottomRightRadius = ToggleKnobSize / 2f;
            knob.style.backgroundColor = new UITK.StyleColor(TextPrimary);
            knob.pickingMode = UITK.PickingMode.Ignore;

            var knobOffOffset = ToggleKnobInset;
            var knobOnOffset = ToggleTrackWidth - ToggleKnobSize - ToggleKnobInset;

            (input ?? (UITK.VisualElement)toggle).Add(knob);

            applyVisual = isOn =>
            {
                toggle.style.backgroundColor = new UITK.StyleColor(isOn ? Accent : TabInactiveBg);
                knob.style.left = isOn ? knobOnOffset : knobOffOffset;
            };
        }

        // Called when the player clicks one of the density buttons. Updates
        // which index is selected and repaints all button visuals so exactly
        // one is shown active (green) at a time.
        private void SelectDensityLevel(int index, string level)
        {
            _selectedDensityIndex = index;
            ApplyDensityButtonVisuals();
            TinyBarnMHL.SettingsSave.Instance?.SetTreeDensityIndex(index);

            // Call TreeDensity system to apply the density level
            switch (level)
            {
                case "Low":
                    TreeDensity.Instance.SetDensityLow();
                    break;
                case "Medium":
                    TreeDensity.Instance.SetDensityMedium();
                    break;
                case "High":
                    TreeDensity.Instance.SetDensityHigh();
                    break;
                case "Very High":
                    TreeDensity.Instance.SetDensityVeryHigh();
                    break;
            }

            Debug.Log($"[MyMod] Tree density set to \"{level}\".");
        }

        // Repaints every density button so the one at _selectedDensityIndex
        // is highlighted green and all others use the normal button color.
        private void ApplyDensityButtonVisuals()
        {
            for (int i = 0; i < _densityButtons.Count; i++)
            {
                bool isActive = (i == _selectedDensityIndex);
                var btn = _densityButtons[i];
                btn.style.backgroundColor = new UITK.StyleColor(isActive ? Accent : ButtonBg);
                btn.style.color = isActive ? PanelBg : TextMuted;
            }
        }

        // Loads (or reuses) the given AssetBundle and instantiates the named
        // prefab from it, replacing any rink that's already been spawned.
        private void SpawnRink(RinkOption option)
        {
            try
            {
                var voteManager = TinyBarnMHL.RinkVoteManager.Instance;
                if (voteManager == null)
                {
                    Debug.LogError("[MyMod] RinkVoteManager was not found; rink vote was skipped.");
                    return;
                }

                // Queue the rink and cast this player's /vw vote. The rink is
                // spawned only after the real warmup vote passes.
                bool requestSent = voteManager.RequestVote(
                    option.Label,
                    option.BundleFileName,
                    option.PrefabName);
                if (!requestSent)
                    return;

                // Keep the menu available until the server confirms that it
                // accepted this request and broadcasts the vote-start event.
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MyMod] SpawnRink failed for \"{option.BundleFileName}\"/\"{option.PrefabName}\": {ex}");
            }
        }

        // ── Vote popup ──────────────────────────────────────────────────
        /// <summary>
        /// Call this on the server for its local popup, or on a client when it
        /// receives the server's vote-start message. prefabName is the
        /// RinkOption.PrefabName: "SmallRink", "sqaurerink" or "circlerink".
        /// </summary>
        public static void NotifyRinkVoteStarted(string prefabName, bool isInitiator = false)
        {
            if (Instance == null) return;
            foreach (var opt in RinkOptions)
            {
                if (string.Equals(opt.PrefabName, prefabName, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(opt.Label, prefabName, StringComparison.OrdinalIgnoreCase))
                {
                    if (isInitiator && Instance._isVisible)
                        Instance.FullHideUI();
                    Instance.ShowVotePopup(opt, isInitiator);
                    return;
                }
            }
            Debug.LogWarning("[MyMod] NotifyRinkVoteStarted: unknown rink prefab '" + prefabName + "'.");
        }

        /// <summary>
        /// Call when the vote ends. passed=true also closes the MHL menu if this
        /// player still has it open. (Also triggered automatically from
        /// NotifyRinkPrefabSpawned, i.e. when the rink actually spawns.)
        /// </summary>
        public static void NotifyRinkVoteEnded(bool passed = false)
        {
            var inst = Instance;
            if (inst == null) return;

            if (passed && inst._isVisible)
                inst.FullHideUI();

            inst._votePopup?.Hide();
        }

        private void ShowVotePopup(RinkOption option, bool isInitiator)
        {
            if (_votePopup == null)
            {
                Debug.LogWarning("[MyMod] Vote popup requested but the popup UI isn't built yet (no UI root).");
                return;
            }

            _votePopup.Show(
                option.Label,
                option.PrefabName,
                isInitiator,
                // ACCEPT: the starter already voted; everyone else types /vw.
                () =>
                {
                    if (isInitiator) return;
                    TinyBarnMHL.RinkVoteManager.SendVwChatCommand();
                },
                // DECLINE: no vote is cast.
                null);
        }

        /// <summary>
        /// Called when a rink prefab has been spawned so scenery and tree density
        /// can reapply their current selections.
        /// </summary>
        public static void NotifyRinkPrefabSpawned(GameObject rinkPrefab)
        {
            try
            {
                Debug.Log($"[MyMod] NotifyRinkPrefabSpawned BEGIN root='{(rinkPrefab != null ? rinkPrefab.name : "null")}'.");
                NotifyRinkVoteEnded(true); // vote passed: close popup + menu for this player
                SceneryRowCreator.Instance?.OnRinkPrefabSpawned(rinkPrefab);
                TreeDensity.Instance.OnRinkPrefabSpawned(rinkPrefab);
                TinyBarnMHL.NightTime.Instance?.Refresh();
                Debug.Log($"[MyMod] NotifyRinkPrefabSpawned COMPLETE root='{(rinkPrefab != null ? rinkPrefab.name : "null")}'.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MyMod] Failed to notify systems of new rink prefab: {ex}");
            }
        }

        private static void ReturnAllPlayersToPositionSelect()
        {
            var playerManager = MHLGameApi.Players;
            if (playerManager == null)
                return;

            var players = playerManager.GetPlayers();
            if (players == null)
                return;

            foreach (var player in players)
            {
                if (player != null)
                    player.Client_RequestPositionSelectRpc(default);
            }
        }

        // Loads an AssetBundle by file name from the mod's own plugin folder
        // (caching it so repeat spawns don't reload from disk) and returns
        // the requested prefab asset from it.
        private static GameObject LoadPrefabFromBundle(string bundleFileName, string prefabName)
        {
            if (!_loadedBundles.TryGetValue(bundleFileName, out var bundle) || bundle == null)
            {
                string pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                string[] bundlePaths =
                {
                    Path.Combine(pluginDir, "Windows", bundleFileName),
                    Path.Combine(pluginDir, "Linux", bundleFileName),
                    Path.Combine(pluginDir, bundleFileName)
                };
                string bundlePath = null;
                foreach (var candidatePath in bundlePaths)
                {
                    if (File.Exists(candidatePath))
                    {
                        bundlePath = candidatePath;
                        break;
                    }
                }

                if (bundlePath == null)
                {
                    Debug.LogError($"[MyMod] AssetBundle \"{bundleFileName}\" not found in: {string.Join(" | ", bundlePaths)}");
                    return null;
                }

                bundle = AssetBundle.LoadFromFile(bundlePath);
                if (bundle == null)
                {
                    Debug.LogError($"[MyMod] Failed to load AssetBundle \"{bundlePath}\".");
                    return null;
                }

                _loadedBundles[bundleFileName] = bundle;
            }

            var prefab = bundle.LoadAsset<GameObject>(prefabName);
            if (prefab != null)
                return prefab;

            var requestedName = Path.GetFileNameWithoutExtension(prefabName);
            foreach (var assetName in bundle.GetAllAssetNames())
            {
                var assetFileName = Path.GetFileNameWithoutExtension(assetName);
                if (string.Equals(assetFileName, requestedName, StringComparison.OrdinalIgnoreCase))
                {
                    prefab = bundle.LoadAsset<GameObject>(assetName);
                    if (prefab != null)
                    {
                        Debug.Log($"[MyMod] Resolved prefab \"{prefabName}\" as bundle asset \"{assetName}\".");
                        return prefab;
                    }
                }
            }

            return null;
        }

        // ── Small helpers ───────────────────────────────────────────────
        private UITK.VisualElement MakeRow(string label, string description)
        {
            var row = new UITK.VisualElement();
            row.style.flexDirection = UITK.FlexDirection.Row;
            row.style.alignItems = UITK.Align.Center;
            row.style.justifyContent = UITK.Justify.SpaceBetween;
            row.style.backgroundColor = new UITK.StyleColor(RowBg);
            row.style.borderTopLeftRadius = 8; row.style.borderTopRightRadius = 8;
            row.style.borderBottomLeftRadius = 8; row.style.borderBottomRightRadius = 8;
            SetBorderWidth(row, 1f);
            SetBorderColor(row, PanelBorder);
            row.style.borderTopWidth = 3;
            row.style.borderTopColor = new UITK.StyleColor(AccentDim);
            row.style.paddingLeft = 14; row.style.paddingRight = 14;
            row.style.paddingTop = 12; row.style.paddingBottom = 12;
            row.style.marginBottom = 8;

            row.RegisterCallback<PointerEnterEvent>(_ => row.style.backgroundColor = new UITK.StyleColor(RowBgHover));
            row.RegisterCallback<PointerLeaveEvent>(_ => row.style.backgroundColor = new UITK.StyleColor(RowBg));

            var textCol = new UITK.VisualElement();
            var titleLbl = new UITK.Label(label);
            titleLbl.style.color = TextPrimary;
            titleLbl.style.fontSize = 14;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            textCol.Add(titleLbl);

            var descLbl = new UITK.Label(description);
            descLbl.style.color = TextMuted;
            descLbl.style.fontSize = 11;
            textCol.Add(descLbl);

            row.Add(textCol);
            return row;
        }

        // Same shape as MakeRow but noticeably smaller — used for the
        // descendant rows under a collapsible pass-type group, so they read
        // as "children" of the group header and don't eat up menu space.
        private UITK.VisualElement MakeSmallRow(string label, string description)
        {
            var row = new UITK.VisualElement();
            row.style.flexDirection = UITK.FlexDirection.Row;
            row.style.alignItems = UITK.Align.Center;
            row.style.justifyContent = UITK.Justify.SpaceBetween;
            row.style.backgroundColor = new UITK.StyleColor(RowBg);
            row.style.borderTopLeftRadius = 6; row.style.borderTopRightRadius = 6;
            row.style.borderBottomLeftRadius = 6; row.style.borderBottomRightRadius = 6;
            SetBorderWidth(row, 1f);
            SetBorderColor(row, PanelBorder);
            row.style.borderTopWidth = 2;
            row.style.borderTopColor = new UITK.StyleColor(AccentDim);
            row.style.paddingLeft = 10; row.style.paddingRight = 10;
            row.style.paddingTop = 6; row.style.paddingBottom = 6;
            row.style.marginBottom = 4;

            row.RegisterCallback<PointerEnterEvent>(_ => row.style.backgroundColor = new UITK.StyleColor(RowBgHover));
            row.RegisterCallback<PointerLeaveEvent>(_ => row.style.backgroundColor = new UITK.StyleColor(RowBg));

            var textCol = new UITK.VisualElement();
            var titleLbl = new UITK.Label(label);
            titleLbl.style.color = TextPrimary;
            titleLbl.style.fontSize = 12;
            titleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            textCol.Add(titleLbl);

            var descLbl = new UITK.Label(description);
            descLbl.style.color = TextMuted;
            descLbl.style.fontSize = 10;
            textCol.Add(descLbl);

            row.Add(textCol);
            return row;
        }

        private void StyleActionButton(UITK.Button b)
        {
            b.style.height = 30;
            b.style.paddingLeft = 12; b.style.paddingRight = 12;
            b.style.fontSize = 11;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.letterSpacing = 1.5f;
            b.style.backgroundColor = new UITK.StyleColor(ButtonBg);
            b.style.color = Accent;
            b.style.borderTopLeftRadius = 5; b.style.borderTopRightRadius = 5;
            b.style.borderBottomLeftRadius = 5; b.style.borderBottomRightRadius = 5;
            SetBorderWidth(b, 1f);
            SetBorderColor(b, AccentDim);
        }

        private UITK.Button MakeTab(string text, Action onClick)
        {
            var b = new UITK.Button(onClick) { text = text };
            b.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            b.style.height = 36;
            b.style.flexGrow = 1;
            b.style.flexShrink = 1;
            b.style.flexBasis = 0;
            b.style.minWidth = 0;
            b.style.marginRight = 6;
            b.style.marginTop = 0; b.style.marginBottom = 0;
            b.style.fontSize = 13;
            b.style.unityFontStyleAndWeight = FontStyle.Normal;
            b.style.letterSpacing = 1.5f;
            b.style.borderTopLeftRadius = 4; b.style.borderTopRightRadius = 4;
            b.style.borderBottomLeftRadius = 4; b.style.borderBottomRightRadius = 4;
            SetBorderWidth(b, 0f);
            b.style.backgroundColor = new UITK.StyleColor(PanelBg);
            b.style.color = TextMuted;
            return b;
        }

        private UITK.VisualElement MakeFooterButtonRow()
        {
            var row = new UITK.VisualElement();
            row.style.flexDirection = UITK.FlexDirection.Row;
            row.style.alignItems = UITK.Align.Center;
            row.style.height = 44;
            row.style.flexShrink = 0;
            row.style.marginBottom = 10;
            return row;
        }

        private void StyleFooterLinkButton(UITK.Button button)
        {
            button.style.flexGrow = 1;
            button.style.flexShrink = 0;
            button.style.minWidth = 0;
            button.style.height = 42;
            button.style.backgroundColor = new UITK.StyleColor(ButtonBg);
            button.style.color = TextPrimary;
            button.style.borderTopLeftRadius = 5;
            button.style.borderTopRightRadius = 5;
            button.style.borderBottomLeftRadius = 5;
            button.style.borderBottomRightRadius = 5;
            SetBorderWidth(button, 1f);
            SetBorderColor(button, AccentDim);
            button.RegisterCallback<PointerEnterEvent>(_ =>
            {
                button.style.backgroundColor = new UITK.StyleColor(Accent);
                button.style.color = PanelBg;
                button.Query<UITK.Label>().ForEach(label => label.style.color = PanelBg);
            });
            button.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                button.style.backgroundColor = new UITK.StyleColor(ButtonBg);
                button.style.color = TextPrimary;
                button.Query<UITK.Label>().ForEach(label => label.style.color = TextPrimary);
            });
        }

        private static void SetBorderWidth(UITK.VisualElement ve, float w)
        {
            ve.style.borderTopWidth = w;
            ve.style.borderBottomWidth = w;
            ve.style.borderLeftWidth = w;
            ve.style.borderRightWidth = w;
        }

        private static void SetBorderColor(UITK.VisualElement ve, Color c)
        {
            var sc = new UITK.StyleColor(c);
            ve.style.borderTopColor = sc;
            ve.style.borderBottomColor = sc;
            ve.style.borderLeftColor = sc;
            ve.style.borderRightColor = sc;
        }
    }
}
