using System;
using System.IO;
using UnityEngine;

namespace TinyBarnMHL
{
    [Serializable]
    internal sealed class MHLIntegrationSettingsData
    {
        public string apiKey;
    }

    internal static class MHLIntegrationSettings
    {
        private const string FileName = "MHLIntegrationSettings.json";
        private const string ApiKeyEditorSteamId = "76561198980566127";
        private static MHLIntegrationSettingsData _data;
        private static bool _loaded;

        internal static bool CanEditApiKey
        {
            get
            {
                try
                {
                    if (!Steamworks.SteamUser.BLoggedOn())
                        return false;

                    return string.Equals(
                        Steamworks.SteamUser.GetSteamID().ToString(),
                        ApiKeyEditorSteamId,
                        StringComparison.Ordinal);
                }
                catch (Exception ex)
                {
                    Debug.LogError("[MHL] Could not verify the Steam account for API key access: " + ex);
                    return false;
                }
            }
        }

        internal static bool EnvironmentKeyConfigured =>
            !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MHL_MOD_API_KEY"));

        internal static string SavedApiKey
        {
            get
            {
                Load();
                return _data.apiKey ?? string.Empty;
            }
        }

        internal static string ApiKey
        {
            get
            {
                string savedKey = SavedApiKey;
                if (!string.IsNullOrWhiteSpace(savedKey))
                    return savedKey.Trim();

                string environmentKey = Environment.GetEnvironmentVariable("MHL_MOD_API_KEY");
                return string.IsNullOrWhiteSpace(environmentKey) ? string.Empty : environmentKey.Trim();
            }
        }

        internal static bool TrySaveApiKey(string apiKey, out string error)
        {
            error = null;
            if (!CanEditApiKey)
            {
                error = "This Steam account is not authorized to change the API key.";
                return false;
            }

            string normalized = (apiKey ?? string.Empty).Trim();
            if (normalized.Length > 0 && normalized.Length < 32)
            {
                error = "The MHL mod API key must be at least 32 characters.";
                return false;
            }

            try
            {
                string directory = Application.persistentDataPath;
                Directory.CreateDirectory(directory);
                var next = new MHLIntegrationSettingsData { apiKey = normalized };
                string path = Path.Combine(directory, FileName);
                File.WriteAllText(path, JsonUtility.ToJson(next));
                _data = next;
                _loaded = true;
                return true;
            }
            catch (Exception ex)
            {
                error = "Could not save the MHL API key: " + ex.Message;
                Debug.LogError("[MHL] " + error);
                return false;
            }
        }

        private static void Load()
        {
            if (_loaded)
                return;

            _loaded = true;
            _data = new MHLIntegrationSettingsData();
            string path = Path.Combine(Application.persistentDataPath, FileName);
            if (!File.Exists(path))
                return;

            try
            {
                var loaded = JsonUtility.FromJson<MHLIntegrationSettingsData>(File.ReadAllText(path));
                if (loaded == null)
                    throw new InvalidDataException("The settings file did not contain valid JSON.");
                if (!string.IsNullOrEmpty(loaded.apiKey) && loaded.apiKey.Trim().Length < 32)
                    throw new InvalidDataException("The saved MHL mod API key is shorter than 32 characters.");
                _data = loaded;
            }
            catch (Exception ex)
            {
                Debug.LogError("[MHL] Could not load integration settings: " + ex.Message);
            }
        }
    }
}
