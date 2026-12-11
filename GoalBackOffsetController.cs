// GoalBackOffsetController.cs — watches which TinyBarnStubby rink is currently
// spawned and sets CompetitiveAdjustments' GoalBackOffset to the correct value
// for that rink, automatically, with no admin intervention required.
//
// Why this touches CompetitiveAdjustments' config instead of moving the Goal
// transforms ourselves: GoalBackOffset is the exact knob DashFallMod.GoalNetTweaks
// already reads every refresh (SyncGoals -> cfg.GoalBackOffset) and re-applies on
// its own 1 Hz tick / level spawn / pregame hooks. Writing the same value it
// already understands means we get all of its existing baseline-capture, cloth-safe
// transform writes, and goal-line pin logic for free instead of fighting it with a
// second, competing position write.
//
// Uses reflection rather than a hard assembly reference so this file compiles and
// safely no-ops if CompetitiveAdjustments isn't installed on a given server.

using System;
using System.Reflection;
using UnityEngine;
using Unity.Netcode;

namespace TinyBarnMHL
{
    public class GoalBackOffsetController : MonoBehaviour
    {
        // ── Rink → offset table ──────────────────────────────────────────
        // Keys match the root GameObject names TinyBarnStubby spawns rinks
        // under (see RinkSpawnBehaviour.SpawnSmallRink / MyModUI.RinkOptions).
        private const string SmallRinkName  = "Smallrink";
        private const string CircleRinkName = "CircleRink";
        private const string SqaureRinkName = "SqaureRink"; // sic — matches the actual asset/prefab name

        private const float SmallRinkOffset  = -9.95f;
        private const float CircleRinkOffset = -12.46f;
        private const float SqaureRinkOffset = -22.8f;

        // If true, GoalBackOffset is force-enabled whenever we apply a rink's
        // offset. GoalNetTweaks only reads GoalBackOffset when
        // EnableGoalNetTweaks is true, so without this an admin who has that
        // toggle off would see no effect at all. Set to false if you'd rather
        // this only ever adjust the number and never flip the toggle itself.
        private const bool ForceEnableGoalNetTweaks = true;

        private const float RecheckIntervalSeconds = 1.5f; // matches RinkSpawnBehaviour's watchdog cadence

        private float _nextCheckTime;
        private string _lastAppliedRink; // null = vanilla/no tracked rink applied yet
        private bool _loggedMissingCompAdjust;

        private void OnEnable()
        {
            _nextCheckTime = 0f;
            _lastAppliedRink = null;
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextCheckTime) return;
            _nextCheckTime = Time.unscaledTime + RecheckIntervalSeconds;

            string activeRink = GetTrackedActiveRinkName();

            // Nothing tracked is spawned (vanilla rink, or a rink we don't have
            // a mapping for) — leave CompetitiveAdjustments' config alone rather
            // than guessing, so an admin's own vanilla-rink settings survive.
            if (activeRink == null) return;

            if (string.Equals(activeRink, _lastAppliedRink, StringComparison.Ordinal)) return;

            float offset = GetOffsetForRink(activeRink);
            if (ApplyGoalBackOffset(offset))
            {
                _lastAppliedRink = activeRink;
                Debug.Log($"[TinyBarnStubby] Detected '{activeRink}'; set GoalBackOffset to {offset}.");
            }
        }

        // Reads the cached RinkContext (set once by RinkSpawnBehaviour when a
        // rink finishes spawning) instead of running its own
        // FindObjectsByType<Transform> scan of the whole scene every 1.5s.
        // Still normalizes to our three known rink-name constants so the rest
        // of this class (GetOffsetForRink, the switch statement) is unchanged.
        private static string GetTrackedActiveRinkName()
        {
            if (!RinkContext.HasActiveRink) return null;

            string name = RinkContext.ActiveRinkName;
            if (string.Equals(name, SmallRinkName, StringComparison.OrdinalIgnoreCase)) return SmallRinkName;
            if (string.Equals(name, CircleRinkName, StringComparison.OrdinalIgnoreCase)) return CircleRinkName;
            if (string.Equals(name, SqaureRinkName, StringComparison.OrdinalIgnoreCase)) return SqaureRinkName;
            return null; // spawned rink doesn't match any rink we have a GoalBackOffset mapping for
        }

        private static float GetOffsetForRink(string rinkName)
        {
            switch (rinkName)
            {
                case SmallRinkName: return SmallRinkOffset;
                case CircleRinkName: return CircleRinkOffset;
                case SqaureRinkName: return SqaureRinkOffset;
                default: return 0f;
            }
        }

        // Writes GoalBackOffset onto CompetitiveAdjustments' live config via
        // reflection, then asks GoalNetTweaks to reapply immediately (rather
        // than waiting up to a second for its own 1 Hz tick).
        private bool ApplyGoalBackOffset(float offset)
        {
            try
            {
                NetworkManager networkManager = NetworkManager.Singleton;
                if (networkManager == null || !networkManager.IsServer)
                    return false;

                Type configManagerType = AccessTools_TypeByName("CompetitiveAdjustments.ConfigManager");
                if (configManagerType == null)
                {
                    if (!_loggedMissingCompAdjust)
                    {
                        _loggedMissingCompAdjust = true;
                        Debug.LogWarning("[TinyBarnStubby] CompetitiveAdjustments.ConfigManager not found — GoalBackOffset auto-adjust is inactive.");
                    }
                    return false;
                }

                // CompetitiveAdjustments.ConfigManager.Config.CompAdjust  (all static)
                PropertyInfo configProp = configManagerType.GetProperty("Config", BindingFlags.Public | BindingFlags.Static)
                                           ?? configManagerType.GetProperty("Config", BindingFlags.NonPublic | BindingFlags.Static);
                object configInstance = configProp?.GetValue(null);
                if (configInstance == null)
                {
                    Debug.LogWarning("[TinyBarnStubby] CompetitiveAdjustments.ConfigManager.Config is null — skipping GoalBackOffset apply this pass.");
                    return false;
                }

                FieldInfo compAdjustField = configInstance.GetType().GetField("CompAdjust", BindingFlags.Public | BindingFlags.Instance);
                PropertyInfo compAdjustProp = compAdjustField == null
                    ? configInstance.GetType().GetProperty("CompAdjust", BindingFlags.Public | BindingFlags.Instance)
                    : null;

                object compAdjust = compAdjustField != null
                    ? compAdjustField.GetValue(configInstance)
                    : compAdjustProp?.GetValue(configInstance);

                if (compAdjust == null)
                {
                    Debug.LogWarning("[TinyBarnStubby] CompAdjust config section not found — skipping GoalBackOffset apply this pass.");
                    return false;
                }

                Type compAdjustType = compAdjust.GetType();

                SetMember(compAdjustType, compAdjust, "GoalBackOffset", offset);

                if (ForceEnableGoalNetTweaks)
                    SetMember(compAdjustType, compAdjust, "EnableGoalNetTweaks", true);

                PersistConfig(configManagerType);
                ApplyAndBroadcast();

                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[TinyBarnStubby] ApplyGoalBackOffset failed: " + ex);
                return false;
            }
        }

        private static void PersistConfig(Type configManagerType)
        {
            string[] saveMethodNames = { "SaveConfig", "Save", "WriteConfig" };
            for (int i = 0; i < saveMethodNames.Length; i++)
            {
                MethodInfo save = configManagerType.GetMethod(
                    saveMethodNames[i], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                    null, Type.EmptyTypes, null);
                if (save == null) continue;

                save.Invoke(null, null);
                return;
            }

            Debug.LogWarning("[TinyBarnStubby] CompetitiveAdjustments config save method was not found; GoalBackOffset is applied for this session only.");
        }

        private static void ApplyAndBroadcast()
        {
            Type applyServiceType = AccessTools_TypeByName("CompetitiveAdjustments.ConfigApplyService");
            MethodInfo apply = applyServiceType?.GetMethod(
                "ApplyAndBroadcast", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null, Type.EmptyTypes, null);
            if (apply != null)
            {
                apply.Invoke(null, null);
                return;
            }

            Debug.LogWarning("[TinyBarnStubby] CompetitiveAdjustments.ConfigApplyService.ApplyAndBroadcast was not found; using direct goal refresh.");
            Type goalNetTweaksType = AccessTools_TypeByName("DashFallMod.GoalNetTweaks");
            MethodInfo refreshAll = goalNetTweaksType?.GetMethod("RefreshAll", BindingFlags.Public | BindingFlags.Static);
            if (refreshAll != null)
            {
                var parameters = refreshAll.GetParameters();
                refreshAll.Invoke(null, parameters.Length == 0 ? null : new object[] { false });
            }
        }

        private static void SetMember(Type type, object instance, string memberName, object value)
        {
            FieldInfo field = type.GetField(memberName, BindingFlags.Public | BindingFlags.Instance);
            if (field != null)
            {
                field.SetValue(instance, value);
                return;
            }

            PropertyInfo prop = type.GetProperty(memberName, BindingFlags.Public | BindingFlags.Instance);
            if (prop != null && prop.CanWrite)
            {
                prop.SetValue(instance, value);
                return;
            }

            Debug.LogWarning($"[TinyBarnStubby] Could not find writable member '{memberName}' on {type.FullName}.");
        }

        // Small helper: search all currently loaded assemblies for a type by
        // full name, since we don't have a project reference to either mod.
        private static Type AccessTools_TypeByName(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType(fullName, throwOnError: false);
                if (t != null) return t;
            }
            return null;
        }
    }
}
