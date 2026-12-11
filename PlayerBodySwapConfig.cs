using System;
using System.IO;
using UnityEngine;

namespace TinyBarnMHL
{
    [Serializable]
    public class PlayerBodyPartConfig
    {
        // Name of the part in BOTH the game body and your prefab (case-insensitive).
        public string Name;

        // Retained for compatibility with existing JSON configs. Replacement
        // parts are now always hidden in first person.
        public bool HideInFirstPerson;

        // Extra original objects (by name, anywhere under the body) whose mesh renderers
        // are ALSO switched off when this part is swapped. Empty by default.
        // "Helmet" objects are always protected and ignored here.
        public string[] ExtraHideNames = new string[0];

        // Offset of your custom part relative to the ORIGINAL part's transform.
        public float PosX = 0f, PosY = 0f, PosZ = 0f;
        public float RotX = 0f, RotY = 0f, RotZ = 0f;
        public float Scale = 1f;

        public PlayerBodyPartConfig() { }
        public PlayerBodyPartConfig(string name, bool hideInFirstPerson)
        {
            Name = name;
            HideInFirstPerson = hideInFirstPerson;
        }
    }

    [Serializable]
    public class PlayerBodySwapConfig
    {
        private const string ConfigDirectory = @"C:\Program Files (x86)\Steam\steamapps\common\Puck\config";
        private const string ConfigFileName = "PlayerBodySwapConfig.json";
        private const int CurrentVersion = 6;

        public int Version = CurrentVersion;
        public bool Enabled = true;

        // Which teams get the skeleton bodies: "Both", "Red", "Blue" or "None".
        public string SkeletonTeams = "None";
        // Asset bundle file that sits next to the mod DLL (no extension needed).
        public string BundleFileName = "custom_playerbody";

        // Name of the prefab inside the bundle.
        public string PrefabName = "CustomPlayerBody";

        // GameObject names of the bodies to modify. "(Clone)" is stripped before comparing.
        public string[] TargetNames = new[] { "Player Body (Attacker)" };

        // Part-level flag is retained for older configs; first-person hiding
        // is now always enabled for all replacement parts.
        public PlayerBodyPartConfig[] Parts = new[]
        {
            new PlayerBodyPartConfig("Head", true),
            new PlayerBodyPartConfig("Torso", true),
            new PlayerBodyPartConfig("Groin", true),
        };

        // Copy the custom Torso's material(s) onto the custom Head.
        public bool HeadUsesTorsoMaterial = true;

        // While the swapper is enabled, tint helmets by team (red team = red, blue team = blue).
        // This only changes colour (via a material property block); the helmet is never hidden,
        // moved or replaced, and the tint is removed when the swapper is disabled.
        public bool TeamColorHelmets = true;
        public Color RedHelmetColor = new Color(0.85f, 0.08f, 0.08f, 1f);
        public Color BlueHelmetColor = new Color(0.08f, 0.30f, 0.90f, 1f);

        // Only helmet renderers whose object name contains one of these are tinted...
        public string[] HelmetTintNameContains = new[] { "helmet" };
        // ...unless the name also contains one of these (visor, cage, flag, straps, neck guard stay as-is).
        public string[] HelmetTintExcludeContains = new[] { "visor", "cage", "flag", "strap", "neck" };

        // true  = EVERY mesh renderer on the body is switched off (head, eyes, hair, beards,
        //         torso, groin, pads, ...) except anything Helmet-like and your custom parts.
        // false = only the renderers of the individual parts in "Parts" are switched off.
        public bool HideEntireBody = true;

        // true  = custom parts keep the world size/rotation they were modelled with in Unity
        //         (the original part's scale is cancelled out). Fixes "everything is huge/tiny".
        // false = custom parts just inherit the original part's scale (old behaviour).
        public bool KeepAuthoredScale = true;

        // Original renderers are NOT hidden if their object name, or the name of any parent
        // up to the body root, contains any of these (case-insensitive), e.g. "stick".
        // ("Helmet" is always protected in code and does not need to be listed.)
        public string[] KeepRendererNameContains = new string[0];

        // Logs the hierarchy of the first matched body (names, renderer types, local scale).
        public bool DumpHierarchy = true;

        public const string SkeletonTeamBoth = "Both";
        public const string SkeletonTeamRed = "Red";
        public const string SkeletonTeamBlue = "Blue";
        public const string SkeletonTeamNone = "None";

        public static string NormalizeTeamMode(string value)
        {
            if (string.Equals(value, SkeletonTeamBoth, StringComparison.OrdinalIgnoreCase)) return SkeletonTeamBoth;
            if (string.Equals(value, SkeletonTeamRed, StringComparison.OrdinalIgnoreCase)) return SkeletonTeamRed;
            if (string.Equals(value, SkeletonTeamBlue, StringComparison.OrdinalIgnoreCase)) return SkeletonTeamBlue;
            if (string.Equals(value, SkeletonTeamNone, StringComparison.OrdinalIgnoreCase)) return SkeletonTeamNone;
            return SkeletonTeamNone; // default / unknown / missing
        }

        public static string ConfigPath()
        {
            return Path.Combine(ConfigDirectory, ConfigFileName);
        }

        public static PlayerBodySwapConfig LoadOrCreate()
        {
            string path = ConfigPath();
            try
            {
                Directory.CreateDirectory(ConfigDirectory);
                if (File.Exists(path))
                {
                    var cfg = JsonUtility.FromJson<PlayerBodySwapConfig>(File.ReadAllText(path));
                    if (cfg != null)
                    {
                        if (cfg.Parts == null || cfg.Parts.Length == 0)
                            cfg.Parts = new PlayerBodySwapConfig().Parts;
                        bool needsSave = cfg.Version < CurrentVersion;

                        // v5 migration: the old on/off toggle becomes the team selector.
                        if (cfg.Version < 5)
                        {
                            cfg.SkeletonTeams = cfg.Enabled ? SkeletonTeamBlue : SkeletonTeamNone;
                            cfg.Enabled = true;
                        }
                        if (cfg.Version < 6 && cfg.SkeletonTeams == SkeletonTeamBlue)
                            cfg.SkeletonTeams = SkeletonTeamNone;
                        cfg.SkeletonTeams = NormalizeTeamMode(cfg.SkeletonTeams);
                        foreach (var part in cfg.Parts)
                        {
                            if (part == null || part.HideInFirstPerson) continue;
                            part.HideInFirstPerson = true;
                            needsSave = true;
                        }

                        if (cfg.Version < CurrentVersion)
                            cfg.Version = CurrentVersion;

                        if (needsSave)
                            cfg.Save();
                        return cfg;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[PlayerBodySwap] Config load failed, using defaults: " + e);
            }

            var def = new PlayerBodySwapConfig();
            def.Save();
            return def;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(ConfigDirectory);
                File.WriteAllText(ConfigPath(), JsonUtility.ToJson(this, true));
            }
            catch (Exception e)
            {
                Debug.LogError("[PlayerBodySwap] Could not save config: " + e);
            }
        }
    }
}
