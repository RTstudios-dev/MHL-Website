using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace TinyBarnMHL
{
    [HarmonyPatch(typeof(RinkSpawnBehaviour), "SpawnSmallRink")]
    internal static class PrefabShadowPolicy
    {
        private const float SmallRinkShadowDistance = 70f;
        private static bool _shadowDistanceCaptured;
        private static float _originalShadowDistance;
        private static ShadowProjection _originalShadowProjection;
        private static int _originalShadowCascades;

        private static void Postfix(RinkSpawnBehaviour __instance)
        {
            try
            {
                var field = AccessTools.Field(typeof(RinkSpawnBehaviour), "spawnedRinkObjects");
                var roots = field == null ? null : field.GetValue(__instance) as IEnumerable;
                if (roots == null) return;

                foreach (var value in roots)
                {
                    var root = value as GameObject;
                    if (root != null)
                    {
                        DisablePrefabShadows(root);
                        ApplySceneryShadowPolicy(root);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnStubby] PrefabShadowPolicy failed: " + ex.Message);
            }
        }

        private static void DisablePrefabShadows(GameObject root)
        {
            int disabled = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || IsSceneryRenderer(renderer)) continue;
                if (renderer.shadowCastingMode == ShadowCastingMode.Off) continue;

                renderer.shadowCastingMode = ShadowCastingMode.Off;
                disabled++;
            }

            if (disabled > 0)
                Debug.Log("[TinyBarnStubby] PrefabShadowPolicy disabled shadows on "
                          + disabled + " non-scenery renderer(s) in " + root.name + ".");
        }

        internal static void RestoreShadowDistance()
        {
            if (!_shadowDistanceCaptured) return;
            QualitySettings.shadowDistance = _originalShadowDistance;
            QualitySettings.shadowProjection = _originalShadowProjection;
            QualitySettings.shadowCascades = _originalShadowCascades;
            _shadowDistanceCaptured = false;
            Debug.Log("[TinyBarnStubby] Restored global shadow settings after MHL rink teardown.");
        }

        private static void ApplySceneryShadowPolicy(GameObject root)
        {
            int sceneryRenderers = 0;
            int castersDisabled = 0;
            int receiversDisabled = 0;
            var shaderCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || !IsSceneryRenderer(renderer)) continue;
                sceneryRenderers++;

                if (renderer.shadowCastingMode != ShadowCastingMode.Off)
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    castersDisabled++;
                }
                if (renderer.receiveShadows)
                {
                    renderer.receiveShadows = false;
                    receiversDisabled++;
                }

                foreach (var material in renderer.sharedMaterials)
                {
                    string shader = material != null && material.shader != null
                        ? material.shader.name : "<null>";
                    shaderCounts.TryGetValue(shader, out int count);
                    shaderCounts[shader] = count + 1;
                }
            }

            if (!_shadowDistanceCaptured)
            {
                _originalShadowDistance = QualitySettings.shadowDistance;
                _originalShadowProjection = QualitySettings.shadowProjection;
                _originalShadowCascades = QualitySettings.shadowCascades;
                _shadowDistanceCaptured = true;
            }

            QualitySettings.shadowDistance = Mathf.Min(QualitySettings.shadowDistance, SmallRinkShadowDistance);
            QualitySettings.shadowCascades = Mathf.Min(QualitySettings.shadowCascades, 2);

            string shaderSummary = string.Join(", ", shaderCounts.Select(pair => pair.Key + "=" + pair.Value));
            Debug.Log("[TinyBarnStubby] SceneryShadowPolicy rink='" + root.name
                + "' renderers=" + sceneryRenderers
                + " castersDisabled=" + castersDisabled
                + " receiversDisabled=" + receiversDisabled
                + " shadowDistance=" + QualitySettings.shadowDistance
                + " cascades=" + QualitySettings.shadowCascades
                + " shaders=[" + shaderSummary + "].");
        }

        private static bool IsSceneryRenderer(Renderer renderer)
        {
            for (Transform current = renderer.transform; current != null; current = current.parent)
            {
                if (current.gameObject.name.IndexOf("scenery", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }
    }
}