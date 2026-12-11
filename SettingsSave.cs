using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using MyMod.Shadows;
using MyMod.Trees;
using MyMod.Scenery;

namespace TinyBarnMHL
{
    /// <summary>
    /// Persists the client-side settings on MyModUI's Settings tab — Stick
    /// Shadow, Skeleton Player Bodies, Sun Intensity, Destroy Sun, Tree Density,
    /// Hide Scenery,
    /// PassPractice's rebindable keybinds, and each pass ability's Power/
    /// Height tuning multipliers — to a small JSON file in the game's
    /// config folder, and re-applies them at startup.
    ///
    /// Deliberately excluded: which scenery/rink is selected. That stays a
    /// per-session choice and is never written here.
    ///
    /// Wiring:
    ///   - MyModUI's toggle/slider/button callbacks call the SetXxx methods
    ///     below whenever the player changes something, which saves to disk
    ///     immediately.
    ///   - Class1.OnEnable calls LoadAndApply() once, after LightingSetup,
    ///     StickShadowToggle and SettingsSave itself have all been added to
    ///     the controller object, to push the saved values into those live
    ///     systems on startup.
    /// </summary>
    public class SettingsSave : MonoBehaviour
    {
        public static SettingsSave Instance { get; private set; }

        [Serializable]
        private class SettingsData
        {
            public bool stickShadowsEnabled = true;
            public float sunIntensity = 0f;
            public bool sunDestroyed = false;
            public int treeDensityIndex = 1; // Medium
            public bool sceneryHidden = false;
            public bool nightSkyboxEnabled = true;

            // PassPractice rebindable keybinds. JsonUtility serializes enum
            // fields directly (as their underlying int), so these round-trip
            // fine without any extra conversion step.
            public Key groundPassFrontKey = Key.G;
            public Key groundPassBackKey = Key.F;
            public Key highPassFrontKey = Key.C;
            public Key highPassBackKey = Key.X;
            public Key customPassKey = Key.None;
            public Key customPass2Key = Key.None;
            public Key customPass3Key = Key.None;

            // Whether this player has ever pressed F2 to open the MHL menu
            // (across all sessions, not just this one). Drives the periodic
            // chat-reminder nag in MyModUI — once true, the nag stops for
            // good, so this is never reset back to false.
            public bool hasPressedF2 = false;
            public bool menuPromptEnabled = true;
            public bool skeletonPlayerBodiesEnabled = true;

            // Per-ability tuning multipliers for PassPractice's pass math
            // (see PassPractice.FirePuck/AirPass). 1.0 = untouched baseline
            // behavior. Ground passes have no lift, so only Power applies
            // there; Height is stored for them too for uniformity but never
            // read.
            public float groundPassFrontPower = 1f;
            public float groundPassBackPower = 1f;
            public float highPassFrontPower = 1f;
            public float highPassFrontHeight = 1f;
            public float highPassBackPower = 1f;
            public float highPassBackHeight = 1f;
            public float groundPassFrontRandomness = 1f;
            public float groundPassBackRandomness = 1f;
            public float highPassFrontRandomness = 1f;
            public float highPassBackRandomness = 1f;
            public float customPassDistance = PassPractice.DefaultCustomDistance;
            public float customPassPower = PassPractice.DefaultCustomPower;
            public float customPassRandomDirectionRange = PassPractice.DefaultCustomRandomDirectionRange;
            public float customPassHeight = PassPractice.DefaultCustomHeight;
            public float customPassSpawnHeight = PassPractice.DefaultCustomSpawnHeight;
            public float customPassSpawnDirection = PassPractice.DefaultCustomSpawnDirection;
            public float customPassLeadDistance = PassPractice.DefaultCustomLeadDistance;
            public float groundPassFrontSpinForce = PassPractice.DefaultSpinForce;
            public float groundPassBackSpinForce = PassPractice.DefaultSpinForce;
            public float highPassFrontSpinForce = PassPractice.DefaultSpinForce;
            public float highPassBackSpinForce = PassPractice.DefaultSpinForce;
            public float customPassSpinForce = 1f;
            public float customPass2Distance = PassPractice.DefaultCustomDistance;
            public float customPass2Power = PassPractice.DefaultCustomPower;
            public float customPass2RandomDirectionRange = PassPractice.DefaultCustomRandomDirectionRange;
            public float customPass2Height = PassPractice.DefaultCustomHeight;
            public float customPass2SpawnHeight = PassPractice.DefaultCustomSpawnHeight;
            public float customPass2SpawnDirection = PassPractice.DefaultCustomSpawnDirection;
            public float customPass2LeadDistance = PassPractice.DefaultCustomLeadDistance;
            public float customPass2SpinForce = 1f;
            public float customPass3Distance = PassPractice.DefaultCustomDistance;
            public float customPass3Power = PassPractice.DefaultCustomPower;
            public float customPass3RandomDirectionRange = PassPractice.DefaultCustomRandomDirectionRange;
            public float customPass3Height = PassPractice.DefaultCustomHeight;
            public float customPass3SpawnHeight = PassPractice.DefaultCustomSpawnHeight;
            public float customPass3SpawnDirection = PassPractice.DefaultCustomSpawnDirection;
            public float customPass3LeadDistance = PassPractice.DefaultCustomLeadDistance;
            public float customPass3SpinForce = 1f;
            public int passTuningVersion = 6;
        }

        private static readonly string[] DensityLevels = { "Low", "Medium", "High", "Very High" };

        // Fixed install location for the game's config folder.
        private const string ConfigDir = @"C:\Program Files (x86)\Steam\steamapps\common\Puck\config";
        private const string SettingsFileName = "mhl_settings.json";

        private SettingsData _data = new SettingsData();
        private string _filePath;
        private bool _loaded;
        private bool _applying; // true while LoadAndApply is pushing values out, to avoid re-saving them

        public bool StickShadowsEnabled => _data.stickShadowsEnabled;
        public float SunIntensity => _data.sunIntensity;
        public bool SunDestroyed => _data.sunDestroyed;
        public int TreeDensityIndex => _data.treeDensityIndex;
        public bool SceneryHidden => _data.sceneryHidden;
        public bool NightSkyboxEnabled => _data.nightSkyboxEnabled;
        public bool HasPressedF2 => _data.hasPressedF2;
        public bool MenuPromptEnabled => _data.menuPromptEnabled;
        public bool SkeletonPlayerBodiesEnabled => _data.skeletonPlayerBodiesEnabled;

        public float GetPassPower(PassPracticeAbility ability)
        {
            switch (ability)
            {
                case PassPracticeAbility.GroundPassFront: return _data.groundPassFrontPower;
                case PassPracticeAbility.GroundPassBack: return _data.groundPassBackPower;
                case PassPracticeAbility.HighPassFront: return _data.highPassFrontPower;
                case PassPracticeAbility.HighPassBack: return _data.highPassBackPower;
                default: return 1f;
            }
        }

        // Meaningless for the two ground-pass abilities (no lift component),
        // but harmless to store/return for them — callers just won't use it.
        public float GetPassHeight(PassPracticeAbility ability)
        {
            switch (ability)
            {
                case PassPracticeAbility.HighPassFront: return _data.highPassFrontHeight;
                case PassPracticeAbility.HighPassBack: return _data.highPassBackHeight;
                default: return 1f;
            }
        }

        public float GetPassRandomness(PassPracticeAbility ability)
        {
            switch (ability)
            {
                case PassPracticeAbility.GroundPassFront: return _data.groundPassFrontRandomness;
                case PassPracticeAbility.GroundPassBack: return _data.groundPassBackRandomness;
                case PassPracticeAbility.HighPassFront: return _data.highPassFrontRandomness;
                case PassPracticeAbility.HighPassBack: return _data.highPassBackRandomness;
                default: return 1f;
            }
        }

        private void Awake()
        {
            Instance = this;
            _filePath = ResolveSettingsFilePath();
        }

        // Uses the game's config folder at the standard Steam install path.
        // If that folder can't be created (different install drive/path,
        // non-Windows, permissions, etc.) falls back to a folder next to the
        // plugin DLL so settings still persist somewhere instead of failing
        // silently.
        private string ResolveSettingsFilePath()
        {
            try
            {
                Directory.CreateDirectory(ConfigDir);
                return Path.Combine(ConfigDir, SettingsFileName);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MyMod] SettingsSave: couldn't use \"" + ConfigDir
                    + "\" (" + ex.Message + "); falling back to the plugin folder.");
                string pluginDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                return Path.Combine(pluginDir ?? ".", SettingsFileName);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ── Called from MyModUI whenever the player changes a setting ────
        public void SetStickShadowsEnabled(bool enabled)
        {
            _data.stickShadowsEnabled = enabled;
            Save();
        }

        public void SetSunIntensity(float intensity)
        {
            _data.sunIntensity = Mathf.Clamp01(intensity);
            Save();
        }

        public void SetSunDestroyed(bool destroyed)
        {
            _data.sunDestroyed = destroyed;
            Save();
        }

        public void SetTreeDensityIndex(int index)
        {
            _data.treeDensityIndex = index;
            Save();
        }

        public void SetSceneryHidden(bool hidden)
        {
            _data.sceneryHidden = hidden;
            Save();
        }

        public void SetNightSkyboxEnabled(bool enabled)
        {
            _data.nightSkyboxEnabled = enabled;
            Save();
            NightTime.Instance?.Refresh();
        }

        public void SetMenuPromptEnabled(bool enabled)
        {
            _data.menuPromptEnabled = enabled;
            Save();
        }

        public void SetSkeletonPlayerBodiesEnabled(bool enabled)
        {
            _data.skeletonPlayerBodiesEnabled = enabled;
            PlayerBodySwapper.Instance?.SetEnabled(enabled);
            Save();
        }

        // Called once — the first time this player ever presses F2 to open
        // the MHL menu. After that it's a permanent no-op, so MyModUI's
        // reminder check never has to write it more than once.
        public void SetHasPressedF2(bool pressed)
        {
            if (_data.hasPressedF2 == pressed) return;
            _data.hasPressedF2 = pressed;
            Save();
        }

        // ── Called from PassPractice whenever the player rebinds an ability ──
        public void SetPassPracticeKeybind(PassPracticeAbility ability, Key key)
        {
            switch (ability)
            {
                case PassPracticeAbility.GroundPassFront: _data.groundPassFrontKey = key; break;
                case PassPracticeAbility.GroundPassBack: _data.groundPassBackKey = key; break;
                case PassPracticeAbility.HighPassFront: _data.highPassFrontKey = key; break;
                case PassPracticeAbility.HighPassBack: _data.highPassBackKey = key; break;
                case PassPracticeAbility.CustomPass1: _data.customPassKey = key; break;
                case PassPracticeAbility.CustomPass2: _data.customPass2Key = key; break;
                case PassPracticeAbility.CustomPass3: _data.customPass3Key = key; break;
            }
            Save();
        }

        // ── Called from MyModUI's pass-value sliders ──────────────────────
        public void SetPassPower(PassPracticeAbility ability, float value)
        {
            switch (ability)
            {
                case PassPracticeAbility.GroundPassFront: _data.groundPassFrontPower = value; break;
                case PassPracticeAbility.GroundPassBack: _data.groundPassBackPower = value; break;
                case PassPracticeAbility.HighPassFront: _data.highPassFrontPower = value; break;
                case PassPracticeAbility.HighPassBack: _data.highPassBackPower = value; break;
            }
            Save();
        }

        public void SetPassHeight(PassPracticeAbility ability, float value)
        {
            switch (ability)
            {
                case PassPracticeAbility.HighPassFront: _data.highPassFrontHeight = value; break;
                case PassPracticeAbility.HighPassBack: _data.highPassBackHeight = value; break;
                // Ground passes have no lift component — nothing to store.
                default: break;
            }
            Save();
        }

        public void SetPassRandomness(PassPracticeAbility ability, float value)
        {
            switch (ability)
            {
                case PassPracticeAbility.GroundPassFront: _data.groundPassFrontRandomness = value; break;
                case PassPracticeAbility.GroundPassBack: _data.groundPassBackRandomness = value; break;
                case PassPracticeAbility.HighPassFront: _data.highPassFrontRandomness = value; break;
                case PassPracticeAbility.HighPassBack: _data.highPassBackRandomness = value; break;
            }
            Save();
        }

        public void SetCustomDistance(float value) { SetCustomDistance(PassPracticeAbility.CustomPass1, value); }
        public void SetCustomPower(float value) { SetCustomPower(PassPracticeAbility.CustomPass1, value); }
        public void SetCustomRandomDirectionRange(float value) { SetCustomRandomDirectionRange(PassPracticeAbility.CustomPass1, value); }
        public void SetCustomHeight(float value) { SetCustomHeight(PassPracticeAbility.CustomPass1, value); }
        public void SetCustomSpawnHeight(float value) { SetCustomSpawnHeight(PassPracticeAbility.CustomPass1, value); }
        public void SetCustomSpawnDirection(float value) { SetCustomSpawnDirection(PassPracticeAbility.CustomPass1, value); }
        public void SetCustomLeadDistance(float value) { SetCustomLeadDistance(PassPracticeAbility.CustomPass1, value); }

        public void SetCustomDistance(PassPracticeAbility ability, float value) { SetCustomValue(ability, value, CustomValue.Distance); }
        public void SetCustomPower(PassPracticeAbility ability, float value) { SetCustomValue(ability, value, CustomValue.Power); }
        public void SetCustomRandomDirectionRange(PassPracticeAbility ability, float value) { SetCustomValue(ability, value, CustomValue.RandomDirection); }
        public void SetCustomHeight(PassPracticeAbility ability, float value) { SetCustomValue(ability, value, CustomValue.Height); }
        public void SetCustomSpawnHeight(PassPracticeAbility ability, float value) { SetCustomValue(ability, value, CustomValue.SpawnHeight); }
        public void SetCustomSpawnDirection(PassPracticeAbility ability, float value) { SetCustomValue(ability, value, CustomValue.SpawnDirection); }
        public void SetCustomLeadDistance(PassPracticeAbility ability, float value) { SetCustomValue(ability, value, CustomValue.LeadDistance); }

        private enum CustomValue { Distance, Power, RandomDirection, Height, SpawnHeight, SpawnDirection, LeadDistance }

        private void SetCustomValue(PassPracticeAbility ability, float value, CustomValue customValue)
        {
            bool slot2 = ability == PassPracticeAbility.CustomPass2;
            bool slot3 = ability == PassPracticeAbility.CustomPass3;
            switch (customValue)
            {
                case CustomValue.Distance:
                    if (slot2) _data.customPass2Distance = value; else if (slot3) _data.customPass3Distance = value; else _data.customPassDistance = value;
                    break;
                case CustomValue.Power:
                    value = Mathf.Min(value, PassPractice.MaxCustomPassPower);
                    if (slot2) _data.customPass2Power = value; else if (slot3) _data.customPass3Power = value; else _data.customPassPower = value;
                    break;
                case CustomValue.RandomDirection:
                    value = Mathf.Min(value, PassPractice.MaxCustomPassDirectionDegrees);
                    if (slot2) _data.customPass2RandomDirectionRange = value; else if (slot3) _data.customPass3RandomDirectionRange = value; else _data.customPassRandomDirectionRange = value;
                    break;
                case CustomValue.Height:
                    value = Mathf.Min(value, PassPractice.MaxCustomPassValue);
                    if (slot2) _data.customPass2Height = value; else if (slot3) _data.customPass3Height = value; else _data.customPassHeight = value;
                    break;
                case CustomValue.SpawnHeight:
                    value = Mathf.Min(value, PassPractice.MaxCustomPassValue);
                    if (slot2) _data.customPass2SpawnHeight = value; else if (slot3) _data.customPass3SpawnHeight = value; else _data.customPassSpawnHeight = value;
                    break;
                case CustomValue.SpawnDirection:
                    value = Mathf.Min(value, PassPractice.MaxCustomPassDirectionDegrees);
                    if (slot2) _data.customPass2SpawnDirection = value; else if (slot3) _data.customPass3SpawnDirection = value; else _data.customPassSpawnDirection = value;
                    break;
                case CustomValue.LeadDistance:
                    value = Mathf.Min(value, PassPractice.MaxCustomPassValue);
                    if (slot2) _data.customPass2LeadDistance = value; else if (slot3) _data.customPass3LeadDistance = value; else _data.customPassLeadDistance = value;
                    break;
            }
            Save();
        }

        public void SetPassSpinForce(PassPracticeAbility ability, float value)
        {
            switch (ability)
            {
                case PassPracticeAbility.GroundPassFront: _data.groundPassFrontSpinForce = value; break;
                case PassPracticeAbility.GroundPassBack: _data.groundPassBackSpinForce = value; break;
                case PassPracticeAbility.HighPassFront: _data.highPassFrontSpinForce = value; break;
                case PassPracticeAbility.HighPassBack: _data.highPassBackSpinForce = value; break;
                case PassPracticeAbility.CustomPass1: _data.customPassSpinForce = Mathf.Min(value, PassPractice.MaxCustomPassValue); break;
                case PassPracticeAbility.CustomPass2: _data.customPass2SpinForce = Mathf.Min(value, PassPractice.MaxCustomPassValue); break;
                case PassPracticeAbility.CustomPass3: _data.customPass3SpinForce = Mathf.Min(value, PassPractice.MaxCustomPassValue); break;
            }
            Save();
        }

        // ── Persistence ───────────────────────────────────────────────────
        public void Save()
        {
            // Don't write back out while we're the ones applying loaded
            // values to the live systems — those calls aren't new player
            // choices, so they shouldn't retrigger a save.
            if (_applying) return;

            try
            {
                string dir = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);

                string json = JsonUtility.ToJson(_data, true);
                File.WriteAllText(_filePath, json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MyMod] SettingsSave: failed to save settings: " + ex.Message);
            }
        }

        public void Load()
        {
            try
            {
                if (File.Exists(_filePath))
                {
                    string json = File.ReadAllText(_filePath);
                    var parsed = JsonUtility.FromJson<SettingsData>(json);
                    if (parsed != null)
                    {
                        if (parsed.passTuningVersion < 1)
                        {
                            parsed.groundPassFrontRandomness = 1f;
                            parsed.groundPassBackRandomness = 1f;
                            parsed.highPassFrontRandomness = 1f;
                            parsed.highPassBackRandomness = 1f;
                            parsed.passTuningVersion = 1;
                        }

                        if (parsed.passTuningVersion < 2)
                        {
                            parsed.customPassDistance = PassPractice.DefaultCustomDistance;
                            parsed.customPassPower = PassPractice.DefaultCustomPower;
                            parsed.customPassRandomDirectionRange = PassPractice.DefaultCustomRandomDirectionRange;
                            parsed.customPassHeight = PassPractice.DefaultCustomHeight;
                            parsed.customPassSpawnHeight = PassPractice.DefaultCustomSpawnHeight;
                            parsed.customPassSpawnDirection = PassPractice.DefaultCustomSpawnDirection;
                            parsed.customPassLeadDistance = PassPractice.DefaultCustomLeadDistance;
                            parsed.passTuningVersion = 2;
                        }

                        if (parsed.passTuningVersion < 3)
                        {
                            parsed.groundPassFrontSpinForce = 1f;
                            parsed.groundPassBackSpinForce = 1f;
                            parsed.highPassFrontSpinForce = 1f;
                            parsed.highPassBackSpinForce = 1f;
                            parsed.customPassSpinForce = 1f;
                            parsed.passTuningVersion = 3;
                        }

                        if (parsed.passTuningVersion < 4)
                        {
                            parsed.customPass2Key = Key.None;
                            parsed.customPass3Key = Key.None;
                            parsed.customPass2Distance = PassPractice.DefaultCustomDistance;
                            parsed.customPass2Power = PassPractice.DefaultCustomPower;
                            parsed.customPass2RandomDirectionRange = PassPractice.DefaultCustomRandomDirectionRange;
                            parsed.customPass2Height = PassPractice.DefaultCustomHeight;
                            parsed.customPass2SpawnHeight = PassPractice.DefaultCustomSpawnHeight;
                            parsed.customPass2SpawnDirection = PassPractice.DefaultCustomSpawnDirection;
                            parsed.customPass2LeadDistance = PassPractice.DefaultCustomLeadDistance;
                            parsed.customPass2SpinForce = 1f;
                            parsed.customPass3Distance = PassPractice.DefaultCustomDistance;
                            parsed.customPass3Power = PassPractice.DefaultCustomPower;
                            parsed.customPass3RandomDirectionRange = PassPractice.DefaultCustomRandomDirectionRange;
                            parsed.customPass3Height = PassPractice.DefaultCustomHeight;
                            parsed.customPass3SpawnHeight = PassPractice.DefaultCustomSpawnHeight;
                            parsed.customPass3SpawnDirection = PassPractice.DefaultCustomSpawnDirection;
                            parsed.customPass3LeadDistance = PassPractice.DefaultCustomLeadDistance;
                            parsed.customPass3SpinForce = 1f;
                            parsed.passTuningVersion = 4;
                        }

                        if (parsed.passTuningVersion < 5)
                        {
                            parsed.groundPassFrontSpinForce = PassPractice.DefaultSpinForce;
                            parsed.groundPassBackSpinForce = PassPractice.DefaultSpinForce;
                            parsed.highPassFrontSpinForce = PassPractice.DefaultSpinForce;
                            parsed.highPassBackSpinForce = PassPractice.DefaultSpinForce;
                            parsed.passTuningVersion = 5;
                        }

                        if (parsed.passTuningVersion < 6)
                        {
                            parsed.groundPassFrontSpinForce = PassPractice.DefaultSpinForce;
                            parsed.groundPassBackSpinForce = PassPractice.DefaultSpinForce;
                            parsed.highPassFrontSpinForce = PassPractice.DefaultSpinForce;
                            parsed.highPassBackSpinForce = PassPractice.DefaultSpinForce;
                            parsed.passTuningVersion = 6;
                        }

                        if (parsed.passTuningVersion < 7)
                        {
                            parsed.nightSkyboxEnabled = true;
                            parsed.passTuningVersion = 7;
                        }

                        if (parsed.passTuningVersion < 8)
                        {
                            parsed.skeletonPlayerBodiesEnabled = true;
                            parsed.passTuningVersion = 8;
                        }

                        _data = parsed;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MyMod] SettingsSave: failed to load settings, using defaults: " + ex.Message);
                _data = new SettingsData();
            }
            finally
            {
                _loaded = true;
            }
        }

        /// <summary>
        /// Loads the saved settings (if not already loaded) and pushes them
        /// into the live systems. Safe to call even if some of those systems
        /// aren't ready yet — it just skips whichever ones are missing.
        /// </summary>
        public void LoadAndApply()
        {
            if (!_loaded) Load();
            ClampCustomPassValues();

            _applying = true;
            try
            {
                StickShadowToggle.Instance?.SetStickShadowsEnabled(_data.stickShadowsEnabled);
                PlayerBodySwapper.Instance?.SetEnabled(_data.skeletonPlayerBodiesEnabled);

                var lighting = LightingSetup.Active;
                if (lighting != null)
                {
                    // Suppress/restore first — it's what builds or tears
                    // down the replacement skybox that the intensity value
                    // then drives.
                    lighting.SetLightingSuppressed(_data.sunDestroyed);
                    lighting.SetSunIntensity(_data.sunIntensity);
                }

                if (_data.treeDensityIndex >= 0 && _data.treeDensityIndex < DensityLevels.Length)
                    ApplyTreeDensity(_data.treeDensityIndex);

                SceneryRowCreator.Instance?.SetSceneryHidden(_data.sceneryHidden);
                NightTime.Instance?.Refresh();

                var passPractice = PassPractice.Instance;
                if (passPractice != null)
                {
                    passPractice.SetKeybind(PassPracticeAbility.GroundPassFront, _data.groundPassFrontKey);
                    passPractice.SetKeybind(PassPracticeAbility.GroundPassBack, _data.groundPassBackKey);
                    passPractice.SetKeybind(PassPracticeAbility.HighPassFront, _data.highPassFrontKey);
                    passPractice.SetKeybind(PassPracticeAbility.HighPassBack, _data.highPassBackKey);
                    passPractice.SetKeybind(PassPracticeAbility.CustomPass, _data.customPassKey);
                    passPractice.SetKeybind(PassPracticeAbility.CustomPass2, _data.customPass2Key);
                    passPractice.SetKeybind(PassPracticeAbility.CustomPass3, _data.customPass3Key);

                    passPractice.SetPowerMultiplier(PassPracticeAbility.GroundPassFront, _data.groundPassFrontPower);
                    passPractice.SetPowerMultiplier(PassPracticeAbility.GroundPassBack, _data.groundPassBackPower);
                    passPractice.SetPowerMultiplier(PassPracticeAbility.HighPassFront, _data.highPassFrontPower);
                    passPractice.SetPowerMultiplier(PassPracticeAbility.HighPassBack, _data.highPassBackPower);
                    passPractice.SetHeightMultiplier(PassPracticeAbility.HighPassFront, _data.highPassFrontHeight);
                    passPractice.SetHeightMultiplier(PassPracticeAbility.HighPassBack, _data.highPassBackHeight);
                    passPractice.SetRandomnessMultiplier(PassPracticeAbility.GroundPassFront, _data.groundPassFrontRandomness);
                    passPractice.SetRandomnessMultiplier(PassPracticeAbility.GroundPassBack, _data.groundPassBackRandomness);
                    passPractice.SetRandomnessMultiplier(PassPracticeAbility.HighPassFront, _data.highPassFrontRandomness);
                    passPractice.SetRandomnessMultiplier(PassPracticeAbility.HighPassBack, _data.highPassBackRandomness);
                    passPractice.SetCustomDistance(_data.customPassDistance);
                    passPractice.SetCustomPower(_data.customPassPower);
                    passPractice.SetCustomRandomDirectionRange(_data.customPassRandomDirectionRange);
                    passPractice.SetCustomHeight(_data.customPassHeight);
                    passPractice.SetCustomSpawnHeight(_data.customPassSpawnHeight);
                    passPractice.SetCustomSpawnDirection(_data.customPassSpawnDirection);
                    passPractice.SetCustomLeadDistance(_data.customPassLeadDistance);
                    passPractice.SetSpinForce(PassPracticeAbility.GroundPassFront, _data.groundPassFrontSpinForce);
                    passPractice.SetSpinForce(PassPracticeAbility.GroundPassBack, _data.groundPassBackSpinForce);
                    passPractice.SetSpinForce(PassPracticeAbility.HighPassFront, _data.highPassFrontSpinForce);
                    passPractice.SetSpinForce(PassPracticeAbility.HighPassBack, _data.highPassBackSpinForce);
                    passPractice.SetSpinForce(PassPracticeAbility.CustomPass, _data.customPassSpinForce);
                    passPractice.SetSpinForce(PassPracticeAbility.CustomPass2, _data.customPass2SpinForce);
                    passPractice.SetSpinForce(PassPracticeAbility.CustomPass3, _data.customPass3SpinForce);
                    ApplyCustomPassSettings(passPractice, PassPracticeAbility.CustomPass2,
                        _data.customPass2Distance, _data.customPass2Power, _data.customPass2RandomDirectionRange,
                        _data.customPass2Height, _data.customPass2SpawnHeight, _data.customPass2SpawnDirection,
                        _data.customPass2LeadDistance);
                    ApplyCustomPassSettings(passPractice, PassPracticeAbility.CustomPass3,
                        _data.customPass3Distance, _data.customPass3Power, _data.customPass3RandomDirectionRange,
                        _data.customPass3Height, _data.customPass3SpawnHeight, _data.customPass3SpawnDirection,
                        _data.customPass3LeadDistance);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError("[MyMod] SettingsSave: failed to apply settings: " + ex);
            }
            finally
            {
                _applying = false;
            }
        }

        private void ClampCustomPassValues()
        {
            _data.customPassPower = Mathf.Min(_data.customPassPower, PassPractice.MaxCustomPassPower);
            _data.customPass2Power = Mathf.Min(_data.customPass2Power, PassPractice.MaxCustomPassPower);
            _data.customPass3Power = Mathf.Min(_data.customPass3Power, PassPractice.MaxCustomPassPower);
            _data.customPassRandomDirectionRange = Mathf.Min(
                _data.customPassRandomDirectionRange, PassPractice.MaxCustomPassDirectionDegrees);
            _data.customPass2RandomDirectionRange = Mathf.Min(
                _data.customPass2RandomDirectionRange, PassPractice.MaxCustomPassDirectionDegrees);
            _data.customPass3RandomDirectionRange = Mathf.Min(
                _data.customPass3RandomDirectionRange, PassPractice.MaxCustomPassDirectionDegrees);
            _data.customPassSpawnDirection = Mathf.Min(
                _data.customPassSpawnDirection, PassPractice.MaxCustomPassDirectionDegrees);
            _data.customPass2SpawnDirection = Mathf.Min(
                _data.customPass2SpawnDirection, PassPractice.MaxCustomPassDirectionDegrees);
            _data.customPass3SpawnDirection = Mathf.Min(
                _data.customPass3SpawnDirection, PassPractice.MaxCustomPassDirectionDegrees);
        }

        private static void ApplyCustomPassSettings(PassPractice passPractice, PassPracticeAbility ability,
            float distance, float power, float randomDirectionRange, float height,
            float spawnHeight, float spawnDirection, float leadDistance)
        {
            passPractice.SetCustomDistance(ability, distance);
            passPractice.SetCustomPower(ability, power);
            passPractice.SetCustomRandomDirectionRange(ability, randomDirectionRange);
            passPractice.SetCustomHeight(ability, height);
            passPractice.SetCustomSpawnHeight(ability, spawnHeight);
            passPractice.SetCustomSpawnDirection(ability, spawnDirection);
            passPractice.SetCustomLeadDistance(ability, leadDistance);
        }

        private void ApplyTreeDensity(int index)
        {
            switch (DensityLevels[index])
            {
                case "Low": TreeDensity.Instance.SetDensityLow(); break;
                case "Medium": TreeDensity.Instance.SetDensityMedium(); break;
                case "High": TreeDensity.Instance.SetDensityHigh(); break;
                case "Very High": TreeDensity.Instance.SetDensityVeryHigh(); break;
            }
        }
    }
}
