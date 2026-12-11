using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityObject = UnityEngine.Object;

namespace TinyBarnMHL
{
    public class NightTime : MonoBehaviour
    {
        public static NightTime Instance { get; private set; }

        private const string BundleName = "rinkchanges";
        private const string SkyboxMaterialName = "NightSkybox";
        private const float CheckIntervalSeconds = 0.5f;

        private GameObject _nightSkybox;
        private Material _nightSkyboxMaterial;
        private Scene _spawnedScene;
        private float _nextCheckTime;
        private readonly List<GameObject> _originalSkyboxes = new List<GameObject>();
        private readonly List<bool> _originalSkyboxStates = new List<bool>();
        private Material _originalRenderSkybox;
        private bool _originalSkyboxStateCaptured;

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged += OnActiveSceneChanged;
            RefreshNightSkybox();
        }

        private void OnDisable()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            RemoveNightSkybox();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void Refresh()
        {
            if (SettingsSave.Instance == null || SettingsSave.Instance.NightSkyboxEnabled)
                RefreshNightSkybox();
            else
                RemoveNightSkybox();
        }

        private void Update()
        {
            if (Time.time < _nextCheckTime)
                return;

            _nextCheckTime = Time.time + CheckIntervalSeconds;
            RefreshNightSkybox();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            RemoveNightSkybox();
            RefreshNightSkybox();
        }

        private void OnActiveSceneChanged(Scene oldScene, Scene newScene)
        {
            RemoveNightSkybox();
            RefreshNightSkybox();
        }

        private void RefreshNightSkybox()
        {
            if (SettingsSave.Instance != null && !SettingsSave.Instance.NightSkyboxEnabled)
            {
                RemoveNightSkybox();
                return;
            }

            Scene activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!activeScene.IsValid())
                return;

            if (_nightSkyboxMaterial == null)
                _nightSkyboxMaterial = RinkSpawnBehaviour.LoadMaterialFromBundle(BundleName, SkyboxMaterialName);
            if (_nightSkyboxMaterial == null)
            {
                Debug.LogWarning("[TinyBarnMHL] NightSkybox material was not found in the rinkchanges bundle.");
                return;
            }

            if (_originalSkyboxStateCaptured && _spawnedScene == activeScene)
            {
                CaptureAndDisableOriginalSkyboxes(activeScene);
                if (RenderSettings.skybox != _nightSkyboxMaterial)
                {
                    _originalRenderSkybox = RenderSettings.skybox;
                    RenderSettings.skybox = _nightSkyboxMaterial;
                    Debug.Log("[TinyBarnMHL] NightSkybox reapplied after game environment change.");
                }
                return;
            }

            CaptureAndDisableOriginalSkyboxes(activeScene);
            RenderSettings.skybox = _nightSkyboxMaterial;
            _spawnedScene = activeScene;
            Debug.Log("[TinyBarnMHL] NightSkybox material applied.");
        }

        private void CaptureAndDisableOriginalSkyboxes(Scene activeScene)
        {
            if (!_originalSkyboxStateCaptured)
            {
                _originalRenderSkybox = RenderSettings.skybox;
                _originalSkyboxStateCaptured = true;
            }

            foreach (Skybox skybox in UnityObject.FindObjectsByType<Skybox>(FindObjectsInactive.Include))
            {
                if (skybox == null || skybox.gameObject.scene != activeScene)
                    continue;

                int existingIndex = _originalSkyboxes.IndexOf(skybox.gameObject);
                if (existingIndex < 0)
                {
                    _originalSkyboxes.Add(skybox.gameObject);
                    _originalSkyboxStates.Add(skybox.gameObject.activeSelf);
                }

                if (skybox.gameObject.activeSelf)
                    skybox.gameObject.SetActive(false);
            }
        }

        private void RemoveNightSkybox()
        {
            if (_nightSkybox != null)
                UnityObject.Destroy(_nightSkybox);

            _nightSkybox = null;
            _spawnedScene = default(Scene);

            if (!_originalSkyboxStateCaptured)
                return;

            for (int i = 0; i < _originalSkyboxes.Count; i++)
            {
                if (_originalSkyboxes[i] != null)
                    _originalSkyboxes[i].SetActive(_originalSkyboxStates[i]);
            }

            RenderSettings.skybox = _originalRenderSkybox;
            _originalSkyboxes.Clear();
            _originalSkyboxStates.Clear();
            _originalRenderSkybox = null;
            _originalSkyboxStateCaptured = false;
        }
    }
}