using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using TMPro;
using UnityEngine;
using UITK = UnityEngine.UIElements;

namespace TinyBarnMHL
{
    internal static class MHLTopScoreboardStyle
    {
        private const float PanelWidth = 500f;
        private const float PanelHeight = 60f;
        private const float CornerRadius = 0f;
        private const float CenterWidth = 116f;
        private const int MinimumSortingOrder = 32760;
        private static readonly Color PanelColor = new Color32(11, 24, 39, 166);
        private static readonly Color SidePanelColor = new Color32(11, 24, 39, 166);
        private static readonly Color BlueColor = new Color32(67, 133, 255, 255);
        private static readonly Color RedColor = new Color32(200, 16, 46, 255);
        private static readonly Color Accent = new Color32(216, 177, 93, 255);
        private static readonly Color ClockWarningColor = new Color32(255, 215, 0, 255);
        private static readonly Color ClockCriticalColor = new Color32(255, 64, 64, 255);
        private static readonly Color InactivePeriodColor = new Color32(56, 73, 91, 255);
        private static readonly Color OvertimePeriodColor = new Color32(160, 218, 241, 255);
        private static readonly Color BorderColor = new Color32(150, 178, 204, 46);
        private static readonly Color TextColor = new Color32(241, 245, 248, 255);
        private static readonly FieldInfo BlueScoreField = GetScoreboardField("blueScoreText");
        private static readonly FieldInfo RedScoreField = GetScoreboardField("redScoreText");
        private static readonly FieldInfo MinutesField = GetScoreboardField("minutesText");
        private static readonly FieldInfo SecondsField = GetScoreboardField("secondsText");
        private static readonly FieldInfo NativeGameStateField = typeof(UIGameState).GetField(
            "gameState", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly Dictionary<UnityEngine.UI.Graphic, bool> HiddenNativeGraphics =
            new Dictionary<UnityEngine.UI.Graphic, bool>();
        private static readonly Dictionary<UIGameState, NativeGameStateVisibility>
            NativeGameStateVisibilityStates =
                new Dictionary<UIGameState, NativeGameStateVisibility>();
        private static readonly HashSet<Scoreboard> VisibleScoreboards =
            new HashSet<Scoreboard>();
        private static readonly HashSet<Scoreboard> LoggedNativeSuppression =
            new HashSet<Scoreboard>();

        private static ScoreboardElements elements;
        private static UITK.VisualElement attachedGameStateRoot;
        private static bool visibilityHooksObserved;
        private static bool rootVisible;
        private static bool standaloneMenuVisible;
        private static bool pauseMenuVisible;
        private static bool pauseMenuClosePending;
        private static int pauseMenuHideGeneration;

        private sealed class ScoreboardElements
        {
            internal UITK.VisualElement Root;
            internal UITK.VisualElement Panel;
            internal UITK.VisualElement Center;
            internal UITK.VisualElement PeriodProgress;
            internal readonly List<UITK.VisualElement> PeriodSegments =
                new List<UITK.VisualElement>();
            internal UITK.Image BlueLogo;
            internal UITK.Image RedLogo;
            internal UITK.Label BlueName;
            internal UITK.Label RedName;
            internal UITK.Label BlueScore;
            internal UITK.Label RedScore;
            internal UITK.Label Clock;
        }

        private sealed class NativeGameStateVisibility
        {
            internal UITK.VisualElement Element;
            internal UITK.StyleEnum<UITK.DisplayStyle> OriginalDisplay;
        }

        internal static void RefreshAll()
        {
            SynchronizeNativeGameStateViews("RefreshAll");
            RemoveDestroyedScoreboards();
            Scoreboard[] scoreboards = UnityEngine.Object.FindObjectsByType<Scoreboard>(
                FindObjectsInactive.Include);
            if (scoreboards.Length == 0)
            {
                VisibleScoreboards.Clear();
                visibilityHooksObserved = false;
                SetRootVisible(false);
                RestoreNativeGraphics();
            }

            foreach (Scoreboard scoreboard in scoreboards)
                Refresh(scoreboard);
        }

        internal static void Refresh(Scoreboard scoreboard)
        {
            if (scoreboard == null)
                return;

            if (!MyMod.UI.MyModUISettings.CustomTopScoreboardEnabled)
            {
                SetRootVisible(false);
                RestoreNativeGraphics();
                SynchronizeNativeGameStateViews("CustomScoreboardDisabled");
                return;
            }

            EnsureElements();
            UpdateValues(scoreboard);
            AttachToGameStateViews();
            bool shouldDisplay = !standaloneMenuVisible && !pauseMenuVisible
                && !pauseMenuClosePending
                && (VisibleScoreboards.Count > 0 || !visibilityHooksObserved || IsWarmupPhase());
            SetRootVisible(shouldDisplay);
            SynchronizeNativeGraphicsForPanelLayout(scoreboard);
        }

        internal static void Show(Scoreboard scoreboard)
        {
            if (scoreboard == null)
                return;

            RemoveDestroyedScoreboards();
            visibilityHooksObserved = true;
            VisibleScoreboards.Add(scoreboard);
            Refresh(scoreboard);
        }

        internal static void Hide(Scoreboard scoreboard)
        {
            if (scoreboard == null)
                return;

            RemoveDestroyedScoreboards();
            visibilityHooksObserved = true;
            VisibleScoreboards.Remove(scoreboard);
            if (VisibleScoreboards.Count == 0)
            {
                if (IsWarmupPhase())
                    Refresh(scoreboard);
                else
                    SetRootVisible(false);
            }

            if (!MyMod.UI.MyModUISettings.CustomTopScoreboardEnabled)
                RestoreNativeGraphics();
        }

        internal static void OnStandaloneMenuOpened()
        {
            standaloneMenuVisible = true;
            SetRootVisible(false);
            Debug.Log("[MHL][SCOREBOARD] Hidden for the MHL menu.");
        }

        internal static void OnStandaloneMenuClosed()
        {
            standaloneMenuVisible = false;
            RefreshAll();
            Debug.Log("[MHL][SCOREBOARD] MHL menu closed; scoreboard visibility refreshed.");
        }

        internal static void OnPauseMenuVisibilityChanged(UIPauseMenu pauseMenu)
        {
            if (pauseMenu == null)
                return;

            if (pauseMenu.IsVisible)
            {
                if (pauseMenuVisible && !pauseMenuClosePending)
                    return;

                pauseMenuHideGeneration++;
                pauseMenuClosePending = false;
                pauseMenuVisible = true;
                SetRootVisible(false);
                Debug.Log("[MHL][SCOREBOARD] Hidden for the pause menu.");
                return;
            }

            if (!pauseMenuVisible || pauseMenuClosePending)
                return;

            int generation = ++pauseMenuHideGeneration;
            pauseMenuClosePending = true;
            UITK.VisualElement pauseView = pauseMenu.View;
            if (pauseView == null || pauseView.panel == null)
            {
                Debug.LogError("[MHL][SCOREBOARD] Pause-menu view is unavailable during close; "
                    + "restoring scoreboard visibility without waiting for a transition.");
                pauseMenuVisible = false;
                pauseMenuClosePending = false;
                RefreshAll();
                return;
            }

            Debug.Log("[MHL][SCOREBOARD] Waiting for the pause-menu hide transition.");
            UITK.IVisualElementScheduledItem transitionCheck = null;
            transitionCheck = pauseView.schedule.Execute(() =>
            {
                if (generation != pauseMenuHideGeneration)
                {
                    transitionCheck.Pause();
                    return;
                }

                if (pauseMenu == null || pauseMenu.IsVisible)
                {
                    pauseMenuVisible = pauseMenu != null && pauseMenu.IsVisible;
                    pauseMenuClosePending = false;
                    transitionCheck.Pause();
                    return;
                }

                if (pauseMenu.View == null
                    || pauseMenu.View.resolvedStyle.display == UITK.DisplayStyle.None)
                {
                    pauseMenuVisible = false;
                    pauseMenuClosePending = false;
                    transitionCheck.Pause();
                    RefreshAll();
                    Debug.Log("[MHL][SCOREBOARD] Pause menu closed; scoreboard restored.");
                }
            }).Every(50).StartingIn(50);
        }

        internal static MHLWebsiteTeam FindSharedWebsiteTeam(PlayerTeam side)
        {
            if (!MHLWebsiteTeamDirectory.IsAvailable)
                return null;

            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var manager = MHLGameApi.Players;
            var players = manager != null ? manager.GetPlayers() : null;
            if (players == null)
                return null;

            foreach (Player player in players)
            {
                if (player == null || player.Team != side)
                    continue;

                string steamId = player.SteamId != null ? player.SteamId : string.Empty;
                if (!MHLRosterData.TryGetPlayer(steamId, out MHLRosterPlayer rosterPlayer)
                    || !MHLWebsiteTeamDirectory.TryGetTeam(
                        rosterPlayer.teamName, out MHLWebsiteTeam websiteTeam))
                    continue;

                counts.TryGetValue(websiteTeam.name, out int count);
                counts[websiteTeam.name] = count + 1;
            }

            foreach (KeyValuePair<string, int> entry in counts)
                if (entry.Value >= 2
                    && MHLWebsiteTeamDirectory.TryGetTeam(entry.Key, out MHLWebsiteTeam team))
                    return team;

            return null;
        }

        internal static void SynchronizeNativeGameState(UIGameState view, string trigger)
        {
            if (view == null || NativeGameStateField == null)
                return;

            UITK.VisualElement element =
                NativeGameStateField.GetValue(view) as UITK.VisualElement;
            if (element == null)
                return;

            if (MyMod.UI.MyModUISettings.CustomTopScoreboardEnabled)
            {
                if (!NativeGameStateVisibilityStates.TryGetValue(
                        view, out NativeGameStateVisibility visibility)
                    || visibility.Element != element)
                {
                    if (visibility != null && visibility.Element != null)
                        visibility.Element.style.display = visibility.OriginalDisplay;

                    visibility = new NativeGameStateVisibility
                    {
                        Element = element,
                        OriginalDisplay = element.style.display,
                    };
                    NativeGameStateVisibilityStates[view] = visibility;
                    Debug.Log("[MHL][SCOREBOARD] Hiding native game-state view '"
                        + view.gameObject.name + "' after " + trigger + ".");
                }

                element.style.display = UITK.DisplayStyle.None;
                if (elements != null && view.View != null)
                    AttachToGameState(view.View);
                return;
            }

            RestoreNativeGameState(view);
        }

        private static void EnsureElements()
        {
            if (elements != null)
                return;

            var root = new UITK.VisualElement { name = "MHL_TopScoreboard_Root" };
            root.style.position = UITK.Position.Absolute;
            root.style.left = 0;
            root.style.top = 0;
            root.style.width = UITK.Length.Percent(100);
            root.style.height = UITK.Length.Percent(100);
            root.style.backgroundColor = new UITK.StyleColor(Color.clear);
            root.style.backgroundImage = new UITK.StyleBackground(UITK.StyleKeyword.None);
            root.pickingMode = UITK.PickingMode.Ignore;

            var panel = new UITK.VisualElement { name = "MHL_TopScoreboard" };
            panel.style.position = UITK.Position.Absolute;
            panel.style.top = 14;
            panel.style.left = UITK.Length.Percent(50);
            panel.style.marginLeft = -PanelWidth * 0.5f;
            panel.style.width = PanelWidth;
            panel.style.height = PanelHeight;
            panel.style.flexDirection = UITK.FlexDirection.Row;
            panel.style.alignItems = UITK.Align.Stretch;
            panel.style.backgroundColor = new UITK.StyleColor(PanelColor);
            panel.style.backgroundImage = new UITK.StyleBackground(UITK.StyleKeyword.None);
            panel.style.borderTopWidth = 1;
            panel.style.borderBottomWidth = 1;
            panel.style.borderLeftWidth = 1;
            panel.style.borderRightWidth = 1;
            panel.style.borderTopColor = new UITK.StyleColor(Accent);
            panel.style.borderBottomColor = new UITK.StyleColor(BorderColor);
            panel.style.borderLeftColor = new UITK.StyleColor(BorderColor);
            panel.style.borderRightColor = new UITK.StyleColor(BorderColor);
            panel.style.borderTopLeftRadius = CornerRadius;
            panel.style.borderTopRightRadius = CornerRadius;
            panel.style.borderBottomLeftRadius = CornerRadius;
            panel.style.borderBottomRightRadius = CornerRadius;
            panel.style.overflow = UITK.Overflow.Hidden;
            panel.pickingMode = UITK.PickingMode.Ignore;

            UITK.VisualElement blueSide = CreateSide(
                "MHL_BlueSide", BlueColor, true);
            UITK.VisualElement center = new UITK.VisualElement { name = "MHL_ClockPanel" };
            center.style.width = CenterWidth;
            center.style.flexShrink = 0;
            center.style.flexDirection = UITK.FlexDirection.Column;
            center.style.alignItems = UITK.Align.Center;
            center.style.justifyContent = UITK.Justify.Center;
            center.style.backgroundColor = new UITK.StyleColor(PanelColor);
            center.style.backgroundImage = new UITK.StyleBackground(UITK.StyleKeyword.None);
            center.style.borderLeftWidth = 1;
            center.style.borderRightWidth = 1;
            center.style.borderLeftColor = new UITK.StyleColor(BorderColor);
            center.style.borderRightColor = new UITK.StyleColor(BorderColor);
            center.pickingMode = UITK.PickingMode.Ignore;

            UITK.VisualElement redSide = CreateSide(
                "MHL_RedSide", RedColor, false);

            UITK.Image blueLogo = CreateLogo("MHL_BlueLogo");
            UITK.Label blueName = CreateLabel(
                "MHL_BlueName", 21, BlueColor, TextAnchor.MiddleLeft);
            blueName.style.flexGrow = 1;
            blueName.style.whiteSpace = UITK.WhiteSpace.NoWrap;
            blueName.style.overflow = UITK.Overflow.Hidden;
            UITK.Label blueScore = CreateLabel(
                "MHL_BlueScore", 30, TextColor, TextAnchor.MiddleRight);
            blueScore.style.width = 42;
            blueScore.style.flexShrink = 0;

            UITK.Label redScore = CreateLabel(
                "MHL_RedScore", 30, TextColor, TextAnchor.MiddleLeft);
            redScore.style.width = 42;
            redScore.style.flexShrink = 0;
            UITK.Image redLogo = CreateLogo("MHL_RedLogo");
            redLogo.style.marginLeft = 0;
            redLogo.style.marginRight = 4;
            UITK.Label redName = CreateLabel(
                "MHL_RedName", 21, RedColor, TextAnchor.MiddleRight);
            redName.style.flexGrow = 1;
            redName.style.whiteSpace = UITK.WhiteSpace.NoWrap;
            redName.style.overflow = UITK.Overflow.Hidden;

            blueSide.Add(blueLogo);
            blueSide.Add(blueName);
            blueSide.Add(blueScore);
            UITK.Label clock = CreateLabel(
                "MHL_GameClock", 24, TextColor, TextAnchor.MiddleCenter);
            center.Add(clock);
            var periodProgress = new UITK.VisualElement { name = "MHL_PeriodProgress" };
            periodProgress.style.width = UITK.Length.Percent(100);
            periodProgress.style.height = 6;
            periodProgress.style.marginTop = 1;
            periodProgress.style.flexDirection = UITK.FlexDirection.Row;
            periodProgress.style.alignItems = UITK.Align.Center;
            periodProgress.style.justifyContent = UITK.Justify.Center;
            periodProgress.pickingMode = UITK.PickingMode.Ignore;
            center.Add(periodProgress);
            redSide.Add(redScore);
            redSide.Add(redLogo);
            redSide.Add(redName);

            panel.Add(blueSide);
            panel.Add(center);
            panel.Add(redSide);
            root.Add(panel);
            SetPickingModeIgnoreRecursively(root);

            elements = new ScoreboardElements
            {
                Root = root,
                Panel = panel,
                Center = center,
                PeriodProgress = periodProgress,
                BlueLogo = blueLogo,
                RedLogo = redLogo,
                BlueName = blueName,
                RedName = redName,
                BlueScore = blueScore,
                RedScore = redScore,
                Clock = clock,
            };
            panel.RegisterCallback<UITK.GeometryChangedEvent>(
                OnScoreboardPanelGeometryChanged);
            root.style.display = UITK.DisplayStyle.None;
            Debug.Log("[MHL][SCOREBOARD] Built native UI Toolkit scoreboard element "
                + "(500x60, 14px corners, dark panel, gold top border).");
        }

        private static UITK.VisualElement CreateSide(string name, Color accent, bool leftSide)
        {
            var side = new UITK.VisualElement { name = name };
            side.style.flexGrow = 1;
            side.style.flexBasis = 0;
            side.style.flexDirection = UITK.FlexDirection.Row;
            side.style.alignItems = UITK.Align.Center;
            side.style.justifyContent = leftSide
                ? UITK.Justify.FlexStart
                : UITK.Justify.FlexEnd;
            side.style.paddingLeft = 10;
            side.style.paddingRight = 10;
            side.style.backgroundColor = new UITK.StyleColor(SidePanelColor);
            side.style.backgroundImage = new UITK.StyleBackground(UITK.StyleKeyword.None);
            side.pickingMode = UITK.PickingMode.Ignore;

            var accentBar = new UITK.VisualElement { name = name + "Accent" };
            accentBar.style.position = UITK.Position.Absolute;
            accentBar.style.top = 0;
            accentBar.style.width = 5;
            accentBar.style.height = UITK.Length.Percent(100);
            if (leftSide)
                accentBar.style.left = 0;
            else
                accentBar.style.right = 0;
            accentBar.style.backgroundColor = new UITK.StyleColor(accent);
            accentBar.style.backgroundImage = new UITK.StyleBackground(UITK.StyleKeyword.None);
            accentBar.pickingMode = UITK.PickingMode.Ignore;
            side.Add(accentBar);
            return side;
        }

        private static UITK.Image CreateLogo(string name)
        {
            var logo = new UITK.Image { name = name };
            logo.scaleMode = ScaleMode.ScaleToFit;
            logo.style.width = 28;
            logo.style.height = 28;
            logo.style.marginLeft = 4;
            logo.style.marginRight = 7;
            logo.style.display = UITK.DisplayStyle.None;
            logo.pickingMode = UITK.PickingMode.Ignore;
            return logo;
        }

        private static UITK.Label CreateLabel(
            string name, int size, Color color, TextAnchor alignment)
        {
            var label = new UITK.Label { name = name };
            label.style.fontSize = size;
            label.style.color = new UITK.StyleColor(color);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.unityTextAlign = alignment;
            label.style.whiteSpace = UITK.WhiteSpace.NoWrap;
            label.style.backgroundColor = new UITK.StyleColor(Color.clear);
            label.style.backgroundImage = new UITK.StyleBackground(UITK.StyleKeyword.None);
            label.pickingMode = UITK.PickingMode.Ignore;
            return label;
        }

        private static void UpdateValues(Scoreboard scoreboard)
        {
            elements.BlueScore.text = ReadLabel(BlueScoreField, scoreboard, "0");
            elements.RedScore.text = ReadLabel(RedScoreField, scoreboard, "0");
            string minutesText = ReadLabel(MinutesField, scoreboard, "00");
            string secondsText = ReadLabel(SecondsField, scoreboard, "00");
            elements.Clock.text = minutesText + ":" + secondsText;
            Color clockColor = TextColor;
            if (int.TryParse(minutesText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes)
                && int.TryParse(secondsText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int seconds)
                && minutes >= 0 && seconds >= 0 && seconds < 60)
            {
                long remainingSeconds = (long)minutes * 60 + seconds;
                if (remainingSeconds <= 10)
                    clockColor = ClockCriticalColor;
                else if (remainingSeconds <= 30)
                    clockColor = ClockWarningColor;
            }
            elements.Clock.style.color = new UITK.StyleColor(clockColor);
            UpdatePeriodProgress(MHLGameApi.GameManager);
            UpdateTeam(elements.BlueName, elements.BlueLogo, PlayerTeam.Blue, "Blue");
            UpdateTeam(elements.RedName, elements.RedLogo, PlayerTeam.Red, "Red");
        }

        private static void UpdatePeriodProgress(GameManager gameManager)
        {
            bool isWarmup = gameManager != null && gameManager.Phase == GamePhase.Warmup;
            int period = gameManager == null
                ? 1
                : isWarmup ? 0 : Math.Max(1, gameManager.Period);
            int overtimeCount = !isWarmup && gameManager != null && gameManager.IsOvertime
                ? Math.Max(1, period - 3)
                : 0;
            int segmentCount = 3 + overtimeCount;

            while (elements.PeriodSegments.Count < segmentCount)
            {
                var segment = new UITK.VisualElement
                {
                    name = "MHL_PeriodSegment_" + elements.PeriodSegments.Count,
                };
                segment.style.width = 16;
                segment.style.minWidth = 8;
                segment.style.height = 4;
                segment.style.flexShrink = 0;
                segment.style.marginLeft = 2;
                segment.style.marginRight = 2;
                segment.style.backgroundImage = new UITK.StyleBackground(UITK.StyleKeyword.None);
                segment.pickingMode = UITK.PickingMode.Ignore;
                elements.PeriodProgress.Add(segment);
                elements.PeriodSegments.Add(segment);
            }

            while (elements.PeriodSegments.Count > segmentCount)
            {
                int lastIndex = elements.PeriodSegments.Count - 1;
                elements.PeriodSegments[lastIndex].RemoveFromHierarchy();
                elements.PeriodSegments.RemoveAt(lastIndex);
            }

            for (int i = 0; i < elements.PeriodSegments.Count; i++)
            {
                Color segmentColor;
                if (i < 3)
                    segmentColor = i < period ? Accent : InactivePeriodColor;
                else
                    segmentColor = OvertimePeriodColor;

                elements.PeriodSegments[i].style.backgroundColor =
                    new UITK.StyleColor(segmentColor);
            }

            float requiredWidth = 12 + segmentCount * 20;
            elements.Center.style.width = Math.Max(CenterWidth, requiredWidth);
        }

        private static bool IsWarmupPhase()
        {
            GameManager gameManager = MHLGameApi.GameManager;
            return gameManager != null && gameManager.Phase == GamePhase.Warmup;
        }

        private static void UpdateTeam(
            UITK.Label nameLabel, UITK.Image logo, PlayerTeam side, string fallback)
        {
            MHLWebsiteTeam team = FindSharedWebsiteTeam(side);
            nameLabel.text = team != null ? team.name : fallback;
            Color teamColor = side == PlayerTeam.Blue ? BlueColor : RedColor;
            if (team != null && ColorUtility.TryParseHtmlString(team.color, out Color websiteColor))
                teamColor = websiteColor;
            nameLabel.style.color = new UITK.StyleColor(teamColor);
            nameLabel.style.fontSize = team != null && team.name.Length > 13 ? 9 : 12;

            if (team != null && MHLWebsiteTeamDirectory.TryGetLogo(team.logo, out Texture2D texture))
            {
                logo.image = texture;
                logo.style.display = UITK.DisplayStyle.Flex;
            }
            else
            {
                logo.image = null;
                logo.style.display = UITK.DisplayStyle.None;
                if (team != null)
                    MHLWebsiteTeamDirectory.RequestLogo(team.logo, GetSyncOwner());
            }
        }

        private static void AttachToGameStateViews()
        {
            UIGameState[] views = UnityEngine.Object.FindObjectsByType<UIGameState>(
                FindObjectsInactive.Include);
            UIGameState fallbackView = null;
            foreach (UIGameState view in views)
            {
                if (view == null || view.View == null)
                    continue;

                if (fallbackView == null)
                    fallbackView = view;

                if (view.isActiveAndEnabled && view.gameObject.activeInHierarchy)
                {
                    SynchronizeNativeGameState(view, "ScoreboardAttach");
                    AttachToGameState(view.View);
                    return;
                }
            }

            if (fallbackView != null)
            {
                SynchronizeNativeGameState(fallbackView, "ScoreboardAttach");
                AttachToGameState(fallbackView.View);
                return;
            }

            if (elements != null && attachedGameStateRoot == null)
                Debug.LogWarning("[MHL][SCOREBOARD] Waiting for the game HUD UI Toolkit root.");
        }

        private static void AttachToGameState(UITK.VisualElement viewRoot)
        {
            if (elements == null || viewRoot == null || elements.Root.parent == viewRoot)
                return;

            if (attachedGameStateRoot != null)
                attachedGameStateRoot.UnregisterCallback<UITK.GeometryChangedEvent>(
                    OnGameStateRootGeometryChanged);

            elements.Root.RemoveFromHierarchy();
            viewRoot.Add(elements.Root);
            elements.Root.BringToFront();
            attachedGameStateRoot = viewRoot;
            viewRoot.RegisterCallback<UITK.GeometryChangedEvent>(
                OnGameStateRootGeometryChanged);
            Debug.Log("[MHL][SCOREBOARD] Attached scoreboard to native game HUD panel '"
                + (string.IsNullOrEmpty(viewRoot.name) ? "<unnamed>" : viewRoot.name)
                + "'; panel=" + elements.Panel.worldBound + ".");
        }

        private static void OnGameStateRootGeometryChanged(UITK.GeometryChangedEvent evt)
        {
            if (elements == null)
                return;

            elements.Panel.style.left = UITK.Length.Percent(50);
            SynchronizeNativeGraphicsForPanelLayout();
        }

        private static void OnScoreboardPanelGeometryChanged(UITK.GeometryChangedEvent evt)
        {
            SynchronizeNativeGraphicsForPanelLayout();
        }

        private static void SynchronizeNativeGraphicsForPanelLayout(Scoreboard scoreboard = null)
        {
            if (!MyMod.UI.MyModUISettings.CustomTopScoreboardEnabled)
            {
                RestoreNativeGraphics();
                return;
            }

            if (!rootVisible)
                return;

            if (!IsPanelReady())
            {
                RestoreNativeGraphics("custom scoreboard layout is not ready");
                return;
            }

            if (scoreboard != null)
            {
                HideNativeGraphics(scoreboard);
                return;
            }

            Scoreboard[] scoreboards = UnityEngine.Object.FindObjectsByType<Scoreboard>(
                FindObjectsInactive.Exclude);
            if (scoreboards.Length == 0)
            {
                RestoreNativeGraphics("no active scoreboards");
                return;
            }

            foreach (Scoreboard activeScoreboard in scoreboards)
                if (activeScoreboard != null && activeScoreboard.isActiveAndEnabled)
                    HideNativeGraphics(activeScoreboard);
        }

        private static bool IsPanelReady()
        {
            if (elements == null || attachedGameStateRoot == null
                || elements.Panel.panel == null)
            {
                return false;
            }

            Rect bounds = elements.Panel.worldBound;
            return !float.IsNaN(bounds.x) && !float.IsInfinity(bounds.x)
                && !float.IsNaN(bounds.y) && !float.IsInfinity(bounds.y)
                && !float.IsNaN(bounds.width) && !float.IsInfinity(bounds.width)
                && !float.IsNaN(bounds.height) && !float.IsInfinity(bounds.height)
                && bounds.width > 0 && bounds.height > 0;
        }

        private static void SetRootVisible(bool visible)
        {
            if (elements == null || rootVisible == visible)
                return;

            rootVisible = visible;
            elements.Root.style.display = visible
                ? UITK.DisplayStyle.Flex
                : UITK.DisplayStyle.None;
            Debug.Log("[MHL][SCOREBOARD] UI Toolkit root visible=" + visible
                + ", customEnabled=" + MyMod.UI.MyModUISettings.CustomTopScoreboardEnabled
                + ", f2Menu=" + standaloneMenuVisible
                + ", pauseMenu=" + pauseMenuVisible
                + ", pauseClosePending=" + pauseMenuClosePending
                + ", panel=" + elements.Panel.worldBound + ".");
        }

        private static void HideNativeGraphics(Scoreboard scoreboard)
        {
            int disabledCount = 0;
            foreach (UnityEngine.UI.Graphic graphic
                in scoreboard.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                if (graphic == null || !graphic.enabled)
                    continue;

                if (!HiddenNativeGraphics.ContainsKey(graphic))
                    HiddenNativeGraphics.Add(graphic, graphic.enabled);
                graphic.enabled = false;
                disabledCount++;
            }

            if (disabledCount > 0 && LoggedNativeSuppression.Add(scoreboard))
                Debug.Log("[MHL][SCOREBOARD] Suppressed " + disabledCount
                    + " native UGUI graphics under '" + scoreboard.gameObject.name + "'.");
        }

        private static void RestoreNativeGraphics(string reason = "custom scoreboard is disabled")
        {
            int restoredCount = 0;
            foreach (KeyValuePair<UnityEngine.UI.Graphic, bool> entry in HiddenNativeGraphics)
            {
                if (entry.Key == null)
                    continue;

                entry.Key.enabled = entry.Value;
                restoredCount++;
            }

            HiddenNativeGraphics.Clear();
            LoggedNativeSuppression.Clear();
            if (restoredCount > 0)
                Debug.Log("[MHL][SCOREBOARD] Restored " + restoredCount
                    + " native UGUI graphics because " + reason + ".");
        }

        private static void SynchronizeNativeGameStateViews(string trigger)
        {
            UIGameState[] views = UnityEngine.Object.FindObjectsByType<UIGameState>(
                FindObjectsInactive.Include);
            foreach (UIGameState view in views)
                SynchronizeNativeGameState(view, trigger);

            var destroyedViews = new List<UIGameState>();
            foreach (UIGameState view in NativeGameStateVisibilityStates.Keys)
                if (view == null)
                    destroyedViews.Add(view);
            foreach (UIGameState view in destroyedViews)
                NativeGameStateVisibilityStates.Remove(view);
        }

        private static void RestoreNativeGameState(UIGameState view)
        {
            if (!NativeGameStateVisibilityStates.TryGetValue(
                    view, out NativeGameStateVisibility visibility))
                return;

            if (visibility.Element != null)
            {
                visibility.Element.style.display = visibility.OriginalDisplay;
                Debug.Log("[MHL][SCOREBOARD] Restored native game-state view '"
                    + view.gameObject.name + "'.");
            }
            NativeGameStateVisibilityStates.Remove(view);
        }

        private static void SetPickingModeIgnoreRecursively(UITK.VisualElement element)
        {
            element.pickingMode = UITK.PickingMode.Ignore;
            foreach (UITK.VisualElement child in element.Children())
                SetPickingModeIgnoreRecursively(child);
        }

        private static MonoBehaviour GetSyncOwner()
        {
            return UnityEngine.Object.FindAnyObjectByType<MHLIceCapSync>(
                FindObjectsInactive.Include);
        }

        private static string ReadLabel(FieldInfo field, Scoreboard scoreboard, string fallback)
        {
            TMP_Text label = field != null ? field.GetValue(scoreboard) as TMP_Text : null;
            return label != null && !string.IsNullOrEmpty(label.text) ? label.text : fallback;
        }

        private static FieldInfo GetScoreboardField(string name)
        {
            return typeof(Scoreboard).GetField(
                name, BindingFlags.Instance | BindingFlags.NonPublic);
        }

        private static void RemoveDestroyedScoreboards()
        {
            VisibleScoreboards.RemoveWhere(scoreboard => scoreboard == null);
        }
    }
}
