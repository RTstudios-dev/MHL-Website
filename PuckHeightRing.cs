// PuckHeightRing.cs — always-on "ground marker" ring under every puck.
//
// The ring is projected straight down from the puck onto whatever surface is
// directly beneath it (ice / boards), sits flat on that surface, and scales
// with the puck's height above it:
//
//   • puck on the ice        → radius ≈ 0, ring hidden (too small to notice)
//   • puck rising            → ring grows smoothly
//   • puck high in the air   → ring keeps growing with height
//
// Purely visual and local — nothing here is networked, every client draws
// its own rings, and it never touches physics (no colliders on the ring).
//
// ── Cost ────────────────────────────────────────────────────────────────
// Same lesson as RinkContext: no per-frame FindObjectsByType. Pucks are
// re-scanned by type (Puck, not Transform) a couple of times a second only
// to pick up newly spawned / removed pucks. The per-frame work is one
// Physics.RaycastNonAlloc per puck, with a reused buffer (zero allocations).
//
// ── Lifecycle ───────────────────────────────────────────────────────────
// Class1.HandleScene disables every Behaviour on the controller object in
// locker_room, so OnDisable tears all rings down there and they're rebuilt
// automatically on re-enable.
//
// ── Style ───────────────────────────────────────────────────────────────
// Colour and opacity are editable from the MHL menu's Settings tab
// (SetColor / SetOpacity below) and persisted through MyModUISettings.
// Defaults: grey, 50% opacity.
//
// Add next to the other components in Class1.cs:
//     controllerObject.AddComponent<PuckHeightRing>();

using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinyBarnMHL
{
    public class PuckHeightRing : MonoBehaviour
    {
        // ── Tuning ──────────────────────────────────────────────────────
        /// <summary>Ring radius (metres) gained per metre of puck height.</summary>
        public static float RadiusPerMetre = 0.35f;
        /// <summary>Below this radius the ring is hidden entirely.</summary>
        public static float MinVisibleRadius = 0.04f;
        /// <summary>How far down (metres) to look for a surface.</summary>
        public static float MaxRayDistance = 40f;
        /// <summary>Lift off the surface to avoid z-fighting with the ice.</summary>
        public static float SurfaceOffset = 0.012f;
        /// <summary>Master switch, handy if you want a menu toggle later.</summary>
        public static bool RingsEnabled = true;

        // ── Style (editable from the Settings tab) ─────────────────────
        // Default: mid grey at 50% opacity.
        public static readonly Color DefaultRgb = new Color(0.5f, 0.5f, 0.5f, 1f);
        public const float DefaultOpacity = 0.5f;

        /// <summary>Ring colour (alpha ignored — opacity is separate).</summary>
        public static Color RingRgb { get; private set; } = DefaultRgb;
        /// <summary>0 = invisible, 1 = solid.</summary>
        public static float RingOpacity { get; private set; } = DefaultOpacity;
        /// <summary>Colour + opacity combined, as applied to the material.</summary>
        public static Color RingColor
        {
            get { return new Color(RingRgb.r, RingRgb.g, RingRgb.b, RingOpacity); }
        }

        private static bool _dirty;

        public static PuckHeightRing Instance { get; private set; }

        /// <summary>Changes the ring colour live (opacity is left alone).</summary>
        public static void SetColor(Color rgb)
        {
            RingRgb = new Color(Mathf.Clamp01(rgb.r), Mathf.Clamp01(rgb.g), Mathf.Clamp01(rgb.b), 1f);
            _dirty = true;
            if (Instance != null) Instance.ApplyStyleToMaterial();
        }

        /// <summary>Changes the ring opacity live (0–1).</summary>
        public static void SetOpacity(float opacity)
        {
            RingOpacity = Mathf.Clamp01(opacity);
            _dirty = true;
            if (Instance != null) Instance.ApplyStyleToMaterial();
        }

        /// <summary>Back to grey / 50%.</summary>
        public static void ResetStyle()
        {
            RingRgb = DefaultRgb;
            RingOpacity = DefaultOpacity;
            _dirty = true;
            if (Instance != null) Instance.ApplyStyleToMaterial();
        }

        /// <summary>Reads the saved style (if any) from MyModUISettings.</summary>
        public static void LoadSettings()
        {
            try
            {
                MyMod.UI.MyModUISettings.Load();
                var d = MyMod.UI.MyModUISettings.Current;
                if (d != null && d.PuckRingSaved)
                {
                    RingRgb = new Color(Mathf.Clamp01(d.PuckRingR), Mathf.Clamp01(d.PuckRingG), Mathf.Clamp01(d.PuckRingB), 1f);
                    RingOpacity = Mathf.Clamp01(d.PuckRingOpacity);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnMHL] PuckHeightRing: could not load saved style: " + ex.Message);
            }
        }

        /// <summary>Writes the style to disk, only if it changed since the last save.</summary>
        public static void SaveSettings()
        {
            if (!_dirty) return;
            try
            {
                var d = MyMod.UI.MyModUISettings.Current;
                d.PuckRingSaved = true;
                d.PuckRingR = RingRgb.r;
                d.PuckRingG = RingRgb.g;
                d.PuckRingB = RingRgb.b;
                d.PuckRingOpacity = RingOpacity;
                MyMod.UI.MyModUISettings.Save();
                _dirty = false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnMHL] PuckHeightRing: could not save style: " + ex.Message);
            }
        }

        // Inner/outer radius ratio of the ring mesh (thickness = 1 - this,
        // as a fraction of the current radius).
        private const float InnerRatio = 0.86f;
        private const int Segments = 64;
        private const float RescanInterval = 0.5f;

        private class Ring
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public Collider PuckCollider;
        }

        private readonly Dictionary<Puck, Ring> _rings = new Dictionary<Puck, Ring>();
        private readonly List<Puck> _deadKeys = new List<Puck>();
        private readonly RaycastHit[] _hits = new RaycastHit[12];

        private Mesh _ringMesh;
        private Material _ringMaterial;
        private int _groundMask = ~0;
        private float _nextScanTime;

        private void Awake()
        {
            Instance = this;
            LoadSettings();

            int ice = LayerMask.NameToLayer("Ice");
            int boards = LayerMask.NameToLayer("Boards");
            int mask = 0;
            if (ice >= 0) mask |= 1 << ice;
            if (boards >= 0) mask |= 1 << boards;
            _groundMask = mask != 0 ? mask : ~0; // fall back to "everything" if the layers don't exist
        }

        private void OnDisable()
        {
            DestroyAllRings();
            _nextScanTime = 0f; // rescan immediately when re-enabled
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            DestroyAllRings();
            if (_ringMesh != null) Destroy(_ringMesh);
            if (_ringMaterial != null) Destroy(_ringMaterial);
        }

        // LateUpdate so we read the puck's final position for the frame.
        private void LateUpdate()
        {
            using (MHLPerformanceDiagnostics.Measure(MHLPerformanceMetric.PuckHeightLateUpdate))
                LateUpdateCore();
        }

        private void LateUpdateCore()
        {
            if (!RingsEnabled)
            {
                if (_rings.Count > 0) DestroyAllRings();
                return;
            }

            if (Time.unscaledTime >= _nextScanTime)
            {
                _nextScanTime = Time.unscaledTime + RescanInterval;
                RefreshPucks();
            }

            _deadKeys.Clear();
            foreach (var kvp in _rings)
            {
                Puck puck = kvp.Key;
                Ring ring = kvp.Value;

                // Puck destroyed (Unity fake-null) or ring object lost.
                if (puck == null || ring.Transform == null)
                {
                    _deadKeys.Add(puck);
                    continue;
                }

                UpdateRing(puck, ring);
            }

            for (int i = 0; i < _deadKeys.Count; i++)
            {
                Puck key = _deadKeys[i];
                if (_rings.TryGetValue(key, out Ring dead) && dead.Transform != null)
                    Destroy(dead.Transform.gameObject);
                _rings.Remove(key);
            }
        }

        private void RefreshPucks()
        {
            Puck[] pucks = FindObjectsByType<Puck>();
            for (int i = 0; i < pucks.Length; i++)
            {
                Puck puck = pucks[i];
                if (puck == null || _rings.ContainsKey(puck))
                    continue;

                Ring ring = CreateRing(puck);
                if (ring != null)
                    _rings[puck] = ring;
            }
        }

        private void UpdateRing(Puck puck, Ring ring)
        {
            Transform puckT = puck.transform;

            // Cast from the collider's centre so the height we measure is the
            // gap under the puck's underside, not under its centre.
            Vector3 origin = puckT.position;
            float halfHeight = 0f;
            if (ring.PuckCollider != null)
            {
                Bounds b = ring.PuckCollider.bounds;
                origin = b.center;
                halfHeight = b.extents.y;
            }

            int count = Physics.RaycastNonAlloc(origin, Vector3.down, _hits, MaxRayDistance,
                _groundMask, QueryTriggerInteraction.Ignore);

            // Nearest hit that isn't the puck itself.
            float bestDist = float.MaxValue;
            int best = -1;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = _hits[i];
                if (h.collider == null || h.collider.transform.IsChildOf(puckT))
                    continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    best = i;
                }
            }

            if (best < 0)
            {
                ring.Renderer.enabled = false; // nothing underneath (off the map, etc.)
                return;
            }

            float height = Mathf.Max(0f, bestDist - halfHeight);
            float radius = height * RadiusPerMetre;

            if (radius < MinVisibleRadius)
            {
                ring.Renderer.enabled = false;
                return;
            }

            RaycastHit hit = _hits[best];
            Vector3 normal = hit.normal;

            ring.Transform.position = hit.point + normal * SurfaceOffset;
            ring.Transform.rotation = Quaternion.FromToRotation(Vector3.up, normal);
            ring.Transform.localScale = new Vector3(radius, 1f, radius);
            ring.Renderer.enabled = true;
        }

        // ── Ring construction ───────────────────────────────────────────
        private Ring CreateRing(Puck sample)
        {
            if (_ringMesh == null)
                _ringMesh = BuildRingMesh();

            if (_ringMaterial == null)
            {
                _ringMaterial = BuildMaterial(sample);
                if (_ringMaterial == null)
                {
                    Debug.LogWarning("[TinyBarnMHL] PuckHeightRing: no usable shader found; rings disabled.");
                    RingsEnabled = false;
                    return null;
                }
            }

            var go = new GameObject("PuckHeightRing");
            go.layer = 2; // Ignore Raycast — belt and braces, the ring has no collider anyway
            // Deliberately NOT parented to the puck: the puck tumbles, the
            // ring must stay flat on the surface.

            go.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _ringMaterial;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.enabled = false;

            return new Ring
            {
                Transform = go.transform,
                Renderer = mr,
                PuckCollider = sample.GetComponentInChildren<Collider>()
            };
        }

        // Flat annulus in the XZ plane, unit outer radius, facing +Y. Built
        // double-sided so winding order can never make it vanish.
        private static Mesh BuildRingMesh()
        {
            int vertCount = Segments * 2;
            var verts = new Vector3[vertCount];
            var normals = new Vector3[vertCount];
            var tris = new int[Segments * 12];

            for (int i = 0; i < Segments; i++)
            {
                float a = (i / (float)Segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c, 0f, s);                          // outer
                verts[i * 2 + 1] = new Vector3(c * InnerRatio, 0f, s * InnerRatio); // inner
                normals[i * 2] = Vector3.up;
                normals[i * 2 + 1] = Vector3.up;
            }

            int t = 0;
            for (int i = 0; i < Segments; i++)
            {
                int o0 = i * 2;
                int i0 = i * 2 + 1;
                int o1 = ((i + 1) % Segments) * 2;
                int i1 = ((i + 1) % Segments) * 2 + 1;

                // front
                tris[t++] = o0; tris[t++] = o1; tris[t++] = i0;
                tris[t++] = i0; tris[t++] = o1; tris[t++] = i1;
                // back
                tris[t++] = o0; tris[t++] = i0; tris[t++] = o1;
                tris[t++] = i0; tris[t++] = i1; tris[t++] = o1;
            }

            var mesh = new Mesh { name = "PuckHeightRingMesh" };
            mesh.vertices = verts;
            mesh.normals = normals;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        // Prefer an unlit shader (ring stays bright at night / under NightTime).
        // Shaders that can do alpha blending come first so the opacity setting
        // works; if none survived build stripping, borrow the puck's own
        // shader, which is guaranteed to be present because the puck is
        // rendering with it.
        private static Material BuildMaterial(Puck sample)
        {
            string[] candidates =
            {
                "Universal Render Pipeline/Unlit",
                "Sprites/Default",
                "Unlit/Color" // opaque only — opacity can't be honoured with this one
            };

            Shader shader = null;
            for (int i = 0; i < candidates.Length && shader == null; i++)
                shader = Shader.Find(candidates[i]);

            bool borrowed = false;
            if (shader == null)
            {
                Renderer r = sample.GetComponentInChildren<Renderer>();
                if (r != null && r.sharedMaterial != null)
                {
                    shader = r.sharedMaterial.shader;
                    borrowed = true;
                }
            }

            if (shader == null)
                return null;

            var mat = new Material(shader) { name = "PuckHeightRingMat" };
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // double-sided

            if (borrowed && mat.HasProperty("_EmissionColor"))
            {
                // Lit fallback: emit so it doesn't go dark in shadow / at night.
                mat.EnableKeyword("_EMISSION");
            }

            bool canFade = MakeTransparent(mat);
            ApplyStyle(mat);

            if (!canFade)
                Debug.LogWarning("[TinyBarnMHL] PuckHeightRing: shader '" + shader.name
                    + "' can't do transparency, so the opacity setting will have no effect.");

            Debug.Log("[TinyBarnMHL] PuckHeightRing using shader: " + shader.name);
            return mat;
        }

        // Puts a URP (Unlit/Lit) material into alpha-blended transparent mode.
        // Sprites/Default is already transparent. Returns false if the shader
        // has no way to blend (e.g. Unlit/Color).
        private static bool MakeTransparent(Material mat)
        {
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f); // 1 = Transparent
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f); // alpha blend
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_SrcBlendAlpha")) mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
                if (mat.HasProperty("_DstBlendAlpha")) mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                return true;
            }

            return mat.shader != null && mat.shader.name == "Sprites/Default";
        }

        // Pushes the current colour + opacity into a material.
        private static void ApplyStyle(Material mat)
        {
            Color c = RingColor;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c); // URP
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", c);         // built-in / sprites
            if (mat.HasProperty("_EmissionColor") && mat.IsKeywordEnabled("_EMISSION"))
                mat.SetColor("_EmissionColor", new Color(c.r * 2f, c.g * 2f, c.b * 2f, 1f));
        }

        // Called live by SetColor / SetOpacity so the menu updates the ring instantly.
        private void ApplyStyleToMaterial()
        {
            if (_ringMaterial != null)
                ApplyStyle(_ringMaterial);
        }

        private void DestroyAllRings()
        {
            foreach (var kvp in _rings)
            {
                if (kvp.Value != null && kvp.Value.Transform != null)
                    Destroy(kvp.Value.Transform.gameObject);
            }
            _rings.Clear();
        }
    }
}
