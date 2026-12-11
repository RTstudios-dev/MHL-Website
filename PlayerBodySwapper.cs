using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace TinyBarnMHL
{
    /// <summary>
    /// Per-part body swap. For each configured part (Head, Torso, Groin) the
    /// original part's mesh renderer(s) are switched off and the matching part
    /// from the custom prefab is parented onto the original part's transform,
    /// so it follows the game's animation. "Helmet" is never touched.
    /// Everything reverts when the body goes away or the swapper is disabled.
    /// </summary>
    public class PlayerBodySwapper : MonoBehaviour
    {
        public static PlayerBodySwapper Instance { get; private set; }

        private const string ProtectedName = "Helmet";
        private const float ScanInterval = 0.5f;

        private class PartState
        {
            public PlayerBodyPartConfig Cfg;
            public Transform Original;
            public Transform CustomT;
            public GameObject Custom;
            public List<Renderer> Hidden = new List<Renderer>();
            public HashSet<Renderer> HiddenSet = new HashSet<Renderer>();
            public Dictionary<Renderer, bool> HiddenOriginal = new Dictionary<Renderer, bool>();
            public Dictionary<Renderer, bool> CustomRenderers = new Dictionary<Renderer, bool>();
        }

        private class SwapState
        {
            public GameObject Body;
            public List<PartState> Parts = new List<PartState>();

            // Whole-body mode: every original renderer that was switched off.
            public List<Renderer> BodyHidden = new List<Renderer>();
            public HashSet<Renderer> BodyHiddenSet = new HashSet<Renderer>();
            public Dictionary<Renderer, bool> BodyHiddenOriginal = new Dictionary<Renderer, bool>();

            // Helmet team tint bookkeeping (colour only; helmets are never hidden or moved).
            public HashSet<Renderer> Tinted = new HashSet<Renderer>();
            public Dictionary<Renderer, MaterialPropertyBlock> OriginalBlocks = new Dictionary<Renderer, MaterialPropertyBlock>();
            public int LastTeam;           // 0 unknown, 1 red, 2 blue
            public bool LoggedUnknownTeam;
        }

        private readonly Dictionary<EntityId, SwapState> swaps = new Dictionary<EntityId, SwapState>();
        private readonly List<EntityId> deadKeys = new List<EntityId>();

        private PlayerBodySwapConfig cfg;
        private AssetBundle bundle;
        private GameObject prefab;
        private bool loadAttempted;
        private bool dumped;
        private float nextScan;

        private readonly MaterialPropertyBlock tintBlock = new MaterialPropertyBlock();
        private EntityId fpBodyId;
        private bool hasFpBody;

        private void Awake()
        {
            Instance = this;
            cfg = PlayerBodySwapConfig.LoadOrCreate();
        }

        private void OnEnable()
        {
            nextScan = 0f;
            // Re-assert visibility right before rendering, after every other script's
            // LateUpdate, so the game can't flip the original meshes back on.
            Camera.onPreCull += HandleCameraPreCull;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= HandleCameraPreCull;
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RevertAll();
        }

        private void OnDestroy()
        {
            RevertAll();
            if (bundle != null)
            {
                bundle.Unload(true);
                bundle = null;
                prefab = null;
            }
            if (Instance == this) Instance = null;
        }

        public bool IsEnabled => cfg != null && cfg.Enabled && TeamMode != PlayerBodySwapConfig.SkeletonTeamNone;

        // "Both", "Red", "Blue" or "None" (persisted in PlayerBodySwapConfig.json).
        public string TeamMode => cfg == null ? PlayerBodySwapConfig.SkeletonTeamBlue : cfg.SkeletonTeams;

        // Picks which teams get skeleton bodies. Saves to the .json, reverts bodies that
        // no longer qualify and lets the next scan apply the newly allowed ones.
        public void SetTeamMode(string mode)
        {
            if (cfg == null) return;
            mode = PlayerBodySwapConfig.NormalizeTeamMode(mode);
            if (cfg.SkeletonTeams == mode) return;
            cfg.SkeletonTeams = mode;
            cfg.Save();
            nextScan = 0f;
            if (mode == PlayerBodySwapConfig.SkeletonTeamNone) RevertAll();
        }

        // Kept so older callers still compile. The team selector replaced the on/off
        // toggle, so this intentionally does nothing; use SetTeamMode instead.
        public void SetEnabled(bool enabled) { }

        // Does the current mode allow a body of this team? (team: 0 unknown, 1 red, 2 blue)
        private bool TeamAllowed(int team)
        {
            switch (cfg.SkeletonTeams)
            {
                case PlayerBodySwapConfig.SkeletonTeamNone: return false;
                case PlayerBodySwapConfig.SkeletonTeamRed: return team == 1;
                case PlayerBodySwapConfig.SkeletonTeamBlue: return team == 2;
                default: return true; // Both: apply even if the team isn't known yet
            }
        }

        private int TeamOf(GameObject body)
        {
            if (!TryGetTeam(body, out bool isRed)) return 0;
            return isRed ? 1 : 2;
        }

        private void Update()
        {
            if (cfg == null || !cfg.Enabled || cfg.SkeletonTeams == PlayerBodySwapConfig.SkeletonTeamNone)
            { if (swaps.Count > 0) RevertAll(); return; }
            if (Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + ScanInterval;
            Scan();

            // Catch renderers the game creates/replaces after spawn (head cosmetics etc.).
            foreach (var s in swaps.Values)
            {
                if (s.Body == null) continue;
                RefreshAll(s, true);
                RefreshHelmets(s);
            }
        }

        private void LateUpdate()
        {
            using (MHLPerformanceDiagnostics.Measure(MHLPerformanceMetric.PlayerBodyLateUpdate))
                LateUpdateCore();
        }

        private void LateUpdateCore()
        {
            if (cfg == null) return;
            ComputeFirstPerson();
            ApplyVisibility();
        }

        private void HandleCameraPreCull(Camera cam) { ApplyVisibility(); }
        private void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam) { ApplyVisibility(); }

        private void ComputeFirstPerson()
        {
            hasFpBody = false;
            fpBodyId = default(EntityId);
            var camera = Camera.main;
            if (camera == null) return;

            float best = float.PositiveInfinity;
            foreach (var pair in swaps)
            {
                var s = pair.Value;
                if (s.Body == null || !CameraIsInsideBody(camera, s)) continue;
                float d = (s.Body.transform.position - camera.transform.position).sqrMagnitude;
                if (d < best) { best = d; fpBodyId = pair.Key; hasFpBody = true; }
            }
        }

        private void ApplyVisibility()
        {
            if (cfg == null) return;
            foreach (var pair in swaps)
            {
                bool isFpBody = hasFpBody && pair.Key == fpBodyId;
                var bodyHidden = pair.Value.BodyHidden;
                for (int i = 0; i < bodyHidden.Count; i++)
                    if (bodyHidden[i] != null && bodyHidden[i].enabled)
                        bodyHidden[i].enabled = false;

                foreach (var part in pair.Value.Parts)
                {
                    for (int i = 0; i < part.Hidden.Count; i++)
                        if (part.Hidden[i] != null && part.Hidden[i].enabled)
                            part.Hidden[i].enabled = false;

                    bool hideCustom = isFpBody;
                    foreach (var entry in part.CustomRenderers)
                    {
                        if (entry.Key == null) continue;
                        bool want = entry.Value && !hideCustom;
                        if (entry.Key.enabled != want) entry.Key.enabled = want;
                    }
                }
            }
        }

        private static bool CameraIsInsideBody(Camera camera, SwapState state)
        {
            bool has = false;
            var bounds = new Bounds();
            foreach (var part in state.Parts)
                foreach (var pair in part.CustomRenderers)
                {
                    if (pair.Key == null) continue;
                    if (!has) { bounds = pair.Key.bounds; has = true; }
                    else bounds.Encapsulate(pair.Key.bounds);
                }
            if (!has) return false;
            bounds.Expand(0.6f);
            return bounds.Contains(camera.transform.position);
        }

        // ── Detection ────────────────────────────────────────────────

        private void Scan()
        {
            deadKeys.Clear();
            foreach (var kv in swaps)
                if (kv.Value.Body == null) deadKeys.Add(kv.Key);
            foreach (var k in deadKeys)
            {
                foreach (var p in swaps[k].Parts)
                    if (p.Custom != null) Destroy(p.Custom);
                swaps.Remove(k);
            }

            // The team mode changed (or a body switched teams): undo bodies that no longer qualify.
            deadKeys.Clear();
            foreach (var kv in swaps)
                if (kv.Value.Body != null && !TeamAllowed(TeamOf(kv.Value.Body))) deadKeys.Add(kv.Key);
            foreach (var k in deadKeys)
            {
                RevertState(swaps[k]);
                swaps.Remove(k);
            }

            var bodies = FindObjectsByType<Rigidbody>();
            for (int i = 0; i < bodies.Length; i++)
            {
                var go = bodies[i].gameObject;
                if (!MatchesTarget(go.name)) continue;
                EntityId id = go.GetEntityId();
                if (swaps.ContainsKey(id)) continue;
                if (!TeamAllowed(TeamOf(go))) continue; // wrong team (or team not known yet: retried next scan)
                Apply(go, id);
            }
        }

        private bool MatchesTarget(string objName)
        {
            string n = objName.Replace("(Clone)", "").Trim();
            foreach (var t in cfg.TargetNames)
                if (string.Equals(n, t, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // ── Apply / Revert ───────────────────────────────────────────

        private void Apply(GameObject body, EntityId id)
        {
            if (!EnsurePrefab()) return;

            if (cfg.DumpHierarchy && !dumped)
            {
                dumped = true;
                DumpHierarchy(body);
            }

            var state = new SwapState { Body = body };
            swaps[id] = state; // register first so a partial failure doesn't retry every scan

            // Instantiate the prefab under an INACTIVE holder so nothing renders or runs
            // while we pull the individual parts out of it.
            var holder = new GameObject("PlayerBodySwap_Holder");
            holder.SetActive(false);
            var inst = Instantiate(prefab, holder.transform, false);

            // Locate every custom part first (a part may be nested in another).
            var customParts = new Dictionary<PlayerBodyPartConfig, Transform>();
            foreach (var part in cfg.Parts)
            {
                var c = FindDeep(inst.transform, part.Name, false);
                if (c == null) Debug.LogWarning("[PlayerBodySwap] Prefab has no child named '" + part.Name + "'.");
                else customParts[part] = c;
            }

            foreach (var part in cfg.Parts)
            {
                if (IsProtected(part.Name)) continue;
                if (!customParts.TryGetValue(part, out var customPart)) continue;

                var original = FindOriginalPart(body.transform, part.Name);
                if (original == null)
                {
                    Debug.LogWarning("[PlayerBodySwap] Body '" + body.name + "' has no part named '" + part.Name + "'.");
                    continue;
                }

                var ps = new PartState { Cfg = part, Custom = customPart.gameObject, CustomT = customPart, Original = original };

                ApplyGameShaders(customPart, original, part.Name);

                // Size/rotation exactly as modelled in the prefab (holder and prefab root are scale 1).
                Vector3 authoredScale = customPart.lossyScale;
                Quaternion authoredRot = customPart.localRotation;

                customPart.SetParent(original, false);
                customPart.localPosition = new Vector3(part.PosX, part.PosY, part.PosZ);

                if (cfg.KeepAuthoredScale)
                {
                    Vector3 parentScale = original.lossyScale;
                    customPart.localScale = new Vector3(
                        authoredScale.x / SafeScale(parentScale.x),
                        authoredScale.y / SafeScale(parentScale.y),
                        authoredScale.z / SafeScale(parentScale.z)) * part.Scale;
                    customPart.localRotation = authoredRot * Quaternion.Euler(part.RotX, part.RotY, part.RotZ);
                }
                else
                {
                    customPart.localRotation = Quaternion.Euler(part.RotX, part.RotY, part.RotZ);
                    customPart.localScale = Vector3.one * part.Scale;
                }

                Debug.Log("[PlayerBodySwap] '" + part.Name + "' original lossyScale=" + original.lossyScale.ToString("F3")
                          + ", custom authored scale=" + authoredScale.ToString("F3")
                          + ", result lossyScale=" + customPart.lossyScale.ToString("F3"));

                foreach (var c in customPart.GetComponentsInChildren<Collider>(true)) Destroy(c);
                foreach (var r in customPart.GetComponentsInChildren<Rigidbody>(true)) Destroy(r);
                foreach (var t in customPart.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = original.gameObject.layer;

                foreach (var r in customPart.GetComponentsInChildren<Renderer>(true))
                    ps.CustomRenderers[r] = r.enabled;

                state.Parts.Add(ps);
                Debug.Log("[PlayerBodySwap] Attached custom '" + part.Name + "' to '" + PathOf(original, body.transform) + "'.");
            }

            ApplyTorsoMaterialToHead(state);

            // Switch off the original meshes (whole body, or just the swapped parts).
            RefreshAll(state, false);
            RefreshHelmets(state);
            int total = state.BodyHidden.Count;
            foreach (var p in state.Parts) total += p.Hidden.Count;
            var names = new StringBuilder();
            foreach (var r in state.BodyHidden) names.Append("\n  ").Append(PathOf(r.transform, body.transform));
            foreach (var p in state.Parts) foreach (var r in p.Hidden) names.Append("\n  ").Append(PathOf(r.transform, body.transform));
            Debug.Log("[PlayerBodySwap] Hid " + total + " original renderers (Helmet untouched):" + names);
            if (total == 0)
                Debug.LogWarning("[PlayerBodySwap] Found NO renderers to hide. Check the hierarchy dump.");

            Destroy(holder); // leftover, unused prefab children go with it
        }

        private void RefreshAll(SwapState state, bool logNew)
        {
            if (state.Body == null) return;
            if (cfg.HideEntireBody) RefreshBodyHidden(state, logNew);
            else foreach (var p in state.Parts) RefreshHidden(state.Body.transform, p, logNew);
        }

        // Whole-body mode: hide every mesh renderer under the body except Helmet-like
        // subtrees and our own custom parts.
        private void RefreshBodyHidden(SwapState state, bool logNew)
        {
            var customRoots = new HashSet<Transform>();
            foreach (var p in state.Parts) if (p.CustomT != null) customRoots.Add(p.CustomT);

            var found = new List<Renderer>();
            CollectBody(state.Body.transform, state.Body.transform, customRoots, found);

            foreach (var r in found)
            {
                if (r == null || !state.BodyHiddenSet.Add(r)) continue;
                state.BodyHiddenOriginal[r] = r.enabled;
                r.enabled = false;
                state.BodyHidden.Add(r);
                if (logNew)
                    Debug.Log("[PlayerBodySwap] Also hid new renderer: " + PathOf(r.transform, state.Body.transform));
            }
        }

        private void CollectBody(Transform t, Transform bodyRoot, HashSet<Transform> customRoots, List<Renderer> result)
        {
            if (customRoots.Contains(t)) return;   // never hide our own meshes
            if (IsHelmetLike(t.name)) return;      // never touch the Helmet (or anything under it)

            var r = t.GetComponent<Renderer>();
            if ((r is MeshRenderer || r is SkinnedMeshRenderer) && !ShouldKeepPath(t, bodyRoot))
                result.Add(r);

            for (int i = 0; i < t.childCount; i++)
                CollectBody(t.GetChild(i), bodyRoot, customRoots, result);
        }

        private bool ShouldKeepPath(Transform t, Transform stop)
        {
            if (cfg.KeepRendererNameContains == null || cfg.KeepRendererNameContains.Length == 0) return false;
            for (var c = t; c != null && c != stop; c = c.parent)
                if (ShouldKeep(c.name)) return true;
            return false;
        }

        // Finds the original part's renderers (plus any ExtraHideNames) that are not yet hidden
        // and switches them off. Safe to call repeatedly.
        private void RefreshHidden(Transform bodyRoot, PartState ps, bool logNew)
        {
            if (ps.Original == null) return;

            var found = new List<Renderer>();
            CollectRenderers(ps.Original, true, ps.CustomT, found);

            if (ps.Cfg.ExtraHideNames != null)
                foreach (var n in ps.Cfg.ExtraHideNames)
                {
                    if (string.IsNullOrEmpty(n) || IsProtected(n)) continue;
                    var extra = FindDeep(bodyRoot, n, true);
                    if (extra != null) CollectRenderers(extra, true, ps.CustomT, found);
                }

            foreach (var r in found)
            {
                if (r == null || !ps.HiddenSet.Add(r)) continue;
                ps.HiddenOriginal[r] = r.enabled;
                r.enabled = false;
                ps.Hidden.Add(r);
                if (logNew)
                    Debug.Log("[PlayerBodySwap] Also hid new renderer for '" + ps.Cfg.Name + "': " + PathOf(r.transform, bodyRoot));
            }
        }

        private void RevertAll()
        {
            foreach (var s in swaps.Values)
                RevertState(s);
            swaps.Clear();
        }

        private void RevertState(SwapState s)
        {
            foreach (var r in s.Tinted)
            {
                if (r == null) continue;
                if (s.OriginalBlocks.TryGetValue(r, out var orig) && orig != null && !orig.isEmpty)
                    r.SetPropertyBlock(orig);
                else
                    r.SetPropertyBlock(null);
            }

            foreach (var r in s.BodyHidden)
                if (r != null) r.enabled = s.BodyHiddenOriginal.TryGetValue(r, out var was) ? was : true;

            foreach (var p in s.Parts)
            {
                foreach (var r in p.Hidden)
                    if (r != null) r.enabled = p.HiddenOriginal.TryGetValue(r, out var was) ? was : true;
                if (p.Custom != null) Destroy(p.Custom);
            }
        }

        // ── Head material from Torso ─────────────────────────────────

        private void ApplyTorsoMaterialToHead(SwapState state)
        {
            if (!cfg.HeadUsesTorsoMaterial) return;

            PartState head = null, torso = null;
            foreach (var p in state.Parts)
            {
                if (NameEq(p.Cfg.Name, "Head")) head = p;
                else if (NameEq(p.Cfg.Name, "Torso")) torso = p;
            }
            if (head == null || torso == null) return;

            Material[] torsoMats = null;
            foreach (var r in torso.CustomRenderers.Keys)
            {
                if (r == null) continue;
                var m = r.sharedMaterials;
                if (m != null && m.Length > 0) { torsoMats = m; break; }
            }
            if (torsoMats == null) return;

            foreach (var r in head.CustomRenderers.Keys)
            {
                if (r == null) continue;
                int n = Mathf.Max(1, r.sharedMaterials.Length);
                var arr = new Material[n];
                for (int i = 0; i < n; i++) arr[i] = torsoMats[Mathf.Min(i, torsoMats.Length - 1)];
                r.sharedMaterials = arr;
            }
            Debug.Log("[PlayerBodySwap] Applied Torso material '" + torsoMats[0].name + "' to the custom Head.");
        }

        private void ApplyGameShaders(Transform customPart, Transform originalPart, string partName)
        {
            var originalRenderers = new List<Renderer>();
            CollectRenderers(originalPart, true, null, originalRenderers);
            var customRenderers = customPart.GetComponentsInChildren<Renderer>(true);

            if (originalRenderers.Count == 0)
            {
                Debug.LogWarning("[PlayerBodySwap] No original renderers found to copy shaders for '" + partName + "'.");
                return;
            }

            int updatedMaterials = 0;
            foreach (var customRenderer in customRenderers)
            {
                if (!(customRenderer is MeshRenderer) && !(customRenderer is SkinnedMeshRenderer))
                    continue;

                var originalRenderer = FindMatchingRenderer(
                    customRenderer.transform, customPart, originalRenderers, originalPart);
                if (originalRenderer == null) continue;

                var sourceMaterials = originalRenderer.sharedMaterials;
                var customMaterials = customRenderer.materials;
                if (sourceMaterials.Length == 0 || customMaterials.Length == 0)
                    continue;

                for (int i = 0; i < customMaterials.Length; i++)
                {
                    var sourceMaterial = sourceMaterials[Mathf.Min(i, sourceMaterials.Length - 1)];
                    var customMaterial = customMaterials[i];
                    if (sourceMaterial == null || customMaterial == null || sourceMaterial.shader == null)
                        continue;

                    customMaterial.shader = sourceMaterial.shader;
                    updatedMaterials++;
                }

                customRenderer.materials = customMaterials;
            }

            if (updatedMaterials == 0)
                Debug.LogWarning("[PlayerBodySwap] No replacement materials received a game shader for '" + partName + "'.");
            else
                Debug.Log("[PlayerBodySwap] Applied game shaders to " + updatedMaterials
                          + " replacement material(s) for '" + partName + "'.");
        }

        private static Renderer FindMatchingRenderer(
            Transform customTransform,
            Transform customRoot,
            List<Renderer> originalRenderers,
            Transform originalRoot)
        {
            string customPath = RelativePath(customTransform, customRoot);
            Renderer first = null;
            Renderer sameName = null;

            foreach (var candidate in originalRenderers)
            {
                if (candidate == null) continue;
                if (first == null) first = candidate;

                string originalPath = RelativePath(candidate.transform, originalRoot);
                if (string.Equals(customPath, originalPath, StringComparison.OrdinalIgnoreCase))
                    return candidate;
                if (sameName == null && string.Equals(
                    customTransform.name, candidate.transform.name, StringComparison.OrdinalIgnoreCase))
                    sameName = candidate;
            }

            return sameName ?? first;
        }

        private static string RelativePath(Transform transform, Transform root)
        {
            string path = transform.name;
            while (transform.parent != null && transform.parent != root)
            {
                transform = transform.parent;
                path = transform.name + "/" + path;
            }
            return path;
        }

        // ── Team helmet colours ──────────────────────────────────────

        private void RefreshHelmets(SwapState s)
        {
            if (!cfg.TeamColorHelmets || s.Body == null) return;

            if (!TryGetTeam(s.Body, out bool isRed))
            {
                if (!s.LoggedUnknownTeam)
                {
                    s.LoggedUnknownTeam = true;
                    Debug.LogWarning("[PlayerBodySwap] Could not determine the team of '" + s.Body.name
                                     + "' yet; helmet tint waits (will keep retrying).");
                }
                return;
            }

            int team = isRed ? 1 : 2;
            if (team != s.LastTeam)
            {
                s.LastTeam = team;
                Debug.Log("[PlayerBodySwap] '" + s.Body.name + "' is " + (isRed ? "RED" : "BLUE") + " team.");
            }

            Color col = isRed ? cfg.RedHelmetColor : cfg.BlueHelmetColor;
            var found = new List<Renderer>();
            CollectHelmetRenderers(s.Body.transform, false, found);

            foreach (var r in found)
            {
                if (r == null) continue;
                if (!s.OriginalBlocks.ContainsKey(r))
                {
                    var orig = new MaterialPropertyBlock();
                    r.GetPropertyBlock(orig);
                    s.OriginalBlocks[r] = orig;
                }
                r.GetPropertyBlock(tintBlock);
                tintBlock.SetColor("_BaseColor", col);
                tintBlock.SetColor("_Color", col);
                r.SetPropertyBlock(tintBlock);
                s.Tinted.Add(r);
            }
        }

        private void CollectHelmetRenderers(Transform t, bool insideHelmet, List<Renderer> result)
        {
            if (IsHelmetLike(t.name)) insideHelmet = true;

            if (insideHelmet)
            {
                var r = t.GetComponent<Renderer>();
                if ((r is MeshRenderer || r is SkinnedMeshRenderer) && HelmetTintMatches(t.name))
                    result.Add(r);
            }

            for (int i = 0; i < t.childCount; i++)
                CollectHelmetRenderers(t.GetChild(i), insideHelmet, result);
        }

        private bool HelmetTintMatches(string objName)
        {
            bool included = false;
            if (cfg.HelmetTintNameContains != null)
                foreach (var k in cfg.HelmetTintNameContains)
                    if (!string.IsNullOrEmpty(k) && objName.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0)
                    { included = true; break; }
            if (!included) return false;

            if (cfg.HelmetTintExcludeContains != null)
                foreach (var k in cfg.HelmetTintExcludeContains)
                    if (!string.IsNullOrEmpty(k) && objName.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0)
                        return false;
            return true;
        }

        // Team lookup via reflection (compile-safe against the game's types): looks for a
        // "Team" member on any component of the body, or on its "Player" member.
        private static bool TryGetTeam(GameObject body, out bool isRed)
        {
            isRed = false;
            foreach (var c in body.GetComponents<Component>())
            {
                if (c == null) continue;
                if (TryTeamFromObject(c, 0, out isRed)) return true;
            }
            return false;
        }

        private static bool TryTeamFromObject(object o, int depth, out bool isRed)
        {
            isRed = false;
            if (o == null || depth > 2) return false;

            foreach (var name in new[] { "Team", "team", "PlayerTeam" })
            {
                var v = GetMemberValue(o, name);
                if (v == null) continue;
                string str = v.ToString();
                if (str.IndexOf("red", StringComparison.OrdinalIgnoreCase) >= 0) { isRed = true; return true; }
                if (str.IndexOf("blue", StringComparison.OrdinalIgnoreCase) >= 0) { isRed = false; return true; }
            }

            foreach (var name in new[] { "Player", "player" })
            {
                var p = GetMemberValue(o, name);
                if (p != null && TryTeamFromObject(p, depth + 1, out isRed)) return true;
            }
            return false;
        }

        private static object GetMemberValue(object o, string name)
        {
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            try
            {
                var type = o.GetType();
                object v = null;
                var prop = type.GetProperty(name, F);
                if (prop != null && prop.GetIndexParameters().Length == 0 && prop.CanRead) v = prop.GetValue(o, null);
                else
                {
                    var field = type.GetField(name, F);
                    if (field != null) v = field.GetValue(o);
                }
                if (v is UnityEngine.Object u && u == null) return null; // destroyed object
                return v;
            }
            catch { return null; }
        }

        // ── Hierarchy helpers ────────────────────────────────────────

        private static float SafeScale(float v)
        {
            return Mathf.Abs(v) < 0.0001f ? 1f : v;
        }

        private static string PathOf(Transform t, Transform stop)
        {
            string path = t.name;
            while (t.parent != null && t.parent != stop)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private static bool NameEq(string a, string b)
        {
            return string.Equals((a ?? "").Replace("(Clone)", "").Trim(),
                                 (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsProtected(string n) { return NameEq(n, ProtectedName); }

        // True for "Helmet" and anything that starts with "Helmet" (e.g. "Helmet Default (attacker)").
        private static bool IsHelmetLike(string n)
        {
            return (n ?? "").TrimStart().StartsWith(ProtectedName, StringComparison.OrdinalIgnoreCase);
        }

        private bool IsPartName(string n)
        {
            foreach (var p in cfg.Parts)
                if (NameEq(n, p.Name)) return true;
            return false;
        }

        // Breadth-first search for a descendant by name. When skipHelmet is true no Helmet
        // subtree is ever entered.
        private static Transform FindDeep(Transform root, string name, bool skipHelmet)
        {
            var q = new Queue<Transform>();
            q.Enqueue(root);
            while (q.Count > 0)
            {
                var t = q.Dequeue();
                if (t != root && NameEq(t.name, name)) return t;
                for (int i = 0; i < t.childCount; i++)
                {
                    var c = t.GetChild(i);
                    if (skipHelmet && IsHelmetLike(c.name)) continue;
                    q.Enqueue(c);
                }
            }
            return null;
        }

        // Like FindDeep, but when several objects share the part's name (e.g. an outer "Head"
        // container holding an inner "Head" mesh plus Eyes/Hair/Beards) it returns the first
        // match that actually carries a mesh renderer. Falls back to the first name match.
        private static Transform FindOriginalPart(Transform root, string name)
        {
            Transform firstMatch = null;
            var q = new Queue<Transform>();
            q.Enqueue(root);
            while (q.Count > 0)
            {
                var t = q.Dequeue();
                if (t != root && NameEq(t.name, name))
                {
                    if (firstMatch == null) firstMatch = t;
                    var r = t.GetComponent<Renderer>();
                    if (r is MeshRenderer || r is SkinnedMeshRenderer) return t;
                }
                for (int i = 0; i < t.childCount; i++)
                {
                    var c = t.GetChild(i);
                    if (IsHelmetLike(c.name)) continue;
                    q.Enqueue(c);
                }
            }
            return firstMatch;
        }

        // Collects mesh renderers belonging to this part only: never anything Helmet-like,
        // never our custom part, and never descends into other swapped parts.
        private void CollectRenderers(Transform t, bool isRoot, Transform skip, List<Renderer> result)
        {
            if (t == skip) return;
            if (IsHelmetLike(t.name)) return;
            if (!isRoot && IsPartName(t.name)) return;

            var r = t.GetComponent<Renderer>();
            if ((r is MeshRenderer || r is SkinnedMeshRenderer) && !ShouldKeep(t.name))
                result.Add(r);

            for (int i = 0; i < t.childCount; i++)
                CollectRenderers(t.GetChild(i), false, skip, result);
        }

        private bool ShouldKeep(string rendererName)
        {
            if (cfg.KeepRendererNameContains == null) return false;
            foreach (var k in cfg.KeepRendererNameContains)
                if (!string.IsNullOrEmpty(k) &&
                    rendererName.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        // ── Bundle loading ───────────────────────────────────────────

        private bool EnsurePrefab()
        {
            if (prefab != null) return true;
            if (loadAttempted) return false;
            loadAttempted = true;

            try
            {
                string modFolder = Path.GetDirectoryName(typeof(PlayerBodySwapper).Assembly.Location);
                string path = Path.Combine(modFolder ?? string.Empty, cfg.BundleFileName);
                if (!File.Exists(path) && File.Exists(path + ".bundle")) path += ".bundle";
                if (!File.Exists(path))
                {
                    Debug.LogError("[PlayerBodySwap] Bundle not found: " + path);
                    return false;
                }

                bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    Debug.LogError("[PlayerBodySwap] Failed to load bundle (Unity version mismatch or already loaded?): " + path);
                    return false;
                }

                prefab = bundle.LoadAsset<GameObject>(cfg.PrefabName);
                if (prefab == null)
                {
                    Debug.LogError("[PlayerBodySwap] Prefab '" + cfg.PrefabName + "' not in bundle. Contents: "
                                   + string.Join(", ", bundle.GetAllAssetNames()));
                    return false;
                }
                Debug.Log("[PlayerBodySwap] Loaded prefab '" + cfg.PrefabName + "'.");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("[PlayerBodySwap] Bundle load exception: " + e);
                return false;
            }
        }

        // ── Debug dump ───────────────────────────────────────────────

        private static void DumpHierarchy(GameObject root)
        {
            var sb = new StringBuilder("[PlayerBodySwap] Hierarchy of " + root.name + ":\n");
            Walk(root.transform, 0, sb);
            Debug.Log(sb.ToString());
        }

        private static void Walk(Transform t, int depth, StringBuilder sb)
        {
            sb.Append(' ', depth * 2).Append(t.name);
            var r = t.GetComponent<Renderer>();
            if (r != null) sb.Append("  [").Append(r.GetType().Name).Append(r.enabled ? "" : ", disabled").Append(']');
            sb.Append("  scale=").Append(t.localScale.ToString("F2")).Append('\n');
            for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), depth + 1, sb);
        }
    }
}
