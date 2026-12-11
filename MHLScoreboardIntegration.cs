using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;

namespace TinyBarnMHL
{
    [HarmonyPatch(typeof(UIScoreboard), "Initialize")]
    internal static class MHLScoreboardInitializePatch
    {
        private static void Postfix(UIScoreboard __instance)
        {
            MHLScoreboardIntegration.Refresh(__instance);
        }
    }

    [HarmonyPatch]
    internal static class MHLScoreboardPlayerRowsUpdatePatch
    {
        [HarmonyTargetMethod]
        private static MethodBase TargetMethod()
        {
            FieldInfo playerRows = MHLScoreboardIntegration.GetPlayerRowsField();
            return playerRows != null
                ? AccessTools.Method(playerRows.FieldType, "Update", new[] { typeof(Player) })
                : null;
        }

        private static void Postfix(object __instance, Player key)
        {
            MHLScoreboardIntegration.RefreshPlayerRows(__instance, key);
        }
    }

    [HarmonyPatch]
    internal static class MHLScoreboardPlayerRowsUpdateAllPatch
    {
        [HarmonyTargetMethod]
        private static MethodBase TargetMethod()
        {
            FieldInfo playerRows = MHLScoreboardIntegration.GetPlayerRowsField();
            return playerRows != null
                ? AccessTools.Method(playerRows.FieldType, "UpdateAll")
                : null;
        }

        private static void Postfix(object __instance)
        {
            MHLScoreboardIntegration.RefreshPlayerRows(__instance);
        }
    }

    [HarmonyPatch(typeof(UIScoreboard), "GetEntry")]
    internal static class MHLScoreboardBaseEntryPatch
    {
        private static void Postfix(Player __0, object __result)
        {
            MHLScoreboardIntegration.UpdateBasePlayerDetails(__0, __result);
        }
    }

    [HarmonyPatch(typeof(UIScoreboard), "Render")]
    internal static class MHLScoreboardRenderPatch
    {
        private static void Postfix(UIScoreboard __instance)
        {
            MHLScoreboardIntegration.RefreshIfNeeded(__instance);
        }
    }

    internal static class MHLScoreboardIntegration
    {
        private sealed class PlayerRowState
        {
            internal VisualElement Host;
            internal VisualElement Container;
            internal VisualElement Row;
            internal PlayerTeam Team;
            internal Label Name;
            internal Label Position;
            internal Label Status;
            internal Label Mmr;
            internal Label Goals;
            internal Label Assists;
            internal Label Points;
            internal Label Ping;
            internal Label Saves;
            internal Label GoalsAgainst;
            internal Label SavePercentage;
            internal Label Shots;
            internal Label Value;
            internal Image AvatarImage;
            internal string PhotoPath;
            internal bool ClientComponentsLoaded;
        }

        private sealed class ScoreboardRootState
        {
            internal StyleBackground BackgroundImage;
            internal StyleColor BackgroundColor;
            internal StyleFloat BorderTopWidth;
            internal StyleFloat BorderBottomWidth;
            internal StyleFloat BorderLeftWidth;
            internal StyleFloat BorderRightWidth;
            internal StyleLength PaddingLeft;
            internal StyleLength PaddingRight;
            internal StyleLength PaddingTop;
            internal StyleLength PaddingBottom;
            internal StyleEnum<FlexDirection> FlexDirection;
            internal StyleEnum<Align> AlignItems;
            internal StyleEnum<Justify> JustifyContent;
            internal StyleEnum<Overflow> Overflow;
            internal readonly Dictionary<VisualElement, StyleEnum<DisplayStyle>> ChildDisplays =
                new Dictionary<VisualElement, StyleEnum<DisplayStyle>>();
        }

        private const string BoardRootName = "MHL_CustomScoreboard";
        private const string BoardTitleName = "MHL_CustomScoreboard_Title";
        private const string BoardScrollName = "MHL_CustomScoreboard_Scroll";
        private const string BlueColumnsName = "MHL_BlueColumns";
        private const string RedColumnsName = "MHL_RedColumns";
        private const string BlueSectionName = "MHL_BlueSection";
        private const string RedSectionName = "MHL_RedSection";
        private const string OtherSectionName = "MHL_OtherSection";
        private const string EmptyPlayerRowName = "MHL_EmptyPlayerRow";
        private const string BlueBudgetName = "MHL_BlueIceCap";
        private const string RedBudgetName = "MHL_RedIceCap";
        private const string BlueScoreValueName = "MHL_BlueScoreValue";
        private const string RedScoreValueName = "MHL_RedScoreValue";
        private const float PlayerRefreshInterval = 1f;
        private const float DuplicatePlayerLogInterval = 5f;
        private const string WebsiteOrigin = "https://mhlwebsite.rtstudios.uk";
        private const float PlayerAvatarSize = 30f;
        private const float PlayerNameFontSize = 17f;
        private const float LeaderboardTextScale = 0.82f;
        private const int MaxPlayerNameCharacters = 14;

        private static readonly Color PanelBackground = new Color32(11, 24, 39, 230);
        private static readonly Color PanelBorder = new Color32(150, 178, 204, 46);
        private static readonly Color HeaderBackground = new Color32(8, 19, 32, 255);
        private static readonly Color RowBackground = new Color32(11, 24, 39, 245);
        private static readonly Color RowAlternateBackground = new Color32(20, 40, 61, 245);
        private static readonly Color Accent = new Color32(216, 177, 93, 255);
        private static readonly Color BlueAccent = new Color32(67, 133, 255, 255);
        private static readonly Color RedAccent = new Color32(200, 16, 46, 255);
        private static readonly Color TextPrimary = new Color32(241, 245, 248, 255);
        private static readonly Color TextMuted = new Color32(154, 171, 186, 255);
        private static readonly Color StatHighlight = new Color32(241, 206, 123, 255);
        private static readonly Color OverCap = new Color32(200, 16, 46, 255);

        private const float ValueColumnWidth = 100;
        private const float StatusColumnWidth = 76;
        private const float MmrColumnWidth = 74;
        private const float GoalColumnWidth = 45;
        private const float AssistColumnWidth = 45;
        private const float PointsColumnWidth = 52;
        private const float PingColumnWidth = 60;
        private const float SavesColumnWidth = 52;
        private const float GoalsAgainstColumnWidth = 45;
        private const float SaveColumnWidth = 67;
        private const float ShotsColumnWidth = 56;

        private const BindingFlags InstanceFieldFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        private static readonly FieldInfo ScoreboardField =
            FindField(typeof(UIScoreboard), "scoreboard");
        private static readonly FieldInfo PlayerRowsField =
            FindField(typeof(UIScoreboard), "playerRows");
        private static readonly MethodInfo BaseGetEntryMethod =
            AccessTools.Method(typeof(UIScoreboard), "GetEntry", new[] { typeof(Player) });
        private static readonly PropertyInfo BaseEntryNameProperty = GetBaseEntryProperty("Name");
        private static readonly PropertyInfo BaseEntryPositionProperty = GetBaseEntryProperty("Position");
        private static readonly PropertyInfo BaseEntryMmrProperty = GetBaseEntryProperty("Mmr");
        private static readonly PropertyInfo BaseEntryMmrChangeProperty = GetBaseEntryProperty("MmrChange");
        private static readonly PropertyInfo BaseEntryGoalsProperty = GetBaseEntryProperty("Goals");
        private static readonly PropertyInfo BaseEntryAssistsProperty = GetBaseEntryProperty("Assists");
        private static readonly PropertyInfo BaseEntryShotsProperty = GetBaseEntryProperty("ShotsOnGoal");
        private static readonly PropertyInfo BaseEntrySavesProperty = GetBaseEntryProperty("Saves");
        private static readonly PropertyInfo BaseEntryGoalsAgainstProperty = GetBaseEntryProperty("GoalsAgainst");
        private static readonly PropertyInfo BaseEntryPingProperty = GetBaseEntryProperty("Ping");
        private static readonly PropertyInfo BaseEntrySupporterLevelProperty = GetBaseEntryProperty("SupporterLevel");
        private static readonly PropertyInfo BaseEntryAdminLevelProperty = GetBaseEntryProperty("AdminLevel");
        private static readonly PropertyInfo BaseEntryMutedProperty = GetBaseEntryProperty("IsMuted");
        private static readonly Dictionary<UIScoreboard, float> NextRefreshTimes =
            new Dictionary<UIScoreboard, float>();
        private static readonly Dictionary<Player, PlayerRowState> PlayerRowStates =
            new Dictionary<Player, PlayerRowState>();
        private static float _nextPlayerRowsRefreshTime;
        private static readonly Dictionary<VisualElement, ScoreboardRootState> RootStates =
            new Dictionary<VisualElement, ScoreboardRootState>();
        private static readonly Dictionary<string, Texture2D> PlayerProfilePhotos =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static readonly HashSet<string> PendingPlayerProfilePhotos =
            new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> FailedPlayerProfilePhotos =
            new HashSet<string>(StringComparer.Ordinal);
        private static bool _warnedMissingRoot;
        private static bool _warnedMissingBaseEntryProperties;
        private static bool _warnedMissingProfilePhotoOwner;
        private static float _nextDuplicatePlayerLogTime;
        private static bool _remoteMhlServerDetected;
        private static MHLIceCapSync _profilePhotoRequestOwner;
        private static VisualElement _playerBannerPreview;
        private static VisualElement _playerBannerPreviewHost;
        private static VisualElement _playerContextMenu;
        private static VisualElement _playerContextMenuHost;
        private static StyleEnum<Overflow> _playerContextMenuOriginalOverflow;
        private static bool _playerContextMenuOverflowSaved;
        private static EventCallback<PointerDownEvent> _contextMenuOutsidePointerDownCallback;
        private static string _hoveredPlayerSteamId;
        private static IVisualElementScheduledItem _playerBannerHideSchedule;
        private static StyleEnum<Overflow> _playerBannerHostOriginalOverflow;
        private static bool _playerBannerHostOverflowSaved;
        private static bool _warnedMissingBannerRenderer;

        internal static FieldInfo GetPlayerRowsField()
        {
            return PlayerRowsField;
        }

        internal static void RefreshAll(bool force = false)
        {
            if (!MHLIceCapSync.IsLeaderboardRefreshPhase())
                return;

            UIScoreboard[] scoreboards = UnityEngine.Object.FindObjectsByType<UIScoreboard>(
                FindObjectsInactive.Include);
            float now = Time.unscaledTime;
            foreach (UIScoreboard scoreboard in scoreboards)
            {
                if (scoreboard != null
                    && (force
                        || !NextRefreshTimes.TryGetValue(scoreboard, out float nextRefresh)
                        || nextRefresh <= now))
                {
                    NextRefreshTimes[scoreboard] = force ? 0f : now;
                }
            }
        }

        internal static void Refresh(UIScoreboard scoreboard)
        {
            Refresh(scoreboard, true);
        }

        internal static void SetRemoteMhlServerDetected(bool detected)
        {
            if (_remoteMhlServerDetected == detected)
                return;

            _remoteMhlServerDetected = detected;
            UIScoreboard[] scoreboards = UnityEngine.Object.FindObjectsByType<UIScoreboard>(
                FindObjectsInactive.Include);
            foreach (UIScoreboard scoreboard in scoreboards)
                if (scoreboard != null)
                    Refresh(scoreboard, true);
        }

        internal static void RefreshIfNeeded(UIScoreboard scoreboard)
        {
            Refresh(scoreboard, false);
        }

        private static void Refresh(UIScoreboard scoreboard, bool force)
        {
            if (scoreboard == null)
                return;

            if (!MyMod.UI.MyModUISettings.CustomLeaderboardEnabled || !IsMhlServerSession())
            {
                HidePlayerBannerPreview();
                RestoreNativeBoard(GetScoreboardRoot(scoreboard));
                PlayerRowStates.Clear();
                return;
            }

            float now = Time.unscaledTime;
            if (!force
                && NextRefreshTimes.TryGetValue(scoreboard, out float nextRefresh)
                && now < nextRefresh)
            {
                return;
            }

            bool canRefreshPlayerData = MHLIceCapSync.IsLeaderboardRefreshPhase();
            NextRefreshTimes[scoreboard] = now + PlayerRefreshInterval;
            VisualElement root = GetScoreboardRoot(scoreboard);
            if (root == null)
            {
                if (!_warnedMissingRoot)
                {
                    Debug.LogError("[MHL] Could not find the game's scoreboard root; the custom leaderboard was not created.");
                    _warnedMissingRoot = true;
                }
                return;
            }

            bool useBackground = MyMod.UI.MyModUISettings.ScoreboardBackgroundEnabled;
            VisualElement board = root.Q<VisualElement>(BoardRootName);
            if (board == null || canRefreshPlayerData)
                board = EnsureBoard(root, useBackground);

            ScrollView scroll = board.Q<ScrollView>(BoardScrollName);
            if (scroll == null)
                return;

            List<Player> players = MHLGameApi.Players.GetPlayers();
            if (IsActiveNetworkSession() && players.Count == 0)
                return;

            if (!canRefreshPlayerData)
            {
                if (scroll.contentContainer.childCount == 0)
                    BuildPlayerRows(root, scroll, useBackground, false, players);
                return;
            }

            Vector2 previousScrollOffset = scroll.scrollOffset;
            HidePlayerBannerPreview();
            BuildPlayerRows(root, scroll, useBackground, true, players);
            scroll.scrollOffset = previousScrollOffset;
        }

        private static void BuildPlayerRows(
            VisualElement root, ScrollView scroll, bool useBackground, bool includeMhlComponents,
            List<Player> currentPlayers)
        {
            PlayerRowStates.Clear();
            scroll.contentContainer.Clear();

            List<Player> bluePlayers = new List<Player>();
            List<Player> redPlayers = new List<Player>();
            List<Player> otherPlayers = new List<Player>();
            List<Player> players = GetUniquePlayers(
                currentPlayers, out int duplicateCount);
            if (duplicateCount > 0 && Time.unscaledTime >= _nextDuplicatePlayerLogTime)
            {
                _nextDuplicatePlayerLogTime = Time.unscaledTime + DuplicatePlayerLogInterval;
                Debug.LogWarning("[MHL] Removed " + duplicateCount
                    + " duplicate player object(s) from the custom leaderboard.");
            }

            foreach (Player player in players)
            {
                if (player.Team == PlayerTeam.Blue)
                    bluePlayers.Add(player);
                else if (player.Team == PlayerTeam.Red)
                    redPlayers.Add(player);
                else
                    otherPlayers.Add(player);
            }

            bluePlayers.Sort(ComparePlayers);
            redPlayers.Sort(ComparePlayers);
            otherPlayers.Sort(ComparePlayers);

            bool clientFeaturesEnabled = MyMod.UI.MyModUISettings.MhlClientFeaturesEnabled;
            bool networkSessionActive = includeMhlComponents && IsActiveNetworkSession();
            AddTeamSection(root, scroll.contentContainer, PlayerTeam.Blue, bluePlayers,
                clientFeaturesEnabled, networkSessionActive, useBackground, includeMhlComponents);
            AddTeamSection(root, scroll.contentContainer, PlayerTeam.Red, redPlayers,
                clientFeaturesEnabled, networkSessionActive, useBackground, includeMhlComponents);
            if (otherPlayers.Count > 0)
                AddOtherPlayersSection(
                    root, scroll.contentContainer, otherPlayers, clientFeaturesEnabled,
                    useBackground, includeMhlComponents);

            UpdateBaseTeamScores();
        }

        private static List<Player> GetUniquePlayers(
            List<Player> source, out int duplicateCount)
        {
            duplicateCount = 0;
            var uniquePlayers = new List<Player>(source.Count);

            foreach (Player player in source)
            {
                if (player == null)
                    continue;

                bool duplicate = false;
                foreach (Player uniquePlayer in uniquePlayers)
                {
                    if (AreSamePlayerIdentity(player, uniquePlayer))
                    {
                        duplicate = true;
                        break;
                    }
                }
                if (duplicate)
                {
                    duplicateCount++;
                    continue;
                }

                uniquePlayers.Add(player);
            }

            return uniquePlayers;
        }

        private static bool AreSamePlayerIdentity(Player first, Player second)
        {
            string firstSteamId = first.SteamId != null ? first.SteamId.Trim() : string.Empty;
            string secondSteamId = second.SteamId != null ? second.SteamId.Trim() : string.Empty;
            if (firstSteamId.Length > 0 && secondSteamId.Length > 0)
                return string.Equals(firstSteamId, secondSteamId, StringComparison.OrdinalIgnoreCase);

            string firstFallbackIdentity = CreateFallbackPlayerIdentity(first);
            string secondFallbackIdentity = CreateFallbackPlayerIdentity(second);
            return firstFallbackIdentity.Length > 0
                && string.Equals(firstFallbackIdentity, secondFallbackIdentity, StringComparison.OrdinalIgnoreCase);
        }

        private static string CreateFallbackPlayerIdentity(Player player)
        {
            string username = player.Username != null ? player.Username.Trim() : string.Empty;
            if (username.Length == 0)
                return string.Empty;

            return player.OwnerClientId.ToString(CultureInfo.InvariantCulture) + ":" + username;
        }

        internal static void RefreshPlayerRows(object playerRows, Player player)
        {
            RefreshMatchingScoreboards(playerRows);
        }

        internal static void UpdateBasePlayerDetails(Player player, object entry)
        {
            if (!IsMhlServerSession() || player == null || entry == null)
            {
                return;
            }

            if (!PlayerRowStates.TryGetValue(player, out PlayerRowState row))
            {
                foreach (Player existingPlayer in PlayerRowStates.Keys)
                {
                    if (AreSamePlayerIdentity(player, existingPlayer))
                        return;
                }

                AddBasePlayerRow(player);
            }
            if (!PlayerRowStates.TryGetValue(player, out row))
                return;

            if (row.Team != player.Team)
            {
                row.Row.RemoveFromHierarchy();
                PlayerRowStates.Remove(player);
                AddBasePlayerRow(player);
                if (!PlayerRowStates.TryGetValue(player, out row))
                    return;
            }

            if (BaseEntryNameProperty == null || BaseEntryPositionProperty == null
                || BaseEntryMmrProperty == null || BaseEntryMmrChangeProperty == null
                || BaseEntryGoalsProperty == null || BaseEntryAssistsProperty == null
                || BaseEntryShotsProperty == null || BaseEntrySavesProperty == null
                || BaseEntryGoalsAgainstProperty == null || BaseEntryPingProperty == null)
            {
                if (!_warnedMissingBaseEntryProperties)
                {
                    Debug.LogError("[MHL] The base scoreboard entry API changed; custom leaderboard details will not stay synchronized.");
                    _warnedMissingBaseEntryProperties = true;
                }
                return;
            }

            string displayName = BaseEntryNameProperty.GetValue(entry, null) as string;
            SetPlayerName(row.Name, player.Number, displayName);

            string position = BaseEntryPositionProperty.GetValue(entry, null) as string;
            row.Position.text = string.IsNullOrWhiteSpace(position) ? "—" : position.Trim();

            int? mmr = ReadNullableInt(BaseEntryMmrProperty, entry);
            int? mmrChange = ReadNullableInt(BaseEntryMmrChangeProperty, entry);
            row.Mmr.text = FormatMmr(mmr, mmrChange);

            int goals = ReadInt(BaseEntryGoalsProperty, entry);
            int assists = ReadInt(BaseEntryAssistsProperty, entry);
            int saves = ReadInt(BaseEntrySavesProperty, entry);
            int goalsAgainst = ReadInt(BaseEntryGoalsAgainstProperty, entry);
            row.Goals.text = goals.ToString(CultureInfo.InvariantCulture);
            row.Assists.text = assists.ToString(CultureInfo.InvariantCulture);
            row.Points.text = (goals + assists).ToString(CultureInfo.InvariantCulture);
            row.Ping.text = FormatNullableLong(ReadNullableLong(BaseEntryPingProperty, entry));
            row.Saves.text = saves.ToString(CultureInfo.InvariantCulture);
            row.GoalsAgainst.text = goalsAgainst.ToString(CultureInfo.InvariantCulture);
            row.SavePercentage.text = FormatSavePercentage(saves, goalsAgainst);
            row.Shots.text = ReadInt(BaseEntryShotsProperty, entry)
                .ToString(CultureInfo.InvariantCulture);

            if (BaseEntrySupporterLevelProperty != null
                && BaseEntryAdminLevelProperty != null
                && BaseEntryMutedProperty != null)
            {
                row.Status.text = FormatPlayerStatus(
                    ReadInt(BaseEntrySupporterLevelProperty, entry),
                    ReadInt(BaseEntryAdminLevelProperty, entry),
                    ReadBool(BaseEntryMutedProperty, entry));
                row.Status.tooltip = row.Status.text;
            }

            UpdateClientPlayerComponents(player, row);
        }

        private static void UpdateClientPlayerComponents(Player player, PlayerRowState row)
        {
            if (row.ClientComponentsLoaded || !MHLRosterData.IsAvailable)
                return;

            row.ClientComponentsLoaded = true;
            if (row.Value != null)
                row.Value.text = GetPlayerValue(player);

            if (row.AvatarImage == null)
            {
                row.Row.Q<VisualElement>("MHL_PlayerAvatarPlaceholder")?.RemoveFromHierarchy();
                row.AvatarImage = AddPlayerAvatar(row.Row, player);
            }

            row.PhotoPath = GetPlayerPhotoPath(player);
            if (!string.IsNullOrEmpty(row.PhotoPath)
                && PlayerProfilePhotos.TryGetValue(row.PhotoPath, out Texture2D texture)
                && texture != null)
            {
                row.AvatarImage.image = texture;
            }
        }

        internal static void UpdateBaseTeamScores()
        {
            GameManager gameManager = MHLGameApi.GameManager;
            if (gameManager == null)
                return;

            UIScoreboard[] scoreboards = UnityEngine.Object.FindObjectsByType<UIScoreboard>(
                FindObjectsInactive.Include);
            foreach (UIScoreboard scoreboard in scoreboards)
            {
                VisualElement root = GetScoreboardRoot(scoreboard);
                Label blueScore = root != null ? root.Q<Label>(BlueScoreValueName) : null;
                Label redScore = root != null ? root.Q<Label>(RedScoreValueName) : null;
                if (blueScore != null)
                    blueScore.text = gameManager.BlueScore.ToString(CultureInfo.InvariantCulture);
                if (redScore != null)
                    redScore.text = gameManager.RedScore.ToString(CultureInfo.InvariantCulture);
            }
        }

        private static void AddBasePlayerRow(Player player)
        {
            UIScoreboard[] scoreboards = UnityEngine.Object.FindObjectsByType<UIScoreboard>(
                FindObjectsInactive.Include);
            foreach (UIScoreboard scoreboard in scoreboards)
            {
                if (scoreboard == null)
                    continue;

                VisualElement root = GetScoreboardRoot(scoreboard);
                VisualElement board = root != null ? root.Q<VisualElement>(BoardRootName) : null;
                ScrollView scroll = board != null ? board.Q<ScrollView>(BoardScrollName) : null;
                if (scroll == null)
                    continue;

                if (player.Team != PlayerTeam.Blue && player.Team != PlayerTeam.Red)
                {
                    if (board.Q<VisualElement>(OtherSectionName) == null)
                    {
                        AddOtherPlayersSection(root, scroll.contentContainer,
                            new List<Player> { player },
                            MyMod.UI.MyModUISettings.MhlClientFeaturesEnabled,
                            MyMod.UI.MyModUISettings.ScoreboardBackgroundEnabled, false, false);
                    }
                    else
                    {
                        AddRowToSection(root, board.Q<VisualElement>(OtherSectionName),
                            player, Color.clear);
                    }
                    continue;
                }

                string sectionName = player.Team == PlayerTeam.Blue
                    ? BlueSectionName
                    : RedSectionName;
                VisualElement section = board.Q<VisualElement>(sectionName);
                if (section != null)
                    AddRowToSection(root, section, player,
                        player.Team == PlayerTeam.Blue ? BlueAccent : RedAccent);
            }
        }

        private static void AddRowToSection(
            VisualElement root, VisualElement section, Player player, Color backgroundTint)
        {
            section.Q<VisualElement>(EmptyPlayerRowName)?.RemoveFromHierarchy();
            AddPlayerRow(root, section, player,
                MyMod.UI.MyModUISettings.MhlClientFeaturesEnabled,
                MyMod.UI.MyModUISettings.ScoreboardBackgroundEnabled,
                section.childCount, backgroundTint, false, false);
        }

        private static PropertyInfo GetBaseEntryProperty(string name)
        {
            return BaseGetEntryMethod == null
                ? null
                : BaseGetEntryMethod.ReturnType.GetProperty(
                    name, BindingFlags.Instance | BindingFlags.Public);
        }

        private static int ReadInt(PropertyInfo property, object entry)
        {
            object value = property.GetValue(entry, null);
            return value is int number ? number : 0;
        }

        private static int? ReadNullableInt(PropertyInfo property, object entry)
        {
            object value = property.GetValue(entry, null);
            return value is int number ? number : (int?)null;
        }

        private static long? ReadNullableLong(PropertyInfo property, object entry)
        {
            object value = property.GetValue(entry, null);
            return value is long number ? number : (long?)null;
        }

        private static bool ReadBool(PropertyInfo property, object entry)
        {
            object value = property.GetValue(entry, null);
            return value is bool flag && flag;
        }

        private static string FormatMmr(int? mmr, int? change)
        {
            if (!mmr.HasValue)
                return "—";

            string value = mmr.Value.ToString(CultureInfo.InvariantCulture);
            if (!change.HasValue || change.Value == 0)
                return value;

            string prefix = change.Value > 0 ? "+" : string.Empty;
            return value + " (" + prefix
                + change.Value.ToString(CultureInfo.InvariantCulture) + ")";
        }

        private static string FormatNullableLong(long? value)
        {
            return value.HasValue
                ? value.Value.ToString(CultureInfo.InvariantCulture)
                : "—";
        }

        private static string FormatPlayerStatus(int supporterLevel, int adminLevel, bool muted)
        {
            string status = string.Empty;
            if (adminLevel > 0)
                status = "ADMIN " + adminLevel.ToString(CultureInfo.InvariantCulture);
            if (supporterLevel > 0)
                status += (status.Length > 0 ? " | " : string.Empty)
                    + "SUP " + supporterLevel.ToString(CultureInfo.InvariantCulture);
            if (muted)
                status += (status.Length > 0 ? " | " : string.Empty) + "MUTED";
            return status.Length > 0 ? status : "—";
        }

        private static string FormatSavePercentage(int saves, int goalsAgainst)
        {
            long shotsAgainst = (long)saves + goalsAgainst;
            return shotsAgainst > 0
                ? (saves * 100d / shotsAgainst).ToString("F1", CultureInfo.InvariantCulture) + "%"
                : "—";
        }

        internal static void RefreshPlayerRows(object playerRows)
        {
            RefreshMatchingScoreboards(playerRows);
        }

        internal static bool IsActiveNetworkSession()
        {
            var networkManager = Unity.Netcode.NetworkManager.Singleton;
            return networkManager != null
                && networkManager.IsListening
                && (networkManager.IsServer || networkManager.IsConnectedClient);
        }

        private static bool IsMhlServerSession()
        {
            var networkManager = Unity.Netcode.NetworkManager.Singleton;
            return networkManager != null
                && networkManager.IsListening
                && (networkManager.IsServer
                    || (networkManager.IsConnectedClient && _remoteMhlServerDetected));
        }

        internal static void RemoveAllBudgetRows()
        {
            RefreshAll();
        }

        private static void RefreshMatchingScoreboards(object playerRows)
        {
            if (!IsMhlServerSession() || playerRows == null || PlayerRowsField == null)
                return;

            if (Time.unscaledTime < _nextPlayerRowsRefreshTime)
                return;
            _nextPlayerRowsRefreshTime = Time.unscaledTime + PlayerRefreshInterval;
            bool canRefreshPlayerData = MHLIceCapSync.IsLeaderboardRefreshPhase();

            UIScoreboard[] scoreboards = UnityEngine.Object.FindObjectsByType<UIScoreboard>(
                FindObjectsInactive.Include);
            foreach (UIScoreboard scoreboard in scoreboards)
            {
                if (scoreboard != null
                    && ReferenceEquals(PlayerRowsField.GetValue(scoreboard), playerRows))
                {
                    if (canRefreshPlayerData)
                        Refresh(scoreboard, false);
                    else
                        RemoveStaleBasePlayerRows(GetScoreboardRoot(scoreboard));
                }
            }
        }

        private static void RemoveStaleBasePlayerRows(VisualElement root)
        {
            if (root == null)
                return;

            List<Player> players = MHLGameApi.Players.GetPlayers();
            var activePlayers = new HashSet<Player>();
            foreach (Player player in players)
                if (player != null)
                    activePlayers.Add(player);

            var removedPlayers = new List<Player>();
            foreach (KeyValuePair<Player, PlayerRowState> entry in PlayerRowStates)
            {
                if (entry.Value.Host == root && !activePlayers.Contains(entry.Key))
                {
                    if (entry.Value.Row != null)
                        entry.Value.Row.RemoveFromHierarchy();
                    removedPlayers.Add(entry.Key);
                }
            }

            foreach (Player player in removedPlayers)
                PlayerRowStates.Remove(player);
        }

        private static FieldInfo FindField(Type type, string name)
        {
            while (type != null)
            {
                FieldInfo field = type.GetField(name, InstanceFieldFlags);
                if (field != null)
                    return field;
                type = type.BaseType;
            }

            return null;
        }

        private static VisualElement GetScoreboardRoot(UIScoreboard scoreboard)
        {
            if (ScoreboardField == null)
                return null;
            return ScoreboardField.GetValue(scoreboard) as VisualElement;
        }

        private static VisualElement EnsureBoard(VisualElement root, bool useBackground)
        {
            ScoreboardRootState rootState = GetOrCreateRootState(root);
            VisualElement board = root.Q<VisualElement>(BoardRootName);
            if (board == null)
            {
                board = new VisualElement { name = BoardRootName };
                root.Add(board);
                var title = new Label(GetLeaderboardTitle()) { name = BoardTitleName };
                title.style.color = new StyleColor(Accent);
                title.style.fontSize = ScaleLeaderboardTextSize(15);
                title.style.unityFontStyleAndWeight = FontStyle.Bold;
                title.style.letterSpacing = 1;
                title.style.paddingLeft = 14;
                title.style.paddingTop = 11;
                title.style.paddingBottom = 9;
                board.Add(title);

                var scroll = new ScrollView { name = BoardScrollName };
                board.Add(scroll);
            }

            for (int i = 0; i < root.hierarchy.childCount; i++)
            {
                VisualElement child = root.hierarchy.ElementAt(i);
                if (child != board && child != _playerBannerPreview)
                {
                    if (!rootState.ChildDisplays.ContainsKey(child))
                        rootState.ChildDisplays[child] = child.style.display;
                    child.style.display = DisplayStyle.None;
                }
            }

            root.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            root.style.backgroundColor = new StyleColor(Color.clear);
            root.style.borderTopWidth = 0;
            root.style.borderBottomWidth = 0;
            root.style.borderLeftWidth = 0;
            root.style.borderRightWidth = 0;
            root.style.paddingLeft = 0;
            root.style.paddingRight = 0;
            root.style.paddingTop = 0;
            root.style.paddingBottom = 0;
            root.style.flexDirection = FlexDirection.Column;
            root.style.alignItems = Align.Center;
            root.style.justifyContent = Justify.Center;
            root.style.overflow = Overflow.Hidden;
            if (_playerBannerPreviewHost == root && _playerBannerPreview != null)
                root.style.overflow = Overflow.Visible;

            board.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            board.style.backgroundColor = useBackground
                ? new StyleColor(PanelBackground)
                : new StyleColor(Color.clear);
            board.style.borderTopWidth = 2;
            board.style.borderBottomWidth = 1;
            board.style.borderLeftWidth = 1;
            board.style.borderRightWidth = 1;
            board.style.borderTopColor = new StyleColor(Accent);
            board.style.borderBottomColor = new StyleColor(PanelBorder);
            board.style.borderLeftColor = new StyleColor(PanelBorder);
            board.style.borderRightColor = new StyleColor(PanelBorder);
            board.style.borderTopLeftRadius = 0;
            board.style.borderTopRightRadius = 0;
            board.style.borderBottomLeftRadius = 0;
            board.style.borderBottomRightRadius = 0;
            board.style.width = new Length(96, LengthUnit.Percent);
            board.style.minWidth = 0;
            board.style.maxWidth = 1000;
            board.style.alignSelf = Align.Center;
            board.style.flexDirection = FlexDirection.Column;
            board.style.flexShrink = 1;
            board.style.overflow = Overflow.Hidden;
            board.style.paddingLeft = 12;
            board.style.paddingRight = 12;
            board.style.paddingBottom = 12;

            var titleLabel = board.Q<Label>(BoardTitleName);
            if (titleLabel != null)
            {
                titleLabel.text = GetLeaderboardTitle();
                titleLabel.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                titleLabel.style.backgroundColor = new StyleColor(Color.clear);
                titleLabel.style.borderBottomWidth = 0;
                titleLabel.style.borderBottomColor = new StyleColor(PanelBorder);
            }

            var scrollView = board.Q<ScrollView>(BoardScrollName);
            if (scrollView != null)
            {
                ClearBackground(scrollView, Color.clear);
                scrollView.style.flexGrow = 1;
                scrollView.style.flexShrink = 1;
                scrollView.style.width = Length.Percent(100);
                scrollView.style.maxHeight = 700;
                scrollView.style.minWidth = 0;
                scrollView.style.alignSelf = Align.Center;
                scrollView.contentContainer.style.flexDirection = FlexDirection.Column;
                scrollView.contentContainer.style.width = Length.Percent(100);
                scrollView.contentContainer.style.minWidth = 0;
                scrollView.horizontalScroller.style.display = DisplayStyle.None;
                ClearBackground(scrollView.contentViewport, Color.clear);
                ClearBackground(scrollView.contentContainer, Color.clear);
                ClearBackground(scrollView.verticalScroller, Color.clear);
                ClearBackground(scrollView.horizontalScroller, Color.clear);
            }

            return board;
        }

        private static string GetLeaderboardTitle()
        {
            ServerManager serverManager = MHLGameApi.Find<ServerManager>();
            FieldInfo serverField = FindField(typeof(ServerManager), "Server");
            object serverVariable = serverManager != null && serverField != null
                ? serverField.GetValue(serverManager)
                : null;
            object server = ReadNetworkVariableValue(serverVariable);
            object serverNameValue = ReadMemberValue(server, "Name");
            string serverName = serverNameValue == null
                ? string.Empty
                : Convert.ToString(serverNameValue, CultureInfo.InvariantCulture).Trim();
            return string.IsNullOrEmpty(serverName)
                ? "MHL LEADERBOARD"
                : "MHL LEADERBOARD - " + serverName;
        }

        private static object ReadNetworkVariableValue(object value)
        {
            return ReadMemberValue(value, "Value");
        }

        private static object ReadMemberValue(object target, string memberName)
        {
            if (target == null)
                return null;

            Type targetType = target.GetType();
            FieldInfo field = targetType.GetField(
                memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field != null)
                return field.GetValue(target);

            PropertyInfo property = targetType.GetProperty(
                memberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return property != null ? property.GetValue(target, null) : null;
        }

        private static ScoreboardRootState GetOrCreateRootState(VisualElement root)
        {
            if (RootStates.TryGetValue(root, out ScoreboardRootState state))
                return state;

            state = new ScoreboardRootState
            {
                BackgroundImage = root.style.backgroundImage,
                BackgroundColor = root.style.backgroundColor,
                BorderTopWidth = root.style.borderTopWidth,
                BorderBottomWidth = root.style.borderBottomWidth,
                BorderLeftWidth = root.style.borderLeftWidth,
                BorderRightWidth = root.style.borderRightWidth,
                PaddingLeft = root.style.paddingLeft,
                PaddingRight = root.style.paddingRight,
                PaddingTop = root.style.paddingTop,
                PaddingBottom = root.style.paddingBottom,
                FlexDirection = root.style.flexDirection,
                AlignItems = root.style.alignItems,
                JustifyContent = root.style.justifyContent,
                Overflow = root.style.overflow,
            };
            RootStates[root] = state;
            return state;
        }

        private static void RestoreNativeBoard(VisualElement root)
        {
            if (root == null)
                return;

            if (RootStates.TryGetValue(root, out ScoreboardRootState state))
            {
                foreach (KeyValuePair<VisualElement, StyleEnum<DisplayStyle>> entry in state.ChildDisplays)
                    if (entry.Key != null)
                        entry.Key.style.display = entry.Value;

                root.style.backgroundImage = state.BackgroundImage;
                root.style.backgroundColor = state.BackgroundColor;
                root.style.borderTopWidth = state.BorderTopWidth;
                root.style.borderBottomWidth = state.BorderBottomWidth;
                root.style.borderLeftWidth = state.BorderLeftWidth;
                root.style.borderRightWidth = state.BorderRightWidth;
                root.style.paddingLeft = state.PaddingLeft;
                root.style.paddingRight = state.PaddingRight;
                root.style.paddingTop = state.PaddingTop;
                root.style.paddingBottom = state.PaddingBottom;
                root.style.flexDirection = state.FlexDirection;
                root.style.alignItems = state.AlignItems;
                root.style.justifyContent = state.JustifyContent;
                root.style.overflow = state.Overflow;
            }

            root.Q<VisualElement>(BoardRootName)?.RemoveFromHierarchy();
        }

        private static void ClearBackground(VisualElement element, Color color)
        {
            if (element == null)
                return;

            element.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            element.style.backgroundColor = new StyleColor(color);
        }

        private static void AddTeamSection(
            VisualElement previewHost, VisualElement parent, PlayerTeam team, List<Player> players,
            bool clientFeaturesEnabled, bool networkSessionActive, bool useBackground,
            bool includeMhlComponents)
        {
            bool isBlue = team == PlayerTeam.Blue;
            Color teamAccent = isBlue ? BlueAccent : RedAccent;
            string fallbackName = isBlue ? "BLUE" : "RED";
            string teamName = fallbackName;
            MHLWebsiteTeam websiteTeam = includeMhlComponents
                ? MHLTopScoreboardStyle.FindSharedWebsiteTeam(team)
                : null;
            if (websiteTeam != null && !string.IsNullOrEmpty(websiteTeam.name))
                teamName = websiteTeam.name.ToUpperInvariant();

            var section = new VisualElement();
            section.style.flexDirection = FlexDirection.Column;
            section.style.width = Length.Percent(100);
            section.style.minWidth = 0;
            section.style.marginTop = 8;
            section.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            section.style.backgroundColor = new StyleColor(Color.clear);
            section.name = isBlue ? BlueSectionName : RedSectionName;
            parent.Add(section);

            AddTeamHeader(section, team, teamName, teamAccent, websiteTeam, true, teamAccent);
            if (includeMhlComponents && clientFeaturesEnabled && networkSessionActive)
                AddIceCapRow(section, team, players, useBackground, teamAccent);

            AddColumnHeader(section, BlueColumnsName + (isBlue ? string.Empty : "_red"),
                clientFeaturesEnabled, useBackground, teamAccent);
            if (players.Count == 0)
            {
                AddEmptyRow(section, useBackground, teamAccent);
                return;
            }

            for (int i = 0; i < players.Count; i++)
                AddPlayerRow(
                    previewHost, section, players[i], clientFeaturesEnabled,
                    useBackground, i, teamAccent, includeMhlComponents);
        }

        private static void AddOtherPlayersSection(
            VisualElement previewHost, VisualElement parent, List<Player> players,
            bool clientFeaturesEnabled, bool useBackground, bool includeMhlComponents,
            bool invokeBaseEntry = true)
        {
            var section = new VisualElement();
            section.style.flexDirection = FlexDirection.Column;
            section.style.width = Length.Percent(100);
            section.style.minWidth = 0;
            section.style.marginTop = 8;
            section.name = OtherSectionName;
            parent.Add(section);

            AddTeamHeader(section, PlayerTeam.Blue, "SPECTATORS", TextMuted, null, false, Color.clear);
            AddColumnHeader(
                section, RedColumnsName + "_spectators", clientFeaturesEnabled, useBackground,
                Color.clear);
            for (int i = 0; i < players.Count; i++)
                AddPlayerRow(
                    previewHost, section, players[i], clientFeaturesEnabled,
                    useBackground, i, Color.clear, includeMhlComponents, invokeBaseEntry);
        }

        private static void AddTeamHeader(
            VisualElement parent, PlayerTeam team, string name, Color accent,
            MHLWebsiteTeam websiteTeam, bool showScore, Color backgroundTint)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.width = Length.Percent(100);
            row.style.minWidth = 0;
            row.style.minHeight = 42;
            row.style.paddingLeft = 12;
            row.style.paddingRight = 12;
            row.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            row.style.backgroundColor = new StyleColor(
                ApplyTeamTint(HeaderBackground, backgroundTint));
            row.style.borderTopWidth = 2;
            row.style.borderBottomWidth = 1;
            row.style.borderTopColor = new StyleColor(accent);
            row.style.borderBottomColor = new StyleColor(PanelBorder);
            parent.Add(row);

            var logo = new Image();
            logo.scaleMode = ScaleMode.ScaleToFit;
            logo.style.width = 24;
            logo.style.height = 24;
            logo.style.marginRight = 8;
            logo.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            logo.style.backgroundColor = new StyleColor(Color.clear);
            logo.style.display = DisplayStyle.None;
            row.Add(logo);

            var title = new Label(name);
            title.style.flexGrow = 1;
            title.style.color = new StyleColor(TextPrimary);
            title.style.fontSize = ScaleLeaderboardTextSize(18);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            row.Add(title);

            if (!showScore)
                return;

            var scoreTitle = new Label("SCORE");
            scoreTitle.style.color = new StyleColor(TextMuted);
            scoreTitle.style.fontSize = ScaleLeaderboardTextSize(12);
            scoreTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            scoreTitle.style.marginRight = 7;
            row.Add(scoreTitle);

            GameManager gameManager = MHLGameApi.GameManager;
            int score = gameManager == null
                ? 0
                : team == PlayerTeam.Blue ? gameManager.BlueScore : gameManager.RedScore;
            var scoreValue = new Label(gameManager == null ? "—" : score.ToString(CultureInfo.InvariantCulture))
            {
                name = team == PlayerTeam.Blue ? BlueScoreValueName : RedScoreValueName,
            };
            scoreValue.style.minWidth = 40;
            scoreValue.style.color = new StyleColor(StatHighlight);
            scoreValue.style.fontSize = ScaleLeaderboardTextSize(24);
            scoreValue.style.unityFontStyleAndWeight = FontStyle.Bold;
            scoreValue.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(scoreValue);

            if (websiteTeam != null && !string.IsNullOrEmpty(websiteTeam.logo)
                && MHLWebsiteTeamDirectory.TryGetLogo(websiteTeam.logo, out Texture2D texture))
            {
                logo.image = texture;
                logo.style.display = DisplayStyle.Flex;
            }
            else if (websiteTeam != null && !string.IsNullOrEmpty(websiteTeam.logo))
            {
                var sync = UnityEngine.Object.FindAnyObjectByType<MHLIceCapSync>(
                    FindObjectsInactive.Include);
                MHLWebsiteTeamDirectory.RequestLogo(websiteTeam.logo, sync);
            }
        }

        private static void AddIceCapRow(
            VisualElement parent, PlayerTeam team, List<Player> players, bool useBackground,
            Color backgroundTint)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.width = Length.Percent(100);
            row.style.minWidth = 0;
            row.style.minHeight = 36;
            row.style.paddingLeft = 12;
            row.style.paddingRight = 12;
            row.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            row.style.backgroundColor = useBackground
                ? new StyleColor(ApplyTeamTint(RowBackground, backgroundTint))
                : new StyleColor(Color.clear);
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new StyleColor(PanelBorder);
            parent.Add(row);

            if (!MHLRosterData.IsAvailable)
            {
                var loading = CreateTextLabel("ICE CAP DATA UNAVAILABLE", TextMuted, 13);
                loading.style.flexGrow = 1;
                row.Add(loading);
                return;
            }

            decimal spent = 0;
            foreach (Player player in players)
            {
                if (player == null || player.Team != team)
                    continue;

                if (!MHLRosterData.TryGetValues(player.SteamId ?? string.Empty,
                    out long skaterValue, out long goalieValue))
                    continue;

                if (player.Role == PlayerRole.Goalie)
                    spent += goalieValue;
                else if (player.Role == PlayerRole.Attacker)
                    spent += skaterValue;
            }

            decimal remaining = MHLRosterData.IceCap - spent;
            row.Add(CreateTextLabel("ICE CAP", TextMuted, 13));
            var capValue = CreateTextLabel(FormatEuro(MHLRosterData.IceCap), Accent, 16);
            capValue.style.marginLeft = 8;
            capValue.style.marginRight = 16;
            row.Add(capValue);
            row.Add(CreateTextLabel("REMAINING", TextMuted, 13));
            var remainingValue = CreateTextLabel(FormatRemaining(remaining),
                remaining < 0 ? OverCap : Accent, 16);
            remainingValue.style.marginLeft = 8;
            row.Add(remainingValue);
        }

        private static void AddColumnHeader(
            VisualElement parent, string name, bool clientFeaturesEnabled, bool useBackground,
            Color backgroundTint)
        {
            var row = new VisualElement { name = name };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.width = Length.Percent(100);
            row.style.minWidth = 0;
            row.style.minHeight = 29;
            row.style.paddingLeft = 12;
            row.style.paddingRight = 12;
            row.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            row.style.backgroundColor = useBackground
                ? new StyleColor(ApplyTeamTint(PanelBackground, backgroundTint))
                : new StyleColor(Color.clear);
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new StyleColor(PanelBorder);
            parent.Add(row);

            AddNameHeader(row, "PLAYER");
            if (clientFeaturesEnabled)
                AddStatHeader(row, "VALUE", ValueColumnWidth);
            AddStatHeader(row, "MMR", MmrColumnWidth);
            AddStatHeader(row, "G", GoalColumnWidth);
            AddStatHeader(row, "A", AssistColumnWidth);
            AddStatHeader(row, "PTS", PointsColumnWidth);
            AddStatHeader(row, "PING", PingColumnWidth);
            AddStatHeader(row, "SV", SavesColumnWidth);
            AddStatHeader(row, "GA", GoalsAgainstColumnWidth);
            AddStatHeader(row, "SV%", SaveColumnWidth);
            AddStatHeader(row, "SHOTS", ShotsColumnWidth);
            AddStatHeader(row, "STATUS", StatusColumnWidth);
        }

        private static void AddNameHeader(VisualElement row, string text)
        {
            var label = CreateTextLabel(text, TextMuted, 12);
            label.style.flexGrow = 1;
            label.style.minWidth = 0;
            label.style.flexShrink = 1;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            row.Add(label);
        }

        private static void AddStatHeader(VisualElement row, string text, float width)
        {
            var label = CreateTextLabel(text, TextMuted, 12);
            label.style.width = width;
            label.style.minWidth = 0;
            label.style.flexShrink = 1;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            row.Add(label);
        }

        private static void SetPlayerName(Label label, int playerNumber, string playerName)
        {
            string displayName = string.IsNullOrWhiteSpace(playerName) ? "Unknown" : playerName;
            string number = playerNumber.ToString(CultureInfo.InvariantCulture);
            string numberedPrefix = "#" + number;
            string plainPrefix = number;
            while (StartsWithPlayerNumber(displayName, numberedPrefix)
                || StartsWithPlayerNumber(displayName, plainPrefix))
            {
                string prefix = displayName.StartsWith(numberedPrefix, StringComparison.Ordinal)
                    ? numberedPrefix
                    : plainPrefix;
                displayName = displayName.Substring(prefix.Length).TrimStart();
            }

            if (displayName.Length == 0)
                displayName = "Unknown";
            string formattedName = numberedPrefix + " " + displayName;
            label.text = numberedPrefix + " " + TruncatePlayerName(displayName);
            label.tooltip = formattedName;
            label.style.fontSize = ScaleLeaderboardTextSize(PlayerNameFontSize);
        }

        private static string TruncatePlayerName(string name)
        {
            int[] characterStarts = StringInfo.ParseCombiningCharacters(name);
            if (characterStarts.Length <= MaxPlayerNameCharacters)
                return name;

            return name.Substring(0, characterStarts[MaxPlayerNameCharacters - 1]) + "…";
        }

        private static bool StartsWithPlayerNumber(string text, string prefix)
        {
            return text.StartsWith(prefix, StringComparison.Ordinal)
                && (text.Length == prefix.Length || char.IsWhiteSpace(text[prefix.Length]));
        }

        private static void AddPlayerRow(
            VisualElement previewHost, VisualElement parent, Player player,
            bool clientFeaturesEnabled, bool useBackground, int index, Color backgroundTint,
            bool includeMhlComponents, bool invokeBaseEntry = true)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.width = Length.Percent(100);
            row.style.minWidth = 0;
            row.style.minHeight = 50;
            row.style.paddingLeft = 12;
            row.style.paddingRight = 12;
            row.style.backgroundImage = new StyleBackground(StyleKeyword.None);
            row.style.backgroundColor = useBackground
                ? new StyleColor(ApplyTeamTint(
                    index % 2 == 0 ? RowBackground : RowAlternateBackground, backgroundTint))
                : new StyleColor(Color.clear);
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = new StyleColor(PanelBorder);
            parent.Add(row);
            if (includeMhlComponents)
            {
                RegisterPlayerBannerHover(row, previewHost, player);
                RegisterPlayerContextMenu(row, previewHost, player);
            }

            var name = CreateTextLabel(player.Username ?? "Unknown",
                TextPrimary, (int)PlayerNameFontSize);
            name.style.flexGrow = 1;
            name.style.minWidth = 0;
            name.style.flexShrink = 1;
            name.style.unityFontStyleAndWeight = FontStyle.Bold;
            SetPlayerName(name, player.Number, player.Username);
            Image avatarImage = null;
            if (includeMhlComponents)
                avatarImage = AddPlayerAvatar(row, player);
            else
                AddPlayerAvatarPlaceholder(row);
            var position = CreateTextLabel(GetPlayerPosition(player), TextMuted, 24);
            position.style.width = 80;
            position.style.minWidth = 0;
            position.style.flexShrink = 1;
            position.style.marginRight = 6;
            position.style.unityTextAlign = TextAnchor.MiddleCenter;
            position.tooltip = "Position";
            row.Add(position);
            row.Add(name);

            Label value = null;
            if (clientFeaturesEnabled)
                value = AddStatCell(row, includeMhlComponents ? GetPlayerValue(player) : "—",
                    ValueColumnWidth, Accent, true);

            var mmr = AddStatCell(row, "—", MmrColumnWidth, TextMuted, false);
            var goals = AddStatCell(row, player.Goals.ToString(CultureInfo.InvariantCulture),
                GoalColumnWidth, TextMuted, false);
            var assists = AddStatCell(row, player.Assists.ToString(CultureInfo.InvariantCulture),
                AssistColumnWidth, TextMuted, false);
            var points = AddStatCell(row, (player.Goals + player.Assists).ToString(CultureInfo.InvariantCulture),
                PointsColumnWidth, StatHighlight, true);
            var ping = AddStatCell(row, player.Ping.ToString(CultureInfo.InvariantCulture),
                PingColumnWidth, TextMuted, false);

            string savePercentage;
            string shots;
            if (includeMhlComponents)
            {
                GetSupplementalStats(player, out savePercentage, out shots);
            }
            else
            {
                savePercentage = FormatSavePercentage(player.Saves, player.GoalsAgainst);
                shots = player.ShotsOnGoal.ToString(CultureInfo.InvariantCulture);
            }
            var saves = AddStatCell(row, player.Saves.ToString(CultureInfo.InvariantCulture),
                SavesColumnWidth, TextMuted, false);
            var goalsAgainst = AddStatCell(row, player.GoalsAgainst.ToString(CultureInfo.InvariantCulture),
                GoalsAgainstColumnWidth, TextMuted, false);
            var savePercentageLabel = AddStatCell(row, savePercentage, SaveColumnWidth, TextMuted, false);
            var shotsLabel = AddStatCell(row, shots, ShotsColumnWidth, TextMuted, false);
            var status = AddStatCell(row, "—", StatusColumnWidth, TextMuted, false);

            PlayerRowStates[player] = new PlayerRowState
            {
                Host = previewHost,
                Container = parent,
                Row = row,
                Team = player.Team,
                Name = name,
                Position = position,
                Status = status,
                Mmr = mmr,
                Goals = goals,
                Assists = assists,
                Points = points,
                Ping = ping,
                Saves = saves,
                GoalsAgainst = goalsAgainst,
                SavePercentage = savePercentageLabel,
                Shots = shotsLabel,
                Value = value,
                AvatarImage = avatarImage,
                PhotoPath = includeMhlComponents ? GetPlayerPhotoPath(player) : null,
                ClientComponentsLoaded = includeMhlComponents && MHLRosterData.IsAvailable,
            };

            if (includeMhlComponents)
                MHLIceCapSync.RequestIncompletePlayerDataRefresh(player.SteamId ?? string.Empty);

            if (invokeBaseEntry && BaseGetEntryMethod != null)
                UpdateBasePlayerDetails(player, BaseGetEntryMethod.Invoke(null, new object[] { player }));
        }

        private static void RegisterPlayerBannerHover(
            VisualElement row, VisualElement previewHost, Player player)
        {
            string steamId = player.SteamId ?? string.Empty;
            string hoverIdentity = steamId.Length > 0
                ? steamId
                : player.Number.ToString(CultureInfo.InvariantCulture) + ":" + player.Username;

            row.RegisterCallback<PointerEnterEvent>(evt =>
                ShowPlayerBannerPreview(previewHost, player, hoverIdentity, evt.position));
            row.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (_hoveredPlayerSteamId == hoverIdentity)
                    PositionPlayerBannerPreview(previewHost, evt.position);
            });
            row.RegisterCallback<PointerLeaveEvent>(_ =>
                SchedulePlayerBannerPreviewHide(hoverIdentity));
        }

        private static void RegisterPlayerContextMenu(
            VisualElement row, VisualElement previewHost, Player player)
        {
            row.RegisterCallback<PointerDownEvent>(evt =>
            {
                if (evt.button != 1)
                    return;

                evt.StopPropagation();
                ShowPlayerContextMenu(previewHost, player, evt.position);
            });
        }

        private static void ShowPlayerContextMenu(
            VisualElement host, Player player, Vector2 pointerPosition)
        {
            if (host == null || player == null)
                return;

            string steamId = player.SteamId ?? string.Empty;
            if (string.IsNullOrWhiteSpace(steamId))
            {
                Debug.LogWarning("[MHL] Cannot open the selected player's Steam profile: Steam ID is unavailable.");
                return;
            }

            HidePlayerContextMenu();
            HidePlayerBannerPreview();
            _playerContextMenuHost = host;
            _playerContextMenuOriginalOverflow = host.style.overflow;
            _playerContextMenuOverflowSaved = true;
            host.style.overflow = Overflow.Visible;

            _playerContextMenu = new VisualElement { name = "MHL_PlayerContextMenu" };
            _playerContextMenu.style.position = Position.Absolute;
            _playerContextMenu.style.width = 184;
            _playerContextMenu.style.paddingTop = 4;
            _playerContextMenu.style.paddingBottom = 4;
            _playerContextMenu.style.paddingLeft = 4;
            _playerContextMenu.style.paddingRight = 4;
            _playerContextMenu.style.backgroundColor = new StyleColor(new Color32(16, 27, 40, 250));
            _playerContextMenu.style.borderTopWidth = 1;
            _playerContextMenu.style.borderBottomWidth = 1;
            _playerContextMenu.style.borderLeftWidth = 1;
            _playerContextMenu.style.borderRightWidth = 1;
            _playerContextMenu.style.borderTopColor = new StyleColor(Accent);
            _playerContextMenu.style.borderBottomColor = new StyleColor(PanelBorder);
            _playerContextMenu.style.borderLeftColor = new StyleColor(PanelBorder);
            _playerContextMenu.style.borderRightColor = new StyleColor(PanelBorder);

            var profileButton = new Button(() =>
            {
                HidePlayerContextMenu();
                if (!MHLWebsiteLauncher.TryOpenSteamProfile(steamId, out string error))
                    Debug.LogWarning("[MHL] Could not open Steam profile: " + error);
            })
            {
                text = "VIEW STEAM PROFILE",
            };
            profileButton.style.height = 32;
            profileButton.style.color = new StyleColor(TextPrimary);
            profileButton.style.backgroundColor = new StyleColor(new Color32(31, 47, 64, 255));
            profileButton.style.borderTopWidth = 0;
            profileButton.style.borderBottomWidth = 0;
            profileButton.style.borderLeftWidth = 0;
            profileButton.style.borderRightWidth = 0;
            profileButton.style.unityFontStyleAndWeight = FontStyle.Bold;
            _playerContextMenu.Add(profileButton);
            host.Add(_playerContextMenu);
            _playerContextMenu.BringToFront();
            PositionPlayerContextMenu(host, pointerPosition);

            _contextMenuOutsidePointerDownCallback = evt =>
            {
                if (!IsInsideElement(evt.target as VisualElement, _playerContextMenu))
                    HidePlayerContextMenu();
            };
            host.RegisterCallback(_contextMenuOutsidePointerDownCallback);
        }

        private static void PositionPlayerContextMenu(VisualElement host, Vector2 pointerPosition)
        {
            if (_playerContextMenu == null || host == null
                || _playerContextMenuHost != host)
            {
                return;
            }

            Vector2 localPosition = host.WorldToLocal(pointerPosition);
            const float menuWidth = 184f;
            const float menuHeight = 40f;
            float left = localPosition.x + 10f;
            if (left + menuWidth > host.resolvedStyle.width)
                left = localPosition.x - menuWidth - 10f;
            float top = localPosition.y + 10f;
            if (top + menuHeight > host.resolvedStyle.height)
                top = localPosition.y - menuHeight - 10f;

            _playerContextMenu.style.left = Mathf.Clamp(
                left, 0f, Mathf.Max(0f, host.resolvedStyle.width - menuWidth));
            _playerContextMenu.style.top = Mathf.Clamp(
                top, 0f, Mathf.Max(0f, host.resolvedStyle.height - menuHeight));
        }

        private static bool IsInsideElement(VisualElement element, VisualElement ancestor)
        {
            while (element != null)
            {
                if (element == ancestor)
                    return true;
                element = element.parent;
            }

            return false;
        }

        private static void HidePlayerContextMenu()
        {
            if (_contextMenuOutsidePointerDownCallback != null && _playerContextMenuHost != null)
                _playerContextMenuHost.UnregisterCallback(_contextMenuOutsidePointerDownCallback);

            if (_playerContextMenu != null)
                _playerContextMenu.RemoveFromHierarchy();
            if (_playerContextMenuOverflowSaved && _playerContextMenuHost != null)
                _playerContextMenuHost.style.overflow = _playerContextMenuOriginalOverflow;

            _playerContextMenu = null;
            _playerContextMenuHost = null;
            _contextMenuOutsidePointerDownCallback = null;
            _playerContextMenuOverflowSaved = false;
        }

        private static void ShowPlayerBannerPreview(
            VisualElement host, Player player, string hoverIdentity, Vector2 pointerPosition)
        {
            if (host == null || player == null)
                return;

            if (_playerContextMenu != null)
                return;

            _playerBannerHideSchedule?.Pause();
            _playerBannerHideSchedule = null;
            if (_playerBannerPreview != null
                && _playerBannerPreviewHost == host
                && _hoveredPlayerSteamId == hoverIdentity)
            {
                PositionPlayerBannerPreview(host, pointerPosition);
                return;
            }

            HidePlayerBannerPreview();
            _playerBannerPreviewHost = host;
            _playerBannerHostOriginalOverflow = host.style.overflow;
            _playerBannerHostOverflowSaved = true;
            host.style.overflow = Overflow.Visible;
            _hoveredPlayerSteamId = hoverIdentity;

            string steamId = player.SteamId ?? string.Empty;
            MHLRosterData.TryGetPlayer(steamId, out MHLRosterPlayer profile);
            MyMod.UI.MyModUI bannerRenderer = MyMod.UI.MyModUI.Instance;
            if (bannerRenderer == null)
            {
                if (!_warnedMissingBannerRenderer)
                {
                    Debug.LogWarning("[MHL] Cannot show player banner previews: "
                        + "the MHL UI component is unavailable.");
                    _warnedMissingBannerRenderer = true;
                }
                HidePlayerBannerPreview();
                return;
            }

            _playerBannerPreview =
                bannerRenderer.CreateLeaderboardPlayerBannerPreview(steamId, profile);
            _playerBannerPreview.style.position = Position.Absolute;
            _playerBannerPreview.style.borderTopWidth = 1;
            _playerBannerPreview.style.borderBottomWidth = 1;
            _playerBannerPreview.style.borderLeftWidth = 1;
            _playerBannerPreview.style.borderRightWidth = 1;
            _playerBannerPreview.style.borderTopColor = new StyleColor(Accent);
            _playerBannerPreview.style.borderBottomColor = new StyleColor(PanelBorder);
            _playerBannerPreview.style.borderLeftColor = new StyleColor(PanelBorder);
            _playerBannerPreview.style.borderRightColor = new StyleColor(PanelBorder);
            SetPickingModeIgnoreRecursively(_playerBannerPreview);
            host.Add(_playerBannerPreview);
            _playerBannerPreview.BringToFront();
            PositionPlayerBannerPreview(host, pointerPosition);
        }

        private static void PositionPlayerBannerPreview(VisualElement host, Vector2 pointerPosition)
        {
            if (_playerBannerPreview == null || host == null
                || _playerBannerPreviewHost != host)
                return;

            float hostWidth = host.resolvedStyle.width;
            float hostHeight = host.resolvedStyle.height;
            Vector2 localPosition = host.WorldToLocal(pointerPosition);
            float previewWidth = _playerBannerPreview.resolvedStyle.width;
            float previewHeight = _playerBannerPreview.resolvedStyle.height;
            if (previewWidth <= 0f)
                previewWidth = 170f;
            if (previewHeight <= 0f)
                previewHeight = 240f;

            float left = localPosition.x + 16f;
            if (left + previewWidth > hostWidth)
                left = localPosition.x - previewWidth - 16f;
            float top = localPosition.y + 16f;
            if (top + previewHeight > hostHeight)
                top = localPosition.y - previewHeight - 16f;

            _playerBannerPreview.style.left = Mathf.Clamp(
                left, 0f, Mathf.Max(0f, hostWidth - previewWidth));
            _playerBannerPreview.style.top = Mathf.Clamp(
                top, 0f, Mathf.Max(0f, hostHeight - previewHeight));
        }

        private static void SchedulePlayerBannerPreviewHide(string hoverIdentity)
        {
            if (_hoveredPlayerSteamId != hoverIdentity || _playerBannerPreviewHost == null)
                return;

            _playerBannerHideSchedule?.Pause();
            _playerBannerHideSchedule = _playerBannerPreviewHost.schedule.Execute(() =>
            {
                _playerBannerHideSchedule = null;
                if (_hoveredPlayerSteamId == hoverIdentity)
                    HidePlayerBannerPreview();
            }).StartingIn(200);
        }

        private static void HidePlayerBannerPreview()
        {
            _playerBannerHideSchedule?.Pause();
            _playerBannerHideSchedule = null;
            if (_playerBannerPreview != null)
                _playerBannerPreview.RemoveFromHierarchy();
            if (_playerBannerHostOverflowSaved && _playerBannerPreviewHost != null)
                _playerBannerPreviewHost.style.overflow = _playerBannerHostOriginalOverflow;

            _playerBannerPreview = null;
            _playerBannerPreviewHost = null;
            _hoveredPlayerSteamId = null;
            _playerBannerHostOverflowSaved = false;
        }

        private static void SetPickingModeIgnoreRecursively(VisualElement element)
        {
            element.pickingMode = PickingMode.Ignore;
            foreach (VisualElement child in element.Children())
                SetPickingModeIgnoreRecursively(child);
        }

        private static Image AddPlayerAvatar(VisualElement row, Player player)
        {
            var avatar = new VisualElement { name = "MHL_PlayerAvatar" };
            avatar.style.width = PlayerAvatarSize;
            avatar.style.height = PlayerAvatarSize;
            avatar.style.flexShrink = 0;
            avatar.style.marginRight = 10;
            avatar.style.backgroundColor = new StyleColor(HeaderBackground);
            avatar.style.borderTopLeftRadius = PlayerAvatarSize * 0.5f;
            avatar.style.borderTopRightRadius = PlayerAvatarSize * 0.5f;
            avatar.style.borderBottomLeftRadius = PlayerAvatarSize * 0.5f;
            avatar.style.borderBottomRightRadius = PlayerAvatarSize * 0.5f;
            avatar.style.overflow = Overflow.Hidden;
            avatar.style.borderTopWidth = 1;
            avatar.style.borderBottomWidth = 1;
            avatar.style.borderLeftWidth = 1;
            avatar.style.borderRightWidth = 1;
            avatar.style.borderTopColor = new StyleColor(PanelBorder);
            avatar.style.borderBottomColor = new StyleColor(PanelBorder);
            avatar.style.borderLeftColor = new StyleColor(PanelBorder);
            avatar.style.borderRightColor = new StyleColor(PanelBorder);
            avatar.pickingMode = PickingMode.Ignore;

            var photoImage = new Image
            {
                name = "MHL_PlayerAvatarImage",
                scaleMode = ScaleMode.ScaleAndCrop,
            };
            photoImage.style.width = Length.Percent(100);
            photoImage.style.height = Length.Percent(100);
            photoImage.pickingMode = PickingMode.Ignore;
            avatar.Add(photoImage);

            string photoPath = GetPlayerPhotoPath(player);
            if (!string.IsNullOrEmpty(photoPath))
            {
                if (PlayerProfilePhotos.TryGetValue(photoPath, out Texture2D texture)
                    && texture != null)
                    photoImage.image = texture;
                else
                    RequestPlayerProfilePhoto(photoPath);
            }

            row.Insert(0, avatar);
            return photoImage;
        }

        private static string GetPlayerPhotoPath(Player player)
        {
            return MHLRosterData.TryGetPlayer(player.SteamId ?? string.Empty, out MHLRosterPlayer profile)
                && MHLRosterData.IsValidPhotoPath(profile.photo)
                && !string.IsNullOrEmpty(profile.photo)
                ? profile.photo
                : null;
        }

        private static void AddPlayerAvatarPlaceholder(VisualElement row)
        {
            var placeholder = new VisualElement { name = "MHL_PlayerAvatarPlaceholder" };
            placeholder.style.width = PlayerAvatarSize;
            placeholder.style.height = PlayerAvatarSize;
            placeholder.style.flexShrink = 0;
            placeholder.style.marginRight = 10;
            row.Add(placeholder);
        }

        private static void RequestPlayerProfilePhoto(string photoPath)
        {
            if (PlayerProfilePhotos.ContainsKey(photoPath)
                || FailedPlayerProfilePhotos.Contains(photoPath)
                || !PendingPlayerProfilePhotos.Add(photoPath))
                return;

            if (_profilePhotoRequestOwner == null)
                _profilePhotoRequestOwner = UnityEngine.Object.FindAnyObjectByType<MHLIceCapSync>(
                    FindObjectsInactive.Include);
            if (_profilePhotoRequestOwner == null)
            {
                PendingPlayerProfilePhotos.Remove(photoPath);
                if (!_warnedMissingProfilePhotoOwner)
                {
                    Debug.LogWarning("[MHL] Cannot load leaderboard profile photos: "
                        + "the roster sync component is unavailable.");
                    _warnedMissingProfilePhotoOwner = true;
                }
                return;
            }

            _profilePhotoRequestOwner.StartCoroutine(DownloadPlayerProfilePhoto(photoPath));
        }

        private static IEnumerator DownloadPlayerProfilePhoto(string photoPath)
        {
            string photoUrl = WebsiteOrigin + photoPath;
            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(photoUrl))
            {
                request.timeout = 12;
                yield return request.SendWebRequest();
                PendingPlayerProfilePhotos.Remove(photoPath);
                if (request.result != UnityWebRequest.Result.Success)
                {
                    FailedPlayerProfilePhotos.Add(photoPath);
                    Debug.LogWarning("[MHL] Could not load leaderboard player profile photo: "
                        + request.error);
                    yield break;
                }

                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                if (texture == null)
                {
                    FailedPlayerProfilePhotos.Add(photoPath);
                    Debug.LogWarning("[MHL] The website returned an empty leaderboard profile photo: "
                        + photoPath);
                    yield break;
                }

                PlayerProfilePhotos[photoPath] = texture;
                foreach (PlayerRowState row in PlayerRowStates.Values)
                {
                    if (row.AvatarImage != null
                        && string.Equals(row.PhotoPath, photoPath, StringComparison.Ordinal))
                    {
                        row.AvatarImage.image = texture;
                    }
                }
            }
        }

        private static void AddEmptyRow(VisualElement parent, bool useBackground, Color backgroundTint)
        {
            var row = new VisualElement { name = EmptyPlayerRowName };
            row.style.minHeight = 48;
            row.style.paddingLeft = 12;
            row.style.justifyContent = Justify.Center;
            row.style.backgroundColor = useBackground
                ? new StyleColor(ApplyTeamTint(RowBackground, backgroundTint))
                : new StyleColor(Color.clear);
            var label = CreateTextLabel("No players", TextMuted, 13);
            row.Add(label);
            parent.Add(row);
        }

        private static Color ApplyTeamTint(Color background, Color teamTint)
        {
            return teamTint.a > 0 ? Color.Lerp(background, teamTint, 0.10f) : background;
        }

        private static Label AddStatCell(
            VisualElement row, string text, float width, Color color, bool bold)
        {
            var label = CreateTextLabel(text, color, 17);
            label.style.width = width;
            label.style.minWidth = 0;
            label.style.flexShrink = 1;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            if (bold)
                label.style.unityFontStyleAndWeight = FontStyle.Bold;
            row.Add(label);
            return label;
        }

        private static Label CreateTextLabel(string text, Color color, int fontSize)
        {
            var label = new Label(text);
            label.enableRichText = false;
            label.style.color = new StyleColor(color);
            label.style.fontSize = ScaleLeaderboardTextSize(fontSize);
            label.style.whiteSpace = WhiteSpace.NoWrap;
            label.style.overflow = Overflow.Hidden;
            return label;
        }

        private static float ScaleLeaderboardTextSize(float fontSize)
        {
            return fontSize * LeaderboardTextScale;
        }

        private static string GetPlayerValue(Player player)
        {
            if (!MHLRosterData.TryGetValues(player.SteamId ?? string.Empty,
                out long skaterValue, out long goalieValue))
            {
                return "—";
            }

            if (player.Role == PlayerRole.Goalie)
                return FormatEuro(goalieValue);
            if (player.Role == PlayerRole.Attacker)
                return FormatEuro(skaterValue);
            return "—";
        }

        private static string GetPlayerPosition(Player player)
        {
            return player.PlayerPosition != null && !string.IsNullOrWhiteSpace(player.PlayerPosition.Name)
                ? player.PlayerPosition.Name.Trim()
                : "—";
        }

        private static void GetSupplementalStats(Player player, out string savePercentage, out string shots)
        {
            bool hasStats = MHLGameStatsTracker.TryGetScoreboardStats(
                player.SteamId ?? string.Empty, out int shotCount, out int savePercentageBasisPoints);

            if (player.Role == PlayerRole.Goalie && savePercentageBasisPoints >= 0)
            {
                savePercentage = (savePercentageBasisPoints / 100d)
                    .ToString("F1", CultureInfo.InvariantCulture) + "%";
            }
            else if (player.Role == PlayerRole.Goalie && player.Saves + player.GoalsAgainst > 0)
            {
                double percent = player.Saves * 100d / (player.Saves + player.GoalsAgainst);
                savePercentage = percent.ToString("F1", CultureInfo.InvariantCulture) + "%";
            }
            else
            {
                savePercentage = "—";
            }

            int displayedShots = hasStats && shotCount >= 0
                ? shotCount
                : Math.Max(0, player.ShotsOnGoal);
            shots = displayedShots.ToString(CultureInfo.InvariantCulture);
        }

        private static int ComparePlayers(Player left, Player right)
        {
            int numberComparison = left.Number.CompareTo(right.Number);
            if (numberComparison != 0)
                return numberComparison;
            return string.Compare(left.Username, right.Username, StringComparison.OrdinalIgnoreCase);
        }

        private static string FormatEuro(long amount)
        {
            return "€" + FormatCompact(amount);
        }

        private static string FormatRemaining(decimal amount)
        {
            return (amount < 0 ? "-€" : "€") + FormatCompact(Math.Abs(amount));
        }

        private static string FormatCompact(decimal amount)
        {
            if (Math.Abs(amount) >= 1_000_000m)
            {
                decimal millions = decimal.Round(
                    amount / 1_000_000m, 1, MidpointRounding.AwayFromZero);
                return millions.ToString("0.#", CultureInfo.InvariantCulture) + "M";
            }

            return amount.ToString("N0", CultureInfo.InvariantCulture);
        }
    }
}
