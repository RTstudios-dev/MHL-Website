using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityObject = UnityEngine.Object;

namespace TinyBarnMHL
{
	// Token: 0x02000006 RID: 6
	public class RinkSpawnBehaviour : MonoBehaviour
	{
		// Token: 0x0600001D RID: 29 RVA: 0x00002E61 File Offset: 0x00001061
		private void OnEnable()
		{
			this.LoadBundle();
			UnityEngine.SceneManagement.SceneManager.sceneLoaded += this.OnSceneLoaded;
			UnityEngine.SceneManagement.SceneManager.activeSceneChanged += this.OnActiveSceneChanged;
			this.HandleCurrentScene();
		}

		// Token: 0x0600001E RID: 30 RVA: 0x00002E98 File Offset: 0x00001098
		private void OnDisable()
		{
			UnityEngine.SceneManagement.SceneManager.sceneLoaded -= this.OnSceneLoaded;
			UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= this.OnActiveSceneChanged;
			bool flag = this.spawnCoroutine != null;
			if (flag)
			{
				base.StopCoroutine(this.spawnCoroutine);
			}
			this.spawnCoroutine = null;
			RinkContext.ClearActiveRink();
		}

		// ── NEW: watchdog that catches match/arena resets that don't fire a scene-load event ──
		private void Update()
		{
			using (MHLPerformanceDiagnostics.Measure(MHLPerformanceMetric.RinkWatchdog))
				UpdateCore();
		}

		private void UpdateCore()
		{
			if (Time.time < this.nextWatchdogCheckTime) return;
			this.nextWatchdogCheckTime = Time.time + WatchdogIntervalSeconds;

			Scene activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
			if (!RinkSpawnBehaviour.IsSupportedArenaScene(activeScene)) return;

			bool selectedRinkMissing = !this.IsSelectedRinkPresent();
			// The full transform walk is only meaningful when the selected rink is
			// already missing. In the steady state this removes the expensive scan.
			bool baseRinkReappeared = selectedRinkMissing && this.DetectBaseRinkObjectsPresent();

			if ((selectedRinkMissing || baseRinkReappeared) && this.spawnCoroutine == null)
			{
				Debug.Log(string.Format(
					"[TinyBarnStubby] Watchdog: map needs reapplying (missing selected rink: {0}, stock rink detected: {1}). Reapplying {2}.",
					selectedRinkMissing, baseRinkReappeared, string.IsNullOrEmpty(this.selectedRinkName) ? "Smallrink" : this.selectedRinkName));
				this.spawnCoroutine = base.StartCoroutine(this.DeleteThenSpawn());
			}
		}

		private bool IsSelectedRinkPresent()
		{
			if (this.spawnedRinkObjects.Any(go => go != null))
			{
				return true;
			}

			string expectedName = string.IsNullOrEmpty(this.selectedRinkName) ? "Smallrink" : this.selectedRinkName;
			foreach (Transform transform in UnityObject.FindObjectsByType<Transform>())
			{
				if (transform != null && transform.parent == null && string.Equals(transform.name, expectedName, StringComparison.OrdinalIgnoreCase))
				{
					this.spawnedRinkObjects.Add(transform.gameObject);
					return true;
				}
			}

			return false;
		}

		// ── NEW: detects whether stock rink pieces have reappeared (e.g. after a match reset) ──
		private bool DetectBaseRinkObjectsPresent()
		{
			int boardsLayer = LayerMask.NameToLayer("Boards");
			int iceLayer = LayerMask.NameToLayer("Ice");

			foreach (Transform t in UnityObject.FindObjectsByType<Transform>())
			{
				if (t == null) continue;
				GameObject go = t.gameObject;

				// Skip our own spawned rink and everything under it — it reuses names like
				// "Ice Top"/"Barrier"/"Glass" which would otherwise falsely trigger this check.
				bool isOwnRink = this.spawnedRinkObjects.Any(root => root != null && (go == root || t.IsChildOf(root.transform)));
				if (isOwnRink) continue;

				// FIX: the disabled template board (kept alive, not destroyed, by
				// DeleteBaseRinkObjects for future offset reference) still has a live
				// Collider/Renderer component even though both are disabled. Without this
				// check it matches ShouldRemoveBaseArenaObject forever, so the watchdog
				// "detects" the stock rink on every tick and endlessly destroys/respawns
				// the active rink even when nothing actually needs deleting.
				if (go == this.templateBoardObject) continue;

				if (RinkSpawnBehaviour.ShouldRemoveBaseArenaObject(go, boardsLayer, iceLayer))
				{
					// TEMP DIAGNOSTIC: log exactly what tripped this and what we're
					// currently tracking as "our own rink," instead of just returning
					// true blind. Remove once the real culprit is identified and fixed
					// at the source (this should never be needed permanently).
					string layerName = LayerMask.LayerToName(go.layer);
					string ownRoots = string.Join(", ", this.spawnedRinkObjects
						.Where(r => r != null)
						.Select(r => r.name));
					Debug.LogWarning(string.Format(
						"[TinyBarnStubby] Watchdog false-positive candidate: '{0}' (layer={1}). Tracked rink root(s): [{2}].",
						RinkSpawnBehaviour.DescribeTransformPath(t), layerName, ownRoots));
					return true;
				}
			}
			return false;
		}

		// Token: 0x0600001F RID: 31 RVA: 0x00002EEC File Offset: 0x000010EC
		private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			bool flag = RinkSpawnBehaviour.IsSupportedArenaScene(scene);
			if (flag)
			{
				bool flag2 = this.spawnCoroutine != null;
				if (flag2)
				{
					base.StopCoroutine(this.spawnCoroutine);
				}
				this.spawnCoroutine = base.StartCoroutine(this.DeleteThenSpawn());
			}
		}

		// Token: 0x06000020 RID: 32 RVA: 0x00002F34 File Offset: 0x00001134
		private void OnActiveSceneChanged(Scene oldScene, Scene newScene)
		{
			bool flag = RinkSpawnBehaviour.IsSupportedArenaScene(newScene);
			if (flag)
			{
				bool flag2 = this.spawnCoroutine != null;
				if (flag2)
				{
					base.StopCoroutine(this.spawnCoroutine);
				}
				this.spawnCoroutine = base.StartCoroutine(this.DeleteThenSpawn());
			}
		}

		// Token: 0x06000021 RID: 33 RVA: 0x00002F7C File Offset: 0x0000117C
		private void HandleCurrentScene()
		{
			Scene activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
			bool flag = RinkSpawnBehaviour.IsSupportedArenaScene(activeScene);
			if (flag)
			{
				bool flag2 = this.spawnCoroutine != null;
				if (flag2)
				{
					base.StopCoroutine(this.spawnCoroutine);
				}
				this.spawnCoroutine = base.StartCoroutine(this.DeleteThenSpawn());
			}
		}

		// Token: 0x06000022 RID: 34 RVA: 0x00002FC8 File Offset: 0x000011C8
		internal static bool IsSupportedArenaScene(Scene scene)
		{
			bool flag = !scene.IsValid();
			bool result;
			if (flag)
			{
				result = false;
			}
			else
			{
				string text = scene.name ?? string.Empty;
				string text2 = text.ToLowerInvariant();
				result = (text2.Contains("level") || text2.Contains("default") || text2.Contains("arena") || text2.Contains("rink"));
			}
			return result;
		}

		// Token: 0x06000023 RID: 35 RVA: 0x0000303C File Offset: 0x0000123C
		private void LoadBundle()
		{
			// FIX: only load once per game process. If the plugin gets disabled/re-enabled
			// (e.g. leaving and rejoining a server), a fresh component instance would otherwise
			// try AssetBundle.LoadFromFile on the same path again — but the previous bundle
			// handle is still open (nothing ever unloads it), so the second load silently
			// fails and returns null forever, until the whole game process restarts.
			if (RinkSpawnBehaviour.bundle != null && RinkSpawnBehaviour.smallRinkPrefab != null)
			{
				Debug.Log("[TinyBarnStubby] Reusing already-loaded 'rinkchanges' bundle and Smallrink prefab.");
				return;
			}

			try
			{
				string bundlePath = FindBundlePath("rinkchanges");
				if (bundlePath != null)
				{
					RinkSpawnBehaviour.bundle = AssetBundle.LoadFromFile(bundlePath);
					if (RinkSpawnBehaviour.bundle != null)
						_loadedBundles["rinkchanges"] = RinkSpawnBehaviour.bundle;
				}

				bool flag4 = RinkSpawnBehaviour.bundle == null;
				if (flag4)
				{
					Debug.LogError("[TinyBarnStubby] Bundle 'rinkchanges' was not found beside the plugin or in the installed Workshop content.");
				}
				else
				{
					RinkSpawnBehaviour.smallRinkPrefab = RinkSpawnBehaviour.bundle.LoadAsset<GameObject>("SmallRink");
					bool flag5 = RinkSpawnBehaviour.smallRinkPrefab == null;
					if (flag5)
					{
						// Exclude variant assets when looking for the base rink prefab.
						string text4 = Enumerable.FirstOrDefault<string>(RinkSpawnBehaviour.bundle.GetAllAssetNames(), (string n) => n.IndexOf("SmallRink", StringComparison.OrdinalIgnoreCase) >= 0 && n.IndexOf("Dark", StringComparison.OrdinalIgnoreCase) < 0);
						bool flag6 = !string.IsNullOrEmpty(text4);
						if (flag6)
						{
							RinkSpawnBehaviour.smallRinkPrefab = RinkSpawnBehaviour.bundle.LoadAsset<GameObject>(text4);
						}
					}
					bool flag7 = RinkSpawnBehaviour.smallRinkPrefab == null;
					if (flag7)
					{
						Debug.LogError("[TinyBarnStubby] 'SmallRink' not found in bundle. Assets: [" + string.Join(", ", RinkSpawnBehaviour.bundle.GetAllAssetNames()) + "]");
					}
					else
					{
						Debug.Log("[TinyBarnStubby] Loaded 'SmallRink' from bundle.");
					}

				}
			}
			catch (Exception exception)
			{
				Debug.LogException(exception);
			}
		}

		public GameObject LoadExternalRinkPrefab(string prefabName)
		{
			if (RinkSpawnBehaviour.bundle == null || string.IsNullOrEmpty(prefabName))
			{
				return null;
			}

			GameObject prefab = RinkSpawnBehaviour.bundle.LoadAsset<GameObject>(prefabName);
			if (prefab != null)
			{
				return prefab;
			}

			string requestedName = Path.GetFileNameWithoutExtension(prefabName);
			foreach (string assetName in RinkSpawnBehaviour.bundle.GetAllAssetNames())
			{
				if (!string.Equals(Path.GetFileNameWithoutExtension(assetName), requestedName, StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}

				prefab = RinkSpawnBehaviour.bundle.LoadAsset<GameObject>(assetName);
				if (prefab != null)
				{
					return prefab;
				}
			}

			return null;
		}

		public void SpawnDefaultRink()
		{
			if (RinkSpawnBehaviour.smallRinkPrefab == null)
			{
				Debug.LogError("[TinyBarnStubby] Default Smallrink prefab is not loaded.");
				return;
			}

			this.selectedPrefab = RinkSpawnBehaviour.smallRinkPrefab;
			this.selectedRinkName = "Smallrink";
			if (this.spawnCoroutine != null)
			{
				base.StopCoroutine(this.spawnCoroutine);
			}
			this.spawnCoroutine = base.StartCoroutine(this.DeleteThenSpawn(this.selectedPrefab, this.selectedRinkName));
		}

		public string SelectedRinkName
		{
			get { return this.selectedRinkName; }
		}

		// Token: 0x06000024 RID: 36 RVA: 0x00003218 File Offset: 0x00001418
		public void SpawnExternalRink(GameObject prefab, string spawnedName)
		{
			if (prefab == null)
			{
				Debug.LogError("[TinyBarnStubby] External rink prefab is missing.");
				return;
			}

			this.selectedPrefab = prefab;
			this.selectedRinkName = spawnedName;

			if (this.spawnCoroutine != null)
			{
				base.StopCoroutine(this.spawnCoroutine);
			}
			this.spawnCoroutine = base.StartCoroutine(this.DeleteThenSpawn(prefab, spawnedName));
		}

		public bool SpawnRinkByBundle(string bundleFileName, string prefabName)
		{
			if (string.Equals(bundleFileName, "rinkchanges", StringComparison.OrdinalIgnoreCase))
			{
				if (RinkSpawnBehaviour.smallRinkPrefab == null)
					return false;

				SpawnDefaultRink();
				return true;
			}

			GameObject prefab = LoadRinkPrefabFromBundle(bundleFileName, prefabName);
			if (prefab == null)
				return false;

			SpawnExternalRink(prefab, prefabName);
			return true;
		}

		public static GameObject LoadRinkPrefabFromBundle(string bundleFileName, string prefabName)
		{
			if (string.IsNullOrEmpty(bundleFileName) || string.IsNullOrEmpty(prefabName))
				return null;

			AssetBundle bundle;
			if (!_loadedBundles.TryGetValue(bundleFileName, out bundle) || bundle == null)
			{
				string bundlePath = FindBundlePath(bundleFileName);
				if (bundlePath == null)
					return null;

				bundle = AssetBundle.LoadFromFile(bundlePath);
				if (bundle != null)
					_loadedBundles[bundleFileName] = bundle;
			}

			if (bundle == null)
				return null;

			GameObject prefab = bundle.LoadAsset<GameObject>(prefabName);
			if (prefab != null)
				return prefab;

			string requestedName = Path.GetFileNameWithoutExtension(prefabName);
			foreach (string assetName in bundle.GetAllAssetNames())
			{
				if (!string.Equals(Path.GetFileNameWithoutExtension(assetName), requestedName, StringComparison.OrdinalIgnoreCase))
					continue;

				prefab = bundle.LoadAsset<GameObject>(assetName);
				if (prefab != null)
					return prefab;
			}

			return null;
		}

		public static Material LoadMaterialFromBundle(string bundleFileName, string materialName)
		{
			if (string.IsNullOrEmpty(bundleFileName) || string.IsNullOrEmpty(materialName))
				return null;

			AssetBundle bundle;
			if (!_loadedBundles.TryGetValue(bundleFileName, out bundle) || bundle == null)
			{
				string bundlePath = FindBundlePath(bundleFileName);
				if (bundlePath == null)
					return null;

				bundle = AssetBundle.LoadFromFile(bundlePath);
				if (bundle != null)
					_loadedBundles[bundleFileName] = bundle;
			}

			if (bundle == null)
				return null;

			Material material = bundle.LoadAsset<Material>(materialName);
			if (material != null)
				return material;

			string requestedName = Path.GetFileNameWithoutExtension(materialName);
			foreach (string assetName in bundle.GetAllAssetNames())
			{
				if (!string.Equals(Path.GetFileNameWithoutExtension(assetName), requestedName, StringComparison.OrdinalIgnoreCase))
					continue;

				material = bundle.LoadAsset<Material>(assetName);
				if (material != null)
					return material;
			}

			return null;
		}

		private static string FindBundlePath(string bundleFileName)
		{
			string directoryName = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
			string[] localCandidates =
			{
				Path.Combine(directoryName, "Windows", bundleFileName),
				Path.Combine(directoryName, "Linux", bundleFileName),
				Path.Combine(directoryName, bundleFileName)
			};

			foreach (string candidatePath in localCandidates)
				if (File.Exists(candidatePath)) return candidatePath;

			try
			{
				string gameDirectory = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
			string steamAppsDirectory = Directory.GetParent(gameDirectory)?.Parent?.FullName;
				string workshopDirectory = steamAppsDirectory == null
					? null
					: Path.Combine(steamAppsDirectory, "workshop", "content", "2994020");

				if (workshopDirectory != null && Directory.Exists(workshopDirectory))
				{
					string[] matches = Directory.GetFiles(workshopDirectory, bundleFileName, SearchOption.AllDirectories);
					if (matches.Length > 0) return matches[0];
				}
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[TinyBarnStubby] Workshop bundle search failed: " + ex.Message);
			}

			return null;
		}

		private IEnumerator DeleteThenSpawn()
		{
			yield return this.DeleteThenSpawn(this.selectedPrefab, this.selectedRinkName);
		}

		private IEnumerator DeleteThenSpawn(GameObject prefabOverride, string spawnedName)
		{
			yield return null;
			this.CaptureMaterialsAndTemplate();
			this.DeleteBaseRinkObjects();
			this.HideRemainingStockRinkVisualsForCircle(spawnedName);
			this.SpawnSmallRink(prefabOverride, spawnedName);
			this.spawnCoroutine = null; // FIX: clear so watchdog/event handlers know we're idle again
		}

		private void HideRemainingStockRinkVisualsForCircle(string spawnedName)
		{
			if (!string.Equals(spawnedName, "circlerink", StringComparison.OrdinalIgnoreCase))
			{
				return;
			}

			Transform stockRoot = UnityObject.FindObjectsByType<Transform>(
				FindObjectsInactive.Include)
				.FirstOrDefault(t => t != null && string.Equals(t.name, "Level Default", StringComparison.OrdinalIgnoreCase));
			Transform stockRinkRoot = stockRoot != null ? stockRoot.Find("Rink") : null;
			if (stockRinkRoot == null)
			{
				Debug.LogWarning("[TinyBarnStubby] CircleRink stock-visual cleanup could not find 'Level Default/Rink'.");
				return;
			}

			int disabledRendererCount = 0;
			int preservedGoalRendererCount = 0;
			foreach (Renderer renderer in stockRinkRoot.GetComponentsInChildren<Renderer>(true))
			{
				if (renderer == null)
				{
					continue;
				}

				if (renderer.GetComponentInParent<Goal>() != null)
				{
					preservedGoalRendererCount++;
					continue;
				}

				if (!renderer.enabled)
				{
					continue;
				}

				renderer.enabled = false;
				disabledRendererCount++;
				string materials = string.Join(",",
					renderer.sharedMaterials
						.Where(material => material != null)
						.Select(material => material.name));
				Debug.Log(string.Format(
					"[TinyBarnStubby] CircleRink hid stock renderer '{0}' (layer={1}, type={2}, materials=[{3}]).",
					RinkSpawnBehaviour.DescribeTransformPath(renderer.transform),
					LayerMask.LayerToName(renderer.gameObject.layer),
					renderer.GetType().Name,
					materials));
			}

			Debug.Log(string.Format(
				"[TinyBarnStubby] CircleRink stock-visual cleanup complete: disabled {0} renderer(s), preserved {1} Goal renderer(s) under '{2}'.",
				disabledRendererCount,
				preservedGoalRendererCount,
				RinkSpawnBehaviour.DescribeTransformPath(stockRinkRoot)));
		}

		// Token: 0x06000025 RID: 37 RVA: 0x00003228 File Offset: 0x00001428
		private void CaptureMaterialsAndTemplate()
		{
			Transform stockRinkRoot = UnityObject.FindObjectsByType<Transform>(FindObjectsInactive.Include)
				.FirstOrDefault(transform => transform != null
					&& string.Equals(transform.name, "Level Default", StringComparison.OrdinalIgnoreCase));
			this.CaptureStockGameMarkings(stockRinkRoot);

			bool flag = this.capturedGlassMaterial != null && this.capturedIceTopMaterial != null && this.capturedIceBottomMaterial != null && this.capturedBarrierBottomBorderMaterial != null && this.capturedBarrierMaterial != null && this.capturedPillarsMaterial != null && this.capturedBarrierTopBorderMaterial != null && this.templateBoardObject != null;
			if (!flag)
			{
				int num = LayerMask.NameToLayer("Boards");
				foreach (Renderer renderer in UnityObject.FindObjectsByType<Renderer>())
				{
					bool flag2 = renderer == null || renderer.sharedMaterial == null;
					if (!flag2)
					{
						string text = renderer.gameObject.name.ToLowerInvariant();
						bool isStockRinkRenderer = stockRinkRoot != null
							&& (renderer.transform == stockRinkRoot || renderer.transform.IsChildOf(stockRinkRoot));
						bool flag3 = this.capturedGlassMaterial == null && RinkSpawnBehaviour.IsGlassTargetName(renderer.gameObject.name);
						if (flag3)
						{
							this.capturedGlassMaterial = CloneCapturedMaterial(renderer.sharedMaterial);
							bool flag4 = this.capturedGlassMaterial.HasProperty("_Smoothness");
							if (flag4)
							{
								this.capturedGlassMaterial.SetFloat("_Smoothness", 1f);
							}
							bool flag5 = this.capturedGlassMaterial.HasProperty("_Glossiness");
							if (flag5)
							{
								this.capturedGlassMaterial.SetFloat("_Glossiness", 1f);
							}
							string[] array2 = new string[5];
							array2[0] = "[TinyBarnStubby] Captured glass from '";
							array2[1] = renderer.gameObject.name;
							array2[2] = "' (shader: ";
							int num2 = 3;
							Shader shader = renderer.sharedMaterial.shader;
							array2[num2] = ((shader != null) ? shader.name : null);
							array2[4] = ").";
							Debug.Log(string.Concat(array2));
						}
						bool flag6 = this.capturedIceTopMaterial == null && isStockRinkRenderer
							&& (text.Equals("ice top") || text.Contains("ice top") || text.Equals("ice_top") || text.Contains("ice_top"));
						if (flag6)
						{
							this.capturedIceTopMaterial = CloneCapturedMaterial(renderer.sharedMaterial);
							Debug.Log("[TinyBarnStubby] Captured ice top material from '" + renderer.gameObject.name + "'.");
						}
						bool flag7 = this.capturedIceBottomMaterial == null && isStockRinkRenderer
							&& (text.Equals("ice bottom") || text.Equals("ice bottem") || text.Contains("ice bottom") || text.Contains("ice bottem") || text.Equals("ice_bottom") || text.Contains("ice_bottom") || text.Equals("ice_bottem") || text.Contains("ice_bottem"));
						if (flag7)
						{
							this.capturedIceBottomMaterial = CloneCapturedMaterial(renderer.sharedMaterial);
							Texture capturedTexture = renderer.sharedMaterial.mainTexture;
							Debug.Log("[TinyBarnStubby] Captured ice bottom material from '"
								+ renderer.gameObject.name + "' with texture '"
								+ (capturedTexture != null ? capturedTexture.name : "<none>")
								+ "'; preserving the captured material.");
						}
						bool flag8 = this.capturedBarrierBottomBorderMaterial == null && RinkSpawnBehaviour.MatchesTargetName(renderer.gameObject.name, new string[]
						{
							"Barrier Bottom Border"
						});
						if (flag8)
						{
							this.capturedBarrierBottomBorderMaterial = CloneCapturedMaterial(renderer.sharedMaterial);
							Debug.Log("[TinyBarnStubby] Captured barrier bottom border material from '" + renderer.gameObject.name + "'.");
						}
						bool flag9 = this.capturedBarrierMaterial == null && RinkSpawnBehaviour.MatchesTargetName(renderer.gameObject.name, new string[]
						{
							"Barrier"
						});
						if (flag9)
						{
							this.capturedBarrierMaterial = CloneCapturedMaterial(renderer.sharedMaterial);
							Debug.Log("[TinyBarnStubby] Captured barrier material from '" + renderer.gameObject.name + "'.");
						}
						bool flag10 = this.capturedPillarsMaterial == null && RinkSpawnBehaviour.MatchesTargetName(renderer.gameObject.name, new string[]
						{
							"Pillars"
						});
						if (flag10)
						{
							this.capturedPillarsMaterial = CloneCapturedMaterial(renderer.sharedMaterial);
							Debug.Log("[TinyBarnStubby] Captured pillar material from '" + renderer.gameObject.name + "'.");
						}
						bool flag11 = this.capturedBarrierTopBorderMaterial == null && RinkSpawnBehaviour.MatchesTargetName(renderer.gameObject.name, new string[]
						{
							"Barrier Top Border"
						});
						if (flag11)
						{
							this.capturedBarrierTopBorderMaterial = CloneCapturedMaterial(renderer.sharedMaterial);
							Debug.Log("[TinyBarnStubby] Captured barrier top border material from '" + renderer.gameObject.name + "'.");
						}
						bool flag12 = this.templateBoardObject == null && num >= 0 && renderer.gameObject.layer == num;
						if (flag12)
						{
							bool flag13 = renderer.gameObject.GetComponent<Collider>() != null;
							if (flag13)
							{
								this.templateBoardObject = renderer.gameObject;
								Debug.Log("[TinyBarnStubby] Captured board template '" + renderer.gameObject.name + "'.");
							}
						}
						bool flag14 = this.capturedGlassMaterial != null && this.capturedIceTopMaterial != null && this.capturedIceBottomMaterial != null && this.capturedBarrierBottomBorderMaterial != null && this.capturedBarrierMaterial != null && this.capturedPillarsMaterial != null && this.capturedBarrierTopBorderMaterial != null && this.templateBoardObject != null;
						if (flag14)
						{
							break;
						}
					}
				}
				bool flag15 = this.capturedGlassMaterial == null;
				if (flag15)
				{
					Debug.LogWarning("[TinyBarnStubby] Glass material not found.");
				}
				bool flag16 = this.capturedIceTopMaterial == null;
				if (flag16)
				{
					Debug.LogWarning("[TinyBarnStubby] Ice Top material not found.");
				}
				bool flag17 = this.capturedIceBottomMaterial == null;
				if (flag17)
				{
					Debug.LogWarning("[TinyBarnStubby] Ice Bottom material not found.");
				}
				bool flag18 = this.capturedBarrierBottomBorderMaterial == null;
				if (flag18)
				{
					Debug.LogWarning("[TinyBarnStubby] Barrier Bottom Border material not found.");
				}
				bool flag19 = this.capturedBarrierMaterial == null;
				if (flag19)
				{
					Debug.LogWarning("[TinyBarnStubby] Barrier material not found.");
				}
				bool flag20 = this.capturedPillarsMaterial == null;
				if (flag20)
				{
					Debug.LogWarning("[TinyBarnStubby] Pillars material not found.");
				}
				bool flag21 = this.capturedBarrierTopBorderMaterial == null;
				if (flag21)
				{
					Debug.LogWarning("[TinyBarnStubby] Barrier Top Border material not found.");
				}
				bool flag22 = this.templateBoardObject == null;
				if (flag22)
				{
					Debug.LogWarning("[TinyBarnStubby] Board template not captured (Boards layer objects missing or without collider).");
				}
			}
		}

		private static Material CloneCapturedMaterial(Material source)
		{
			Material clone = new Material(source);
			clone.name = source.name;
			return clone;
		}

		private void CaptureStockGameMarkings(Transform stockRinkRoot)
		{
			if (capturedBaseGameMarkingsTemplate != null || stockRinkRoot == null)
			{
				return;
			}

			Transform stockIceBottom = stockRinkRoot.Find("Rink/rink/Ice Bottom");
			Transform sourceMarkings = stockRinkRoot.Find("Rink/Decals/Markings");
			if (stockIceBottom == null || sourceMarkings == null)
			{
				return;
			}

			MeshFilter sourceMeshFilter = sourceMarkings.GetComponent<MeshFilter>();
			Renderer sourceRenderer = sourceMarkings.GetComponent<Renderer>();
			if (sourceMeshFilter == null || sourceMeshFilter.sharedMesh == null || sourceRenderer == null)
			{
				Debug.LogWarning("[TinyBarnStubby] Base-game rink markings object is missing its mesh or renderer.");
				return;
			}

			capturedBaseGameMarkingsLocalPosition = stockIceBottom.InverseTransformPoint(sourceMarkings.position);
			capturedBaseGameMarkingsLocalRotation = Quaternion.Inverse(stockIceBottom.rotation) * sourceMarkings.rotation;
			capturedBaseGameMarkingsLocalScale = DivideScale(sourceMarkings.lossyScale, stockIceBottom.lossyScale);

			capturedBaseGameMarkingsTemplate = UnityObject.Instantiate(
				sourceMarkings.gameObject, sourceMarkings.position, sourceMarkings.rotation);
			capturedBaseGameMarkingsTemplate.name = "TinyBarn_BaseGameMarkingsTemplate";
			capturedBaseGameMarkingsTemplate.transform.SetParent(null, true);
			capturedBaseGameMarkingsTemplate.transform.localScale = sourceMarkings.lossyScale;
			capturedBaseGameMarkingsTemplate.SetActive(false);

			MeshFilter templateMeshFilter = capturedBaseGameMarkingsTemplate.GetComponent<MeshFilter>();
			templateMeshFilter.sharedMesh = UnityObject.Instantiate(sourceMeshFilter.sharedMesh);
			templateMeshFilter.sharedMesh.name = "TinyBarn_BaseGameMarkingsMesh";

			Renderer templateRenderer = capturedBaseGameMarkingsTemplate.GetComponent<Renderer>();
			templateRenderer.sharedMaterials = sourceRenderer.sharedMaterials
				.Select(material => material != null ? new Material(material) : null)
				.ToArray();
			var propertyBlock = new MaterialPropertyBlock();
			sourceRenderer.GetPropertyBlock(propertyBlock);
			templateRenderer.SetPropertyBlock(propertyBlock);

			Debug.Log("[TinyBarnStubby] Captured base-game rink markings mesh '"
				+ sourceMeshFilter.sharedMesh.name + "' and decal material.");
		}

		private static Vector3 DivideScale(Vector3 value, Vector3 divisor)
		{
			return new Vector3(
				Mathf.Abs(divisor.x) > 0.0001f ? value.x / divisor.x : value.x,
				Mathf.Abs(divisor.y) > 0.0001f ? value.y / divisor.y : value.y,
				Mathf.Abs(divisor.z) > 0.0001f ? value.z / divisor.z : value.z);
		}

		private void ApplyCapturedBaseGameMarkings(GameObject rinkRoot)
		{
			if (capturedBaseGameMarkingsTemplate == null || rinkRoot == null)
			{
				return;
			}

			Transform targetIceBottom = rinkRoot.GetComponentsInChildren<Transform>(true)
				.FirstOrDefault(transform => transform != null
					&& (string.Equals(transform.name, "Ice Bottom", StringComparison.OrdinalIgnoreCase)
						|| string.Equals(transform.name, "Ice_Bottom", StringComparison.OrdinalIgnoreCase)
						|| string.Equals(transform.name, "Ice Bottem", StringComparison.OrdinalIgnoreCase)
						|| string.Equals(transform.name, "Ice_Bottem", StringComparison.OrdinalIgnoreCase)));
			if (targetIceBottom == null)
			{
				Debug.LogWarning("[TinyBarnStubby] Could not find Ice Bottom on the spawned rink; base-game markings were skipped.");
				return;
			}

			GameObject markings = UnityObject.Instantiate(capturedBaseGameMarkingsTemplate, targetIceBottom, false);
			markings.name = "TinyBarn_BaseGameMarkings";
			markings.transform.localPosition = capturedBaseGameMarkingsLocalPosition;
			markings.transform.localRotation = capturedBaseGameMarkingsLocalRotation;
			markings.transform.localScale = capturedBaseGameMarkingsLocalScale;
			markings.layer = targetIceBottom.gameObject.layer;
			markings.SetActive(true);

			Transform stockRinkRoot = UnityObject.FindObjectsByType<Transform>(FindObjectsInactive.Include)
				.FirstOrDefault(transform => transform != null
					&& string.Equals(transform.name, "Level Default", StringComparison.OrdinalIgnoreCase));
			Transform stockMarkings = stockRinkRoot != null
				? stockRinkRoot.Find("Rink/Decals/Markings")
				: null;
			Renderer stockRenderer = stockMarkings != null ? stockMarkings.GetComponent<Renderer>() : null;
			if (stockRenderer != null)
			{
				stockRenderer.enabled = false;
			}

			Debug.Log("[TinyBarnStubby] Applied base-game rink markings mesh to '"
				+ targetIceBottom.name + "'.");
		}

		// Token: 0x06000026 RID: 38 RVA: 0x00003938 File Offset: 0x00001B38
		private void DeleteBaseRinkObjects()
		{
			List<GameObject> list = new List<GameObject>();
			int num = LayerMask.NameToLayer("Boards");
			int iceLayer = LayerMask.NameToLayer("Ice");
			foreach (Transform transform in UnityObject.FindObjectsByType<Transform>())
			{
				bool flag = transform == null;
				if (!flag)
				{
					GameObject gameObject = transform.gameObject;
					bool isOwnRink = this.spawnedRinkObjects.Any(root => root != null && (gameObject == root || transform.IsChildOf(root.transform)));
					if (isOwnRink) continue;

					if (gameObject == this.templateBoardObject)
					{
						foreach (Collider templateCollider in gameObject.GetComponents<Collider>())
						{
							if (templateCollider != null) templateCollider.enabled = false;
						}
						foreach (Renderer templateRenderer in gameObject.GetComponents<Renderer>())
						{
							if (templateRenderer != null) templateRenderer.enabled = false;
						}
						continue;
					}

					string nameLower = (gameObject.name ?? string.Empty).ToLowerInvariant();
					// FIX: "light row"/"lightrow" removed from this list — these are the real
					// scene lights (not just visual arena dressing), so deleting them here
					// left the spawned rink with no direct lighting. Leave them alone.
					string[] arenaNames = new string[] { "carpet", "door", "doors", "floor", "hangar", "rafter", "rafters", "rafter edge", "rafteredge", "side rafter ties", "side rafter", "small roof rafters", "small side rafters", "window borders", "windowborder", "spectator booth", "spectatorbooth" };
					bool matchesArenaName = arenaNames.Any(n => nameLower.Contains(n));
					bool flag2 = RinkSpawnBehaviour.ShouldRemoveBaseArenaObject(gameObject, num, iceLayer) || matchesArenaName;
					if (flag2)
					{
						bool flag3 = !RinkSpawnBehaviour.IsDescendantOfAny(gameObject, list);
						if (flag3)
						{
							list.Add(gameObject);
						}
					}
				}
			}

			foreach (Transform transform in UnityObject.FindObjectsByType<Transform>())
			{
				if (transform == null) continue;
				GameObject gameObject = transform.gameObject;
				bool isOwnRink = this.spawnedRinkObjects.Any(root => root != null && (gameObject == root || transform.IsChildOf(root.transform)));
				if (isOwnRink || gameObject == this.templateBoardObject) continue;

				string nameLower = (gameObject.name ?? string.Empty).ToLowerInvariant();
				if ((nameLower.Contains("combined") && nameLower.Contains("mesh")) || nameLower.Contains("combined_mesh") || nameLower.Contains("combinedmesh"))
				{
					if (!RinkSpawnBehaviour.IsDescendantOfAny(gameObject, list)) list.Add(gameObject);
				}
			}

			bool flag4 = this.templateBoardObject == null && num >= 0;
			if (flag4)
			{
				foreach (GameObject gameObject2 in list)
				{
					bool flag5 = gameObject2 == null;
					if (!flag5)
					{
						bool flag6 = gameObject2.layer == num && gameObject2.GetComponent<Collider>() != null;
						if (flag6)
						{
							this.templateBoardObject = gameObject2;
							Debug.Log("[TinyBarnStubby] Picked template board '" + gameObject2.name + "' from arena objects.");
							break;
						}
					}
				}
			}
			int num2 = 0;
			foreach (GameObject gameObject3 in list)
			{
				bool flag7 = gameObject3 == null;
				if (!flag7)
				{
					bool flag8 = gameObject3.GetComponent<Goal>() != null;
					if (!flag8)
					{
						bool flag9 = gameObject3 == this.templateBoardObject;
						if (!flag9)
						{
							// FIX: log what's actually being deleted, not just a count. This is
							// the difference between "collision is right but visuals reset to
							// default position" reading as a mystery and reading as "oh, we just
							// deleted <name>" the moment it happens.
							Debug.Log("[TinyBarnStubby] Deleting base rink object '" + RinkSpawnBehaviour.DescribeTransformPath(gameObject3.transform) + "'.");
							RinkSpawnBehaviour.RemoveCollidersFromStaticGameObject(gameObject3);
							UnityObject.Destroy(gameObject3);
							num2++;
						}
					}
				}
			}
			Debug.Log(string.Format("[TinyBarnStubby] Deleted {0} base rink object(s).", num2));
		}

		// Token: 0x06000027 RID: 39 RVA: 0x00003B24 File Offset: 0x00001D24
		private static bool ShouldRemoveBaseArenaObject(GameObject go, int boardsLayer, int iceLayer)
		{
			bool flag = go == null;
			bool result;
			if (flag)
			{
				result = false;
			}
			else
			{
				// FIX: CompetitiveAdjustments spawns its own visual proxy clones (e.g. the
				// per-goal frame/net proxy it uses to move statically-batched goal geometry
				// that it can't reposition in place) to work around the same "goal frame"
				// naming this method's own heuristics look for. Those clones aren't parented
				// under the real Goal component, so the flag2 check below never sees them, and
				// their names can legitimately contain "frame"/"border"/etc — which used to get
				// them swept up and destroyed by this method as presumed stock rink debris,
				// leaving the goal collider correctly offset while its visual snapped back to
				// default. CompetitiveAdjustments consistently names/parents everything it owns
				// with a "CompAdjust" prefix (it uses the same convention to protect its own
				// objects from its own scene scans — see its ArenaTweaks.cs), so we mirror that
				// convention here rather than guessing by object type.
				if (IsDescendantOfCompAdjust(go))
				{
					result = false;
					return result;
				}

				bool flag2 = go.GetComponent<Goal>() != null || go.GetComponentInParent<Goal>() != null;
				if (flag2)
				{
					result = false;
				}
				else
				{
					string text = go.name.ToLowerInvariant();
					bool flag3 = text.Contains("goal") || text.Contains("player") || text.Contains("spawn") || text.Contains("camera");
					if (flag3)
					{
						result = false;
					}
					else
					{
						bool flag4 = (boardsLayer >= 0 && go.layer == boardsLayer) || (iceLayer >= 0 && go.layer == iceLayer);
						bool flag5 = text.Contains("barrier") || text.Contains("glass") || text.Contains("ice") || text.Contains("board") || text.Contains("rafter") || text.Contains("pillar") || text.Contains("circle") || text.Contains("frame") || text.Contains("border") || text.Contains("combined mesh");
						bool flag6 = go.GetComponent<Renderer>() != null || go.GetComponent<Collider>() != null;
						result = ((flag4 || flag5) && flag6);
					}
				}
			}
			return result;
		}

		// FIX: builds a short "Parent/Child/Grandchild" path for log messages, so a
		// deleted object can actually be identified (there can be many renderers
		// named e.g. "Frame" in a scene; the name alone doesn't say which one).
		private static string DescribeTransformPath(Transform t)
		{
			List<string> list = new List<string>();
			for (Transform current = t; current != null && list.Count < 6; current = current.parent)
			{
				list.Add(current.name);
			}
			list.Reverse();
			return string.Join("/", list);
		}

		// FIX: walks up the hierarchy looking for CompetitiveAdjustments' own naming
		// convention, so anything it owns (goal frame/net visual proxies above all) is
		// never treated as stock rink debris by DeleteBaseRinkObjects/the watchdog.
		// Ordinal + StartsWith to match CompetitiveAdjustments' own check exactly
		// (their ArenaTweaks.cs uses current.name.StartsWith("CompAdjust", StringComparison.Ordinal)
		// to exempt its own spawned objects from its own scene scans).
		private static bool IsDescendantOfCompAdjust(GameObject go)
		{
			if (go == null) return false;
			for (Transform t = go.transform; t != null; t = t.parent)
			{
				if (t.name.StartsWith("CompAdjust", StringComparison.Ordinal))
				{
					return true;
				}
			}
			return false;
		}

		// Token: 0x06000028 RID: 40 RVA: 0x00003C90 File Offset: 0x00001E90
		private static bool IsDescendantOfAny(GameObject go, IEnumerable<GameObject> candidates)
		{
			bool flag = go == null;
			bool result;
			if (flag)
			{
				result = false;
			}
			else
			{
				foreach (GameObject gameObject in candidates)
				{
					bool flag2 = gameObject == null;
					if (!flag2)
					{
						bool flag3 = go == gameObject;
						if (flag3)
						{
							return true;
						}
						bool flag4 = go.transform.IsChildOf(gameObject.transform);
						if (flag4)
						{
							return true;
						}
					}
				}
				result = false;
			}
			return result;
		}

		// Token: 0x06000029 RID: 41 RVA: 0x00003D24 File Offset: 0x00001F24
		private void SpawnSmallRink(GameObject prefabOverride = null, string spawnedName = null)
		{
			Debug.Log(string.Format("[TinyBarnStubby] SpawnSmallRink BEGIN prefab='{0}' spawnedName='{1}' external={2}.",
				(prefabOverride != null ? prefabOverride.name : "<default>"), spawnedName ?? "<default>", prefabOverride != null));
			bool isExternalPrefab = prefabOverride != null;
			GameObject prefabToSpawn = isExternalPrefab ? prefabOverride : RinkSpawnBehaviour.smallRinkPrefab;

			bool flag = prefabToSpawn == null;
			if (flag)
			{
				Debug.LogError("[TinyBarnStubby] Rink prefab missing — abort spawn.");
				RinkContext.ClearActiveRink();
			}
			else
			{
				this.DestroyExistingSpawnedRinks();
				GameObject gameObject2 = UnityObject.Instantiate<GameObject>(prefabToSpawn, Vector3.zero, Quaternion.identity);
				gameObject2.name = string.IsNullOrEmpty(spawnedName) ? "SmallRink" : spawnedName;
				this.spawnedRinkObjects.Add(gameObject2);
				Rigidbody rigidbody = gameObject2.GetComponent<Rigidbody>() ?? gameObject2.AddComponent<Rigidbody>();
				rigidbody.isKinematic = true;
				rigidbody.useGravity = false;
				RinkSpawnBehaviour.DisableColliderRenderers(gameObject2);
				RinkSpawnBehaviour.RemoveCollidersFromIceObjects(gameObject2);
				this.EnsureColliders(gameObject2);
				this.ForceLayersAndBoardSettings(gameObject2);

				Material capturedIceBottomMaterial = isExternalPrefab
					? this.capturedIceBottomMaterial
					: null;
				RinkSpawnBehaviour.ApplyCapturedSurfaceMaterials(gameObject2, this.capturedGlassMaterial, null, capturedIceBottomMaterial, this.capturedBarrierBottomBorderMaterial, this.capturedBarrierMaterial, this.capturedPillarsMaterial, this.capturedBarrierTopBorderMaterial);
				this.ApplyCapturedBaseGameMarkings(gameObject2);

				Debug.Log(string.Format("[TinyBarnStubby] {0} spawned and configured.", gameObject2.name));

				// Publish the newly-spawned rink so downstream systems (minimap
				// bounds, goal offset, arena scale, position-select cameras,
				// bounds enforcement) can just read this instead of each running
				// their own full-scene FindObjectsByType scan to figure out which
				// rink is active. See RinkContext.cs for why this matters.
				RinkContext.SetActiveRink(gameObject2.name, gameObject2.transform);

				// Let scenery/tree-density systems know a new rink instance exists so
				// they can (re)scan it and re-apply the current settings.
				MyMod.UI.MyModUI.NotifyRinkPrefabSpawned(gameObject2);
				base.StartCoroutine(this.ReapplySelectedIceReskinAfterSpawn(gameObject2));
			}
		}

		private IEnumerator ReapplySelectedIceReskinAfterSpawn(GameObject rink)
		{
			// Let Unity finish destroying the stock rink before TRL searches for the ice by name.
			yield return null;

			if (rink == null || !this.spawnedRinkObjects.Contains(rink))
				yield break;

			this.ReapplySelectedIceReskin(rink);
		}

		private void ReapplySelectedIceReskin(GameObject rink)
		{
			const string iceSwapperTypeName = "ToasterReskinLoader.swappers.IceSwapper";
			foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
			{
				Type iceSwapperType = assembly.GetType(iceSwapperTypeName, false);
				if (iceSwapperType == null)
					continue;

				MethodInfo setIceTexture = iceSwapperType.GetMethod(
					"SetIceTexture",
					BindingFlags.Public | BindingFlags.Static,
					null,
					Type.EmptyTypes,
					null);
				if (setIceTexture == null)
				{
					Debug.LogWarning("[TinyBarnStubby] TRL IceSwapper.SetIceTexture() was not found.");
					return;
				}

				try
				{
					setIceTexture.Invoke(null, null);
					Debug.Log("[TinyBarnStubby] Reapplied TRL-selected ice reskin after rink spawn.");

					if (!TryIsBaseGameIceSelected(out bool isBaseGameIce))
					{
						Debug.LogWarning("[TinyBarnStubby] Could not verify the selected TRL ice; leaving its texture untouched.");
						return;
					}

					if (isBaseGameIce)
						ApplyMhlIceTexture(rink);
				}
				catch (TargetInvocationException ex)
				{
					Debug.LogError("[TinyBarnStubby] TRL failed to apply the selected ice reskin: "
						+ (ex.InnerException ?? ex));
				}
				return;
			}

			ApplyMhlIceTexture(rink);
		}

		private static bool TryIsBaseGameIceSelected(out bool isBaseGameIce)
		{
			isBaseGameIce = false;
			string gameDirectory = Directory.GetParent(Application.dataPath)?.FullName;
			if (string.IsNullOrEmpty(gameDirectory))
				return false;

			string profilePath = Path.Combine(gameDirectory, "reskinprofiles", "ReskinProfile.json");
			if (!File.Exists(profilePath))
				return false;

			try
			{
				JObject profile = JObject.Parse(File.ReadAllText(profilePath));
				JToken iceReference = profile["iceRef"];
				if (iceReference == null)
					return false;

				isBaseGameIce = iceReference.Type == JTokenType.Null;
				return isBaseGameIce || iceReference.Type == JTokenType.Object;
			}
			catch (Exception ex)
			{
				Debug.LogWarning("[TinyBarnStubby] Could not read the TRL ice selection: " + ex.Message);
				return false;
			}
		}

		private static void ApplyMhlIceTexture(GameObject rink)
		{
			if (mhlIceTexture == null)
			{
				string modDirectory = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
				string texturePath = string.IsNullOrEmpty(modDirectory)
					? null
					: Path.Combine(modDirectory, "MHL-Ice.png");
				if (string.IsNullOrEmpty(texturePath) || !File.Exists(texturePath))
				{
					Debug.LogWarning("[TinyBarnStubby] MHL-Ice.png was not found beside the mod; stock ice was left unchanged.");
					return;
				}

				try
				{
					mhlIceTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
					if (!mhlIceTexture.LoadImage(File.ReadAllBytes(texturePath)))
					{
						UnityObject.Destroy(mhlIceTexture);
						mhlIceTexture = null;
						Debug.LogWarning("[TinyBarnStubby] Could not decode MHL-Ice.png; stock ice was left unchanged.");
						return;
					}

					mhlIceTexture.name = "MHL-Ice";
				}
				catch (Exception ex)
				{
					if (mhlIceTexture != null)
					{
						UnityObject.Destroy(mhlIceTexture);
						mhlIceTexture = null;
					}
					Debug.LogWarning("[TinyBarnStubby] Could not load MHL-Ice.png: " + ex.Message);
					return;
				}
			}

			if (rink == null)
			{
				Debug.LogWarning("[TinyBarnStubby] Could not locate the active rink to apply MHL ice.");
				return;
			}

			int updatedRenderers = 0;
			int updatedMaterialSlots = 0;
			int baseMapTextureProperty = Shader.PropertyToID("_BaseMap");
			int mainTextureProperty = Shader.PropertyToID("_MainTex");
			foreach (Transform transform in rink.GetComponentsInChildren<Transform>(true))
			{
				if (transform == null
					|| !IsIceBottomObjectName(transform.name))
					continue;

				foreach (Renderer renderer in transform.GetComponents<Renderer>())
				{
					if (renderer == null)
						continue;

					Material[] materials = renderer.materials;
					var rendererPropertyBlock = new MaterialPropertyBlock();
					renderer.GetPropertyBlock(rendererPropertyBlock);
					bool rendererPropertyBlockUpdated = false;
					int materialSlotsForRenderer = 0;
					for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
					{
						Material material = materials[materialIndex];
						if (material == null)
							continue;

						material.mainTexture = mhlIceTexture;
						updatedMaterialSlots++;
						materialSlotsForRenderer++;

						if (material.HasProperty(baseMapTextureProperty))
						{
							rendererPropertyBlock.SetTexture(baseMapTextureProperty, mhlIceTexture);
							rendererPropertyBlockUpdated = true;
						}
						if (material.HasProperty(mainTextureProperty))
						{
							rendererPropertyBlock.SetTexture(mainTextureProperty, mhlIceTexture);
							rendererPropertyBlockUpdated = true;
						}

						var materialPropertyBlock = new MaterialPropertyBlock();
						renderer.GetPropertyBlock(materialPropertyBlock, materialIndex);
						bool materialPropertyBlockUpdated = false;
						if (material.HasProperty(baseMapTextureProperty))
						{
							materialPropertyBlock.SetTexture(baseMapTextureProperty, mhlIceTexture);
							materialPropertyBlockUpdated = true;
						}
						if (material.HasProperty(mainTextureProperty))
						{
							materialPropertyBlock.SetTexture(mainTextureProperty, mhlIceTexture);
							materialPropertyBlockUpdated = true;
						}
						if (materialPropertyBlockUpdated)
							renderer.SetPropertyBlock(materialPropertyBlock, materialIndex);
					}

					if (rendererPropertyBlockUpdated)
						renderer.SetPropertyBlock(rendererPropertyBlock);
					if (materialSlotsForRenderer > 0)
						updatedRenderers++;
				}
			}

			if (updatedRenderers > 0)
				Debug.Log("[TinyBarnStubby] Applied MHL ice to " + updatedRenderers
					+ " Ice Bottom renderer(s) across " + updatedMaterialSlots + " material slot(s).");
			else
				Debug.LogWarning("[TinyBarnStubby] Could not find an Ice Bottom renderer on the active rink.");
		}

		private void DestroyExistingSpawnedRinks()
		{
			var existingRinks = new HashSet<GameObject>();
			foreach (GameObject rink in this.spawnedRinkObjects)
			{
				if (rink != null)
					existingRinks.Add(rink);
			}

			foreach (Transform transform in UnityObject.FindObjectsByType<Transform>(
				FindObjectsInactive.Include))
			{
				if (transform == null || transform.parent != null || !IsManagedRinkName(transform.name))
					continue;

				existingRinks.Add(transform.gameObject);
			}

			foreach (GameObject rink in existingRinks)
			{
				if (rink == null)
					continue;

				rink.SetActive(false);
				UnityObject.Destroy(rink);
			}

			this.spawnedRinkObjects.Clear();
		}

		private static bool IsManagedRinkName(string rinkName)
		{
			switch ((rinkName ?? string.Empty).ToLowerInvariant())
			{
				case "smallrink":
				case "sqaurerink":
				case "squarerink":
				case "circlerink":
					return true;
				default:
					return false;
			}
		}

		// Token: 0x0600002A RID: 42 RVA: 0x00003E58 File Offset: 0x00002058
		private static void DisableColliderRenderers(GameObject root)
		{
			bool flag = root == null;
			if (!flag)
			{
				foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
				{
					bool flag2 = transform == null;
					if (!flag2)
					{
						string text = transform.name.ToLowerInvariant();
						bool flag3 = !text.Contains("_collider");
						if (!flag3)
						{
							MeshRenderer component = transform.GetComponent<MeshRenderer>();
							bool flag4 = component != null;
							if (flag4)
							{
								component.enabled = false;
							}
						}
					}
				}
			}
		}

		private static void RemoveCollidersFromIceObjects(GameObject root)
		{
			if (root == null)
			{
				return;
			}

			foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
			{
				if (transform == null)
				{
					continue;
				}

				GameObject gameObject = transform.gameObject;
				string objectName = gameObject.name ?? string.Empty;
				if (objectName.IndexOf("Ice", StringComparison.OrdinalIgnoreCase) < 0)
				{
					continue;
				}

				Collider[] colliders = gameObject.GetComponents<Collider>();
				if (colliders == null || colliders.Length == 0)
				{
					continue;
				}

				foreach (Collider collider in colliders)
				{
					if (collider != null)
					{
						UnityObject.Destroy(collider);
					}
				}
			}
		}

		private static void RemoveCollidersFromStaticGameObject(GameObject gameObject)
		{
			if (gameObject == null || !gameObject.isStatic)
			{
				return;
			}

			foreach (Collider collider in gameObject.GetComponents<Collider>())
			{
				if (collider != null)
				{
					UnityObject.Destroy(collider);
				}
			}
		}

		// Token: 0x0600002B RID: 43 RVA: 0x00003EE4 File Offset: 0x000020E4
		private void EnsureColliders(GameObject root)
		{
			bool flag = root == null;
			if (!flag)
			{
				foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
				{
					bool flag2 = transform == null;
					if (!flag2)
					{
						GameObject gameObject = transform.gameObject;
						string objectName = gameObject.name ?? string.Empty;
						bool isIceObject = objectName.IndexOf("Ice", StringComparison.OrdinalIgnoreCase) >= 0;
						if (isIceObject)
						{
							continue;
						}

						// PATCH: only ever add colliders to objects that are actually meant
						// to have them (named "collider" or "_board"). Everything else —
						// scenery, decoration, etc. — gets skipped so EnsureColliders stops
						// dropping a MeshCollider/BoxCollider on every renderer in the rink.
						bool isColliderCandidate =
							objectName.IndexOf("collider", StringComparison.OrdinalIgnoreCase) >= 0 ||
							objectName.IndexOf("collison", StringComparison.OrdinalIgnoreCase) >= 0 ||
							objectName.IndexOf("_board", StringComparison.OrdinalIgnoreCase) >= 0;
						if (!isColliderCandidate)
						{
							continue;
						}

						bool flag3 = gameObject.GetComponent<Collider>() != null;
						if (!flag3)
						{
							MeshFilter component = gameObject.GetComponent<MeshFilter>();
							bool flag4 = component != null && component.sharedMesh != null;
							if (flag4)
							{
								MeshCollider meshCollider = gameObject.AddComponent<MeshCollider>();
								meshCollider.sharedMesh = component.sharedMesh;
								meshCollider.convex = false;
							}
							else
							{
								bool flag5 = gameObject.GetComponent<Renderer>() != null;
								if (flag5)
								{
									gameObject.AddComponent<BoxCollider>();
								}
							}
						}
					}
				}
			}
		}

		// Token: 0x0600002C RID: 44 RVA: 0x00003FC0 File Offset: 0x000021C0
		private void ForceLayersAndBoardSettings(GameObject root)
		{
			bool flag = root == null;
			if (!flag)
			{
				int num = LayerMask.NameToLayer("Ice");
				int num2 = LayerMask.NameToLayer("Boards");
				Collider collider = (this.templateBoardObject != null) ? this.templateBoardObject.GetComponent<Collider>() : null;
				foreach (Transform transform in root.GetComponentsInChildren<Transform>(true))
				{
					bool flag2 = transform == null;
					if (!flag2)
					{
						GameObject gameObject = transform.gameObject;
						string text = gameObject.name.ToLowerInvariant();
						bool flag3 = text.Contains("_board") && num2 >= 0;
						if (flag3)
						{
							gameObject.layer = num2;
							try
							{
								gameObject.tag = "Soft Collider";
							}
							catch (Exception)
							{
							}
							Collider component = gameObject.GetComponent<Collider>();
							bool flag4 = component != null && collider != null;
							if (flag4)
							{
								component.sharedMaterial = collider.sharedMaterial;
							}
						}
						else
						{
							bool flag5 = num >= 0;
							if (flag5)
							{
								gameObject.layer = num;
							}
						}
					}
				}
			}
		}

		private static bool MatchesTargetName(string objectName, params string[] expectedNames)
		{
			bool flag = string.IsNullOrEmpty(objectName);
			if (flag)
			{
				return false;
			}
			string text = objectName.ToLowerInvariant();
			foreach (string text2 in expectedNames)
			{
				bool flag2 = string.IsNullOrEmpty(text2);
				if (!flag2)
				{
					string value = text2.ToLowerInvariant();
					bool flag3 = text.Equals(value) || text.Contains(value);
					if (flag3)
					{
						return true;
					}
				}
			}
			return false;
		}

		private static bool IsGlassTargetName(string objectName)
		{
			return string.Equals(objectName, "Glass", StringComparison.OrdinalIgnoreCase)
				|| string.Equals(objectName, "Barrier Glass", StringComparison.OrdinalIgnoreCase)
				|| string.Equals(objectName, "SubMesh_0.041", StringComparison.OrdinalIgnoreCase)
				|| string.Equals(objectName, "SubMesh041", StringComparison.OrdinalIgnoreCase);
		}

		private static bool IsIceBottomObjectName(string objectName)
		{
			return string.Equals(objectName, "Ice Bottom", StringComparison.OrdinalIgnoreCase)
				|| string.Equals(objectName, "Ice_Bottom", StringComparison.OrdinalIgnoreCase)
				|| string.Equals(objectName, "Ice Bottem", StringComparison.OrdinalIgnoreCase)
				|| string.Equals(objectName, "Ice_Bottem", StringComparison.OrdinalIgnoreCase);
		}

		// Token: 0x0600002E RID: 46 RVA: 0x00004180 File Offset: 0x00002380
		private static void ApplyCapturedSurfaceMaterials(GameObject root, Material glassMat, Material iceTopMat, Material iceBottomMat, Material barrierBottomBorderMat, Material barrierMat, Material pillarsMat, Material barrierTopBorderMat)
		{
			bool flag = root == null;
			if (!flag)
			{
				bool flag2 = false;
				bool flag3 = false;
				bool flag4 = false;
				bool flag5 = false;
				bool flag6 = false;
				bool flag7 = false;
				bool flag8 = false;
				foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
				{
					bool flag9 = renderer == null;
					if (!flag9)
					{
						string name = renderer.gameObject.name;
						bool flag10 = !flag2 && glassMat != null && RinkSpawnBehaviour.MatchesTargetName(name, new string[]
						{
							"Glass",
							"SubMesh_0.041",
							"SubMesh041"
						});
						if (flag10)
						{
							renderer.material = glassMat;
							flag2 = true;
							Debug.Log("[TinyBarnStubby] Applied glass to " + name);
						}
						bool flag11 = !flag3 && iceTopMat != null && RinkSpawnBehaviour.MatchesTargetName(name, new string[]
						{
							"Ice Top",
							"Ice_Top"
						});
						if (flag11)
						{
							renderer.material = iceTopMat;
							flag3 = true;
							Debug.Log("[TinyBarnStubby] Applied ice top material to " + name);
						}
						bool flag12 = !flag4 && iceBottomMat != null && RinkSpawnBehaviour.MatchesTargetName(name, new string[]
						{
							"Ice Bottom",
							"Ice Bottem",
							"Ice_Bottom",
							"Ice_Bottem"
						});
						if (flag12)
						{
							renderer.material = iceBottomMat;
							flag4 = true;
							Debug.Log("[TinyBarnStubby] Applied ice bottom material to " + name);
						}
						bool flag13 = !flag5 && barrierBottomBorderMat != null && RinkSpawnBehaviour.MatchesTargetName(name, new string[]
						{
							"Barrier Bottom Border"
						});
						if (flag13)
						{
							renderer.material = barrierBottomBorderMat;
							flag5 = true;
							Debug.Log("[TinyBarnStubby] Applied barrier bottom border material to " + name);
						}
						bool flag14 = !flag6 && barrierMat != null && RinkSpawnBehaviour.MatchesTargetName(name, new string[]
						{
							"Barrier"
						});
						if (flag14)
						{
							renderer.material = barrierMat;
							flag6 = true;
							Debug.Log("[TinyBarnStubby] Applied barrier material to " + name);
						}
						bool flag15 = !flag7 && pillarsMat != null && RinkSpawnBehaviour.MatchesTargetName(name, new string[]
						{
							"Pillars"
						});
						if (flag15)
						{
							renderer.material = pillarsMat;
							flag7 = true;
							Debug.Log("[TinyBarnStubby] Applied pillar material to " + name);
						}
						bool flag16 = !flag8 && barrierTopBorderMat != null && RinkSpawnBehaviour.MatchesTargetName(name, new string[]
						{
							"Barrier Top Border"
						});
						if (flag16)
						{
							renderer.material = barrierTopBorderMat;
							flag8 = true;
							Debug.Log("[TinyBarnStubby] Applied barrier top border material to " + name);
						}
						bool flag17 = flag2 && flag3 && flag4 && flag5 && flag6 && flag7 && flag8;
						if (flag17)
						{
							break;
						}
					}
				}
				bool flag18 = (!flag2 || !flag3 || !flag4 || !flag5 || !flag6 || !flag7 || !flag8) && (glassMat != null || iceTopMat != null || iceBottomMat != null || barrierBottomBorderMat != null || barrierMat != null || pillarsMat != null || barrierTopBorderMat != null);
				if (flag18)
				{
					foreach (Renderer renderer2 in root.GetComponentsInChildren<Renderer>(true))
					{
						bool flag19 = renderer2 == null;
						if (!flag19)
						{
							string text = renderer2.gameObject.name.ToLowerInvariant();
							bool flag20 = !flag2 && glassMat != null && RinkSpawnBehaviour.MatchesTargetName(renderer2.gameObject.name, new string[]
							{
								"Glass",
								"SubMesh_0.041",
								"SubMesh041"
							});
							if (flag20)
							{
								renderer2.material = glassMat;
								flag2 = true;
								Debug.Log("[TinyBarnStubby] Fallback applied glass to " + renderer2.gameObject.name);
							}
							bool isIceSurface = text.Contains("ice") || text.Contains("floor") || text.Contains("submesh_0.040") || text.Contains("submesh040");
							bool isIceBottom = isIceSurface
								&& (text.Contains("bottom") || text.Contains("bottem"));
							if (!flag4 && iceBottomMat != null && isIceBottom)
							{
								renderer2.material = iceBottomMat;
								flag4 = true;
								Debug.Log("[TinyBarnStubby] Fallback applied ice bottom material to " + renderer2.gameObject.name);
							}
							else if (!flag3 && iceTopMat != null && isIceSurface && !isIceBottom)
							{
								renderer2.material = iceTopMat;
								flag3 = true;
								Debug.Log("[TinyBarnStubby] Fallback applied ice top material to " + renderer2.gameObject.name);
							}
							bool flag23 = !flag5 && barrierBottomBorderMat != null && RinkSpawnBehaviour.MatchesTargetName(renderer2.gameObject.name, new string[]
							{
								"Barrier Bottom Border"
							});
							if (flag23)
							{
								renderer2.material = barrierBottomBorderMat;
								flag5 = true;
								Debug.Log("[TinyBarnStubby] Fallback applied barrier bottom border material to " + renderer2.gameObject.name);
							}
							bool flag24 = !flag6 && barrierMat != null && RinkSpawnBehaviour.MatchesTargetName(renderer2.gameObject.name, new string[]
							{
								"Barrier"
							});
							if (flag24)
							{
								renderer2.material = barrierMat;
								flag6 = true;
								Debug.Log("[TinyBarnStubby] Fallback applied barrier material to " + renderer2.gameObject.name);
							}
							bool flag25 = !flag7 && pillarsMat != null && RinkSpawnBehaviour.MatchesTargetName(renderer2.gameObject.name, new string[]
							{
								"Pillars"
							});
							if (flag25)
							{
								renderer2.material = pillarsMat;
								flag7 = true;
								Debug.Log("[TinyBarnStubby] Fallback applied pillar material to " + renderer2.gameObject.name);
							}
							bool flag26 = !flag8 && barrierTopBorderMat != null && RinkSpawnBehaviour.MatchesTargetName(renderer2.gameObject.name, new string[]
							{
								"Barrier Top Border"
							});
							if (flag26)
							{
								renderer2.material = barrierTopBorderMat;
								flag8 = true;
								Debug.Log("[TinyBarnStubby] Fallback applied barrier top border material to " + renderer2.gameObject.name);
							}
							bool flag27 = flag2 && flag3 && flag4 && flag5 && flag6 && flag7 && flag8;
							if (flag27)
							{
								break;
							}
						}
					}
				}
				bool flag28 = !flag2 && glassMat != null;
				if (flag28)
				{
					Debug.LogWarning("[TinyBarnStubby] Could not apply glass material to spawned rink.");
				}
				bool flag29 = !flag3 && iceTopMat != null;
				if (flag29)
				{
					Debug.LogWarning("[TinyBarnStubby] Could not apply Ice Top material to spawned rink.");
				}
				bool flag30 = !flag4 && iceBottomMat != null;
				if (flag30)
				{
					Debug.LogWarning("[TinyBarnStubby] Could not apply Ice Bottom material to spawned rink.");
				}
				bool flag31 = !flag5 && barrierBottomBorderMat != null;
				if (flag31)
				{
					Debug.LogWarning("[TinyBarnStubby] Could not apply Barrier Bottom Border material to spawned rink.");
				}
				bool flag32 = !flag6 && barrierMat != null;
				if (flag32)
				{
					Debug.LogWarning("[TinyBarnStubby] Could not apply Barrier material to spawned rink.");
				}
				bool flag33 = !flag7 && pillarsMat != null;
				if (flag33)
				{
					Debug.LogWarning("[TinyBarnStubby] Could not apply Pillars material to spawned rink.");
				}
				bool flag34 = !flag8 && barrierTopBorderMat != null;
				if (flag34)
				{
					Debug.LogWarning("[TinyBarnStubby] Could not apply Barrier Top Border material to spawned rink.");
				}
			}
		}

		// Token: 0x04000010 RID: 16
		private const string BundleFileName = "rinkchanges";

		// Token: 0x04000011 RID: 17
		private const string SmallRinkAssetName = "SmallRink";

		// Token: 0x04000012 RID: 18
		private const float GoalOffsetAmount = 21.4f;

		// NEW: watchdog timing
		private const float WatchdogIntervalSeconds = 30f;
		private float nextWatchdogCheckTime;

		// Token: 0x04000013 RID: 19
		// FIX: static — loaded once per game process, never re-loaded/unloaded on plugin reload
		private static AssetBundle bundle;
		private static readonly Dictionary<string, AssetBundle> _loadedBundles = new Dictionary<string, AssetBundle>();
		private static Texture2D mhlIceTexture;

		// Token: 0x04000014 RID: 20
		private static GameObject smallRinkPrefab;

		// Token: 0x04000015 RID: 21
		private readonly List<GameObject> spawnedRinkObjects = new List<GameObject>();

		// Token: 0x04000016 RID: 22
		private Material capturedGlassMaterial;

		// Token: 0x04000017 RID: 23
		private Material capturedIceTopMaterial;

		// Token: 0x04000018 RID: 24
		private Material capturedIceBottomMaterial;

		private GameObject capturedBaseGameMarkingsTemplate;
		private Vector3 capturedBaseGameMarkingsLocalPosition;
		private Quaternion capturedBaseGameMarkingsLocalRotation;
		private Vector3 capturedBaseGameMarkingsLocalScale;

		// Token: 0x04000019 RID: 25
		private Material capturedBarrierBottomBorderMaterial;

		// Token: 0x0400001A RID: 26
		private Material capturedBarrierMaterial;

		// Token: 0x0400001B RID: 27
		private Material capturedPillarsMaterial;

		// Token: 0x0400001C RID: 28
		private Material capturedBarrierTopBorderMaterial;

		// Token: 0x0400001D RID: 29
		private GameObject templateBoardObject;

		// Token: 0x0400001E RID: 30
		private Coroutine spawnCoroutine;

		private GameObject selectedPrefab;

		private string selectedRinkName;
	}
}