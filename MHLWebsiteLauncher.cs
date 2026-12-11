using System;
using System.Reflection;
using UnityEngine;

namespace TinyBarnMHL
{
    internal static class MHLWebsiteLauncher
    {
        internal const string WebsiteUrl = "https://mhlwebsite.rtstudios.uk/";
        internal const string PlayerLoginUrl = WebsiteUrl + "player-login";
        internal const string PlayerBannerUrl = WebsiteUrl + "player-banner";
        private static bool _warnedSteamIdLookupFailure;

        internal static bool TryOpenInSteamOverlay(out string error)
        {
            return TryOpenInSteamOverlay(WebsiteUrl, out error);
        }

        internal static bool TryOpenInSteamOverlay(string url, out string error)
        {
            error = null;
            try
            {
                var steamFriends = Type.GetType(
                    "Steamworks.SteamFriends, com.rlabrecque.steamworks.net",
                    throwOnError: false);
                if (steamFriends == null)
                {
                    error = "Steamworks SteamFriends API is unavailable.";
                    return false;
                }

                MethodInfo openPage = null;
                foreach (var method in steamFriends.GetMethods(BindingFlags.Public | BindingFlags.Static))
                {
                    if (method.Name != "ActivateGameOverlayToWebPage")
                        continue;

                    var parameters = method.GetParameters();
                    if (parameters.Length > 0 && parameters[0].ParameterType == typeof(string))
                    {
                        openPage = method;
                        break;
                    }
                }

                if (openPage == null)
                {
                    error = "Steamworks overlay browser API is unavailable.";
                    return false;
                }

                var args = new object[openPage.GetParameters().Length];
                args[0] = url;
                for (int i = 1; i < args.Length; i++)
                {
                    var parameter = openPage.GetParameters()[i];
                    args[i] = parameter.HasDefaultValue
                        ? parameter.DefaultValue
                        : Activator.CreateInstance(parameter.ParameterType);
                }

                openPage.Invoke(null, args);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetBaseException().Message;
                return false;
            }
        }

        internal static bool TryOpenSteamProfile(string steamId, out string error)
        {
            error = null;
            if (!ulong.TryParse(steamId, out ulong steamIdValue) || steamIdValue == 0)
            {
                error = "The selected player has an invalid Steam ID.";
                return false;
            }

            try
            {
                if (!Steamworks.SteamUser.BLoggedOn())
                {
                    error = "Steam is not logged in.";
                    return false;
                }

                Steamworks.SteamFriends.ActivateGameOverlayToUser(
                    "steamid", new Steamworks.CSteamID(steamIdValue));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.GetBaseException().Message;
                return false;
            }
        }

        internal static string GetCurrentSteamId()
        {
            try
            {
                return Steamworks.SteamUser.BLoggedOn()
                    ? Steamworks.SteamUser.GetSteamID().ToString()
                    : string.Empty;
            }
            catch (Exception ex)
            {
                if (!_warnedSteamIdLookupFailure)
                {
                    Debug.LogWarning("[MHL] Could not identify the local Steam account: "
                        + ex.GetBaseException().Message);
                    _warnedSteamIdLookupFailure = true;
                }

                return string.Empty;
            }
        }

        internal static void OpenInSteamOverlayOrBrowser(string url)
        {
            if (MHLWebsiteLoginRunner.TryStart(url))
                return;

            OpenDirectlyInSteamOverlayOrBrowser(url);
        }

        internal static void OpenDirectlyInSteamOverlayOrBrowser(string url)
        {
            if (TryOpenInSteamOverlay(url, out string error))
                return;

            Debug.LogWarning("[MHL] Could not open Steam overlay browser: " + error
                + " Opening the website in the system browser instead.");
            Application.OpenURL(url);
        }
    }
}
