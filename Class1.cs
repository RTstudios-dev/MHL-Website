using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using HarmonyLib;
using System.Reflection;

namespace TinyBarnMHL
{
    // ── Entry point ──────────────────────────────────────────────────
    public class Class1 : IPuckPlugin
    {
        private static GameObject controllerObject;

        private static Harmony harmony;

        public bool OnEnable()
        {
            Debug.Log("[TinyBarnMHL] Enabled");
            try
            {
                LogBuildIdentity();
                MHLServerBrowserCompatibilityGuard.Install();
                UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
                UnityEngine.SceneManagement.SceneManager.activeSceneChanged += OnActiveSceneChanged;
                HandleScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[TinyBarnStubby] OnEnable failed: " + ex);
                return false;
            }
        }

        private static void LogBuildIdentity()
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            AssemblyInformationalVersionAttribute versionAttribute =
                assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
            string version = versionAttribute != null
                ? versionAttribute.InformationalVersion
                : "not-stamped";
            string moduleVersionId = assembly.ManifestModule.ModuleVersionId.ToString("D");

            Debug.Log("[TinyBarnMHL] Build " + version
                + " | MVID=" + moduleVersionId
                + " | Assembly=" + assembly.Location);
        }

        public bool OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= OnActiveSceneChanged;

            RemoveHarmonyPatches();

            if (controllerObject != null)
            {
                UnityEngine.Object.Destroy(controllerObject);
                controllerObject = null;
            }
            Debug.Log("[TinyBarnStubby] Disabled");
            return true;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            HandleScene(scene);
        }

        private void OnActiveSceneChanged(Scene oldScene, Scene newScene)
        {
            HandleScene(newScene);
        }

        private void HandleScene(Scene scene)
        {
            if (!scene.IsValid())
                return;

            bool isGameplayScene = RinkSpawnBehaviour.IsSupportedArenaScene(scene);
            if (isGameplayScene)
            {
                if (!EnsureHarmonyPatches())
                    return;

                EnsureController();
                Debug.Log("[TinyBarnStubby] Gameplay scene detected; enabling mod behavior.");
                SetGameplayComponentsEnabled(true);
            }
            else
            {
                RemoveHarmonyPatches();
                Debug.Log("[TinyBarnStubby] Non-gameplay scene detected; disabling mod behavior and Harmony patches.");
                SetGameplayComponentsEnabled(false);
            }
        }

        private static void EnsureController()
        {
            if (controllerObject != null)
                return;

            controllerObject = new GameObject("TinyBarnMHLController");
            UnityEngine.Object.DontDestroyOnLoad(controllerObject);
            controllerObject.AddComponent<RinkSpawnBehaviour>();
            controllerObject.AddComponent<RinkBoundsEnforcer>();
            controllerObject.AddComponent<MinimapTextureSwapper>();
            controllerObject.AddComponent<GoalBackOffsetController>();
            controllerObject.AddComponent<CircleRinkArenaScaleController>();
            controllerObject.AddComponent<PositionSelectCameraOffsetController>();
            controllerObject.AddComponent<BaseRinkCollisionRemoval>();
            controllerObject.AddComponent<RinkNetworkAuthority>();
            controllerObject.AddComponent<RinkVoteManager>();
            controllerObject.AddComponent<NightTime>();
            controllerObject.AddComponent<MyMod.UI.MyModUI>();
            controllerObject.AddComponent<LightingSetup>();
            controllerObject.AddComponent<MyMod.Shadows.StickShadowToggle>();
            controllerObject.AddComponent<MyMod.Scenery.SceneryRowCreator>();
            controllerObject.AddComponent<PassPractice>();
            controllerObject.AddComponent<PuckHeightRing>();
            controllerObject.AddComponent<PlayerBodySwapper>();
            controllerObject.AddComponent<SettingsSave>();
            controllerObject.AddComponent<MHLWebsiteLoginRunner>();
            controllerObject.AddComponent<MHLIceCapSync>();
            controllerObject.AddComponent<MHLGameStatsTracker>();
            controllerObject.AddComponent<MHLGameIntroSequence>();
            controllerObject.AddComponent<MHLPerformanceDiagnostics>();
            controllerObject.AddComponent<MHLGameplayBudget>();

            // Push saved settings into the systems above now that they all exist.
            SettingsSave.Instance?.LoadAndApply();
        }

        private static bool EnsureHarmonyPatches()
        {
            if (harmony != null)
                return true;

            var newHarmony = new Harmony("com.reuben.tinybarn.stubby");
            try
            {
                newHarmony.PatchAll(Assembly.GetExecutingAssembly());
                harmony = newHarmony;
                Debug.Log("[TinyBarnMHL] Harmony patching complete.");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[TinyBarnMHL] Harmony patching failed: " + ex);
                newHarmony.UnpatchSelf();
                return false;
            }
        }

        private static void RemoveHarmonyPatches()
        {
            if (harmony == null)
                return;

            harmony.UnpatchSelf();
            harmony = null;
        }

        private static void SetGameplayComponentsEnabled(bool enabled)
        {
            if (controllerObject == null)
                return;

            MHLGameplayBudget budget = controllerObject.GetComponent<MHLGameplayBudget>();
            if (!enabled && budget != null)
                budget.enabled = false;

            foreach (var component in controllerObject.GetComponents<Behaviour>())
            {
                if (component == null
                    || component is MHLWebsiteLoginRunner
                    || component is MHLGameplayBudget)
                    continue;

                component.enabled = enabled;
            }

            if (enabled && budget != null)
                budget.enabled = true;
        }
    }
}
