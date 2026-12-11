using System;
using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace TinyBarnMHL
{
    internal sealed class MHLWebsiteLoginRunner : MonoBehaviour
    {
        private const string SteamTicketIdentity = "mhlwebsite.rtstudios.uk";
        private static MHLWebsiteLoginRunner _instance;
        private bool _isRunning;
        private bool _ticketInUse;
        private bool _ticketReceived;
        private string _ticketHex = string.Empty;
        private string _ticketError = string.Empty;
        private object _webApiTicketHandle;
        private object _webApiCallback;

        private const string GameLoginEndpoint =
            MHLWebsiteLauncher.WebsiteUrl + "api/player/game-login";

        internal static bool TryStart(string url)
        {
            if (_instance == null)
                return false;

            _instance.StartLogin(url);
            return true;
        }

        internal static bool RequestTicket(Action<string, string> callback)
        {
            if (callback == null)
                throw new ArgumentNullException(nameof(callback));

            if (_instance == null)
            {
                callback(string.Empty, "Steam account verification is unavailable.");
                return false;
            }

            return _instance.StartTicketRequest(callback);
        }

        internal static void CompleteTicketRequest()
        {
            if (_instance == null || !_instance._ticketInUse)
                return;

            _instance.ReleaseTicketResources();
            _instance._ticketInUse = false;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }

            _instance = this;
        }

        private void OnDestroy()
        {
            if (_ticketInUse)
            {
                ReleaseTicketResources();
                _ticketInUse = false;
            }
            if (_instance == this)
                _instance = null;
        }

        private void StartLogin(string targetUrl)
        {
            if (_isRunning || _ticketInUse)
            {
                Debug.LogWarning("[MHL] Steam website sign-in is already in progress.");
                return;
            }

            if (!TryGetReturnPath(targetUrl, out string returnPath))
            {
                MHLWebsiteLauncher.OpenDirectlyInSteamOverlayOrBrowser(targetUrl);
                return;
            }

            _isRunning = true;
            StartCoroutine(SignInAndOpen(returnPath, targetUrl));
        }

        private bool StartTicketRequest(Action<string, string> callback)
        {
            if (_isRunning || _ticketInUse)
            {
                callback(string.Empty, "Steam account verification is already in progress. Please try again.");
                return false;
            }

            _isRunning = true;
            StartCoroutine(RequestTicketForApi(callback));
            return true;
        }

        private IEnumerator RequestTicketForApi(Action<string, string> callback)
        {
            string ticket = string.Empty;
            string error = string.Empty;
            try
            {
                if (!Steamworks.SteamUser.BLoggedOn())
                {
                    error = "Could not identify the Steam account running the game.";
                }
                else
                {
                    try
                    {
                        RequestWebApiTicket();
                    }
                    catch (Exception ex)
                    {
                        error = "Could not verify the Steam account running the game: "
                            + ex.GetBaseException().Message;
                    }

                    if (string.IsNullOrEmpty(error))
                    {
                        float ticketDeadline = Time.realtimeSinceStartup + 15f;
                        while (!_ticketReceived && Time.realtimeSinceStartup < ticketDeadline)
                            yield return null;

                        if (!_ticketReceived || string.IsNullOrEmpty(_ticketHex))
                            error = "Steam could not verify the account running the game: "
                                + (_ticketError.Length > 0 ? _ticketError : "timed out waiting for Steam.");
                        else
                            ticket = _ticketHex;
                    }
                }
            }
            finally
            {
                _isRunning = false;
                if (!string.IsNullOrEmpty(error))
                    ReleaseTicketResources();
                else
                    _ticketInUse = true;
            }

            try
            {
                callback(ticket, error);
            }
            catch (Exception ex)
            {
                if (_ticketInUse)
                {
                    ReleaseTicketResources();
                    _ticketInUse = false;
                }
                Debug.LogError("[MHL] Steam ticket callback failed: " + ex);
            }
        }

        private IEnumerator SignInAndOpen(string returnPath, string fallbackUrl)
        {
            try
            {
                if (!Steamworks.SteamUser.BLoggedOn())
                {
                    Debug.LogWarning("[MHL] Steam is not signed in; opening the website's normal sign-in page.");
                    MHLWebsiteLauncher.OpenDirectlyInSteamOverlayOrBrowser(fallbackUrl);
                    yield break;
                }

                try
                {
                    RequestWebApiTicket();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MHL] Could not request a Steam Web API sign-in ticket: "
                        + ex.GetBaseException().Message);
                    MHLWebsiteLauncher.OpenDirectlyInSteamOverlayOrBrowser(fallbackUrl);
                    yield break;
                }

                float ticketDeadline = Time.realtimeSinceStartup + 15f;
                while (!_ticketReceived && Time.realtimeSinceStartup < ticketDeadline)
                    yield return null;

                if (!_ticketReceived || string.IsNullOrEmpty(_ticketHex))
                {
                    Debug.LogWarning("[MHL] Steam Web API sign-in ticket was unavailable: "
                        + (_ticketError.Length > 0 ? _ticketError : "timed out waiting for Steam."));
                    MHLWebsiteLauncher.OpenDirectlyInSteamOverlayOrBrowser(fallbackUrl);
                    yield break;
                }

                string payload = JsonUtility.ToJson(new GameLoginRequest
                {
                    ticket = _ticketHex,
                    returnPath = returnPath,
                });
                byte[] payloadBytes = Encoding.UTF8.GetBytes(payload);
                using (var request = new UnityWebRequest(GameLoginEndpoint, "POST"))
                {
                    request.uploadHandler = new UploadHandlerRaw(payloadBytes);
                    request.downloadHandler = new DownloadHandlerBuffer();
                    request.timeout = 15;
                    request.SetRequestHeader("Content-Type", "application/json");
                    yield return request.SendWebRequest();

                    if (request.result != UnityWebRequest.Result.Success || request.responseCode != 200)
                    {
                        Debug.LogWarning("[MHL] Steam sign-in handoff failed (HTTP "
                            + request.responseCode + "): " + request.error
                            + ". Opening the website's normal sign-in page.");
                        MHLWebsiteLauncher.OpenDirectlyInSteamOverlayOrBrowser(fallbackUrl);
                        yield break;
                    }

                    GameLoginResponse response;
                    try
                    {
                        response = JsonUtility.FromJson<GameLoginResponse>(request.downloadHandler.text);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("[MHL] The website returned an invalid Steam sign-in response: "
                            + ex.GetBaseException().Message);
                        MHLWebsiteLauncher.OpenDirectlyInSteamOverlayOrBrowser(fallbackUrl);
                        yield break;
                    }

                    if (response == null || string.IsNullOrEmpty(response.code)
                        || response.code.Length != 64)
                    {
                        Debug.LogWarning("[MHL] The website did not return a valid Steam sign-in code.");
                        MHLWebsiteLauncher.OpenDirectlyInSteamOverlayOrBrowser(fallbackUrl);
                        yield break;
                    }

                    string loginUrl = MHLWebsiteLauncher.WebsiteUrl + "game-login#" + response.code;
                    MHLWebsiteLauncher.OpenDirectlyInSteamOverlayOrBrowser(loginUrl);
                }
            }
            finally
            {
                ReleaseTicketResources();
                _isRunning = false;
            }
        }

        private void RequestWebApiTicket()
        {
            Assembly steamAssembly = typeof(Steamworks.SteamUser).Assembly;
            Type ticketResponseType = steamAssembly.GetType(
                "Steamworks.GetTicketForWebApiResponse_t", throwOnError: false);
            Type callbackDefinition = steamAssembly.GetType("Steamworks.Callback`1", throwOnError: false);
            MethodInfo getTicket = typeof(Steamworks.SteamUser).GetMethod(
                "GetAuthTicketForWebApi",
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(string) },
                null);
            if (ticketResponseType == null || callbackDefinition == null || getTicket == null)
                throw new MissingMethodException("The Steamworks runtime does not support Web API auth tickets.");

            Type callbackType = callbackDefinition.MakeGenericType(ticketResponseType);
            Type dispatchDelegateType = callbackType.GetNestedType(
                "DispatchDelegate", BindingFlags.Public);
            if (dispatchDelegateType != null && dispatchDelegateType.IsGenericTypeDefinition)
                dispatchDelegateType = dispatchDelegateType.MakeGenericType(ticketResponseType);
            MethodInfo callbackMethod = callbackType.GetMethod(
                "Create", BindingFlags.Public | BindingFlags.Static);
            MethodInfo receiver = GetType().GetMethod(
                "OnWebApiTicketResponse", BindingFlags.Instance | BindingFlags.Public);
            if (dispatchDelegateType == null || callbackMethod == null || receiver == null)
                throw new MissingMethodException("The Steamworks Web API ticket callback is unavailable.");

            ParameterExpression parameter = Expression.Parameter(ticketResponseType, "response");
            MethodCallExpression callbackBody = Expression.Call(
                Expression.Constant(this),
                receiver,
                Expression.Convert(parameter, typeof(object)));
            Delegate callback = Expression.Lambda(dispatchDelegateType, callbackBody, parameter).Compile();
            _webApiCallback = callbackMethod.Invoke(null, new object[] { callback });
            _webApiTicketHandle = getTicket.Invoke(null, new object[] { SteamTicketIdentity });
        }

        public void OnWebApiTicketResponse(object response)
        {
            _ticketReceived = true;
            try
            {
                Type responseType = response.GetType();
                object result = responseType.GetField("m_eResult").GetValue(response);
                if (!(result is Steamworks.EResult steamResult)
                    || steamResult != Steamworks.EResult.k_EResultOK)
                {
                    _ticketError = "Steam returned " + (result == null ? "an invalid result" : result.ToString()) + ".";
                    return;
                }

                int ticketSize = Convert.ToInt32(responseType.GetField("m_cubTicket").GetValue(response));
                var ticketData = responseType.GetField("m_rgubTicket").GetValue(response) as byte[];
                if (ticketData == null || ticketSize < 1 || ticketSize > ticketData.Length)
                {
                    _ticketError = "Steam returned an invalid ticket payload.";
                    return;
                }

                var ticketHex = new StringBuilder(ticketSize * 2);
                for (int i = 0; i < ticketSize; i++)
                    ticketHex.Append(ticketData[i].ToString("x2"));
                _ticketHex = ticketHex.ToString();

                if (_webApiTicketHandle == null)
                    _webApiTicketHandle = responseType.GetField("m_hAuthTicket").GetValue(response);
            }
            catch (Exception ex)
            {
                _ticketError = ex.GetBaseException().Message;
            }
        }

        private void ReleaseTicketResources()
        {
            if (_webApiTicketHandle != null)
            {
                try
                {
                    MethodInfo cancelTicket = typeof(Steamworks.SteamUser).GetMethod(
                        "CancelAuthTicket", BindingFlags.Public | BindingFlags.Static);
                    if (cancelTicket != null)
                        cancelTicket.Invoke(null, new[] { _webApiTicketHandle });
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MHL] Could not cancel the temporary Steam identity ticket: "
                        + ex.GetBaseException().Message);
                }
            }

            if (_webApiCallback is IDisposable disposableCallback)
            {
                try
                {
                    disposableCallback.Dispose();
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MHL] Could not release the Steam sign-in callback: "
                        + ex.GetBaseException().Message);
                }
            }

            _webApiTicketHandle = null;
            _webApiCallback = null;
            _ticketReceived = false;
            _ticketHex = string.Empty;
            _ticketError = string.Empty;
        }

        private static bool TryGetReturnPath(string url, out string returnPath)
        {
            returnPath = null;
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri)
                || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(uri.Host, "mhlwebsite.rtstudios.uk", StringComparison.OrdinalIgnoreCase)
                || !string.IsNullOrEmpty(uri.Query)
                || !string.IsNullOrEmpty(uri.Fragment))
                return false;

            if (uri.AbsolutePath == "/")
                returnPath = "/";
            else if (uri.AbsolutePath == "/player-login" || uri.AbsolutePath == "/player-banner")
                returnPath = uri.AbsolutePath;

            return returnPath != null;
        }

        [Serializable]
        private sealed class GameLoginRequest
        {
            public string ticket;
            public string returnPath;
        }

        [Serializable]
        private sealed class GameLoginResponse
        {
            public string code = string.Empty;
        }
    }
}
