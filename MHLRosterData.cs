using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TinyBarnMHL
{
    [Serializable]
    internal sealed class MHLRosterSnapshot
    {
        public long iceCap;
        public Dictionary<string, int> statXp = new Dictionary<string, int>(StringComparer.Ordinal);
        public MHLRosterPlayer[] players;
    }

    [Serializable]
    internal sealed class MHLRosterPlayer
    {
        public string steamId;
        public string name = string.Empty;
        public int unreadNotificationCount;
        public Dictionary<string, int> unreadBannerNotificationCounts =
            new Dictionary<string, int>(StringComparer.Ordinal);
        public string position = string.Empty;
        public string teamName = string.Empty;
        public string photo = string.Empty;
        public string cardArtwork = string.Empty;
        public string[] badgeImages = new string[3];
        public string bannerImage = string.Empty;
        public string borderImage = string.Empty;
        public string helmetImage = string.Empty;
        public string torsoImage = string.Empty;
        public string stickImage = string.Empty;
        public string puckImage = string.Empty;
        public string[] defaultBadgeImages = new string[3];
        public string defaultBannerImage = string.Empty;
        public string defaultBorderImage = string.Empty;
        public string defaultHelmetImage = string.Empty;
        public string defaultTorsoImage = string.Empty;
        public string defaultStickImage = string.Empty;
        public string defaultPuckImage = string.Empty;
        public MHLBannerTransform[] badgeTransforms = new MHLBannerTransform[3];
        public MHLBannerTransform helmetTransform = new MHLBannerTransform();
        public MHLBannerTransform torsoTransform = new MHLBannerTransform();
        public MHLBannerTransform stickTransform = new MHLBannerTransform();
        public MHLBannerTransform puckTransform = new MHLBannerTransform();
        public MHLBannerTransform bannerTransform = new MHLBannerTransform();
        public string[] equippedStats = new string[0];
        public MHLBannerDefaults bannerDefaults;
        public MHLBannerLayer[] bannerLayers = new MHLBannerLayer[0];
        public MHLBannerAsset[] badges = new MHLBannerAsset[0];
        public MHLBannerAsset[] bannerSprites = new MHLBannerAsset[0];
        public MHLBannerAsset[] borderSprites = new MHLBannerAsset[0];
        public MHLBannerAsset[] backgroundSprites = new MHLBannerAsset[0];
        public MHLBannerAsset[] helmetSprites = new MHLBannerAsset[0];
        public MHLBannerAsset[] torsoSprites = new MHLBannerAsset[0];
        public MHLBannerAsset[] stickSprites = new MHLBannerAsset[0];
        public MHLBannerAsset[] puckSprites = new MHLBannerAsset[0];
        public string[] badgeSlots = new string[3];
        public long xp = 0;
        public int level = 1;
        public string levelTier = "blue-gold";
        public Dictionary<string, int> statRanks = new Dictionary<string, int>(StringComparer.Ordinal);
        public MHLBannerConfig bannerConfig;
        public MHLBannerPose[] bannerPoses = new MHLBannerPose[0];
        public MHLBannerStats trackedStats = null;
        public long skaterValue;
        public long goalieValue;
        public long goals = 0;
        public long volleyGoals = 0;
        public long assists = 0;
        public long saves = 0;
        public long wins = 0;
        public long losses = 0;
        public long stickSaves = 0;
        public long bodySaves = 0;
        public long passes = 0;
        public long gamesPlayed = 0;
        public long shots = 0;
        public long goalieGames = 0;
        public long skaterGames = 0;
        public long gamesWith100PercentGoalPercentage = 0;
        public long savePercentageTotalBasisPoints = 0;
        public long savePercentageGames = 0;
        public long gamesScoredIn = 0;
        public long gamesWith3Goals = 0;
        public long gamesWith5Goals = 0;
        public long gamesWith10Goals = 0;
        public long gamesWith100PercentSavePercentage = 0;
        public long gamesWith10Saves = 0;
        public long gamesWith20Saves = 0;
        public long gamesWith30Saves = 0;
        public bool statsAvailable = false;
        [JsonExtensionData]
        public IDictionary<string, object> extensionData = null;
    }

    [Serializable]
    internal sealed class MHLBannerTransform
    {
        public float x;
        public float y;
        public float scale = 1f;
        public float rotation = 0f;
        public bool equipped = true;
    }

    [Serializable]
    internal sealed class MHLBannerConfig
    {
        public string poseId = string.Empty;
        public string bannerSpriteId = string.Empty;
        public string borderSpriteId = string.Empty;
        public string backgroundSpriteId = string.Empty;
        public string helmetSpriteId = string.Empty;
        public string torsoSpriteId = string.Empty;
        public string stickSpriteId = string.Empty;
        public string puckSpriteId = string.Empty;
        public MHLBannerTransform[] badgeTransforms = new MHLBannerTransform[3];
        public MHLBannerTransform bannerTransform;
        public MHLBannerTransform helmetTransform;
        public MHLBannerTransform torsoTransform;
        public MHLBannerTransform stickTransform;
        public MHLBannerTransform puckTransform;
        public bool defaultBadgeCleared;
        public string[] equippedStats = new string[0];
    }

    [Serializable]
    internal sealed class MHLBannerDefaults
    {
        public string badge = string.Empty;
        public string banner = string.Empty;
        public string border = string.Empty;
        public string poseId = string.Empty;
        public string background = string.Empty;
        public string helmet = string.Empty;
        public string torso = string.Empty;
        public string stick = string.Empty;
        public string puck = string.Empty;
        public MHLBannerTransform[] badgeTransforms = new MHLBannerTransform[0];
        public MHLBannerTransform[] statTransforms = new MHLBannerTransform[0];
        public MHLBannerTransform[] statValueTransforms = new MHLBannerTransform[0];
        public MHLBannerTransform playerNameTransform;
        public MHLBannerTransform playerValueTransform;
        public string[] layerOrder = new string[0];
        public int canvasVersion = 0;
    }

    [Serializable]
    internal sealed class MHLBannerAsset
    {
        public string id = string.Empty;
        public string name = string.Empty;
        public string description = string.Empty;
        public string poseId = string.Empty;
        public string image = string.Empty;
        public int naturalWidth = 0;
        public int naturalHeight = 0;
        public float scale = 1f;
        public MHLBannerTransform transform = null;
        public MHLBannerRequirements requirements = null;
        public bool requireAllStats = true;
        public bool unlocked = true;
        public bool isLevelBadge = false;
        public int level = 1;
        public string levelTier = "blue-gold";
    }

    [Serializable]
    internal sealed class MHLBannerPose
    {
        public string id = string.Empty;
        public string name = string.Empty;
        public string previewImage = string.Empty;
        public MHLBannerRequirements requirements = null;
        public bool requireAllStats = true;
        public bool allPlayers = false;
        public bool season1Players = false;
        public bool season2Players = false;
        public bool unlocked = true;
    }

    [Serializable]
    internal sealed class MHLBannerRequirements
    {
        public long goals = 0;
        public long volleyGoals = 0;
        public long assists = 0;
        public long saves = 0;
        public long shots = 0;
        public double goalPercentage = 0;
        public long goalieGames = 0;
        public long skaterGames = 0;
        public long points = 0;
        public long gamesScoredIn = 0;
        public long gamesWith3Goals = 0;
        public long gamesWith5Goals = 0;
        public long gamesWith10Goals = 0;
        public long gamesWith100PercentGoalPercentage = 0;
        public long gamesWith100PercentSavePercentage = 0;
        public long gamesWith10Saves = 0;
        public long gamesWith20Saves = 0;
        public long gamesWith30Saves = 0;
    }

    [Serializable]
    internal sealed class MHLBannerStats
    {
        public long goals = 0;
        public long volleyGoals = 0;
        public long assists = 0;
        public long saves = 0;
        public long wins = 0;
        public long losses = 0;
        public long stickSaves = 0;
        public long bodySaves = 0;
        public long passes = 0;
        public long gamesPlayed = 0;
        public long shots = 0;
        public long goalieGames = 0;
        public long skaterGames = 0;
        public long gamesWith100PercentGoalPercentage = 0;
        public long savePercentageTotalBasisPoints = 0;
        public long savePercentageGames = 0;
        public long gamesScoredIn = 0;
        public long gamesWith3Goals = 0;
        public long gamesWith5Goals = 0;
        public long gamesWith10Goals = 0;
        public long gamesWith100PercentSavePercentage = 0;
        public long gamesWith10Saves = 0;
        public long gamesWith20Saves = 0;
        public long gamesWith30Saves = 0;
    }

    [Serializable]
    internal sealed class MHLBannerLayer
    {
        public string id = string.Empty;
        public string name = string.Empty;
        public string image = string.Empty;
        public int naturalWidth = 0;
        public int naturalHeight = 0;
        public MHLBannerTransform transform = null;
    }

    internal static class MHLRosterData
    {
        private static Dictionary<string, MHLRosterPlayer> _players =
            new Dictionary<string, MHLRosterPlayer>(StringComparer.Ordinal);
        private static Dictionary<string, int> _statXpRates =
            new Dictionary<string, int>(StringComparer.Ordinal);

        internal static bool IsAvailable { get; private set; }
        internal static long IceCap { get; private set; }
        internal static int PlayerCount => _players.Count;
        internal static int GetStatXpRate(string stat) =>
            !string.IsNullOrEmpty(stat) && _statXpRates.TryGetValue(stat, out int rate) ? rate : 0;

        internal static bool TryCalculateStatXpGains(
            string steamId,
            IDictionary<string, double> gameStats,
            int savePercentageBasisPoints,
            out Dictionary<string, double> xpGains)
        {
            xpGains = new Dictionary<string, double>(StringComparer.Ordinal);
            if (!TryFindPlayer(steamId, out MHLRosterPlayer player))
                return false;

            double gameGoals = GameStatValue(gameStats, "goals");
            double gameAssists = GameStatValue(gameStats, "assists");
            double gameShots = GameStatValue(gameStats, "shots");
            double gameSavePercentageGames = savePercentageBasisPoints >= 0 ? 1 : 0;

            foreach (KeyValuePair<string, int> rate in _statXpRates)
            {
                if (rate.Value <= 0)
                    continue;

                double before = StatMetricValue(
                    player, rate.Key, gameStats, savePercentageBasisPoints, false,
                    gameGoals, gameAssists, gameShots, gameSavePercentageGames);
                double after = StatMetricValue(
                    player, rate.Key, gameStats, savePercentageBasisPoints, true,
                    gameGoals, gameAssists, gameShots, gameSavePercentageGames);
                xpGains[rate.Key] = StatXpFor(after, rate.Value) - StatXpFor(before, rate.Value);
            }

            return true;
        }

        private static double StatMetricValue(
            MHLRosterPlayer player,
            string stat,
            IDictionary<string, double> gameStats,
            int savePercentageBasisPoints,
            bool afterGame,
            double gameGoals,
            double gameAssists,
            double gameShots,
            double gameSavePercentageGames)
        {
            double goals = NumericStatValue(player, "goals");
            double assists = NumericStatValue(player, "assists");
            double shots = NumericStatValue(player, "shots");
            if (afterGame)
            {
                goals += gameGoals;
                assists += gameAssists;
                shots += gameShots;
            }

            if (stat == "points")
                return goals + assists;
            if (stat == "goalPercentage")
                return shots > 0 ? goals / shots * 100 : 0;
            if (stat == "savePercentage")
            {
                double games = NumericStatValue(player, "savePercentageGames");
                double totalBasisPoints = NumericStatValue(player, "savePercentageTotalBasisPoints");
                if (afterGame && savePercentageBasisPoints >= 0)
                {
                    games += gameSavePercentageGames;
                    totalBasisPoints += savePercentageBasisPoints;
                }
                return games > 0 ? totalBasisPoints / games / 100 : 0;
            }

            double current = NumericStatValue(player, stat);
            return Math.Max(0, current + (afterGame ? GameStatValue(gameStats, stat) : 0));
        }

        private static double StatXpFor(double value, int rate)
        {
            const double maxSafeInteger = 9007199254740991d;
            return Math.Min(maxSafeInteger, Math.Floor(Math.Max(0, value) * rate));
        }

        private static double GameStatValue(IDictionary<string, double> gameStats, string stat)
        {
            return gameStats != null && gameStats.TryGetValue(stat, out double value)
                ? Math.Max(0, value)
                : 0;
        }

        private static double NumericStatValue(MHLRosterPlayer player, string stat)
        {
            FieldInfo field = typeof(MHLRosterPlayer).GetField(
                stat, BindingFlags.Instance | BindingFlags.Public);
            if (field != null && TryParseStatValue(field.GetValue(player), out double fieldValue))
                return Math.Max(0, fieldValue);

            if (player.extensionData != null
                && player.extensionData.TryGetValue(stat, out object extensionValue)
                && TryParseStatValue(extensionValue, out double parsedValue))
                return Math.Max(0, parsedValue);

            return 0;
        }

        private static bool TryParseStatValue(object value, out double result)
        {
            result = 0;
            if (value is JValue jsonValue)
            {
                if (jsonValue.Type != JTokenType.Integer && jsonValue.Type != JTokenType.Float)
                    return false;
                value = jsonValue.Value;
            }
            if (!(value is IConvertible))
                return false;

            result = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return !double.IsNaN(result) && !double.IsInfinity(result);
        }

        internal static bool TryApply(MHLRosterSnapshot snapshot, out string error)
        {
            error = null;
            if (snapshot == null || snapshot.iceCap < 0 || snapshot.players == null)
            {
                error = "The roster response is missing its Ice Cap or player list.";
                return false;
            }

            var statXpRates = new Dictionary<string, int>(StringComparer.Ordinal);
            if (snapshot.statXp != null)
            {
                foreach (KeyValuePair<string, int> rate in snapshot.statXp)
                {
                    if (string.IsNullOrWhiteSpace(rate.Key) || rate.Value < 0 || rate.Value > 10000)
                    {
                        error = "The roster response contains an invalid stat XP rate.";
                        return false;
                    }
                    statXpRates.Add(rate.Key, rate.Value);
                }
            }

            var players = new Dictionary<string, MHLRosterPlayer>(StringComparer.Ordinal);
            foreach (var player in snapshot.players)
            {
                if (player != null)
                    player.steamId = player.steamId != null ? player.steamId.Trim() : null;
                if (player != null && player.badgeImages == null)
                    player.badgeImages = new string[3];
                if (player != null && (player.badgeTransforms == null || player.badgeTransforms.Length != 3))
                    player.badgeTransforms = new MHLBannerTransform[3];
                if (player != null && (player.defaultBadgeImages == null || player.defaultBadgeImages.Length != 3))
                    player.defaultBadgeImages = new string[3];
                if (player != null && (player.badgeSlots == null || player.badgeSlots.Length != 3))
                    player.badgeSlots = new string[3];
                if (player != null && player.bannerConfig == null)
                    player.bannerConfig = new MHLBannerConfig();
                if (player != null && player.bannerPoses == null)
                    player.bannerPoses = new MHLBannerPose[0];
                if (player != null && player.bannerConfig.badgeTransforms == null)
                    player.bannerConfig.badgeTransforms = new MHLBannerTransform[3];
                if (player != null)
                {
                    if (player.bannerConfig == null)
                        player.bannerConfig = new MHLBannerConfig();
                    if (player.bannerConfig.badgeTransforms == null)
                        player.bannerConfig.badgeTransforms = new MHLBannerTransform[3];
                    for (int i = 0; i < player.bannerConfig.badgeTransforms.Length && i < 3; i++)
                        if (player.bannerConfig.badgeTransforms[i] == null)
                            player.bannerConfig.badgeTransforms[i] = new MHLBannerTransform();
                    if (player.bannerConfig.helmetTransform == null) player.bannerConfig.helmetTransform = new MHLBannerTransform();
                    if (player.bannerConfig.torsoTransform == null) player.bannerConfig.torsoTransform = new MHLBannerTransform();
                    if (player.bannerConfig.stickTransform == null) player.bannerConfig.stickTransform = new MHLBannerTransform();
                    if (player.bannerConfig.puckTransform == null) player.bannerConfig.puckTransform = new MHLBannerTransform();
                    if (player.bannerConfig.bannerTransform == null) player.bannerConfig.bannerTransform = new MHLBannerTransform();
                    if (player.bannerConfig.equippedStats == null)
                        player.bannerConfig.equippedStats = new string[0];
                    if (player.bannerDefaults == null) player.bannerDefaults = new MHLBannerDefaults();
                    if (player.bannerDefaults.badgeTransforms == null) player.bannerDefaults.badgeTransforms = new MHLBannerTransform[0];
                    if (player.bannerDefaults.statTransforms == null) player.bannerDefaults.statTransforms = new MHLBannerTransform[0];
                    if (player.bannerDefaults.statValueTransforms == null) player.bannerDefaults.statValueTransforms = new MHLBannerTransform[0];
                    if (player.bannerDefaults.playerNameTransform == null) player.bannerDefaults.playerNameTransform = new MHLBannerTransform { x = 424.5f, y = 45f, scale = 1f };
                    if (player.bannerDefaults.playerValueTransform == null) player.bannerDefaults.playerValueTransform = new MHLBannerTransform { x = 50f, y = 120f, scale = 1f };
                    if (player.bannerDefaults.layerOrder == null) player.bannerDefaults.layerOrder = new string[0];
                    if (player.bannerLayers == null) player.bannerLayers = new MHLBannerLayer[0];
                    if (player.badges == null) player.badges = new MHLBannerAsset[0];
                    if (player.bannerSprites == null) player.bannerSprites = new MHLBannerAsset[0];
                    if (player.borderSprites == null) player.borderSprites = new MHLBannerAsset[0];
                    if (player.backgroundSprites == null) player.backgroundSprites = new MHLBannerAsset[0];
                    if (player.helmetSprites == null) player.helmetSprites = new MHLBannerAsset[0];
                    if (player.torsoSprites == null) player.torsoSprites = new MHLBannerAsset[0];
                    if (player.stickSprites == null) player.stickSprites = new MHLBannerAsset[0];
                    if (player.puckSprites == null) player.puckSprites = new MHLBannerAsset[0];
                    if (player.statRanks == null) player.statRanks = new Dictionary<string, int>(StringComparer.Ordinal);
                    if (player.unreadBannerNotificationCounts == null)
                        player.unreadBannerNotificationCounts = new Dictionary<string, int>(StringComparer.Ordinal);
                }
                if (player != null)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        if (player.badgeTransforms[i] == null)
                            player.badgeTransforms[i] = new MHLBannerTransform();
                    }
                    if (player.helmetTransform == null) player.helmetTransform = new MHLBannerTransform();
                    if (player.torsoTransform == null) player.torsoTransform = new MHLBannerTransform();
                    if (player.stickTransform == null) player.stickTransform = new MHLBannerTransform();
                    if (player.puckTransform == null) player.puckTransform = new MHLBannerTransform();
                    if (player.bannerTransform == null) player.bannerTransform = new MHLBannerTransform();
                    if (player.equippedStats == null) player.equippedStats = new string[0];
                }
                if (player == null || !IsSteamId(player.steamId) || !IsValidPhotoPath(player.photo)
                    || !IsValidPhotoPath(player.cardArtwork)
                    || player.badgeImages.Length != 3 || !AreValidBadgePaths(player.badgeImages)
                    || player.unreadNotificationCount < 0
                    || HasNegativeNotificationCount(player.unreadBannerNotificationCounts)
                    || player.xp < 0 || player.level < 1
                    || player.skaterValue < 0 || player.goalieValue < 0
                    || player.goals < 0 || player.volleyGoals < 0
                    || player.assists < 0 || player.saves < 0
                    || player.shots < 0 || player.goalieGames < 0 || player.skaterGames < 0
                    || player.gamesWith100PercentGoalPercentage < 0
                    || player.wins < 0 || player.losses < 0)
                {
                    error = "The roster response contains an invalid player entry.";
                    return false;
                }

                if (players.ContainsKey(player.steamId))
                {
                    error = "The roster response contains duplicate Steam IDs.";
                    return false;
                }

                players.Add(player.steamId, player);
            }

            _players = players;
            _statXpRates = statXpRates;
            IceCap = snapshot.iceCap;
            IsAvailable = true;
            Debug.Log("[MHL:UI] Roster applied: players=" + players.Count
                + ", withBannerDefaults=" + CountPlayersWithBannerDefaults(players)
                + ", withCustomLayers=" + CountPlayersWithCustomLayers(players));
            return true;
        }

        internal static bool TryGetValues(string steamId, out long skaterValue, out long goalieValue)
        {
            skaterValue = 0;
            goalieValue = 0;
            if (!TryFindPlayer(steamId, out MHLRosterPlayer player))
                return false;

            skaterValue = player.skaterValue;
            goalieValue = player.goalieValue;
            return true;
        }

        internal static bool TryGetProfileStats(string steamId, out MHLRosterPlayer player)
        {
            return TryFindPlayer(steamId, out player) && player.statsAvailable;
        }

        internal static bool TryGetPlayer(string steamId, out MHLRosterPlayer player)
        {
            return TryFindPlayer(steamId, out player);
        }

        internal static bool TryGetUnreadNotificationCount(string steamId, out int count)
        {
            count = 0;
            if (!TryFindPlayer(steamId, out MHLRosterPlayer player))
                return false;

            count = player.unreadNotificationCount;
            return true;
        }

        private static bool TryFindPlayer(string steamId, out MHLRosterPlayer player)
        {
            player = null;
            string normalizedSteamId = steamId != null ? steamId.Trim() : string.Empty;
            return IsSteamId(normalizedSteamId)
                && _players.TryGetValue(normalizedSteamId, out player);
        }

        internal static string ResolveBannerImage(MHLRosterPlayer player)
        {
            if (player == null) return string.Empty;
            if (!string.IsNullOrEmpty(player.bannerImage)) return player.bannerImage;
            return FirstExtensionString(player,
                "defaultBannerImage", "bannerDefaultImage", "defaultBanner")
                ?? player.defaultBannerImage;
        }

        internal static string ResolveSpriteImage(MHLRosterPlayer player, string category)
        {
            if (player == null) return string.Empty;
            if (string.Equals(category, "Helmets", StringComparison.Ordinal))
            {
                if (!string.IsNullOrEmpty(player.helmetImage)) return player.helmetImage;
                return FirstExtensionString(player,
                    "defaultHelmetImage", "helmetDefaultImage", "defaultHelmet")
                    ?? player.defaultHelmetImage;
            }
            if (string.Equals(category, "Torso", StringComparison.Ordinal))
            {
                if (!string.IsNullOrEmpty(player.torsoImage)) return player.torsoImage;
                return FirstExtensionString(player,
                    "defaultTorsoImage", "torsoDefaultImage", "defaultTorso")
                    ?? player.defaultTorsoImage;
            }
            if (string.Equals(category, "Stick", StringComparison.Ordinal))
            {
                if (!string.IsNullOrEmpty(player.stickImage)) return player.stickImage;
                return FirstExtensionString(player,
                    "defaultStickImage", "stickDefaultImage", "defaultStick")
                    ?? player.defaultStickImage;
            }
            if (string.Equals(category, "Puck", StringComparison.Ordinal))
            {
                if (!string.IsNullOrEmpty(player.puckImage)) return player.puckImage;
                return FirstExtensionString(player,
                    "defaultPuckImage", "puckDefaultImage", "defaultPuck")
                    ?? player.defaultPuckImage;
            }
            return string.Empty;
        }

        internal static string ResolveBadgeImage(MHLRosterPlayer player, int slot)
        {
            if (player == null) return string.Empty;
            if (player.badgeImages != null && slot >= 0 && slot < player.badgeImages.Length
                && !string.IsNullOrEmpty(player.badgeImages[slot]))
                return player.badgeImages[slot];
            if (player.defaultBadgeImages != null && slot >= 0 && slot < player.defaultBadgeImages.Length)
                return player.defaultBadgeImages[slot];
            return string.Empty;
        }

        private static string FirstExtensionString(MHLRosterPlayer player, params string[] keys)
        {
            if (player.extensionData == null) return null;
            foreach (string key in keys)
            {
                if (player.extensionData.TryGetValue(key, out var value) && value != null)
                {
                    string text = value as string;
                    if (!string.IsNullOrEmpty(text)) return text;
                }
            }
            return null;
        }

        internal static MHLRosterSnapshot ForOnlinePlayers()
        {
            var onlineIds = new HashSet<string>(StringComparer.Ordinal);
            var manager = MHLGameApi.Players;
            if (manager != null)
            {
                var onlinePlayers = manager.GetPlayers();
                if (onlinePlayers != null)
                {
                    foreach (var player in onlinePlayers)
                    {
                        if (player == null || player.SteamId == null)
                            continue;

                        string steamId = player.SteamId.Trim();
                        if (IsSteamId(steamId))
                            onlineIds.Add(steamId);
                    }
                }
            }

            var snapshot = new MHLRosterSnapshot
            {
                iceCap = IceCap,
                players = new MHLRosterPlayer[onlineIds.Count]
            };
            int index = 0;
            foreach (string steamId in onlineIds)
            {
                if (_players.TryGetValue(steamId, out var player))
                {
                    snapshot.players[index++] = new MHLRosterPlayer
                    {
                        steamId = player.steamId,
                        name = player.name,
                        unreadNotificationCount = player.unreadNotificationCount,
                        unreadBannerNotificationCounts = player.unreadBannerNotificationCounts,
                        position = player.position,
                        teamName = player.teamName,
                        photo = player.photo,
                        cardArtwork = player.cardArtwork,
                        badgeImages = player.badgeImages,
                        bannerImage = player.bannerImage,
                        borderImage = player.borderImage,
                        helmetImage = player.helmetImage,
                        torsoImage = player.torsoImage,
                        stickImage = player.stickImage,
                        puckImage = player.puckImage,
                        badgeTransforms = player.badgeTransforms,
                        helmetTransform = player.helmetTransform,
                        torsoTransform = player.torsoTransform,
                        stickTransform = player.stickTransform,
                        puckTransform = player.puckTransform,
                        bannerTransform = player.bannerTransform,
                        equippedStats = player.equippedStats,
                        bannerConfig = player.bannerConfig,
                        bannerDefaults = player.bannerDefaults,
                        bannerLayers = player.bannerLayers,
                        badges = player.badges,
                        badgeSlots = player.badgeSlots,
                        bannerSprites = player.bannerSprites,
                        borderSprites = player.borderSprites,
                        backgroundSprites = player.backgroundSprites,
                        helmetSprites = player.helmetSprites,
                        torsoSprites = player.torsoSprites,
                        stickSprites = player.stickSprites,
                        puckSprites = player.puckSprites,
                        statRanks = player.statRanks,
                        defaultBadgeImages = player.defaultBadgeImages,
                        defaultBannerImage = player.defaultBannerImage,
                        defaultBorderImage = player.defaultBorderImage,
                        defaultHelmetImage = player.defaultHelmetImage,
                        defaultTorsoImage = player.defaultTorsoImage,
                        defaultStickImage = player.defaultStickImage,
                        defaultPuckImage = player.defaultPuckImage,
                        skaterValue = player.skaterValue,
                        goalieValue = player.goalieValue,
                        goals = player.goals,
                        volleyGoals = player.volleyGoals,
                        assists = player.assists,
                        saves = player.saves,
                        wins = player.wins,
                        losses = player.losses,
                        stickSaves = player.stickSaves,
                        bodySaves = player.bodySaves,
                        passes = player.passes,
                        gamesPlayed = player.gamesPlayed,
                        savePercentageTotalBasisPoints = player.savePercentageTotalBasisPoints,
                        savePercentageGames = player.savePercentageGames,
                        gamesScoredIn = player.gamesScoredIn,
                        gamesWith3Goals = player.gamesWith3Goals,
                        gamesWith5Goals = player.gamesWith5Goals,
                        gamesWith10Goals = player.gamesWith10Goals,
                        gamesWith100PercentSavePercentage = player.gamesWith100PercentSavePercentage,
                        gamesWith10Saves = player.gamesWith10Saves,
                        gamesWith20Saves = player.gamesWith20Saves,
                        gamesWith30Saves = player.gamesWith30Saves,
                        statsAvailable = player.statsAvailable,
                    };
                }
            }

            if (index != snapshot.players.Length)
                Array.Resize(ref snapshot.players, index);
            return snapshot;
        }

        internal static void Clear()
        {
            _players.Clear();
            _statXpRates.Clear();
            IceCap = 0;
            IsAvailable = false;
        }

        private static int CountPlayersWithBannerDefaults(Dictionary<string, MHLRosterPlayer> players)
        {
            int count = 0;
            foreach (var player in players.Values)
                if (player != null && player.bannerDefaults != null)
                    count++;
            return count;
        }

        private static int CountPlayersWithCustomLayers(Dictionary<string, MHLRosterPlayer> players)
        {
            int count = 0;
            foreach (var player in players.Values)
                if (player != null && player.bannerLayers != null && player.bannerLayers.Length > 0)
                    count++;
            return count;
        }

        private static bool HasNegativeNotificationCount(Dictionary<string, int> counts)
        {
            if (counts == null)
                return false;
            foreach (int count in counts.Values)
                if (count < 0)
                    return true;
            return false;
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

        internal static bool IsValidPhotoPath(string photo)
        {
            if (string.IsNullOrEmpty(photo))
                return true;
            if (!photo.StartsWith("/uploads/", StringComparison.Ordinal))
                return false;

            string fileName = photo.Substring(9);
            int extensionStart = fileName.LastIndexOf('.');
            if (extensionStart != 16 || fileName.Length - extensionStart < 4)
                return false;

            for (int i = 0; i < extensionStart; i++)
            {
                char value = fileName[i];
                if (!((value >= '0' && value <= '9') || (value >= 'a' && value <= 'f')))
                    return false;
            }

            string extension = fileName.Substring(extensionStart + 1);
            return string.Equals(extension, "png", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, "jpg", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, "webp", StringComparison.OrdinalIgnoreCase)
                || string.Equals(extension, "gif", StringComparison.OrdinalIgnoreCase);
        }

        private static bool AreValidBadgePaths(string[] badgeImages)
        {
            foreach (string image in badgeImages)
            {
                if (!string.IsNullOrEmpty(image)
                    && (!image.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                        || !IsValidPhotoPath(image)))
                    return false;
            }
            return true;
        }
    }
}
