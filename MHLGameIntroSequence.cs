using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace TinyBarnMHL
{
    internal sealed class MHLGameIntroSequence : MonoBehaviour
    {
        private static readonly Color BlueTextColor = new Color32(67, 135, 245, 255);
        private static readonly Color RedTextColor = new Color32(215, 44, 73, 255);
        private static readonly Color GoldLineColor = new Color32(201, 163, 92, 255);
        private static readonly KeyValuePair<string, string>[] PostGameStatLabels =
        {
            new KeyValuePair<string, string>("goals", "GOALS"),
            new KeyValuePair<string, string>("volleyGoals", "VOLLEY GOALS"),
            new KeyValuePair<string, string>("assists", "ASSISTS"),
            new KeyValuePair<string, string>("points", "POINTS"),
            new KeyValuePair<string, string>("gameWinningGoals", "GAME-WINNING GOALS"),
            new KeyValuePair<string, string>("saves", "SAVES"),
            new KeyValuePair<string, string>("stickSaves", "STICK SAVES"),
            new KeyValuePair<string, string>("bodySaves", "BODY SAVES"),
            new KeyValuePair<string, string>("shots", "SHOTS"),
            new KeyValuePair<string, string>("goalsAgainst", "GOALS AGAINST"),
            new KeyValuePair<string, string>("savePercentage", "SAVE %"),
            new KeyValuePair<string, string>("goalPercentage", "GOAL %"),
            new KeyValuePair<string, string>("blockedShots", "BLOCKED SHOTS"),
            new KeyValuePair<string, string>("hits", "HITS"),
            new KeyValuePair<string, string>("takeaways", "TAKEAWAYS"),
            new KeyValuePair<string, string>("giveaways", "GIVEAWAYS"),
            new KeyValuePair<string, string>("faceoffs", "FACEOFFS"),
            new KeyValuePair<string, string>("passes", "PASSES"),
            new KeyValuePair<string, string>("timeOnIce", "TIME ON ICE"),
            new KeyValuePair<string, string>("distanceSkated", "DISTANCE SKATED"),
            new KeyValuePair<string, string>("gamesPlayed", "GAMES PLAYED"),
            new KeyValuePair<string, string>("wins", "WINS"),
            new KeyValuePair<string, string>("losses", "LOSSES"),
            new KeyValuePair<string, string>("goalieGames", "GOALIE GAMES"),
            new KeyValuePair<string, string>("skaterGames", "SKATER GAMES"),
            new KeyValuePair<string, string>("gamesScoredIn", "GAMES SCORED IN"),
            new KeyValuePair<string, string>("gamesWith3Goals", "GAMES WITH 3+ GOALS"),
            new KeyValuePair<string, string>("gamesWith5Goals", "GAMES WITH 5+ GOALS"),
            new KeyValuePair<string, string>("gamesWith10Goals", "GAMES WITH 10+ GOALS"),
            new KeyValuePair<string, string>("gamesWith100PercentGoalPercentage", "GAMES WITH 100% GOAL %"),
            new KeyValuePair<string, string>("gamesWith100PercentSavePercentage", "GAMES WITH 100% SAVE %"),
            new KeyValuePair<string, string>("gamesWith10Saves", "GAMES WITH 10+ SAVES"),
            new KeyValuePair<string, string>("gamesWith20Saves", "GAMES WITH 20+ SAVES"),
            new KeyValuePair<string, string>("gamesWith30Saves", "GAMES WITH 30+ SAVES"),
        };

        private readonly List<CardAnimation> _animations = new List<CardAnimation>();
        private bool _waitingForStart;
        private bool _matchIntroStartedForCurrentPreGame;
        private bool _playedWinner;
        private UITK.VisualElement _overlay;
        private Coroutine _sequenceCoroutine;
        private Coroutine _levelProgressCoroutine;
        private Action<GoalScored> _goalScoredListener;
        private bool _matchStartLevelCaptureOpen;
        private bool _hasMatchStartLevelProgress;
        private LevelProgressSnapshot _matchStartLevelProgress;
        private LevelProgressSnapshot _overviewStartLevelProgress;
        private UITK.VisualElement _overviewLevelBadge;
        private UITK.Label _overviewLevelLabel;
        private UITK.VisualElement _overviewXpViewport;
        private UITK.Label _overviewXpLabel;
        private UITK.Label _overviewXpNextLabel;
        private UITK.VisualElement _overviewLevelProgressFill;

        internal static MHLGameIntroSequence Instance { get; private set; }

        private struct LevelProgressSnapshot
        {
            internal int Level;
            internal long Xp;
            internal long XpIntoLevel;
            internal string Tier;
            internal string BadgeImage;
        }

        private struct CardAnimation
        {
            internal UITK.VisualElement Card;
            internal float StartX;
            internal float TargetX;
            internal float ExitX;
            internal float Delay;
        }

        private void Awake()
        {
            Instance = this;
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
            StopSequence();
        }

        private void Update()
        {
            var gameManager = MHLGameApi.GameManager;
            if (gameManager == null)
            {
                _waitingForStart = false;
                _matchIntroStartedForCurrentPreGame = false;
                _playedWinner = false;
                _matchStartLevelCaptureOpen = false;
                _hasMatchStartLevelProgress = false;
                StopSequence();
                return;
            }

            GamePhase phase = gameManager.Phase;
            if (!MyMod.UI.MyModUISettings.MhlClientFeaturesEnabled)
            {
                StopSequence();
                _waitingForStart = phase == GamePhase.PreGame;
                _matchIntroStartedForCurrentPreGame = phase == GamePhase.PreGame;
                _playedWinner = phase == GamePhase.GameOver;
                return;
            }

            if (phase == GamePhase.PreGame)
            {
                if (!_waitingForStart)
                {
                    StopSequence();
                    _waitingForStart = true;
                    _matchIntroStartedForCurrentPreGame = false;
                    _playedWinner = false;
                    _matchStartLevelCaptureOpen = true;
                    _hasMatchStartLevelProgress = false;
                    CaptureMatchStartLevelProgress();
                }

                if (!_matchIntroStartedForCurrentPreGame
                    && !MatchStartVoteManager.ShouldDelayMatchIntro)
                {
                    _matchIntroStartedForCurrentPreGame = true;
                    _sequenceCoroutine = StartCoroutine(ShowMatchIntro());
                }
                return;
            }

            if (phase == GamePhase.None || phase == GamePhase.Warmup)
            {
                _waitingForStart = false;
                _matchIntroStartedForCurrentPreGame = false;
                _matchStartLevelCaptureOpen = false;
                _hasMatchStartLevelProgress = false;
                return;
            }

            if (phase == GamePhase.GameOver)
            {
                _waitingForStart = false;
                _matchStartLevelCaptureOpen = false;
                if (!_playedWinner)
                {
                    _playedWinner = true;
                    StopSequence();
                    if (gameManager.BlueScore != gameManager.RedScore)
                    {
                        PlayerTeam winner = gameManager.BlueScore > gameManager.RedScore
                            ? PlayerTeam.Blue
                            : PlayerTeam.Red;
                        _sequenceCoroutine = StartCoroutine(ShowWinnerIntro(winner));
                    }
                }
                return;
            }

            if (phase == GamePhase.PostGame)
            {
                _waitingForStart = false;
                return;
            }

        }

        private void CaptureMatchStartLevelProgress()
        {
            var ui = MyMod.UI.MyModUI.Instance;
            if (ui == null || TryCaptureLevelProgress(ui))
                return;

            ui.RequestNativeAchievementsForMatchStart(succeeded =>
            {
                if (succeeded && _matchStartLevelCaptureOpen && !_hasMatchStartLevelProgress)
                    TryCaptureLevelProgress(ui);
            });
        }

        private bool TryCaptureLevelProgress(MyMod.UI.MyModUI ui)
        {
            if (!ui.TryGetLevelProgress(
                out int level, out long xp, out long xpIntoLevel,
                out string tier, out string badgeImage))
                return false;

            _matchStartLevelProgress = new LevelProgressSnapshot
            {
                Level = Math.Max(1, level),
                Xp = Math.Max(0L, xp),
                XpIntoLevel = Math.Max(0L, xpIntoLevel),
                Tier = string.IsNullOrEmpty(tier) ? "blue-gold" : tier,
                BadgeImage = badgeImage ?? string.Empty,
            };
            _hasMatchStartLevelProgress = true;
            return true;
        }

        private void OnGoalScored(GoalScored message)
        {
            if (!MyMod.UI.MyModUISettings.MhlClientFeaturesEnabled
                || message == null
                || message.GoalPlayer == null)
                return;

            Player scorer = message.GoalPlayer;
            var gameManager = MHLGameApi.GameManager;
            if (gameManager == null || gameManager.Phase == GamePhase.GameOver
                || gameManager.Phase == GamePhase.PostGame
                || gameManager.Phase == GamePhase.PreGame
                || gameManager.Phase == GamePhase.Warmup
                || gameManager.Phase == GamePhase.None)
                return;

            StopSequence();
            _sequenceCoroutine = StartCoroutine(ShowScorerCard(scorer));
        }

        private IEnumerator ShowScorerCard(Player scorer)
        {
            UITK.VisualElement root = null;
            MyMod.UI.MyModUI playerCardRenderer = null;
            float deadline = Time.unscaledTime + 3f;
            while (Time.unscaledTime < deadline
                && !TryGetGameUi(out root, out playerCardRenderer))
            {
                yield return null;
            }

            if (root == null || root.resolvedStyle.width <= 0 || root.resolvedStyle.height <= 0
                || playerCardRenderer == null)
            {
                Debug.LogWarning("[MHL] The goal card could not access the game UI and player-card renderer.");
                _sequenceCoroutine = null;
                yield break;
            }

            float width = root.resolvedStyle.width;
            float height = root.resolvedStyle.height;
            float cardWidth = Mathf.Min(320f, Mathf.Max(1f, (height - 48f) * 210f / 297f));
            float cardHeight = cardWidth * 297f / 210f;
            float startX = -cardWidth - 30f;
            float centerX = (width - cardWidth) * 0.5f;
            float exitX = width + 30f;
            float top = (height - cardHeight) * 0.5f;

            CreateOverlay(root);
            var card = playerCardRenderer.CreateMatchIntroPlayerCard(scorer, cardWidth);
            card.style.left = startX;
            card.style.top = top;
            _overlay.Add(card);

            yield return AnimateGoalCard(card, startX, centerX, entering: true);
            yield return new WaitForSecondsRealtime(0.7f);
            yield return AnimateGoalCard(card, centerX, exitX, entering: false);
            FinishSequence();
        }

        private IEnumerator AnimateGoalCard(
            UITK.VisualElement card, float startX, float targetX, bool entering)
        {
            const float duration = 1f;
            const float continuousMotion = 0.08f;
            float startTime = Time.unscaledTime;
            while (Time.unscaledTime - startTime < duration)
            {
                float progress = Mathf.Clamp01((Time.unscaledTime - startTime) / duration);
                float eased = entering
                    ? 1f - Mathf.Pow(1f - progress, 3f)
                    : progress * progress;
                eased = Mathf.Lerp(eased, progress, continuousMotion);
                card.style.left = Mathf.Lerp(startX, targetX, eased);
                yield return null;
            }

            card.style.left = targetX;
        }

        private IEnumerator ShowMatchIntro()
        {
            UITK.VisualElement root = null;
            MyMod.UI.MyModUI playerCardRenderer = null;
            float deadline = Time.unscaledTime + 3f;
            while (Time.unscaledTime < deadline
                && !TryGetGameUi(out root, out playerCardRenderer))
            {
                yield return null;
            }

            if (root == null || root.resolvedStyle.width <= 0 || root.resolvedStyle.height <= 0
                || playerCardRenderer == null)
            {
                Debug.LogWarning("[MHL] The match intro could not access the game UI and player-card renderer.");
                _sequenceCoroutine = null;
                yield break;
            }

            List<Player> bluePlayers;
            List<Player> redPlayers;
            float playersDeadline = Time.unscaledTime + 3f;
            do
            {
                GetPlayersByTeam(out bluePlayers, out redPlayers);
                if (bluePlayers.Count > 0 || redPlayers.Count > 0)
                    break;
                yield return null;
            }
            while (Time.unscaledTime < playersDeadline);

            if (bluePlayers.Count == 0 && redPlayers.Count == 0)
            {
                _sequenceCoroutine = null;
                yield break;
            }

            bluePlayers.Sort(ComparePlayers);
            redPlayers.Sort(ComparePlayers);
            _animations.Clear();
            CreateOverlay(root, dimBackground: true);

            float width = root.resolvedStyle.width;
            float height = root.resolvedStyle.height;
            float halfHeight = height * 0.5f;
            const float headerTopInset = 18f;
            const float headerHeight = 22f;
            const float headerCardGap = 16f;
            const float cardBottomGap = 16f;
            const float lineThickness = 2f;

            AddTeamHeader("BLUE TEAM", headerTopInset, width, BlueTextColor);
            AddTeamHeader("RED TEAM", halfHeight + lineThickness * 0.5f + headerTopInset,
                width, RedTextColor);
            AddCenterLine(height);

            float blueCardsTop = headerTopInset + headerHeight + headerCardGap;
            float redCardsTop = halfHeight + lineThickness * 0.5f + headerTopInset
                + headerHeight + headerCardGap;
            float maxCardHeight = Mathf.Max(1f, halfHeight - headerTopInset
                - headerHeight - headerCardGap - cardBottomGap - lineThickness * 0.5f);
            AddMatchCards(playerCardRenderer, bluePlayers, PlayerTeam.Blue,
                width, blueCardsTop, maxCardHeight);
            AddMatchCards(playerCardRenderer, redPlayers, PlayerTeam.Red,
                width, redCardsTop, maxCardHeight);

            yield return AnimateCardsIn();
            yield return new WaitForSecondsRealtime(GetIntroPauseDuration());
            yield return AnimateCardsOut();
            FinishSequence();
        }

        private IEnumerator ShowWinnerIntro(PlayerTeam winner)
        {
            UITK.VisualElement root = null;
            MyMod.UI.MyModUI playerCardRenderer = null;
            float deadline = Time.unscaledTime + 3f;
            while (Time.unscaledTime < deadline
                && !TryGetGameUi(out root, out playerCardRenderer))
            {
                yield return null;
            }

            if (root == null || root.resolvedStyle.width <= 0 || root.resolvedStyle.height <= 0
                || playerCardRenderer == null)
            {
                Debug.LogWarning("[MHL] The winner intro could not access the game UI and player-card renderer.");
                _sequenceCoroutine = null;
                yield break;
            }

            GetPlayersByTeam(out var bluePlayers, out var redPlayers);
            List<Player> winners = winner == PlayerTeam.Blue ? bluePlayers : redPlayers;
            if (winners.Count == 0)
            {
                Debug.LogWarning("[MHL] The winning team had no player cards to display.");
                _sequenceCoroutine = null;
                yield break;
            }

            winners.Sort(ComparePlayers);
            _animations.Clear();
            CreateOverlay(root, dimBackground: true);

            float width = root.resolvedStyle.width;
            float height = root.resolvedStyle.height;
            float leftWidth = width * 0.52f;
            Color winnerTextColor = winner == PlayerTeam.Blue ? BlueTextColor : RedTextColor;
            AddTeamHeader(winner == PlayerTeam.Blue ? "BLUE TEAM WINS" : "RED TEAM WINS",
                24f, leftWidth, winnerTextColor);
            AddWinnerGridCards(playerCardRenderer, winners, winner, leftWidth, height);
            AddPostGameOverview(winner, leftWidth, width, height, playerCardRenderer);

            yield return AnimateCardsIn();
            yield return new WaitForSecondsRealtime(GetIntroPauseDuration());
            yield return AnimateCardsOut();
            FinishSequence();
        }

        private static bool TryGetGameUi(
            out UITK.VisualElement root,
            out MyMod.UI.MyModUI playerCardRenderer)
        {
            var document = UnityEngine.Object.FindAnyObjectByType<UITK.UIDocument>(FindObjectsInactive.Include);
            root = document != null ? document.rootVisualElement : null;
            playerCardRenderer = MyMod.UI.MyModUI.Instance;
            return root != null && root.resolvedStyle.width > 0 && root.resolvedStyle.height > 0
                && playerCardRenderer != null;
        }

        private static void GetPlayersByTeam(out List<Player> bluePlayers, out List<Player> redPlayers)
        {
            bluePlayers = new List<Player>();
            redPlayers = new List<Player>();
            var players = MHLGameApi.Players != null ? MHLGameApi.Players.GetPlayers() : null;
            if (players == null)
                return;

            foreach (Player player in players)
            {
                if (player == null)
                    continue;
                if (player.Team == PlayerTeam.Blue)
                    bluePlayers.Add(player);
                else if (player.Team == PlayerTeam.Red)
                    redPlayers.Add(player);
            }
        }

        private static int ComparePlayers(Player left, Player right)
        {
            int numberOrder = left.Number.CompareTo(right.Number);
            return numberOrder != 0
                ? numberOrder
                : string.Compare(left.Username.ToString(), right.Username.ToString(),
                    StringComparison.Ordinal);
        }

        private void CreateOverlay(UITK.VisualElement root, bool dimBackground = false)
        {
            _overlay?.RemoveFromHierarchy();
            _overlay = new UITK.VisualElement { name = "MHL_MatchIntroOverlay" };
            _overlay.pickingMode = PickingMode.Ignore;
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0;
            _overlay.style.top = 0;
            _overlay.style.right = 0;
            _overlay.style.bottom = 0;
            _overlay.style.backgroundColor = new StyleColor(dimBackground
                ? new Color(0f, 0f, 0f, 0.8f)
                : Color.clear);
            _overlay.style.opacity = 1f;
            root.Add(_overlay);
        }

        private void AddTeamHeader(string text, float top, float width, Color color)
        {
            var header = new UITK.Label(text);
            header.pickingMode = PickingMode.Ignore;
            header.style.position = Position.Absolute;
            header.style.top = top;
            header.style.left = 0;
            header.style.width = width;
            header.style.height = 22f;
            header.style.color = color;
            header.style.fontSize = 17;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.unityTextAlign = TextAnchor.MiddleCenter;
            header.style.letterSpacing = 2;
            _overlay.Add(header);
        }

        private void AddWinnerGridCards(
            MyMod.UI.MyModUI playerCardRenderer,
            List<Player> winners,
            PlayerTeam winner,
            float leftWidth,
            float height)
        {
            const float edgePadding = 24f;
            const float cardGap = 10f;
            float availableWidth = Mathf.Max(1f, leftWidth - edgePadding * 2f);
            float availableHeight = Mathf.Max(1f, height - 112f);
            int bestColumns = 1;
            float cardWidth = 1f;
            float bestCardWidth = 0f;
            for (int columns = 1; columns <= winners.Count; columns++)
            {
                int rows = (winners.Count + columns - 1) / columns;
                float columnWidth = (availableWidth - cardGap * (columns - 1)) / columns;
                float rowHeight = (availableHeight - cardGap * (rows - 1)) / rows;
                float candidate = Mathf.Min(columnWidth, rowHeight * 210f / 297f, 260f);
                if (candidate > bestCardWidth)
                {
                    bestCardWidth = candidate;
                    bestColumns = columns;
                }
            }

            cardWidth = Mathf.Max(1f, bestCardWidth);
            float cardHeight = cardWidth * 297f / 210f;
            float gridHeight = Mathf.Ceil((float)winners.Count / bestColumns) * cardHeight
                + (Mathf.Ceil((float)winners.Count / bestColumns) - 1f) * cardGap;
            float gridTop = 82f + Mathf.Max(0f, (availableHeight - gridHeight) * 0.5f);
            float startX = winner == PlayerTeam.Blue ? -cardWidth - 30f : leftWidth + 30f;
            float exitX = winner == PlayerTeam.Blue ? leftWidth + 30f : -cardWidth - 30f;

            for (int index = 0; index < winners.Count; index++)
            {
                int row = index / bestColumns;
                int column = index % bestColumns;
                int rowCount = Mathf.Min(bestColumns, winners.Count - row * bestColumns);
                float rowWidth = rowCount * cardWidth + (rowCount - 1) * cardGap;
                float targetX = edgePadding + (availableWidth - rowWidth) * 0.5f
                    + column * (cardWidth + cardGap);
                float targetY = gridTop + row * (cardHeight + cardGap);
                var card = playerCardRenderer.CreateMatchIntroPlayerCard(winners[index], cardWidth);
                card.style.left = startX;
                card.style.top = targetY;
                _overlay.Add(card);
                _animations.Add(new CardAnimation
                {
                    Card = card,
                    StartX = startX,
                    TargetX = targetX,
                    ExitX = exitX,
                    Delay = index * 0.07f,
                });
            }
        }

        private void AddPostGameOverview(
            PlayerTeam winner,
            float leftWidth,
            float width,
            float height,
            MyMod.UI.MyModUI playerCardRenderer)
        {
            var panel = new UITK.VisualElement { name = "MHL_PostGameOverview" };
            panel.pickingMode = PickingMode.Ignore;
            panel.style.position = Position.Absolute;
            panel.style.left = leftWidth + 10f;
            panel.style.top = 40f;
            panel.style.width = Mathf.Max(1f, width - leftWidth - 34f);
            panel.style.height = Mathf.Max(1f, height - 80f);
            panel.style.flexDirection = FlexDirection.Column;
            panel.style.paddingLeft = 18f;
            panel.style.paddingRight = 18f;
            panel.style.paddingTop = 18f;
            panel.style.paddingBottom = 116f;
            panel.style.overflow = Overflow.Hidden;
            panel.style.backgroundColor = new StyleColor(new Color32(11, 24, 39, 245));
            panel.style.borderTopWidth = 2f;
            panel.style.borderBottomWidth = 2f;
            panel.style.borderLeftWidth = 2f;
            panel.style.borderRightWidth = 2f;
            panel.style.borderTopColor = new StyleColor(GoldLineColor);
            panel.style.borderBottomColor = new StyleColor(GoldLineColor);
            panel.style.borderLeftColor = new StyleColor(GoldLineColor);
            panel.style.borderRightColor = new StyleColor(GoldLineColor);

            AddOverviewText(panel, "POST-GAME OVERVIEW", 16f, GoldLineColor, true, 0f);
            AddOverviewText(panel, "YOUR PERFORMANCE", 11f, new Color32(154, 171, 186, 255), true, 12f);

            Player localPlayer = MHLGameApi.Players != null
                ? MHLGameApi.Players.GetLocalPlayer()
                : null;
            bool localPlayerWon = localPlayer != null && localPlayer.Team == winner;
            AddOverviewText(panel, localPlayerWon ? "VICTORY" : "MATCH COMPLETE",
                24f, localPlayerWon ? (Color)new Color32(241, 206, 123, 255) : Color.white, true, 8f);

            GameManager gameManager = MHLGameApi.GameManager;
            if (gameManager != null)
                AddOverviewText(panel,
                    "FINAL SCORE   BLUE " + gameManager.BlueScore + " - " + gameManager.RedScore + " RED",
                    12f, Color.white, true, 8f);

            var statsContainer = new UITK.ScrollView
            {
                name = "MHL_PostGameStats",
                verticalScrollerVisibility = UITK.ScrollerVisibility.Auto,
                horizontalScrollerVisibility = UITK.ScrollerVisibility.Hidden,
            };
            statsContainer.pickingMode = PickingMode.Position;
            statsContainer.style.flexGrow = 1;
            statsContainer.style.minHeight = 0;
            statsContainer.style.marginTop = 10f;
            panel.Add(statsContainer);

            string steamId = MHLWebsiteLauncher.GetCurrentSteamId();
            MHLGameStatsPostGameSummary stats = MHLGameStatsTracker.GetPostGameSummary(steamId);
            if (stats.StatValues.Count > 0)
            {
                bool hasEstimatedXp = false;
                if (stats.StatXpEligible)
                {
                    foreach (KeyValuePair<string, string> stat in PostGameStatLabels)
                    {
                        if (stats.StatValues.ContainsKey(stat.Key)
                            && MHLRosterData.GetStatXpRate(stat.Key) > 0
                            && !stats.StatXpValues.ContainsKey(stat.Key))
                        {
                            hasEstimatedXp = true;
                            break;
                        }
                    }
                }
                if (hasEstimatedXp)
                    AddOverviewText(statsContainer,
                        "~ indicates estimated XP because lifetime totals were unavailable.",
                        9f, new Color32(154, 171, 186, 255), false, 4f);

                foreach (KeyValuePair<string, string> stat in PostGameStatLabels)
                {
                    if (!stats.StatValues.TryGetValue(stat.Key, out double value))
                        continue;

                    int xpRate = MHLRosterData.GetStatXpRate(stat.Key);
                    bool hasExactXp = stats.StatXpValues.TryGetValue(stat.Key, out double earnedXp);
                    if (!hasExactXp)
                        earnedXp = stats.StatXpEligible ? Math.Floor(value * xpRate) : 0;
                    string estimatePrefix = stats.StatXpEligible && xpRate > 0 && !hasExactXp
                        ? "~"
                        : string.Empty;
                    AddOverviewStat(statsContainer, stat.Value,
                        FormatPostGameStatValue(stat.Key, value),
                        estimatePrefix + earnedXp.ToString("N0", CultureInfo.InvariantCulture) + " XP");
                }
            }
            else
            {
                AddOverviewText(statsContainer, "Personal game stats are unavailable on this client.",
                    12f, new Color32(154, 171, 186, 255), false, 18f);
            }

            LevelProgressSnapshot startProgress;
            if (_hasMatchStartLevelProgress)
            {
                startProgress = _matchStartLevelProgress;
            }
            else if (!TryReadLevelProgress(playerCardRenderer, out startProgress))
            {
                startProgress = new LevelProgressSnapshot
                {
                    Level = 1,
                    Xp = 0,
                    XpIntoLevel = 0,
                    Tier = "blue-gold",
                    BadgeImage = string.Empty,
                };
            }
            _overviewStartLevelProgress = startProgress;
            AddOverviewLevelProgress(panel, playerCardRenderer, startProgress);

            _overlay.Add(panel);
            _levelProgressCoroutine = StartCoroutine(RefreshPostGameLevelProgress(playerCardRenderer));
        }

        private static bool TryReadLevelProgress(
            MyMod.UI.MyModUI ui, out LevelProgressSnapshot progress)
        {
            progress = default(LevelProgressSnapshot);
            if (ui == null || !ui.TryGetLevelProgress(
                out int level, out long xp, out long xpIntoLevel,
                out string tier, out string badgeImage))
                return false;

            progress = new LevelProgressSnapshot
            {
                Level = Math.Max(1, level),
                Xp = Math.Max(0L, xp),
                XpIntoLevel = Math.Max(0L, xpIntoLevel),
                Tier = string.IsNullOrEmpty(tier) ? "blue-gold" : tier,
                BadgeImage = badgeImage ?? string.Empty,
            };
            return true;
        }

        private void AddOverviewLevelProgress(
            UITK.VisualElement panel,
            MyMod.UI.MyModUI playerCardRenderer,
            LevelProgressSnapshot progress)
        {
            var dock = new UITK.VisualElement { name = "MHL_PostGameLevelProgress" };
            dock.pickingMode = PickingMode.Ignore;
            dock.style.position = Position.Absolute;
            dock.style.left = 18f;
            dock.style.right = 18f;
            dock.style.bottom = 18f;
            dock.style.height = 86f;
            dock.style.flexDirection = FlexDirection.Row;
            dock.style.alignItems = Align.Center;
            dock.style.paddingLeft = 10f;
            dock.style.paddingRight = 10f;
            dock.style.backgroundColor = new StyleColor(new Color32(7, 17, 29, 255));
            dock.style.borderTopWidth = 1f;
            dock.style.borderBottomWidth = 1f;
            dock.style.borderLeftWidth = 1f;
            dock.style.borderRightWidth = 1f;
            dock.style.borderTopColor = new StyleColor(GoldLineColor);
            dock.style.borderBottomColor = new StyleColor(GoldLineColor);
            dock.style.borderLeftColor = new StyleColor(GoldLineColor);
            dock.style.borderRightColor = new StyleColor(GoldLineColor);

            _overviewLevelBadge = playerCardRenderer.CreateMatchIntroLevelBadge(
                progress.Level, progress.Tier, progress.BadgeImage, 48f);
            _overviewLevelBadge.style.marginRight = 12f;
            dock.Add(_overviewLevelBadge);

            var details = new UITK.VisualElement();
            details.style.flexGrow = 1;
            details.style.minWidth = 0;
            details.style.flexDirection = FlexDirection.Column;
            details.pickingMode = PickingMode.Ignore;
            dock.Add(details);

            var header = new UITK.VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.alignItems = Align.Center;
            details.Add(header);

            _overviewLevelLabel = new UITK.Label();
            _overviewLevelLabel.style.flexGrow = 1;
            _overviewLevelLabel.style.color = new StyleColor(GoldLineColor);
            _overviewLevelLabel.style.fontSize = 15f;
            _overviewLevelLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.Add(_overviewLevelLabel);

            _overviewXpViewport = new UITK.VisualElement();
            _overviewXpViewport.style.width = 154f;
            _overviewXpViewport.style.height = 20f;
            _overviewXpViewport.style.overflow = Overflow.Hidden;
            _overviewXpViewport.pickingMode = PickingMode.Ignore;
            header.Add(_overviewXpViewport);

            _overviewXpLabel = CreateXpTickerLabel();
            _overviewXpNextLabel = CreateXpTickerLabel();
            _overviewXpNextLabel.style.top = 20f;
            _overviewXpViewport.Add(_overviewXpLabel);
            _overviewXpViewport.Add(_overviewXpNextLabel);

            var track = new UITK.VisualElement();
            track.style.height = 11f;
            track.style.minHeight = 11f;
            track.style.marginTop = 7f;
            track.style.backgroundColor = new StyleColor(new Color32(30, 45, 59, 255));
            track.style.overflow = Overflow.Hidden;
            details.Add(track);

            _overviewLevelProgressFill = new UITK.VisualElement();
            _overviewLevelProgressFill.style.height = new Length(100f, LengthUnit.Percent);
            _overviewLevelProgressFill.style.backgroundColor = new StyleColor(new Color32(75, 145, 190, 255));
            track.Add(_overviewLevelProgressFill);
            SetOverviewLevelProgress(progress.Level, progress.XpIntoLevel);
            panel.Add(dock);
        }

        private static UITK.Label CreateXpTickerLabel()
        {
            var label = new UITK.Label();
            label.pickingMode = PickingMode.Ignore;
            label.style.position = Position.Absolute;
            label.style.left = 0f;
            label.style.top = 0f;
            label.style.width = new Length(100f, LengthUnit.Percent);
            label.style.height = 20f;
            label.style.color = Color.white;
            label.style.fontSize = 11f;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.unityTextAlign = TextAnchor.MiddleRight;
            return label;
        }

        private void SetOverviewLevelProgress(int level, long xpIntoLevel)
        {
            if (_overviewLevelLabel == null || _overviewXpLabel == null
                || _overviewLevelProgressFill == null)
                return;

            long progressXp = Math.Max(0L, Math.Min(10000L, xpIntoLevel));
            _overviewLevelLabel.text = "LEVEL " + Math.Max(1, level);
            _overviewXpLabel.text = FormatLevelXp(progressXp);
            if (_overviewXpNextLabel != null)
                _overviewXpNextLabel.text = _overviewXpLabel.text;
            _overviewLevelProgressFill.style.width = new Length(
                Mathf.Clamp01(progressXp / 10000f) * 100f, LengthUnit.Percent);
        }

        private static string FormatLevelXp(long xp)
        {
            return xp.ToString("N0") + " / 10,000 XP";
        }

        private static string FormatPostGameStatValue(string stat, double value)
        {
            if (stat == "timeOnIce")
            {
                int totalSeconds = Math.Max(0, (int)Math.Floor(value));
                return (totalSeconds / 60).ToString(CultureInfo.InvariantCulture)
                    + ":" + (totalSeconds % 60).ToString("00", CultureInfo.InvariantCulture);
            }
            if (stat == "distanceSkated")
                return value.ToString("0.##", CultureInfo.InvariantCulture) + " m";
            if (stat == "goalPercentage" || stat == "savePercentage")
                return value.ToString("0.0", CultureInfo.InvariantCulture) + "%";
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private void AddOverviewStat(
            UITK.VisualElement container, string labelText, string valueText, string xpText)
        {
            var row = new UITK.VisualElement();
            row.pickingMode = PickingMode.Ignore;
            row.style.height = 38f;
            row.style.minHeight = 38f;
            row.style.flexShrink = 0;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.paddingLeft = 8f;
            row.style.paddingRight = 8f;
            row.style.borderBottomWidth = 1f;
            row.style.borderBottomColor = new StyleColor(new Color32(53, 70, 85, 255));

            var label = new UITK.Label(labelText);
            label.pickingMode = PickingMode.Ignore;
            label.style.color = new StyleColor(new Color32(154, 171, 186, 255));
            label.style.flexGrow = 1;
            label.style.flexShrink = 1;
            label.style.minWidth = 0;
            label.style.fontSize = 10f;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            row.Add(label);

            var value = new UITK.Label(valueText);
            value.pickingMode = PickingMode.Ignore;
            value.style.color = Color.white;
            value.style.width = 64f;
            value.style.marginLeft = 4f;
            value.style.fontSize = 16f;
            value.style.unityFontStyleAndWeight = FontStyle.Bold;
            value.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(value);

            var xp = new UITK.Label(xpText);
            xp.pickingMode = PickingMode.Ignore;
            xp.style.width = 78f;
            xp.style.marginLeft = 8f;
            xp.style.color = new StyleColor(GoldLineColor);
            xp.style.fontSize = 12f;
            xp.style.unityFontStyleAndWeight = FontStyle.Bold;
            xp.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(xp);
            container.Add(row);
        }

        private IEnumerator RefreshPostGameLevelProgress(MyMod.UI.MyModUI ui)
        {
            yield return new WaitForSecondsRealtime(1.5f);
            if (ui == null || _overlay == null)
            {
                _levelProgressCoroutine = null;
                yield break;
            }

            bool completed = false;
            bool succeeded = false;
            ui.RefreshNativeAchievementsForPostGame(result =>
            {
                succeeded = result;
                completed = true;
            });

            float deadline = Time.unscaledTime + 18f;
            while (!completed && _overlay != null && Time.unscaledTime < deadline)
                yield return null;

            if (completed && succeeded && _overlay != null
                && TryReadLevelProgress(ui, out LevelProgressSnapshot finalProgress))
            {
                yield return AnimateLevelProgress(_overviewStartLevelProgress, finalProgress, ui);
            }

            _levelProgressCoroutine = null;
        }

        private IEnumerator AnimateLevelProgress(
            LevelProgressSnapshot start,
            LevelProgressSnapshot final,
            MyMod.UI.MyModUI ui)
        {
            if (_overviewLevelBadge == null || _overviewLevelLabel == null
                || _overviewLevelProgressFill == null || final.Xp <= start.Xp)
                yield break;

            int currentLevel = Math.Max(1, start.Level);
            long currentXp = Math.Max(0L, Math.Min(10000L, start.XpIntoLevel));
            int targetLevel = Math.Max(currentLevel, final.Level);
            long targetXp = Math.Max(0L, Math.Min(10000L, final.XpIntoLevel));

            while (currentLevel < targetLevel && _overlay != null)
            {
                yield return AnimateXpSegment(currentLevel, currentXp, 10000L, 0.55f);
                currentLevel++;
                yield return AnimateLevelBadgeUp(currentLevel, final, ui);
                currentXp = 0L;
            }

            if (_overlay != null && targetXp >= currentXp)
                yield return AnimateXpSegment(currentLevel, currentXp, targetXp, 0.8f);

            if (_overlay != null)
            {
                SetOverviewLevelProgress(targetLevel, targetXp);
                ui.SetMatchIntroLevelBadge(
                    _overviewLevelBadge, final.Level, final.Tier, final.BadgeImage, 48f);
            }
        }

        private IEnumerator AnimateXpSegment(int level, long fromXp, long toXp, float duration)
        {
            if (_overviewXpViewport == null || _overviewXpLabel == null
                || _overviewXpNextLabel == null || _overviewLevelProgressFill == null)
                yield break;

            fromXp = Math.Max(0L, Math.Min(10000L, fromXp));
            toXp = Math.Max(0L, Math.Min(10000L, toXp));
            SetOverviewLevelProgress(level, fromXp);
            _overviewXpNextLabel.text = FormatLevelXp(toXp);
            _overviewXpLabel.style.top = 0f;
            _overviewXpNextLabel.style.top = 20f;

            float startTime = Time.unscaledTime;
            while (_overlay != null && Time.unscaledTime - startTime < duration)
            {
                float progress = Mathf.Clamp01((Time.unscaledTime - startTime) / duration);
                float eased = Mathf.SmoothStep(0f, 1f, progress);
                long shownXp = (long)Math.Round(Mathf.Lerp(fromXp, toXp, eased));
                _overviewLevelProgressFill.style.width = new Length(
                    Mathf.Clamp01(shownXp / 10000f) * 100f, LengthUnit.Percent);
                _overviewXpLabel.style.top = -20f * eased;
                _overviewXpNextLabel.style.top = 20f * (1f - eased);
                yield return null;
            }

            _overviewXpLabel.text = FormatLevelXp(toXp);
            _overviewXpLabel.style.top = 0f;
            _overviewXpNextLabel.text = _overviewXpLabel.text;
            _overviewXpNextLabel.style.top = 20f;
            _overviewLevelProgressFill.style.width = new Length(
                Mathf.Clamp01(toXp / 10000f) * 100f, LengthUnit.Percent);
        }

        private IEnumerator AnimateLevelBadgeUp(
            int level,
            LevelProgressSnapshot final,
            MyMod.UI.MyModUI ui)
        {
            const float halfDuration = 0.22f;
            float startTime = Time.unscaledTime;
            while (_overlay != null && Time.unscaledTime - startTime < halfDuration)
            {
                float progress = Mathf.Clamp01((Time.unscaledTime - startTime) / halfDuration);
                float scale = Mathf.Lerp(1f, 2f, Mathf.SmoothStep(0f, 1f, progress));
                _overviewLevelBadge.style.scale = new Scale(new Vector2(scale, scale));
                yield return null;
            }

            if (_overlay == null)
                yield break;

            _overviewLevelBadge.style.scale = new Scale(new Vector2(2f, 2f));
            ui.SetMatchIntroLevelBadge(
                _overviewLevelBadge,
                level,
                final.Tier,
                level == final.Level ? final.BadgeImage : string.Empty,
                48f);
            SetOverviewLevelProgress(level, 0L);

            startTime = Time.unscaledTime;
            while (_overlay != null && Time.unscaledTime - startTime < halfDuration)
            {
                float progress = Mathf.Clamp01((Time.unscaledTime - startTime) / halfDuration);
                float scale = Mathf.Lerp(2f, 1f, Mathf.SmoothStep(0f, 1f, progress));
                _overviewLevelBadge.style.scale = new Scale(new Vector2(scale, scale));
                yield return null;
            }

            if (_overviewLevelBadge != null)
                _overviewLevelBadge.style.scale = new Scale(Vector2.one);
        }

        private static void AddOverviewText(
            UITK.VisualElement panel,
            string text,
            float fontSize,
            Color color,
            bool bold,
            float marginTop)
        {
            var label = new UITK.Label(text);
            label.pickingMode = PickingMode.Ignore;
            label.style.marginTop = marginTop;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.fontSize = fontSize;
            label.style.color = new StyleColor(color);
            label.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            panel.Add(label);
        }

        private void AddCenterLine(float height)
        {
            var line = new UITK.VisualElement();
            line.pickingMode = PickingMode.Ignore;
            line.style.position = Position.Absolute;
            line.style.left = 0;
            line.style.right = 0;
            line.style.top = height * 0.5f - 1f;
            line.style.height = 2f;
            line.style.backgroundColor = new StyleColor(GoldLineColor);
            _overlay.Add(line);
        }

        private void AddMatchCards(
            MyMod.UI.MyModUI playerCardRenderer,
            List<Player> players,
            PlayerTeam team,
            float width,
            float top,
            float maxCardHeight)
        {
            if (players.Count == 0)
                return;

            const float edgePadding = 24f;
            const float cardGap = 12f;
            float availableWidth = Mathf.Max(1f, width - edgePadding * 2f);
            float widthLimit = (availableWidth - cardGap * (players.Count - 1)) / players.Count;
            float heightLimit = maxCardHeight * 210f / 297f;
            float cardWidth = Mathf.Max(1f, Mathf.Min(280f, widthLimit, heightLimit));
            float rowWidth = players.Count * cardWidth + (players.Count - 1) * cardGap;
            float targetStartX = (width - rowWidth) * 0.5f;
            AddCards(playerCardRenderer, players, team, width, top,
                cardWidth, cardGap, targetStartX);
        }

        private void AddCards(
            MyMod.UI.MyModUI playerCardRenderer,
            List<Player> players,
            PlayerTeam team,
            float width,
            float top,
            float cardWidth,
            float cardGap,
            float targetStartX)
        {
            float startX = team == PlayerTeam.Blue ? -cardWidth - 30f : width + 30f;
            float exitX = team == PlayerTeam.Blue ? width + cardWidth + 30f : -cardWidth - 30f;

            for (int index = 0; index < players.Count; index++)
            {
                float targetX = targetStartX + index * (cardWidth + cardGap);
                var card = playerCardRenderer.CreateMatchIntroPlayerCard(players[index], cardWidth);
                card.style.left = startX;
                card.style.top = top;
                _overlay.Add(card);
                _animations.Add(new CardAnimation
                {
                    Card = card,
                    StartX = startX,
                    TargetX = targetX,
                    ExitX = exitX,
                    Delay = index * 0.07f,
                });
            }
        }

        private IEnumerator AnimateCardsIn()
        {
            const float duration = 1.25f;
            float startTime = Time.unscaledTime;
            while (Time.unscaledTime - startTime < duration + LastCardDelay())
            {
                float elapsed = Time.unscaledTime - startTime;
                foreach (CardAnimation animation in _animations)
                {
                    if (animation.Card == null)
                        continue;
                    float progress = Mathf.Clamp01((elapsed - animation.Delay) / duration);
                    float eased = 1f - Mathf.Pow(1f - progress, 3f);
                    animation.Card.style.left = Mathf.Lerp(animation.StartX, animation.TargetX, eased);
                }
                yield return null;
            }

            foreach (CardAnimation animation in _animations)
                if (animation.Card != null)
                    animation.Card.style.left = animation.TargetX;
        }

        private IEnumerator AnimateCardsOut()
        {
            const float duration = 1.25f;
            float startTime = Time.unscaledTime;
            while (Time.unscaledTime - startTime < duration + LastCardDelay())
            {
                float elapsed = Time.unscaledTime - startTime;
                foreach (CardAnimation animation in _animations)
                {
                    if (animation.Card == null)
                        continue;
                    float progress = Mathf.Clamp01((elapsed - animation.Delay) / duration);
                    float eased = progress * progress;
                    animation.Card.style.left = Mathf.Lerp(animation.TargetX, animation.ExitX, eased);
                }
                yield return null;
            }

            foreach (CardAnimation animation in _animations)
                if (animation.Card != null)
                    animation.Card.style.left = animation.ExitX;
        }

        private float LastCardDelay()
        {
            float lastDelay = 0f;
            foreach (CardAnimation animation in _animations)
                lastDelay = Mathf.Max(lastDelay, animation.Delay);
            return lastDelay;
        }

        private float GetIntroPauseDuration()
        {
            const float totalSequenceDuration = 8f;
            const float cardTransitionDuration = 1.25f;
            return Mathf.Max(0f, totalSequenceDuration
                - 2f * (cardTransitionDuration + LastCardDelay()));
        }

        private void FinishSequence()
        {
            StopLevelProgressAnimation();
            _overlay?.RemoveFromHierarchy();
            _overlay = null;
            _animations.Clear();
            _sequenceCoroutine = null;
        }

        private void StopSequence()
        {
            if (_sequenceCoroutine != null)
            {
                StopCoroutine(_sequenceCoroutine);
                _sequenceCoroutine = null;
            }
            StopLevelProgressAnimation();
            _overlay?.RemoveFromHierarchy();
            _overlay = null;
            _animations.Clear();
        }

        private void StopLevelProgressAnimation()
        {
            if (_levelProgressCoroutine != null)
            {
                StopCoroutine(_levelProgressCoroutine);
                _levelProgressCoroutine = null;
            }

            _overviewLevelBadge = null;
            _overviewLevelLabel = null;
            _overviewXpViewport = null;
            _overviewXpLabel = null;
            _overviewXpNextLabel = null;
            _overviewLevelProgressFill = null;
        }

        private void OnDestroy()
        {
            StopSequence();
            if (Instance == this)
                Instance = null;
        }
    }
}
