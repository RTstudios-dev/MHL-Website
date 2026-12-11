using System;
using System.Collections;
using HarmonyLib;
using UnityEngine;

namespace TinyBarnMHL
{
    [HarmonyPatch(typeof(RinkSpawnBehaviour), "SpawnSmallRink")]
    internal static class AssetLightingPatch
    {
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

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
                    if (root == null) continue;
                    MatirialFix.FixShaders(root);
                    ConvertUnlitMaterials(root);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnStubby] AssetLightingPatch failed: " + ex.Message);
            }
        }

        private static void ConvertUnlitMaterials(GameObject root)
        {
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
            {
                Debug.LogWarning("[TinyBarnStubby] AssetLightingPatch: URP Lit shader was not found.");
                return;
            }

            int converted = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null) continue;
                var materials = renderer.sharedMaterials;
                bool changed = false;

                for (int i = 0; i < materials.Length; i++)
                {
                    var source = materials[i];
                    if (source == null || source.shader == null || !LooksUnlit(source.shader.name))
                        continue;

                    var replacement = new Material(litShader) { name = source.name + "_MHL_Lit" };
                    CopyTexture(source, replacement, BaseMapId, MainTexId);
                    CopyColor(source, replacement, BaseColorId, ColorId);
                    if (source.HasProperty("_Metallic") && replacement.HasProperty("_Metallic"))
                        replacement.SetFloat("_Metallic", source.GetFloat("_Metallic"));
                    if (source.HasProperty("_Smoothness") && replacement.HasProperty("_Smoothness"))
                        replacement.SetFloat("_Smoothness", source.GetFloat("_Smoothness"));

                    materials[i] = replacement;
                    changed = true;
                    converted++;
                }

                if (changed) renderer.sharedMaterials = materials;
            }

            if (converted > 0)
                Debug.Log("[TinyBarnStubby] AssetLightingPatch converted " + converted + " unlit material(s) to URP Lit.");
        }

        private static bool LooksUnlit(string shaderName)
        {
            return shaderName.IndexOf("unlit", StringComparison.OrdinalIgnoreCase) >= 0
                || shaderName.IndexOf("sprite", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void CopyTexture(Material source, Material target, int preferredId, int fallbackId)
        {
            if (source.HasProperty(preferredId) && target.HasProperty(preferredId))
                target.SetTexture(preferredId, source.GetTexture(preferredId));
            else if (source.HasProperty(fallbackId) && target.HasProperty(preferredId))
                target.SetTexture(preferredId, source.GetTexture(fallbackId));
        }

        private static void CopyColor(Material source, Material target, int preferredId, int fallbackId)
        {
            if (source.HasProperty(preferredId) && target.HasProperty(preferredId))
                target.SetColor(preferredId, source.GetColor(preferredId));
            else if (source.HasProperty(fallbackId) && target.HasProperty(preferredId))
                target.SetColor(preferredId, source.GetColor(fallbackId));
        }
    }
}