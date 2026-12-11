using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TinyBarnMHL
{
    public class LightingSetup : MonoBehaviour
    {
        public static LightingSetup Active { get; private set; }

        private static readonly Color DayColor = new Color(0.99216f, 0.94686f, 0.85275f);
        private static readonly Color AmbientDay = new Color(
            DayColor.r * 0.6f, DayColor.g * 0.6f, DayColor.b * 0.6f);

        // Colors used to tint the replacement skybox at min/max slider value
        // when we can't get the built-in procedural skybox shader and have
        // to fall back to a flat-color one. Warm white throughout, dimmed
        // rather than blacked out at the low end so it's still visible.
        private static readonly Color FlatSkyDark = new Color(0.10f, 0.075f, 0.05f);
        private static readonly Color FlatSkyBright = new Color(1.0f, 0.93f, 0.8f);

        // Exposure range mapped onto the 0..1 slider when using the
        // procedural skybox shader. Floor is kept well above zero so the
        // sky never reads as pitch black even at minimum brightness.
        private const float ProceduralExposureMin = 0.3f;
        private const float ProceduralExposureMax = 1.4f;

        // Ambient light applied while the sun is destroyed, so objects
        // aren't lit purely by the background — same warm palette as the
        // replacement skybox, scaled by the Sun Intensity slider. Floor is
        // kept well above black so geometry stays readable at minimum.
        private static readonly Color AmbientDestroyedDark = new Color(0.12f, 0.095f, 0.07f);
        private static readonly Color AmbientDestroyedBright = new Color(0.85f, 0.78f, 0.62f);

        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
        private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
        private static readonly int AtmosphereThicknessId = Shader.PropertyToID("_AtmosphereThickness");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Light _sun;
        private bool _captured;
        private AmbientMode _originalAmbientMode;
        private Color _originalAmbientLight;
        private float _originalAmbientIntensity;
        private Light _originalSun;
        private readonly List<Light> _suppressedLights = new List<Light>();
        private readonly List<bool> _suppressedLightStates = new List<bool>();
        private float _savedSunIntensity;
        private bool _lightingSuppressed;

        // Logical 0..1 value driven by the Sun Intensity slider. What it
        // controls depends on mode: the fake shadow-casting sun's intensity
        // normally, or the replacement skybox's brightness while the sun is
        // destroyed.
        private float _intensityValue;

        // Replacement skybox shown only while lighting is suppressed.
        private Material _runtimeSkybox;
        private Material _originalSkybox;
        private bool _skyboxCaptured;
        private bool _usingProceduralSkybox;

        public float SunIntensity => _intensityValue;
        public bool LightingSuppressed => _lightingSuppressed;

        private void Awake()
        {
            Active = this;
            CreateSun();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            ApplyLighting();
        }

        private void OnEnable()
        {
            ApplyLighting();
        }

        private void OnDisable()
        {
            if (_lightingSuppressed)
                RestoreSuppressedLighting();
            PrefabShadowPolicy.RestoreShadowDistance();
            RestoreLighting();
        }

        private void OnDestroy()
        {
            PrefabShadowPolicy.RestoreShadowDistance();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            RestoreLighting();
            if (Active == this) Active = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _captured = false;
            ApplyLighting();
            if (_lightingSuppressed)
                SuppressLighting();
        }

        private void CreateSun()
        {
            if (_sun != null) return;

            var sunObject = new GameObject("MHL Warm Afternoon Sun");
            sunObject.transform.SetParent(transform, false);
            sunObject.transform.rotation = Quaternion.Euler(40f, -120f, 0f);

            _sun = sunObject.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.color = DayColor;
            _sun.intensity = 0f;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowStrength = 1f;
        }

        /// <summary>
        /// Driven by the Sun Intensity slider (0..1). While the sun is
        /// destroyed this controls the replacement skybox's brightness
        /// instead of the light itself.
        /// </summary>
        public void SetSunIntensity(float value)
        {
            value = Mathf.Clamp01(value);
            _intensityValue = value;

            if (_lightingSuppressed)
            {
                ApplySkyboxBrightness(value);
            }
            else
            {
                if (_sun == null) CreateSun();
                _sun.intensity = Mathf.Clamp(value, 0f, 2f);
            }
        }

        public void SetLightingSuppressed(bool suppressed)
        {
            if (suppressed == _lightingSuppressed)
                return;

            if (suppressed)
                SuppressLighting();
            else
                RestoreSuppressedLighting();
        }

        private void SuppressLighting()
        {
            Scene activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            _suppressedLights.Clear();
            _suppressedLightStates.Clear();
            _savedSunIntensity = _sun != null ? _sun.intensity : 0f;

            foreach (Light light in UnityEngine.Object.FindObjectsByType<Light>(
                FindObjectsInactive.Include))
            {
                if (light == null || light == _sun
                    || light.gameObject.scene != activeScene)
                    continue;

                _suppressedLights.Add(light);
                _suppressedLightStates.Add(light.enabled);
                light.enabled = false;
            }

            if (_sun != null)
                _sun.intensity = 0f;

            RenderSettings.sun = null;
            // Ambient light + skybox brightness are both set together below,
            // driven by the current Sun Intensity value.
            ReplaceSkybox();

            _lightingSuppressed = true;
        }

        private void RestoreSuppressedLighting()
        {
            for (int i = 0; i < _suppressedLights.Count; i++)
            {
                if (_suppressedLights[i] != null)
                    _suppressedLights[i].enabled = _suppressedLightStates[i];
            }

            _suppressedLights.Clear();
            _suppressedLightStates.Clear();
            if (_sun == null) CreateSun();
            _sun.intensity = _savedSunIntensity;
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = AmbientDay;
            RenderSettings.ambientIntensity = 1f;

            RestoreSkybox();

            _lightingSuppressed = false;
        }

        // ── Replacement skybox ──────────────────────────────────────────
        // Tears the current skybox out entirely and drops in our own, whose
        // brightness tracks the Sun Intensity slider. Restored to the
        // original skybox when the sun is brought back.
        private void ReplaceSkybox()
        {
            if (!_skyboxCaptured)
            {
                _originalSkybox = RenderSettings.skybox;
                _skyboxCaptured = true;
            }

            // Completely remove the existing skybox first...
            RenderSettings.skybox = null;

            if (_runtimeSkybox == null)
                CreateRuntimeSkybox();

            // ...then respawn our own in its place.
            if (_runtimeSkybox != null)
                RenderSettings.skybox = _runtimeSkybox;

            ApplySkyboxBrightness(_intensityValue);
        }

        private void RestoreSkybox()
        {
            if (!_skyboxCaptured) return;
            RenderSettings.skybox = _originalSkybox;
            _skyboxCaptured = false;
        }

        private void CreateRuntimeSkybox()
        {
            // Prefer Unity's built-in procedural skybox — it has a proper
            // sky/ground gradient and a dedicated exposure knob that maps
            // cleanly onto the slider. Tinted warm white with a thin
            // atmosphere (low scattering) rather than the shader's default
            // cool blue, for a soft hazy-afternoon look.
            Shader proceduralShader = Shader.Find("Skybox/Procedural");
            if (proceduralShader != null)
            {
                _runtimeSkybox = new Material(proceduralShader) { name = "MHL_ReplacementSkybox" };
                _usingProceduralSkybox = true;

                if (_runtimeSkybox.HasProperty(SkyTintId))
                    _runtimeSkybox.SetColor(SkyTintId, new Color(0.98f, 0.92f, 0.82f));
                if (_runtimeSkybox.HasProperty(GroundColorId))
                    _runtimeSkybox.SetColor(GroundColorId, new Color(0.55f, 0.48f, 0.4f));
                if (_runtimeSkybox.HasProperty(AtmosphereThicknessId))
                    _runtimeSkybox.SetFloat(AtmosphereThicknessId, 0.35f);
                return;
            }

            // Fall back to a flat unlit color if the procedural shader isn't
            // included in the build — still better than no skybox at all,
            // and its color is what we fade for brightness.
            Shader flatShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (flatShader != null)
            {
                _runtimeSkybox = new Material(flatShader) { name = "MHL_ReplacementSkybox_Flat" };
                _usingProceduralSkybox = false;
                return;
            }

            Debug.LogWarning("[TinyBarnStubby] LightingSetup: no usable skybox shader found; skybox stays removed.");
        }

        private void ApplySkyboxBrightness(float t)
        {
            t = Mathf.Clamp01(t);

            // Ambient light is what actually lights up every object in the
            // scene (not just the skybox itself) — set it regardless of
            // whether the runtime skybox material below exists.
            if (_lightingSuppressed)
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.Lerp(AmbientDestroyedDark, AmbientDestroyedBright, t);
                RenderSettings.ambientIntensity = 1f;
            }

            if (_runtimeSkybox == null) return;

            if (_usingProceduralSkybox)
            {
                if (_runtimeSkybox.HasProperty(ExposureId))
                {
                    float exposure = Mathf.Lerp(ProceduralExposureMin, ProceduralExposureMax, t);
                    _runtimeSkybox.SetFloat(ExposureId, exposure);
                }
            }
            else
            {
                Color c = Color.Lerp(FlatSkyDark, FlatSkyBright, t);
                if (_runtimeSkybox.HasProperty(BaseColorId))
                    _runtimeSkybox.SetColor(BaseColorId, c);
                else if (_runtimeSkybox.HasProperty(ColorId))
                    _runtimeSkybox.SetColor(ColorId, c);
            }
        }

        private void ApplyLighting()
        {
            if (_sun == null) CreateSun();
            if (_captured) return;

            _originalAmbientMode = RenderSettings.ambientMode;
            _originalAmbientLight = RenderSettings.ambientLight;
            _originalAmbientIntensity = RenderSettings.ambientIntensity;
            _originalSun = RenderSettings.sun;
            _captured = true;

            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = AmbientDay;
            RenderSettings.ambientIntensity = 1f;
            // Shadow distance/cascades are intentionally left alone here —
            // SceneryShadowPolicy already tunes those per rink (e.g. 70
            // units / 2 cascades for a ~2200-renderer rink). Forcing a
            // blanket 200/4 on top of that on every scene load fights that
            // per-rink tuning and was the main source of the frame drop.
        }

        private void RestoreLighting()
        {
            if (!_captured) return;

            if (RenderSettings.sun == _sun)
                RenderSettings.sun = _originalSun;
            RenderSettings.ambientMode = _originalAmbientMode;
            RenderSettings.ambientLight = _originalAmbientLight;
            RenderSettings.ambientIntensity = _originalAmbientIntensity;
            _captured = false;
        }
    }
}
