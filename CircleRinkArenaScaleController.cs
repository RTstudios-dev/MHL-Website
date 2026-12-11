using System;
using System.Reflection;
using UnityEngine;
using Unity.Netcode;

namespace TinyBarnMHL
{
    /// <summary>
    /// Adjusts CompetitiveAdjustments' arena scale while CircleRink is spawned.
    /// CompetitiveAdjustments is optional, so all access is resolved through reflection.
    /// </summary>
    public class CircleRinkArenaScaleController : MonoBehaviour
    {
        private const string CircleRinkName = "CircleRink";
        private const float CircleRinkScale = 1.005f;
        private const float ResetScale = 0f;
        private const float RecheckIntervalSeconds = 1.5f;

        private float nextCheckTime;
        private bool? lastCircleRinkActive;
        private bool loggedMissingCompAdjust;

        private void OnEnable()
        {
            nextCheckTime = 0f;
            lastCircleRinkActive = null;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheckTime)
                return;

            nextCheckTime = Time.unscaledTime + RecheckIntervalSeconds;

            NetworkManager networkManager = NetworkManager.Singleton;
            if (networkManager == null || !networkManager.IsServer)
                return;

            bool circleRinkActive = IsCircleRinkActive();
            if (lastCircleRinkActive.HasValue && lastCircleRinkActive.Value == circleRinkActive)
                return;

            float scale = circleRinkActive ? CircleRinkScale : ResetScale;
            if (ApplyArenaScale(scale, circleRinkActive))
            {
                lastCircleRinkActive = circleRinkActive;
                Debug.Log("[TinyBarnMHL] CircleRink "
                    + (circleRinkActive ? "spawned; set" : "despawned; reset")
                    + " ArenaScaleX and ArenaScaleZ to " + scale + ".");
            }
        }

        private void OnDisable()
        {
            NetworkManager networkManager = NetworkManager.Singleton;
            if (networkManager != null && networkManager.IsServer)
                ApplyArenaScale(ResetScale, false);

            lastCircleRinkActive = null;
        }

        // Reads the cached RinkContext instead of a full-scene
        // FindObjectsByType<Transform> scan every 1.5s.
        private static bool IsCircleRinkActive()
        {
            return RinkContext.HasActiveRink
                && string.Equals(RinkContext.ActiveRinkName, CircleRinkName, StringComparison.OrdinalIgnoreCase);
        }

        private bool ApplyArenaScale(float scale, bool enableArenaTweaks)
        {
            try
            {
                Type configManagerType = FindType("CompetitiveAdjustments.ConfigManager");
                if (configManagerType == null)
                {
                    LogMissingCompAdjust();
                    return false;
                }

                PropertyInfo configProperty = configManagerType.GetProperty(
                    "Config", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                object config = configProperty?.GetValue(null);
                if (config == null)
                    return false;

                object compAdjust = GetMember(config.GetType(), config, "CompAdjust");
                if (compAdjust == null)
                    return false;

                Type compAdjustType = compAdjust.GetType();
                if (!SetMember(compAdjustType, compAdjust, "ArenaScaleX", scale)
                    || !SetMember(compAdjustType, compAdjust, "ArenaScaleZ", scale)
                    || !SetMember(compAdjustType, compAdjust, "EnableArenaTweaks", enableArenaTweaks))
                    return false;

                PersistConfig(configManagerType);
                ApplyAndBroadcast();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[TinyBarnMHL] ApplyArenaScale failed: " + ex);
                return false;
            }
        }

        private void LogMissingCompAdjust()
        {
            if (loggedMissingCompAdjust)
                return;

            loggedMissingCompAdjust = true;
            Debug.LogWarning("[TinyBarnMHL] CompetitiveAdjustments.ConfigManager not found; CircleRink arena scale is inactive.");
        }

        private static object GetMember(Type type, object instance, string memberName)
        {
            FieldInfo field = type.GetField(memberName, BindingFlags.Public | BindingFlags.Instance);
            if (field != null)
                return field.GetValue(instance);

            PropertyInfo property = type.GetProperty(memberName, BindingFlags.Public | BindingFlags.Instance);
            return property?.GetValue(instance);
        }

        private static bool SetMember(Type type, object instance, string memberName, object value)
        {
            FieldInfo field = type.GetField(memberName, BindingFlags.Public | BindingFlags.Instance);
            if (field != null)
            {
                field.SetValue(instance, value);
                return true;
            }

            PropertyInfo property = type.GetProperty(memberName, BindingFlags.Public | BindingFlags.Instance);
            if (property != null && property.CanWrite)
            {
                property.SetValue(instance, value);
                return true;
            }

            Debug.LogWarning("[TinyBarnMHL] Could not find writable member '" + memberName + "'.");
            return false;
        }

        private static void PersistConfig(Type configManagerType)
        {
            string[] methodNames = { "SaveConfig", "Save", "WriteConfig" };
            for (int i = 0; i < methodNames.Length; i++)
            {
                MethodInfo method = configManagerType.GetMethod(
                    methodNames[i], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                    null, Type.EmptyTypes, null);
                if (method == null)
                    continue;

                method.Invoke(null, null);
                return;
            }
        }

        private static void ApplyAndBroadcast()
        {
            Type applyServiceType = FindType("CompetitiveAdjustments.ConfigApplyService");
            MethodInfo apply = applyServiceType?.GetMethod(
                "ApplyAndBroadcast", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null, Type.EmptyTypes, null);
            if (apply != null)
            {
                apply.Invoke(null, null);
                return;
            }

            Type goalNetTweaksType = FindType("DashFallMod.GoalNetTweaks");
            MethodInfo refreshAll = goalNetTweaksType?.GetMethod(
                "RefreshAll", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (refreshAll != null)
            {
                ParameterInfo[] parameters = refreshAll.GetParameters();
                refreshAll.Invoke(null, parameters.Length == 0 ? null : new object[] { false });
            }
        }

        private static Type FindType(string fullName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type type = assembly.GetType(fullName, false);
                if (type != null)
                    return type;
            }

            return null;
        }
    }
}