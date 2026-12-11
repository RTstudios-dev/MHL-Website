using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace TinyBarnMHL
{
    internal static class MHLServerBrowserCompatibilityGuard
    {
        private const string HarmonyId = "com.reuben.tinybarn.stubby.serverbrowsercompatibility";
        private const string TrlServerBrowserSortTypeName =
            "ToasterReskinLoader.serverbrowser.ServerBrowserSort+HandleShown_Reapply_Postfix";
        private static Harmony _harmony;
        private static GameObject _monitor;
        private static bool _attempted;

        internal static void Install()
        {
            if (_harmony != null || _monitor != null || _attempted)
                return;

            _monitor = new GameObject("MHLServerBrowserCompatibilityMonitor");
            UnityEngine.Object.DontDestroyOnLoad(_monitor);
            _monitor.AddComponent<MHLServerBrowserCompatibilityMonitor>();
        }

        internal static bool TryInstall()
        {
            if (_harmony != null || _attempted)
                return true;

            Type sortType = AccessTools.TypeByName(TrlServerBrowserSortTypeName);
            if (sortType == null)
                return false;

            MethodInfo target = AccessTools.Method(
                sortType,
                "Postfix",
                new[] { typeof(UIServerBrowser) });
            if (target == null)
                return false;

            MethodInfo prefix = typeof(MHLServerBrowserCompatibilityGuard).GetMethod(
                nameof(SkipTrlServerBrowserSort),
                BindingFlags.Static | BindingFlags.NonPublic);
            if (prefix == null)
            {
                _attempted = true;
                Debug.LogError("[MHL][Compatibility] Could not find TRL server-browser sort guard.");
                return true;
            }

            var harmony = new Harmony(HarmonyId);
            try
            {
                harmony.Patch(target, prefix: new HarmonyMethod(prefix));
                _harmony = harmony;
                _attempted = true;
                Debug.LogWarning("[MHL][Compatibility] Disabled TRL's server-browser re-sort "
                    + "for this game session; the guard remains active if MHL is disabled.");
            }
            catch (Exception ex)
            {
                _attempted = true;
                harmony.UnpatchSelf();
                Debug.LogError("[MHL][Compatibility] Failed to guard TRL server-browser sorting: " + ex);
            }

            return true;
        }

        internal static void StopMonitoring(GameObject monitor)
        {
            if (_monitor != monitor)
                return;

            _monitor = null;
            UnityEngine.Object.Destroy(monitor);
        }

        private static bool SkipTrlServerBrowserSort()
        {
            return false;
        }
    }

    internal sealed class MHLServerBrowserCompatibilityMonitor : MonoBehaviour
    {
        private const float PollIntervalSeconds = 0.25f;
        private const float TimeoutSeconds = 20f;
        private float _nextPollAt;
        private float _timeoutAt;

        private void Awake()
        {
            _timeoutAt = Time.unscaledTime + TimeoutSeconds;
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextPollAt)
                return;

            _nextPollAt = Time.unscaledTime + PollIntervalSeconds;
            if (MHLServerBrowserCompatibilityGuard.TryInstall())
            {
                MHLServerBrowserCompatibilityGuard.StopMonitoring(gameObject);
                return;
            }

            if (Time.unscaledTime >= _timeoutAt)
            {
                Debug.LogWarning("[MHL][Compatibility] TRL server-browser sort was not found; "
                    + "no compatibility guard was applied.");
                MHLServerBrowserCompatibilityGuard.StopMonitoring(gameObject);
            }
        }
    }
}
