using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace MyMod.Shadows
{
    public class StickShadowToggle : MonoBehaviour
    {
        private static StickShadowToggle _instance;
        private const float RescanIntervalSeconds = 1f;

        private readonly List<Renderer> _stickRenderers = new List<Renderer>();
        private readonly Dictionary<Renderer, ShadowCastingMode> _originalModes
            = new Dictionary<Renderer, ShadowCastingMode>();
        private bool _shadowsEnabled = true;
        private float _nextRescanTime;

        public static StickShadowToggle Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("StickShadowToggle");
                    _instance = go.AddComponent<StickShadowToggle>();
                    DontDestroyOnLoad(go);
                }
                return _instance;
            }
        }

        public bool AreStickShadowsEnabled => _shadowsEnabled;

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

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            RestoreOriginalModes();
        }

        private void OnDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            RestoreOriginalModes();
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            if (Time.unscaledTime < _nextRescanTime) return;
            _nextRescanTime = Time.unscaledTime + RescanIntervalSeconds;

            if (RefreshStickRenderers())
                ApplyShadowState();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RestoreOriginalModes();
            _stickRenderers.Clear();
            _originalModes.Clear();
            RefreshStickRenderers();
            ApplyShadowState();
        }

        public void SetStickShadowsEnabled(bool enabled)
        {
            _shadowsEnabled = enabled;
            RefreshStickRenderers();
            ApplyShadowState();
        }

        private bool RefreshStickRenderers()
        {
            var found = new List<Renderer>();
            foreach (var stick in FindObjectsByType<Stick>())
            {
                if (stick == null) continue;
                found.AddRange(stick.GetComponentsInChildren<Renderer>(true));
            }

            bool changed = found.Count != _stickRenderers.Count
                || found.Except(_stickRenderers).Any();

            foreach (var renderer in found)
            {
                if (renderer != null && !_originalModes.ContainsKey(renderer))
                    _originalModes[renderer] = renderer.shadowCastingMode;
            }

            if (!changed) return false;

            _stickRenderers.Clear();
            _stickRenderers.AddRange(found);
            return true;
        }

        private void ApplyShadowState()
        {
            var mode = _shadowsEnabled ? ShadowCastingMode.On : ShadowCastingMode.Off;
            foreach (var renderer in _stickRenderers)
            {
                if (renderer != null)
                    renderer.shadowCastingMode = mode;
            }
        }

        private void RestoreOriginalModes()
        {
            foreach (var pair in _originalModes)
            {
                if (pair.Key != null)
                    pair.Key.shadowCastingMode = pair.Value;
            }
        }
    }
}