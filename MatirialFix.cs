using System.Collections.Generic;
using UnityEngine;

namespace TinyBarnMHL
{
	// ── MatirialFix ──────────────────────────────────────────────────
	//
	// RinkSpawnBehaviour only ever repairs 7 named surfaces (Glass, Ice Top,
	// Ice Bottom, Barrier Bottom Border, Barrier, Pillars, Barrier Top
	// Border) via CaptureMaterialsAndTemplate / ApplyCapturedSurfaceMaterials.
	// Everything else in the spawned SmallRink prefab (spectator booths,
	// hangar pieces, misc props, etc.) keeps whatever material/shader
	// reference it was exported into the "rinkchanges" AssetBundle with,
	// and never gets touched by any runtime fix.
	//
	// OWP's FixDartBoardVisuals doesn't have that gap — it walks every
	// renderer on the spawned object unconditionally and repairs/normalizes
	// the shader on every material it finds, regardless of object name.
	// This class reimplements that same "blanket pass" approach so it can
	// run as a safety net over the whole spawned rink, after (or instead
	// of) the named whitelist swap.
	//
	// Call MatirialFix.FixShaders(gameObject2) once, right after the
	// existing ApplyCapturedSurfaceMaterials(...) calls in
	// RinkSpawnBehaviour.SpawnSmallRink.

	public static class MatirialFix
	{
		// Fallback shader used when a material's shader is missing entirely
		// (name lookup fails) rather than just stale/unlinked.
		private const string FallbackShaderName = "Universal Render Pipeline/Lit";

		// Reasonable ceiling for emission intensity. Bundle materials
		// exported from the editor sometimes carry an emission color baked
		// at editor exposure, which reads as "blown out"/wrong once lit by
		// the game's actual runtime lighting.
		private const float MaxEmissionChannel = 2.0f;

		public static int FixShaders(GameObject root, bool alsoEnableDisabledRenderers = false)
		{
			if (root == null)
			{
				Debug.LogWarning("[TinyBarnStubby] MatirialFix.FixShaders called with a null root — skipped.");
				return 0;
			}

			int enabledGoCount = 0;
			int enabledRendererCount = 0;
			int fixedShaderCount = 0;
			int normalizedLitCount = 0;

			Shader fallbackShader = Shader.Find(FallbackShaderName);

			Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
			foreach (Renderer renderer in renderers)
			{
				if (renderer == null)
				{
					continue;
				}

				if (alsoEnableDisabledRenderers)
				{
					if (!renderer.gameObject.activeSelf)
					{
						renderer.gameObject.SetActive(true);
						enabledGoCount++;
					}
					if (!renderer.enabled)
					{
						renderer.enabled = true;
						enabledRendererCount++;
					}
				}

				// sharedMaterials is intentional here: these materials came from
				// AssetBundle.LoadAsset and are already shared across every
				// instance spawned from this bundle load, so repairing them
				// once here fixes every current and future spawn without
				// instantiating a per-renderer copy.
				Material[] materials = renderer.sharedMaterials;
				bool changedAny = false;

				for (int i = 0; i < materials.Length; i++)
				{
					Material mat = materials[i];
					if (mat == null)
					{
						continue;
					}

					bool shaderBroken = mat.shader == null
						|| mat.shader.name == "Hidden/InternalErrorShader"
						|| mat.shader.passCount == 0;

					if (shaderBroken)
					{
						if (fallbackShader != null)
						{
							mat.shader = fallbackShader;
							fixedShaderCount++;
							changedAny = true;
						}
					}
					else
					{
						// Bundles can carry a shader reference that matches by
						// name but isn't the project's actual compiled variant —
						// re-resolving by name and reassigning fixes materials
						// that render black/pink/flat despite looking "valid".
						Shader resolved = Shader.Find(mat.shader.name);
						if (resolved != null && resolved != mat.shader)
						{
							mat.shader = resolved;
							fixedShaderCount++;
							changedAny = true;
						}
					}

					if (NormalizeLitEmission(mat))
					{
						normalizedLitCount++;
						changedAny = true;
					}
				}

				if (changedAny)
				{
					renderer.sharedMaterials = materials;
				}
			}

			Debug.Log(string.Format(
				"[TinyBarnStubby] MatirialFix — enabled {0} GO(s), {1} renderer(s), fixed {2} shader(s), light-normalized {3} lit material(s).",
				enabledGoCount, enabledRendererCount, fixedShaderCount, normalizedLitCount));

			return fixedShaderCount + normalizedLitCount;
		}

		// Returns true if the material was a lit material and its emission
		// state/intensity was adjusted.
		private static bool NormalizeLitEmission(Material mat)
		{
			if (mat == null || mat.shader == null)
			{
				return false;
			}

			bool isLit = mat.shader.name.IndexOf("Lit", System.StringComparison.OrdinalIgnoreCase) >= 0;
			if (!isLit || !mat.HasProperty("_EmissionColor"))
			{
				return false;
			}

			Color emission = mat.GetColor("_EmissionColor");
			bool hasEmission = emission.maxColorComponent > 0.001f;
			bool changed = false;

			// Keep the emission keyword truthful — a nonzero _EmissionColor with
			// _EMISSION disabled (or vice versa) is a common bundle-export
			// mismatch and causes inconsistent-looking "lit" surfaces.
			bool keywordEnabled = mat.IsKeywordEnabled("_EMISSION");
			if (hasEmission != keywordEnabled)
			{
				if (hasEmission)
				{
					mat.EnableKeyword("_EMISSION");
				}
				else
				{
					mat.DisableKeyword("_EMISSION");
				}
				changed = true;
			}

			// Clamp editor-exposure emission spikes down to something sane
			// under the game's actual runtime lighting.
			if (hasEmission && emission.maxColorComponent > MaxEmissionChannel)
			{
				float scale = MaxEmissionChannel / emission.maxColorComponent;
				Color clamped = new Color(emission.r * scale, emission.g * scale, emission.b * scale, emission.a);
				mat.SetColor("_EmissionColor", clamped);
				changed = true;
			}

			return changed;
		}
	}
}
