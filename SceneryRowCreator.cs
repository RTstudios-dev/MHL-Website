// SceneryRowCreator.cs — auto-populates MyModUI's "Scenery" tab (tab 3) with
// one row per scenery object found in the scene, instead of a single on/off
// toggle. Each row's button makes that object's scenery the only ACTIVE one
// — i.e. a single-select "which scenery set is active" switcher.
//
// ── Redesign note (performance) ─────────────────────────────────────────
// This used to enforce "only one visible" by disabling every "*scenery*"
// object's MeshRenderers and re-enabling just the selected one's, via a
// fresh full-scene FindObjectsByType scan on every single click. That left
// every non-selected variant's GameObject hierarchy fully ACTIVE the whole
// time (colliders still live, any scripts under it still ticking, particle
// systems still simulating) — fine for one variant, but a real cost once
// several exist simultaneously, since you pay full runtime cost for all of
// them at once. That's what was causing the frame-rate drop.
//
// Now: ApplySceneryToTransform() calls gameObject.SetActive() on each known
// scenery ROOT (deactivating everything except the selected one), using the
// already-cached _knownSceneryObjects list instead of rescanning the scene.
// A deactivated hierarchy is skipped by Unity outright, which is the closest
// you can get to "each scenery acts like its own static scene" without
// actually splitting these into separately loaded/unloaded assets.
//
// Selection behaviour (unchanged):
//   - Only one scenery option can ever be active. Clicking a row's button
//     deactivates every other scenery root, then activates just that row's.
//   - Before the player has ever clicked a row, the scenery object whose
//     name contains "Default" is selected; if none exists, the first
//     discovered variant is used instead,
//     so there is always exactly one active variant rather than none (which
//     would otherwise leave everything deactivated and nothing visible).
//   - The active row's button turns green and reads "Current" instead of
//     "Switch"; every other row's button is restored to its normal look.
//   - The selection is remembered by display name (not by Transform — those
//     get destroyed/recreated every time a rink is respawned) and is
//     automatically re-applied whenever the map/rink changes.
//
// Search scope:
//   - All 3 rink prefabs (Stubby/Square/Circle) can be spawned at any point
//     after joining, so this searches the whole active scene directly for
//     "_Scenery" objects rather than being scoped to one specific prefab.
//
// Row discovery + naming rule:
//   - Any GameObject whose name contains "_Scenery" (case-insensitive)
//     becomes its own row (one row per object, not one row per group).
//   - The row's display label is the text between the "_Scenery" match and
//     the nearest "_" before it. e.g.
//       "Blue_Forest_Scenery_01" -> "Forest"
//       "Forest_Scenery"         -> "Forest"
//       "MyRock_Scenery_Big"     -> "MyRock"
//
// ── How to wire this in (Class1.cs, one line, no rewrite needed) ──────────
//
//   controllerObject.AddComponent<MyMod.Scenery.SceneryRowCreator>();
//
// Add it next to the other MyMod.* components in OnEnable(). It waits for
// MyModUI.Instance, then refreshes only on rink-spawn notifications or when
// MyModUI rebuilds the Scenery tab.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UITK = UnityEngine.UIElements;
using MyMod.UI;
using MyMod.Trees;
using UnityObject = UnityEngine.Object;

namespace MyMod.Scenery
{
    /// <summary>
    /// Builds one row per "_Scenery" object into MyModUI's Scenery tab, each
    /// with a button that makes that object the only ACTIVE scenery root.
    /// Only one option is ever active at a time, and the choice survives
    /// map/rink changes.
    /// </summary>
    public class SceneryRowCreator : MonoBehaviour
    {
        public static SceneryRowCreator Instance { get; private set; }

        private const string SwitchButtonText  = "Switch";
        private const string CurrentButtonText = "Current";

        // Display name that should be selected (and made active) before the
        // player has ever clicked a row — i.e. what "only one scenery set
        // active at a time" resolves to by default.
        private const string DefaultSceneryNamePart = "Default";

        // "Current" button look — overridden on top of MyModUI's normal
        // action-button styling, which is restored via reflection whenever
        // a button stops being the current selection.
        private static readonly Color CurrentBg   = (Color)new Color32(201, 163, 92, 255);
        private static readonly Color CurrentText = (Color)new Color32(17, 16, 19, 255);

        private bool _refreshPending = true;
        private bool _hasRinkScenerySnapshot;
        private GameObject _lastRinkPrefab;

        // The container VisualElement we own and append our rows into. Lives
        // inside MyModUI's tab-three section; rebuilt automatically if
        // MyModUI ever rebuilds its panel (e.g. on a UI root change) and
        // wipes our container out along with everything else in that tab.
        private UITK.VisualElement _rowsContainer;

        private readonly List<Transform> _knownSceneryObjects = new List<Transform>();

        // Scenery roots that have already had HardenSceneryRoot() run on them.
        // Tracked by Transform reference (a rink respawn creates brand new
        // scenery Transforms, so this naturally re-hardens fresh instances
        // without ever re-processing the same hierarchy twice).
        private readonly HashSet<Transform> _hardenedSceneryRoots = new HashSet<Transform>();

        // Display name (e.g. "Forest") of the currently active scenery
        // option, or null if nothing's been picked yet. Kept by name rather
        // than by Transform reference so it survives a rink respawn, where
        // every scenery Transform is a brand new instance.
        private string _currentDisplayName;
        private bool _hasUserSelectedScenery;

        // Toggle-scenery state: true means every scenery root is kept
        // deactivated regardless of _currentDisplayName, until un-hidden.
        // Deliberately separate from _currentDisplayName so the selected
        // variant is remembered and restored exactly as it was rather than
        // needing to be re-picked after showing scenery again.
        private bool _sceneryHidden;
        public bool IsSceneryHidden => _sceneryHidden;

        // Row buttons for the currently-built row set, keyed by display
        // name, so a click can restyle every other row's button back to
        // normal without a full rebuild.
        private readonly Dictionary<string, UITK.Button> _rowButtonsByDisplayName =
            new Dictionary<string, UITK.Button>(StringComparer.OrdinalIgnoreCase);

        // Cached reflection handles into MyModUI's private helpers, so rows
        // built here look pixel-identical to MyModUI's own rows/buttons
        // instead of duplicating its color palette and styling by hand.
        private static MethodInfo _makeRowMethod;
        private static MethodInfo _styleActionButtonMethod;
        private static FieldInfo _tabThreeSectionField;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            _rowsContainer?.RemoveFromHierarchy();
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += this.OnSceneLoaded;
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= this.OnSceneLoaded;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // A new scene may have new/removed rink instances entirely —
            // force an immediate rescan and use the code-defined default
            // rather than carrying a prior scene's selection forward.
            _currentDisplayName = null;
            _hasUserSelectedScenery = false;
            _rowsContainer?.RemoveFromHierarchy();
            _rowsContainer = null;
            _knownSceneryObjects.Clear();
            _rowButtonsByDisplayName.Clear();
            _hardenedSceneryRoots.Clear();
            _combinedSceneryRoots.Clear();
            _lastRinkPrefab = null;
            _hasRinkScenerySnapshot = false;
            _refreshPending = true;
        }

        /// <summary>
        /// Called when a new rink is spawned. Uses that rink's scenery roots
        /// directly, avoiding a scene-wide scan.
        /// </summary>
        public void OnRinkPrefabSpawned(GameObject rinkPrefab)
        {
            if (rinkPrefab != null && ReferenceEquals(rinkPrefab, _lastRinkPrefab))
                return;

            _currentDisplayName = null;
            _hasUserSelectedScenery = false;

            if (rinkPrefab != null)
            {
                _lastRinkPrefab = rinkPrefab;
                var rinkScenery = rinkPrefab.GetComponentsInChildren<Transform>(true)
                    .Where(t => t != null && t.gameObject.name.IndexOf("_Scenery", StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(t => t.gameObject.name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                _knownSceneryObjects.Clear();
                _knownSceneryObjects.AddRange(rinkScenery);
                _hasRinkScenerySnapshot = true;
                Transform selected = rinkScenery.FirstOrDefault(ContainsDefaultInName)
                    ?? rinkScenery.FirstOrDefault();

                if (selected != null)
                {
                    _currentDisplayName = GetDisplayName(selected.gameObject.name);
                    foreach (var scenery in rinkScenery)
                        scenery.gameObject.SetActive(!_sceneryHidden && scenery == selected);
                }
            }
            else
            {
                _lastRinkPrefab = null;
                _knownSceneryObjects.Clear();
                _hasRinkScenerySnapshot = false;
            }

            _refreshPending = true;
        }

        /// <summary>
        /// Called after MyModUI rebuilds the Scenery tab, which removes our
        /// row container but does not change the active rink.
        /// </summary>
        public void OnSceneryTabRebuilt()
        {
            _refreshPending = true;
        }

        private void Update()
        {
            if (!_refreshPending) return;

            using (TinyBarnMHL.MHLPerformanceDiagnostics.Measure(TinyBarnMHL.MHLPerformanceMetric.SceneryRefresh))
                UpdateCore();
        }

        private void UpdateCore()
        {
            var ui = MyModUI.Instance;
            if (ui == null) return;

            var tabThreeSection = GetTabThreeSection(ui);
            if (tabThreeSection == null) return;

            // MyModUI notifies us when it rebuilds this section; this check
            // also keeps the container valid if the section was cleared.
            bool containerValid = _rowsContainer != null && _rowsContainer.parent == tabThreeSection;
            if (!containerValid)
            {
                _rowsContainer = new UITK.VisualElement { name = "SceneryRowCreator_Rows" };
                tabThreeSection.Add(_rowsContainer);
            }

            if (!_hasRinkScenerySnapshot)
            {
                _knownSceneryObjects.Clear();
                _knownSceneryObjects.AddRange(FindSceneryObjects());
                _hasRinkScenerySnapshot = true;
            }

            Debug.Log($"[SceneryRowCreator] DISCOVERY roots={_knownSceneryObjects.Count}: "
                + $"{string.Join(", ", _knownSceneryObjects.Where(t => t != null).Select(t => t.name).ToArray())}.");
            _refreshPending = false;
            RebuildRows(ui, _knownSceneryObjects);
            SetSwitchesEnabled(true);
        }

        // ── Row building ─────────────────────────────────────────────────
        private void RebuildRows(MyModUI ui, List<Transform> sceneryObjects)
        {
            // Prefer Default until the player explicitly selects a
            // variant. This also corrects an early fallback if Default
            // appears in a later discovery pass.
            if (!_hasUserSelectedScenery || _currentDisplayName == null)
            {
                Transform defaultMatch = sceneryObjects.FirstOrDefault(ContainsDefaultInName);
                if (defaultMatch != null)
                    _currentDisplayName = GetDisplayName(defaultMatch.gameObject.name);
                else if (_currentDisplayName == null)
                {
                    Transform fallback = sceneryObjects.FirstOrDefault(t => t != null);
                    if (fallback != null)
                        _currentDisplayName = GetDisplayName(fallback.gameObject.name);
                }
            }

            _rowsContainer.Clear();
            _rowButtonsByDisplayName.Clear();

            foreach (var t in sceneryObjects)
            {
                if (t == null) continue;

                // Strip colliders/scripts and mark the hierarchy static once,
                // regardless of whether this variant ends up selected — an
                // inactive-but-untouched hierarchy would still carry colliders
                // and MonoBehaviours that cost nothing while deactivated but
                // would cost real CPU the moment it's ever switched to.
                HardenSceneryRoot(t);

                var displayName = GetDisplayName(t.gameObject.name);
                var row = InvokeMakeRow(ui, displayName, string.Empty);
                if (row == null) continue; // MakeRow signature changed / reflection failed — skip row rather than crash

                var captured = t;             // capture for the closure
                var capturedName = displayName;
                var button = new UITK.Button(() => OnSwitchClicked(capturedName, captured));
                InvokeStyleActionButton(ui, button);
                button.SetEnabled(true);

                bool isCurrent = _currentDisplayName != null
                    && string.Equals(_currentDisplayName, displayName, StringComparison.OrdinalIgnoreCase);
                SetButtonCurrentState(ui, button, isCurrent);

                row.Add(button);
                _rowsContainer.Add(row);
                _rowButtonsByDisplayName[displayName] = button;
            }

            // Enforce "only one scenery variant active at a time" — unless
            // scenery has been toggled hidden, in which case stay hidden
            // across this rebuild too (rink respawn or UI rebuild).
            // rather than silently re-showing it.
            Transform target = null;
            if (!_sceneryHidden && !_hasUserSelectedScenery)
                target = sceneryObjects.FirstOrDefault(ContainsDefaultInName);

            if (!_sceneryHidden && target == null && !string.IsNullOrEmpty(_currentDisplayName))
            {
                target = sceneryObjects.FirstOrDefault(t =>
                    t != null && string.Equals(GetDisplayName(t.gameObject.name), _currentDisplayName, StringComparison.OrdinalIgnoreCase));
            }

            ApplySceneryToTransform(target);
            if (target != null)
            {
                TreeDensity.Instance.ReapplyTreeDensity();
                CombineSceneryRoot(target);
            }

            Debug.Log($"[SceneryRowCreator] BUILD rows={sceneryObjects.Count} selected='{_currentDisplayName ?? "<none>"}'.");
        }

        // ── Switch behaviour ─────────────────────────────────────────────
        // Note: clicking a row's Switch button always shows that variant
        // immediately, even if scenery is currently toggled hidden — it does
        // NOT clear _sceneryHidden. That flag is authoritative and owned by
        // the "Hide Scenery" toggle (MyModUI's Settings tab / SettingsSave),
        // so the next rink respawn or rescan will re-hide it via
        // ApplyCurrentSelection()/RebuildRows() unless the player also
        // switches that toggle off. This keeps the persisted setting and the
        // toggle's on-screen state from silently drifting out of sync with
        // what a Switch click does.
        private void OnSwitchClicked(string displayName, Transform selected)
        {
            ApplySceneryToTransform(selected);
            SetCurrentSelection(displayName);   // this bakes tree density (see below)
            CombineSceneryRoot(selected);        // must run after the bake above
        }

        public void ApplyCurrentSelection()
        {
            if (string.IsNullOrEmpty(_currentDisplayName))
                return;

            if (_sceneryHidden)
            {
                // Scenery is toggled off — keep it hidden across rink
                // respawns too, rather than this call silently re-showing
                // it the next time a rink is spawned.
                ApplySceneryToTransform(null);
                SetSwitchesEnabled(true);
                return;
            }

            Transform selected = GetCurrentSceneryTransform();
            if (selected != null)
            {
                ApplySceneryToTransform(selected);
                TreeDensity.Instance.ReapplyTreeDensity();
                CombineSceneryRoot(selected);
            }

            SetSwitchesEnabled(true);
        }

        /// <summary>
        /// Toggle-scenery entry point. Hiding deactivates the currently
        /// active scenery root (same mechanism as switching, just to "none")
        /// without touching _currentDisplayName, so showing again restores
        /// exactly the variant that was active before. Unlike DestroyScenery,
        /// this is fully reversible and safe to flip repeatedly.
        /// </summary>
        public void SetSceneryHidden(bool hidden)
        {
            if (_sceneryHidden == hidden) return;
            _sceneryHidden = hidden;

            if (hidden)
            {
                ApplySceneryToTransform(null);
                Debug.Log("[SceneryRowCreator] Scenery hidden.");
            }
            else
            {
                ApplyCurrentSelection();
                Debug.Log("[SceneryRowCreator] Scenery shown ('" + (_currentDisplayName ?? "<none>") + "').");
            }
        }

        /// <summary>
        public Transform GetCurrentSceneryTransform()
        {
            if (string.IsNullOrEmpty(_currentDisplayName))
                return null;

            return _knownSceneryObjects.FirstOrDefault(t =>
                t != null && string.Equals(GetDisplayName(t.gameObject.name), _currentDisplayName, StringComparison.OrdinalIgnoreCase));
        }

        private void SetSwitchesEnabled(bool enabled)
        {
            foreach (var button in _rowButtonsByDisplayName.Values)
            {
                if (button != null)
                    button.SetEnabled(enabled);
            }
        }

        // Records the new selection and restyles every known row button so
        // exactly one of them shows "Current" — enforces the one-at-a-time
        // rule visually to match the one-at-a-time rule on the GameObjects.
        private void SetCurrentSelection(string displayName)
        {
            _currentDisplayName = displayName;
            _hasUserSelectedScenery = true;

            var ui = MyModUI.Instance;
            foreach (var kvp in _rowButtonsByDisplayName)
            {
                bool isCurrent = string.Equals(kvp.Key, displayName, StringComparison.OrdinalIgnoreCase);
                SetButtonCurrentState(ui, kvp.Value, isCurrent);
            }

            TreeDensity.Instance.ReapplyTreeDensity();
        }

        private static void SetButtonCurrentState(MyModUI ui, UITK.Button button, bool isCurrent)
        {
            if (isCurrent)
            {
                button.text = CurrentButtonText;
                button.style.backgroundColor = new UITK.StyleColor(CurrentBg);
                button.style.color = CurrentText;
            }
            else
            {
                // Re-apply MyModUI's normal action-button styling to undo
                // the gold "Current" look rather than duplicating it here.
                button.text = SwitchButtonText;
                InvokeStyleActionButton(ui, button);
            }
        }

        // ── Hardening ────────────────────────────────────────────────────
        // Scenery is pure decoration: it should never physically interact
        // with anything, never simulate anything, and never run per-frame
        // logic — whether or not it's the currently selected variant. This
        // strips everything that could cost CPU time on an otherwise-static
        // prop, and marks every GameObject in it static (enables Unity's
        // static batching/culling instead of treating each prop as a
        // dynamic object the engine has to track every frame):
        //   - Collider / Rigidbody      → physics broadphase entries
        //   - MonoBehaviour (scripts)   → per-frame Update()/coroutines
        //   - Light                     → per-frame lighting calculations
        //   - ParticleSystem            → per-frame CPU particle simulation
        //   - Animator / Animation      → per-frame bone/curve evaluation
        //
        // Runs exactly once per scenery root (tracked via _hardenedSceneryRoots),
        // driven only by discovery (scene load / rink respawn),
        // never on a per-frame or per-switch hot path.
        private void HardenSceneryRoot(Transform root)
        {
            if (root == null || _hardenedSceneryRoots.Contains(root)) return;

            int markedStatic = 0;
            int collidersRemoved = 0;
            int rigidbodiesRemoved = 0;
            int scriptsRemoved = 0;
            int lightsRemoved = 0;
            int particleSystemsRemoved = 0;
            int animatorsRemoved = 0;

            try
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t == null) continue;
                    var go = t.gameObject;

                    if (!go.isStatic)
                    {
                        go.isStatic = true;
                        markedStatic++;
                    }

                    foreach (var collider in t.GetComponents<Collider>())
                    {
                        if (collider == null) continue;
                        UnityObject.Destroy(collider);
                        collidersRemoved++;
                    }

                    foreach (var rb in t.GetComponents<Rigidbody>())
                    {
                        if (rb == null) continue;
                        UnityObject.Destroy(rb);
                        rigidbodiesRemoved++;
                    }

                    foreach (var light in t.GetComponents<Light>())
                    {
                        if (light == null) continue;
                        UnityObject.Destroy(light);
                        lightsRemoved++;
                    }

                    // Destroy the ParticleSystemRenderer first — Unity auto-manages
                    // it alongside the ParticleSystem, and destroying the System
                    // without it can leave an orphaned renderer component behind.
                    foreach (var psRenderer in t.GetComponents<ParticleSystemRenderer>())
                    {
                        if (psRenderer == null) continue;
                        UnityObject.Destroy(psRenderer);
                    }
                    foreach (var ps in t.GetComponents<ParticleSystem>())
                    {
                        if (ps == null) continue;
                        UnityObject.Destroy(ps);
                        particleSystemsRemoved++;
                    }

                    foreach (var animator in t.GetComponents<Animator>())
                    {
                        if (animator == null) continue;
                        UnityObject.Destroy(animator);
                        animatorsRemoved++;
                    }
                    foreach (var animation in t.GetComponents<Animation>())
                    {
                        if (animation == null) continue;
                        UnityObject.Destroy(animation);
                        animatorsRemoved++;
                    }

                    // Remove every remaining script component. Scenery has no
                    // business running Update/FixedUpdate/coroutines/etc. —
                    // anything attached here (by the asset bundle export or
                    // otherwise) is pure per-frame overhead for a prop that
                    // never moves and is either fully visible or fully
                    // deactivated.
                    foreach (var behaviour in t.GetComponents<MonoBehaviour>())
                    {
                        if (behaviour == null) continue;
                        UnityObject.Destroy(behaviour);
                        scriptsRemoved++;
                    }
                }

                _hardenedSceneryRoots.Add(root);

                Debug.Log($"[SceneryRowCreator] HARDEN root='{root.name}' "
                    + $"markedStatic={markedStatic} collidersRemoved={collidersRemoved} "
                    + $"rigidbodiesRemoved={rigidbodiesRemoved} lightsRemoved={lightsRemoved} "
                    + $"particleSystemsRemoved={particleSystemsRemoved} animatorsRemoved={animatorsRemoved} "
                    + $"scriptsRemoved={scriptsRemoved}.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[SceneryRowCreator] HardenSceneryRoot failed for '" + root.name + "': " + ex);
            }
        }

        // ── Static batching ──────────────────────────────────────────────
        // Reduces per-object draw-call submission overhead (a CPU cost —
        // every draw call means the CPU has to prepare and submit a command,
        // regardless of whether there's a discrete GPU behind it) by merging
        // this root's static renderers into shared batches.
        //
        // Combined lazily, only for a root once it's actually selected —
        // never for variants sitting deactivated. Combining costs some
        // one-time CPU work and extra memory (combined buffers duplicate
        // vertex data), so there's no reason to pay that for a scenery set
        // the player may never pick.
        //
        // IMPORTANT — call this AFTER TreeDensity.ReapplyTreeDensity(), never
        // before. StaticBatchingUtility.Combine mutates every participating
        // renderer's MeshFilter: the "sharedMesh" it returns afterward is a
        // batch-internal mesh with vertices already baked into world space,
        // and per-object submesh boundaries that aren't recoverable through
        // public API. If TreeDensity reads tree geometry after this has run,
        // it bakes already-transformed vertices through its own transform
        // math again, corrupting every tree's position (this is exactly what
        // happened — the fix is purely about ordering, not tree bake logic).
        // Deactivated GameObjects are automatically excluded from the batch,
        // so calling this after TreeDensity has already deactivated the
        // individual tree objects naturally leaves trees out of it and only
        // batches the remaining non-tree scenery renderers.
        private readonly HashSet<Transform> _combinedSceneryRoots = new HashSet<Transform>();

        private void CombineSceneryRoot(Transform root)
        {
            if (root == null || _combinedSceneryRoots.Contains(root)) return;

            try
            {
                UnityEngine.StaticBatchingUtility.Combine(root.gameObject);
                _combinedSceneryRoots.Add(root);
                Debug.Log("[SceneryRowCreator] COMBINE static-batched root='" + root.name + "'.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[SceneryRowCreator] CombineSceneryRoot failed for '" + root.name + "': " + ex);
            }
        }

        // Makes `selected` the only ACTIVE scenery root, deactivating every
        // other known scenery root's whole GameObject hierarchy (not just
        // its renderers). This is the actual performance fix: an inactive
        // hierarchy costs Unity essentially nothing per frame (no colliders,
        // no Update() calls, no particle sim), whereas a hierarchy that's
        // merely had its MeshRenderers disabled keeps running everything
        // except the draw call. Pass null to deactivate every variant.
        //
        // Uses the already-cached _knownSceneryObjects list rather than a
        // fresh scene-wide search, so switching is cheap (O(number of
        // scenery variants), not O(everything in the scene)) regardless of
        // how many trees/props live under any one variant.
        //
        // Does NOT static-batch here — see CombineSceneryRoot's comment.
        // Callers must run TreeDensity.ReapplyTreeDensity() first and then
        // call CombineSceneryRoot(selected) themselves afterward.
        private void ApplySceneryToTransform(Transform selected)
        {
            try
            {
                int activated = 0;
                int deactivated = 0;

                foreach (var t in _knownSceneryObjects)
                {
                    if (t == null) continue;

                    bool shouldBeActive = ReferenceEquals(t, selected);
                    if (t.gameObject.activeSelf == shouldBeActive)
                        continue;

                    t.gameObject.SetActive(shouldBeActive);
                    if (shouldBeActive) activated++;
                    else deactivated++;
                }

                Debug.Log($"[SceneryRowCreator] APPLY selected='{(selected != null ? selected.name : "null")}' "
                    + $"knownSceneryRoots={_knownSceneryObjects.Count} activated={activated} deactivated={deactivated}.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[SceneryRowCreator] ApplySceneryToTransform failed: " + ex);
            }
        }

        public void DestroyScenery()
        {
            var sceneryObjects = UnityObject.FindObjectsByType<Transform>(
                FindObjectsInactive.Include)
                .Where(transform => transform != null
                    && transform.gameObject.name.IndexOf("scenery", StringComparison.OrdinalIgnoreCase) >= 0
                    && !HasSceneryParent(transform))
                .ToList();

            foreach (var sceneryObject in sceneryObjects)
            {
                if (sceneryObject != null)
                    UnityObject.Destroy(sceneryObject.gameObject);
            }

            _knownSceneryObjects.Clear();
            _rowButtonsByDisplayName.Clear();
            _rowsContainer?.Clear();
            Debug.Log("[SceneryRowCreator] Destroyed " + sceneryObjects.Count
                + " scenery object(s). Restart the game to undo.");
        }

        private static bool HasSceneryParent(Transform transform)
        {
            for (Transform parent = transform.parent; parent != null; parent = parent.parent)
            {
                if (parent.gameObject.name.IndexOf("scenery", StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }

            return false;
        }

        // ── Discovery ────────────────────────────────────────────────────
        // Scans the whole active scene once on scene load, including inactive
        // objects (essential now that unselected variants are deactivated).
        // Rink swaps use the spawned rink's own scenery roots instead.
        private List<Transform> FindSceneryObjects()
        {
            return UnityObject.FindObjectsByType<Transform>(FindObjectsInactive.Include)
                .Where(t => t != null && t.gameObject.name.IndexOf("_Scenery", StringComparison.OrdinalIgnoreCase) >= 0)
                .OrderBy(t => t.gameObject.name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // Display name = the text between "_Scenery" and the nearest "_"
        // before it (or the start of the string, if there is no earlier "_").
        //   "Blue_Forest_Scenery_01" -> "Forest"
        //   "Forest_Scenery"         -> "Forest"
        //   "MyRock_Scenery_Big"     -> "MyRock"
        private static string GetDisplayName(string fullName)
        {
            if (string.IsNullOrEmpty(fullName)) return fullName;

            int sceneryIdx = fullName.IndexOf("_Scenery", StringComparison.OrdinalIgnoreCase);
            if (sceneryIdx < 0) return fullName; // shouldn't happen — caller already filtered on this

            int searchStart = sceneryIdx - 1;
            int start;
            if (searchStart < 0)
            {
                start = 0;
            }
            else
            {
                int prevUnderscoreIdx = fullName.LastIndexOf('_', searchStart);
                start = (prevUnderscoreIdx >= 0) ? prevUnderscoreIdx + 1 : 0;
            }

            string displayName = fullName.Substring(start, sceneryIdx - start);
            return string.IsNullOrEmpty(displayName) ? fullName : displayName;
        }

        private static bool ContainsDefaultInName(Transform scenery)
        {
            return scenery != null
                && scenery.gameObject.name.IndexOf(DefaultSceneryNamePart, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // ── Reflection into MyModUI's private helpers ───────────────────
        // Keeps rows/buttons visually identical to the rest of the panel
        // without duplicating MyModUI's color palette / styling here.
        private static UITK.VisualElement GetTabThreeSection(MyModUI ui)
        {
            try
            {
                if (_tabThreeSectionField == null)
                {
                    _tabThreeSectionField = typeof(MyModUI).GetField(
                        "_tabThreeSection", BindingFlags.NonPublic | BindingFlags.Instance);
                }
                return _tabThreeSectionField?.GetValue(ui) as UITK.VisualElement;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SceneryRowCreator] Failed to access MyModUI's Scenery tab: " + ex.Message);
                return null;
            }
        }

        private static UITK.VisualElement InvokeMakeRow(MyModUI ui, string label, string description)
        {
            try
            {
                if (_makeRowMethod == null)
                {
                    _makeRowMethod = typeof(MyModUI).GetMethod(
                        "MakeRow", BindingFlags.NonPublic | BindingFlags.Instance);
                }
                return _makeRowMethod?.Invoke(ui, new object[] { label, description }) as UITK.VisualElement;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SceneryRowCreator] Failed to build row via MyModUI.MakeRow: " + ex.Message);
                return null;
            }
        }

        private static void InvokeStyleActionButton(MyModUI ui, UITK.Button button)
        {
            try
            {
                if (_styleActionButtonMethod == null)
                {
                    _styleActionButtonMethod = typeof(MyModUI).GetMethod(
                        "StyleActionButton", BindingFlags.NonPublic | BindingFlags.Instance);
                }
                _styleActionButtonMethod?.Invoke(ui, new object[] { button });
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[SceneryRowCreator] Failed to style Switch button via MyModUI.StyleActionButton: " + ex.Message);
            }
        }
    }
}
