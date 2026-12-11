// MyModUISettings.cs — persists MyModUI's menu settings to disk (per player,
// client-side) so they're restored automatically the next time the game is
// launched, instead of resetting to defaults every session.
//
// Storage: reuses the shared PonceMods ModHub config folder (same place
// ModHubConfig.cs already keeps other Ponce mod configs), as
// config/ModHub/MHL_UISettings.json. Nothing here talks to the network —
// this is purely local, client-side UI state, same as ModHubConfig's other
// consumers.
//
// Optional: to also remember which tab (Rink/Settings) was last open, add
// at the top of SelectTab(int tabIndex):
//
//        MyModUISettings.Current.LastTab = tabIndex;
//        MyModUISettings.Save();
//
// and change SelectTab(1) in CreateUI() to SelectTab(MyModUISettings.Current.LastTab).
//
// Adding more settings later: add a field to UISettingsData below, read it
// wherever you build that control, save it in that control's change
// callback — Save() always writes the whole object, so nothing else needs
// to change.

using System;
using UnityEngine;
using PonceMods.Shared;

namespace MyMod.UI
{
    /// <summary>
    /// Plain data bag of everything the MHL menu should remember between
    /// game sessions. Add new fields here as new settings/toggles are added
    /// to the UI — JsonUtility will pick them up automatically as long as
    /// they're public (or [SerializeField]) and of a serializable type.
    /// </summary>
    [Serializable]
    public class UISettingsData
    {
        public int LastTab = 1;            // 1 = Rink tab, 2 = Settings tab

        // ── Puck ring style (Settings tab) ─────────────────────────────
        // PuckRingSaved stays false until the player changes the ring
        // style at least once, so older settings files (which lack these
        // fields) fall back to the built-in defaults: grey at 50% opacity.
        public bool  PuckRingSaved   = false;
        public float PuckRingR       = 0.5f;
        public float PuckRingG       = 0.5f;
        public float PuckRingB       = 0.5f;
        public float PuckRingOpacity = 0.5f;

        public bool ScoreboardBackgroundSaved = false;
        public bool ScoreboardBackgroundEnabled = true;
        public bool CustomTopScoreboardSaved = false;
        public bool CustomTopScoreboardEnabled = true;
        public bool CustomLeaderboardSaved = false;
        public bool CustomLeaderboardEnabled = true;
        public bool MhlNaModeSaved = false;
        public bool MhlNaModeEnabled = false;
    }

    /// <summary>
    /// Loads/saves <see cref="UISettingsData"/> to the shared ModHub config
    /// folder as JSON. Safe to call Load()/Save() as often as needed — both
    /// are cheap, synchronous, and swallow their own errors (falling back to
    /// defaults / logging) so a bad or missing file never breaks the UI.
    /// </summary>
    public static class MyModUISettings
    {
        private const string SettingsFileName = "MHL_UISettings.json";

        private static UISettingsData _current;
        private static bool _loaded;

        /// <summary>
        /// The current settings in memory. Always non-null — defaults are
        /// used until/unless Load() finds a saved file. Mutate this directly
        /// then call Save() to persist.
        /// </summary>
        public static UISettingsData Current
        {
            get
            {
                if (_current == null)
                    _current = new UISettingsData();
                return _current;
            }
            private set => _current = value;
        }

        public static bool ScoreboardBackgroundEnabled
        {
            get
            {
                Load();
                return !Current.ScoreboardBackgroundSaved || Current.ScoreboardBackgroundEnabled;
            }
        }

        public static void SetScoreboardBackgroundEnabled(bool enabled)
        {
            Load();
            Current.ScoreboardBackgroundEnabled = enabled;
            Current.ScoreboardBackgroundSaved = true;
            Save();
        }

        public static bool CustomTopScoreboardEnabled
        {
            get
            {
                Load();
                return !Current.CustomTopScoreboardSaved || Current.CustomTopScoreboardEnabled;
            }
        }

        public static void SetCustomTopScoreboardEnabled(bool enabled)
        {
            Load();
            Current.CustomTopScoreboardEnabled = enabled;
            Current.CustomTopScoreboardSaved = true;
            Save();
        }

        public static bool CustomLeaderboardEnabled
        {
            get
            {
                Load();
                return !Current.CustomLeaderboardSaved || Current.CustomLeaderboardEnabled;
            }
        }

        public static void SetCustomLeaderboardEnabled(bool enabled)
        {
            Load();
            Current.CustomLeaderboardEnabled = enabled;
            Current.CustomLeaderboardSaved = true;
            Save();
        }

        public static bool MhlNaModeEnabled
        {
            get
            {
                Load();
                return Current.MhlNaModeSaved && Current.MhlNaModeEnabled;
            }
        }

        public static bool MhlClientFeaturesEnabled => !MhlNaModeEnabled;

        public static void SetMhlNaModeEnabled(bool enabled)
        {
            Load();
            Current.MhlNaModeEnabled = enabled;
            Current.MhlNaModeSaved = true;
            Save();
        }

        /// <summary>
        /// Reads the saved settings file (if any) into <see cref="Current"/>.
        /// Safe to call multiple times — only actually re-reads from disk if
        /// forceReload is true or nothing has been loaded yet this session.
        /// Falls back to defaults (and logs) if the file is missing, on a
        /// dedicated server, or fails to parse.
        /// </summary>
        public static void Load(bool forceReload = false)
        {
            if (_loaded && !forceReload)
                return;

            _loaded = true;

            try
            {
                if (ModHubConfig.IsDedicatedServer())
                {
                    // No per-player UI on a dedicated server — just use defaults.
                    Current = new UISettingsData();
                    return;
                }

                string json = ModHubConfig.ReadConfig(SettingsFileName);
                if (string.IsNullOrEmpty(json))
                {
                    Current = new UISettingsData();
                    return;
                }

                var loaded = JsonUtility.FromJson<UISettingsData>(json);
                Current = loaded ?? new UISettingsData();
                Debug.Log("[MyMod] Loaded UI settings from " + SettingsFileName);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MyMod] Failed to load UI settings, using defaults: " + ex.Message);
                Current = new UISettingsData();
            }
        }

        /// <summary>
        /// Writes <see cref="Current"/> to disk immediately. Call this right
        /// after changing any setting (e.g. in a Toggle's ChangeEvent
        /// callback) so it survives even if the game is closed uncleanly.
        /// </summary>
        public static void Save()
        {
            try
            {
                if (ModHubConfig.IsDedicatedServer())
                    return;

                string json = JsonUtility.ToJson(Current, prettyPrint: true);
                bool ok = ModHubConfig.WriteConfig(SettingsFileName, json);
                if (!ok)
                    Debug.LogWarning("[MyMod] Failed to save UI settings (write returned false).");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MyMod] Failed to save UI settings: " + ex.Message);
            }
        }
    }
}
