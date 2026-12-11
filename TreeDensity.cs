using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MyMod.Scenery;
using UnityEngine;
using UnityEngine.Rendering;

namespace MyMod.Trees
{
    /// <summary>
    /// Manages tree density for the rink prefab, client-side only.
    /// Trees are identified by names ending in "Tree.XXX" (e.g. "WinterPine_Tree.001"
    /// through "WinterPine_Tree.526") — the prefix before "Tree." doesn't matter,
    /// and the highest number varies per scenery.
    ///
    /// PERFORMANCE MODEL — baked, not managed:
    /// Older versions of this class kept every discovered tree as a live
    /// GameObject with its own MeshRenderer(s), and toggled renderer.enabled
    /// per tree to express the chosen density. That means even a "reduced
    /// density" rink still has hundreds of active Renderer components sitting
    /// in the scene graph, each one costing the engine a per-frame frustum
    /// cull/bounds check regardless of whether it's actually drawing anything.
    ///
    /// This version instead BAKES the current density into a single combined
    /// mesh the moment it's selected:
    ///   1. Pick which trees are visible at the chosen density (same
    ///      percentage-based random selection as before).
    ///   2. Deactivate every source tree GameObject — all of them, visible or
    ///      not — so none of the originals render or get culled individually.
    ///   3. Merge the visible trees' geometry into one Mesh, grouped by
    ///      material (so a bark+leaves tree population still ends up as just
    ///      2 submeshes total, not one per tree), and render that mesh with a
    ///      single MeshFilter/MeshRenderer pair.
    ///
    /// The result: exactly ONE active renderer represents the entire tree
    /// population, no matter how many hundred trees a scenery actually has.
    /// Changing density destroys that renderer's mesh and bakes a fresh one;
    /// between changes there is nothing "managed" per tree at all — nothing
    /// for Unity to do with the un-selected trees except leave them inert.
    ///
    /// Trade-offs, so they're explicit rather than discovered the hard way:
    ///   - Extra memory: the combined mesh duplicates vertex data for every
    ///     visible tree (unavoidable — that's what combining means). Given
    ///     the CPU savings this is normally an easy trade on a CPU-bound game.
    ///   - Rebuilding costs a small one-time hitch when density changes. That
    ///     only happens on an explicit user action (moving the slider), never
    ///     per frame, so it's not a concern in practice.
    ///   - Trees can no longer be moved, LOD'd, or individually toggled after
    ///     baking — they're just triangles in a static mesh until the next
    ///     rebuild. That's fine for decoration that never needs to change
    ///     between bakes.
    ///   - REQUIRES "Read/Write Enabled" on the tree meshes' import settings
    ///     (or however the AssetBundle was built). Without it, Mesh.
    ///     CombineMeshes can't read the source vertex data — it fails
    ///     silently (no exception) and produces empty geometry. This class
    ///     detects that case and falls back to plain per-tree renderer
    ///     toggling (correct, just not the optimized single-renderer path)
    ///     rather than leaving trees invisible with no explanation.
    ///
    /// The selected density level is remembered on this singleton (it survives
    /// scene/rink changes via DontDestroyOnLoad), so whatever the player last
    /// picked is automatically re-applied (re-baked) to a new rink in
    /// OnRinkPrefabSpawned — no extra wiring needed elsewhere.
    /// </summary>
    public class TreeDensity : MonoBehaviour
    {
        private static TreeDensity _instance;

        // Matches any object name ending in "Tree.<digits>", case-insensitive,
        // regardless of what prefix comes before it (e.g. "WinterPine_Tree.495").
        private static readonly Regex TreeNamePattern =
            new Regex(@"Tree\.\d+$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // A single "tree" for our purposes: the matched object plus every
        // MeshRenderer found under it (covers trees that are a single mesh,
        // and trees built from multiple sub-meshes like trunk + leaves).
        private class TreeEntry
        {
            public Transform Root;
            public List<MeshRenderer> Renderers;
        }

        private GameObject _currentRinkPrefab;
        private Transform _currentSceneryRoot;
        private readonly List<TreeEntry> _allTrees = new List<TreeEntry>();

        // The single baked proxy representing every currently-visible tree.
        // Destroyed and rebuilt from scratch on every density change / rescan.
        private GameObject _combinedProxy;

        // Density levels expressed as the PERCENTAGE of found trees to disable.
        private enum DensityLevel
        {
            Low = 75,       // disable 75% of trees found
            Medium = 50,    // disable 50% of trees found
            High = 25,      // disable 25% of trees found
            VeryHigh = 0    // disable 0% of trees found (all visible)
        }

        private DensityLevel _currentDensity = DensityLevel.Medium;
        private bool _densityChosenByUser;

        public static TreeDensity Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("TreeDensity");
                    _instance = go.AddComponent<TreeDensity>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            DestroyCombinedProxy();
        }

        /// <summary>
        /// Register a new rink prefab and re-bake tree density settings.
        /// Call this whenever a new rink is spawned. Because _currentDensity
        /// lives on this singleton, whatever the player last selected is
        /// automatically re-applied to the new rink here.
        /// </summary>
        public void OnRinkPrefabSpawned(GameObject rinkPrefab)
        {
            _currentRinkPrefab = rinkPrefab;
            if (!_densityChosenByUser)
                _currentDensity = DensityLevel.Medium;
            Debug.Log($"[TreeDensity] RinkSpawned root='{(rinkPrefab != null ? rinkPrefab.name : "null")}' "
                + $"density={_currentDensity} userSelected={_densityChosenByUser}.");
            RefreshTreeList();
            ApplyTreeDensity();
        }

        /// <summary>Set tree density to Low (75% of found trees hidden).</summary>
        public void SetDensityLow()
        {
            _densityChosenByUser = true;
            _currentDensity = DensityLevel.Low;
            ApplyTreeDensity();
        }

        /// <summary>Set tree density to Medium (50% of found trees hidden).</summary>
        public void SetDensityMedium()
        {
            _densityChosenByUser = true;
            _currentDensity = DensityLevel.Medium;
            ApplyTreeDensity();
        }

        /// <summary>Set tree density to High (25% of found trees hidden).</summary>
        public void SetDensityHigh()
        {
            _densityChosenByUser = true;
            _currentDensity = DensityLevel.High;
            ApplyTreeDensity();
        }

        /// <summary>Set tree density to Very High (0% of found trees hidden, all visible).</summary>
        public void SetDensityVeryHigh()
        {
            _densityChosenByUser = true;
            _currentDensity = DensityLevel.VeryHigh;
            ApplyTreeDensity();
        }

        /// <summary>Re-apply (re-bake) the selected density after scenery is enabled.</summary>
        public void ReapplyTreeDensity()
        {
            RefreshTreeList();
            ApplyTreeDensity();
        }

        // ── Discovery ────────────────────────────────────────────────
        private void RefreshTreeList()
        {
            _allTrees.Clear();
            _currentSceneryRoot = SceneryRowCreator.Instance?.GetCurrentSceneryTransform();

            if (_currentSceneryRoot == null)
            {
                Debug.Log("[TreeDensity] DISCOVERY no current selected scenery root; tree density not applied.");
                return;
            }

            // Search only the currently selected scenery object for objects
            // whose name ends in "Tree.<number>" (e.g. "WinterPine_Tree.495").
            var allChildren = _currentSceneryRoot.GetComponentsInChildren<Transform>(includeInactive: true);
            foreach (var t in allChildren)
            {
                if (!TreeNamePattern.IsMatch(t.name))
                    continue;

                // Grab every MeshRenderer under this tree object — handles both
                // trees that are a single mesh and trees split into sub-parts
                // (trunk/leaves/etc.) as children of the named object.
                var renderers = t.GetComponentsInChildren<MeshRenderer>(includeInactive: true).ToList();
                if (renderers.Count == 0)
                    continue;

                _allTrees.Add(new TreeEntry { Root = t, Renderers = renderers });
            }

            Debug.Log($"[TreeDensity] DISCOVERY scenery='{_currentSceneryRoot.name}' trees={_allTrees.Count}.");

            if (_allTrees.Count == 0)
            {
                Debug.LogWarning("[TreeDensity] No trees matched the \"Tree.<number>\" naming pattern, or none of the " +
                                  "matched objects have a MeshRenderer anywhere under them. Tree density will have no effect.");
            }
        }

        // ── Baking ───────────────────────────────────────────────────
        private void ApplyTreeDensity()
        {
            DestroyCombinedProxy();

            if (_allTrees.Count == 0 || _currentSceneryRoot == null)
            {
                Debug.Log($"[TreeDensity] BAKE skipped — no trees ({_allTrees.Count}) or no scenery root.");
                return;
            }

            // Same selection algorithm as before: a random PERCENTAGE of the
            // trees found get hidden, as whole units (not individual renderers).
            int percentToDisable = (int)_currentDensity;
            int treesToDisable = Mathf.RoundToInt(_allTrees.Count * (percentToDisable / 100f));
            treesToDisable = Mathf.Min(treesToDisable, _allTrees.Count);

            var shuffled = _allTrees.OrderBy(_ => UnityEngine.Random.value).ToList();
            var hiddenSet = new HashSet<TreeEntry>(shuffled.Take(treesToDisable));
            var visible = _allTrees.Where(tr => !hiddenSet.Contains(tr)).ToList();

            // Hidden trees are always just switched off — this never needs
            // to read any mesh data, so it's safe regardless of what follows.
            foreach (var tree in hiddenSet)
            {
                if (tree.Root != null)
                    tree.Root.gameObject.SetActive(false);
            }

            if (visible.Count == 0)
            {
                Debug.Log($"[TreeDensity] BAKE density={_currentDensity} treesTotal={_allTrees.Count} "
                    + "treesVisible=0 — no proxy built.");
                return;
            }

            // Mesh.CombineMeshes needs CPU-side access to each source mesh's
            // vertex data, which only exists if the mesh has "Read/Write
            // Enabled" set in its import settings. If it's off (common for
            // shipped/bundled assets, since it doubles the mesh's runtime
            // memory), CombineMeshes doesn't throw — it just silently
            // produces empty geometry. That looks exactly like "the trees
            // vanished" with no error anywhere, so it's worth checking for
            // explicitly rather than trusting that a lack of exceptions
            // means the bake actually worked.
            int unreadableTreeCount = visible.Count(tr => !TreeMeshesAreReadable(tr));
            if (unreadableTreeCount > 0)
            {
                // Can't safely combine — fall back to the simple per-tree
                // toggle so the trees are at least CORRECT (visible), even
                // though this loses the single-renderer optimization for
                // this scenery until the underlying asset is fixed.
                foreach (var tree in visible)
                {
                    if (tree.Root == null) continue;
                    tree.Root.gameObject.SetActive(true);
                    foreach (var renderer in tree.Renderers)
                    {
                        if (renderer != null) renderer.enabled = true;
                    }
                }

                Debug.LogWarning($"[TreeDensity] BAKE FALLBACK: {unreadableTreeCount}/{visible.Count} visible tree(s) "
                    + "use a Mesh with Read/Write Enabled OFF in its import settings (or the AssetBundle was built "
                    + "without it). CombineMeshes cannot read vertex data from those — it fails silently and produces "
                    + "an empty mesh, which is why trees disappeared instead of erroring. Falling back to per-tree "
                    + "renderer toggling for now (correct, but not the optimized single-renderer path). FIX: "
                    + "re-export/rebuild the scenery AssetBundle with the tree meshes' 'Read/Write Enabled' checked "
                    + "in their Model Import Settings, then this will bake into a single renderer again automatically.");
                return;
            }

            // Every source tree is inert until baked in — deactivate them
            // all; the visible ones are about to be represented by the
            // combined proxy instead.
            foreach (var tree in visible)
            {
                if (tree.Root != null)
                    tree.Root.gameObject.SetActive(false);
            }

            BuildCombinedProxy(visible);

            Debug.Log($"[TreeDensity] BAKE density={_currentDensity} hidePercent={percentToDisable}% "
                + $"treesTotal={_allTrees.Count} treesVisible={visible.Count} treesHidden={hiddenSet.Count} "
                + $"— baked into a single combined renderer.");
        }

        // True only if every renderer's mesh under this tree can actually be
        // read by CombineMeshes at runtime.
        private static bool TreeMeshesAreReadable(TreeEntry tree)
        {
            foreach (var renderer in tree.Renderers)
            {
                if (renderer == null) continue;
                var meshFilter = renderer.GetComponent<MeshFilter>();
                var mesh = meshFilter != null ? meshFilter.sharedMesh : null;
                if (mesh != null && !mesh.isReadable)
                    return false;
            }
            return true;
        }

        // Merges every visible tree's geometry into one Mesh, grouped by
        // material so the result has the minimum possible number of
        // submeshes (typically 2: bark + leaves) rather than one per tree.
        private void BuildCombinedProxy(List<TreeEntry> visible)
        {
            try
            {
                // Group every submesh of every visible tree renderer by the
                // material it uses.
                var byMaterial = new Dictionary<Material, List<CombineInstance>>();

                foreach (var tree in visible)
                {
                    foreach (var renderer in tree.Renderers)
                    {
                        if (renderer == null) continue;
                        var meshFilter = renderer.GetComponent<MeshFilter>();
                        var mesh = meshFilter != null ? meshFilter.sharedMesh : null;
                        if (mesh == null) continue;

                        var materials = renderer.sharedMaterials;
                        int subMeshCount = Mathf.Min(mesh.subMeshCount, materials.Length);
                        var matrix = _currentSceneryRoot.worldToLocalMatrix * renderer.transform.localToWorldMatrix;

                        for (int sub = 0; sub < subMeshCount; sub++)
                        {
                            var material = materials[sub];
                            if (material == null) continue;

                            if (!byMaterial.TryGetValue(material, out var list))
                            {
                                list = new List<CombineInstance>();
                                byMaterial[material] = list;
                            }

                            list.Add(new CombineInstance
                            {
                                mesh = mesh,
                                subMeshIndex = sub,
                                transform = matrix
                            });
                        }
                    }
                }

                if (byMaterial.Count == 0)
                {
                    Debug.LogWarning("[TreeDensity] BAKE found visible trees but no usable Mesh/Material pairs — proxy not built.");
                    return;
                }

                // Level 1: merge every instance sharing a material into one
                // submesh per material (temporary meshes, cleaned up below).
                var perMaterialInstances = new List<CombineInstance>();
                var finalMaterials = new List<Material>();
                var tempMeshes = new List<Mesh>();

                foreach (var kvp in byMaterial)
                {
                    long vertCount = kvp.Value.Sum(ci => (long)ci.mesh.vertexCount);
                    var groupMesh = new Mesh
                    {
                        indexFormat = vertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                    };
                    groupMesh.CombineMeshes(kvp.Value.ToArray(), mergeSubMeshes: true, useMatrices: true);
                    tempMeshes.Add(groupMesh);

                    perMaterialInstances.Add(new CombineInstance { mesh = groupMesh, transform = Matrix4x4.identity });
                    finalMaterials.Add(kvp.Key);
                }

                // Level 2: stack the per-material meshes into one multi-submesh mesh.
                long finalVertCount = perMaterialInstances.Sum(ci => (long)ci.mesh.vertexCount);
                var finalMesh = new Mesh
                {
                    name = "TreeDensity_CombinedMesh",
                    indexFormat = finalVertCount > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16
                };
                finalMesh.CombineMeshes(perMaterialInstances.ToArray(), mergeSubMeshes: false, useMatrices: true);
                finalMesh.RecalculateBounds();

                // The level-1 temporary meshes are fully baked into finalMesh
                // now — discard them so they don't leak.
                foreach (var temp in tempMeshes)
                    UnityEngine.Object.Destroy(temp);

                var proxyGo = new GameObject("TreeDensity_CombinedProxy");
                proxyGo.transform.SetParent(_currentSceneryRoot, worldPositionStays: false);
                proxyGo.transform.localPosition = Vector3.zero;
                proxyGo.transform.localRotation = Quaternion.identity;
                proxyGo.transform.localScale = Vector3.one;
                proxyGo.isStatic = true;

                var mf = proxyGo.AddComponent<MeshFilter>();
                mf.sharedMesh = finalMesh;

                var mr = proxyGo.AddComponent<MeshRenderer>();
                mr.sharedMaterials = finalMaterials.ToArray();
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;

                _combinedProxy = proxyGo;
            }
            catch (Exception ex)
            {
                Debug.LogError("[TreeDensity] BuildCombinedProxy failed: " + ex);
                DestroyCombinedProxy();
            }
        }

        private void DestroyCombinedProxy()
        {
            if (_combinedProxy == null) return;

            var mf = _combinedProxy.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
                UnityEngine.Object.Destroy(mf.sharedMesh);

            UnityEngine.Object.Destroy(_combinedProxy);
            _combinedProxy = null;
        }
    }
}
