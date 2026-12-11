using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace TinyBarnMHL
{
    [Serializable]
    internal sealed class MHLWebsiteTeamDirectoryResponse
    {
        public MHLWebsiteTeam[] teams = new MHLWebsiteTeam[0];
        public MHLWebsiteTeam[] season2Teams = new MHLWebsiteTeam[0];
    }

    [Serializable]
    internal sealed class MHLWebsiteTeam
    {
        public string name = string.Empty;
        public string logo = string.Empty;
        public string color = string.Empty;
    }

    internal static class MHLWebsiteTeamDirectory
    {
        private const string WebsiteOrigin = "https://mhlwebsite.rtstudios.uk";
        private static readonly Dictionary<string, MHLWebsiteTeam> Teams =
            new Dictionary<string, MHLWebsiteTeam>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture2D> Logos =
            new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Sprite> LogoSprites =
            new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly HashSet<string> PendingLogos =
            new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> FailedLogos =
            new HashSet<string>(StringComparer.Ordinal);

        internal static bool IsAvailable { get; private set; }

        internal static bool TryApply(string json, out string error)
        {
            error = null;
            MHLWebsiteTeamDirectoryResponse response;
            try
            {
                response = JsonConvert.DeserializeObject<MHLWebsiteTeamDirectoryResponse>(json);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }

            if (response == null || response.teams == null)
            {
                error = "The website response did not contain its team list.";
                return false;
            }

            var nextTeams = new Dictionary<string, MHLWebsiteTeam>(StringComparer.OrdinalIgnoreCase);
            AddTeams(nextTeams, response.teams);
            AddTeams(nextTeams, response.season2Teams);
            Teams.Clear();
            FailedLogos.Clear();
            foreach (KeyValuePair<string, MHLWebsiteTeam> team in nextTeams)
                Teams[team.Key] = team.Value;
            IsAvailable = true;
            return true;
        }

        internal static bool TryGetTeam(string name, out MHLWebsiteTeam team)
        {
            team = null;
            return IsAvailable
                && !string.IsNullOrWhiteSpace(name)
                && Teams.TryGetValue(name.Trim(), out team);
        }

        internal static bool TryGetLogo(string path, out Texture2D texture)
        {
            texture = null;
            return !string.IsNullOrEmpty(path) && Logos.TryGetValue(path, out texture);
        }

        internal static Sprite GetLogoSprite(string path)
        {
            return !string.IsNullOrEmpty(path) && LogoSprites.TryGetValue(path, out Sprite sprite)
                ? sprite
                : null;
        }

        internal static void RequestLogo(string path, MonoBehaviour owner)
        {
            if (owner == null || string.IsNullOrEmpty(path)
                || Logos.ContainsKey(path) || FailedLogos.Contains(path)
                || !PendingLogos.Add(path))
                return;

            owner.StartCoroutine(DownloadLogo(path));
        }

        private static IEnumerator DownloadLogo(string path)
        {
            string url = WebsiteOrigin + path;
            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(url))
            {
                request.timeout = 15;
                yield return request.SendWebRequest();
                PendingLogos.Remove(path);
                if (request.result != UnityWebRequest.Result.Success)
                {
                    FailedLogos.Add(path);
                    Debug.LogWarning("[MHL] Could not load a website team logo: " + request.error);
                    yield break;
                }

                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                if (texture == null)
                {
                    FailedLogos.Add(path);
                    Debug.LogWarning("[MHL] The website returned an empty team logo: " + path);
                    yield break;
                }

                Logos[path] = texture;
                LogoSprites[path] = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f));
                MHLTopScoreboardStyle.RefreshAll();
            }
        }

        private static void AddTeams(
            Dictionary<string, MHLWebsiteTeam> destination, MHLWebsiteTeam[] teams)
        {
            if (teams == null)
                return;

            foreach (MHLWebsiteTeam team in teams)
            {
                if (team == null || string.IsNullOrWhiteSpace(team.name)
                    || !IsSafeLogoPath(team.logo))
                    continue;

                destination[team.name.Trim()] = team;
            }
        }

        private static bool IsSafeLogoPath(string path)
        {
            if (string.IsNullOrEmpty(path) || !path.StartsWith("/uploads/", StringComparison.Ordinal))
                return false;

            string fileName = path.Substring(9);
            if (fileName.Length < 5 || fileName.IndexOf('/') >= 0
                || fileName.IndexOf('\\') >= 0 || fileName.IndexOf("..", StringComparison.Ordinal) >= 0)
                return false;

            return path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".webp", StringComparison.OrdinalIgnoreCase);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Scoreboard), "TurnOn")]
    internal static class MHLTopScoreboardTurnOnPatch
    {
        private static void Postfix(Scoreboard __instance)
        {
            MHLTopScoreboardStyle.Show(__instance);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Scoreboard), "TurnOff")]
    internal static class MHLTopScoreboardTurnOffPatch
    {
        private static void Postfix(Scoreboard __instance)
        {
            MHLTopScoreboardStyle.Hide(__instance);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Scoreboard), "SetTick")]
    internal static class MHLTopScoreboardSetTickPatch
    {
        private static void Postfix(Scoreboard __instance)
        {
            MHLTopScoreboardStyle.Refresh(__instance);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Scoreboard), "SetBlueScore")]
    internal static class MHLTopScoreboardSetBlueScorePatch
    {
        private static void Postfix(Scoreboard __instance)
        {
            MHLTopScoreboardStyle.Refresh(__instance);
            MHLScoreboardIntegration.RefreshAll();
            MHLScoreboardIntegration.UpdateBaseTeamScores();
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(Scoreboard), "SetRedScore")]
    internal static class MHLTopScoreboardSetRedScorePatch
    {
        private static void Postfix(Scoreboard __instance)
        {
            MHLTopScoreboardStyle.Refresh(__instance);
            MHLScoreboardIntegration.RefreshAll();
            MHLScoreboardIntegration.UpdateBaseTeamScores();
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(UIGameState), "Initialize")]
    internal static class MHLGameStateInitializePatch
    {
        private static void Postfix(UIGameState __instance)
        {
            MHLTopScoreboardStyle.SynchronizeNativeGameState(__instance, "Initialize");
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(UIGameState), "Render")]
    internal static class MHLGameStateRenderPatch
    {
        private static void Postfix(UIGameState __instance)
        {
            MHLTopScoreboardStyle.SynchronizeNativeGameState(__instance, "Render");
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(UIView), "ApplyVisibility")]
    internal static class MHLPauseMenuVisibilityPatch
    {
        private static void Postfix(UIView __instance)
        {
            UIPauseMenu pauseMenu = __instance as UIPauseMenu;
            if (pauseMenu != null)
                MHLTopScoreboardStyle.OnPauseMenuVisibilityChanged(pauseMenu);
        }
    }

}
