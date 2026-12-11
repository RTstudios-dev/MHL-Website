using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace TinyBarnMHL
{
    public class RinkNetworkAuthority : MonoBehaviour
    {
        private const string RequestMessage = "TinyBarnStubby/RinkRequest";
        private const string StateRequestMessage = "TinyBarnStubby/RinkStateRequest";
        private const string SelectionMessage = "TinyBarnStubby/RinkSelection";
        private const string DefaultBundle = "rinkchanges";
        private const string DefaultPrefab = "SmallRink";
        private const string SquareBundle = "sqaurerink";
        private const string SquareBundleLegacy = "SqaureRink";
        private const string SquarePrefab = "sqaurerink";
        private const string SquarePrefabLegacy = "SqaureRink";
        private const string CircleBundle = "circlerink";
        private const string CirclePrefab = "circlerink";
        private const string CircleBundleLegacy = "CircleRink";
        private const string CirclePrefabLegacy = "CircleRink";

        private bool handlersRegistered;
        private bool serverHandlerRegistered;
        private readonly HashSet<ulong> selectionDelivered = new HashSet<ulong>();
        private string currentBundle = DefaultBundle;
        private string currentPrefab = DefaultPrefab;
        private NetworkManager registeredNetworkManager;
        private CustomMessagingManager registeredMessaging;
        private bool clientStateReceived;
        private float nextStateRequestTime;
        private bool wasConnectedClient;

        private void Update()
        {
            using (MHLPerformanceDiagnostics.Measure(MHLPerformanceMetric.RinkNetworkUpdate))
                UpdateCore();
        }

        private void UpdateCore()
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.CustomMessagingManager == null)
                return;

            if (registeredNetworkManager != networkManager
                || registeredMessaging != networkManager.CustomMessagingManager)
            {
                if (registeredNetworkManager != null || registeredMessaging != null)
                    DetachFromNetworkManager();

                registeredNetworkManager = networkManager;
                registeredMessaging = networkManager.CustomMessagingManager;
                handlersRegistered = false;
                serverHandlerRegistered = false;
                selectionDelivered.Clear();
                clientStateReceived = false;
                nextStateRequestTime = 0f;
                wasConnectedClient = false;
            }

            bool connectedClient = !networkManager.IsServer && networkManager.IsConnectedClient;
            if (connectedClient != wasConnectedClient)
            {
                clientStateReceived = false;
                nextStateRequestTime = 0f;
                MHLScoreboardIntegration.SetRemoteMhlServerDetected(false);
            }
            wasConnectedClient = connectedClient;

            if (!handlersRegistered)
            {
                networkManager.CustomMessagingManager.RegisterNamedMessageHandler(
                    SelectionMessage, OnSelectionMessage);
                networkManager.OnClientConnectedCallback += OnClientConnected;
                handlersRegistered = true;
                Debug.Log("[TinyBarnStubby] Rink client-selection handlers registered.");
            }

            if (networkManager.IsServer && !serverHandlerRegistered)
            {
                networkManager.CustomMessagingManager.RegisterNamedMessageHandler(
                    RequestMessage, OnRequestMessage);
                networkManager.CustomMessagingManager.RegisterNamedMessageHandler(
                    StateRequestMessage, OnStateRequestMessage);
                serverHandlerRegistered = true;
                Debug.Log("[TinyBarnStubby] Rink server-request handlers registered.");
            }

            if (networkManager.IsServer)
                SendCurrentSelectionToNewClients(networkManager);
            else if (networkManager.IsConnectedClient && !clientStateReceived
                     && Time.unscaledTime >= nextStateRequestTime)
                RequestCurrentState(networkManager);
        }

        private void OnDisable()
        {
            DetachFromNetworkManager();
        }

        private void DetachFromNetworkManager()
        {
            try
            {
                if (registeredNetworkManager != null)
                    registeredNetworkManager.OnClientConnectedCallback -= OnClientConnected;
            }
            catch { }

            try
            {
                if (registeredMessaging != null)
                {
                    registeredMessaging.UnregisterNamedMessageHandler(SelectionMessage);
                    registeredMessaging.UnregisterNamedMessageHandler(RequestMessage);
                    registeredMessaging.UnregisterNamedMessageHandler(StateRequestMessage);
                }
            }
            catch { }

            registeredNetworkManager = null;
            registeredMessaging = null;
            handlersRegistered = false;
            serverHandlerRegistered = false;
            selectionDelivered.Clear();
            clientStateReceived = false;
            wasConnectedClient = false;
            MHLScoreboardIntegration.SetRemoteMhlServerDetected(false);
        }

        public void RequestRinkChange(string bundleFileName, string prefabName)
        {
            if (!TryNormalizeSelection(bundleFileName, prefabName, out string normalizedBundle, out string normalizedPrefab))
            {
                Debug.LogWarning("[TinyBarnStubby] Rejected unknown rink selection.");
                return;
            }

            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.CustomMessagingManager == null)
            {
                Debug.LogWarning("[TinyBarnStubby] Cannot change rink before networking is ready.");
                return;
            }

            Debug.Log($"[TinyBarnStubby] Rink change requested: {normalizedBundle}/{normalizedPrefab} server={networkManager.IsServer}.");

            if (networkManager.IsServer)
            {
                ApplyAndBroadcast(normalizedBundle, normalizedPrefab);
                return;
            }

            using (var writer = new FastBufferWriter(256, Allocator.Temp))
            {
                writer.WriteValueSafe(normalizedBundle);
                writer.WriteValueSafe(normalizedPrefab);
                networkManager.CustomMessagingManager.SendNamedMessage(
                    RequestMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
            }
        }

        private void OnRequestMessage(ulong senderClientId, FastBufferReader reader)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || !networkManager.IsServer)
                return;

            try
            {
                reader.ReadValueSafe(out string bundleFileName);
                reader.ReadValueSafe(out string prefabName);

                if (TryNormalizeSelection(bundleFileName, prefabName, out string normalizedBundle, out string normalizedPrefab))
                    ApplyAndBroadcast(normalizedBundle, normalizedPrefab);
                else
                    Debug.LogWarning($"[TinyBarnStubby] Rejected rink request from client {senderClientId}.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnStubby] Could not read rink request: " + ex.Message);
            }
        }

        private void OnStateRequestMessage(ulong senderClientId, FastBufferReader reader)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || !networkManager.IsServer
                || senderClientId == NetworkManager.ServerClientId)
                return;

            SendSelection(networkManager, senderClientId, currentBundle, currentPrefab);
            selectionDelivered.Add(senderClientId);
        }

        private void OnClientConnected(ulong clientId)
        {
            if (registeredNetworkManager == null || !registeredNetworkManager.IsServer
                || clientId == NetworkManager.ServerClientId)
                return;

            SendSelection(registeredNetworkManager, clientId, currentBundle, currentPrefab);
            selectionDelivered.Add(clientId);
            Debug.Log($"[TinyBarnStubby] Sent current rink state to client {clientId}: {currentBundle}/{currentPrefab}.");
        }

        private void RequestCurrentState(NetworkManager networkManager)
        {
            nextStateRequestTime = Time.unscaledTime + 2f;
            using (var writer = new FastBufferWriter(1, Allocator.Temp))
            {
                networkManager.CustomMessagingManager.SendNamedMessage(
                    StateRequestMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
            }
        }
        
        private void ApplyAndBroadcast(string bundleFileName, string prefabName)
        {
            var rinkSpawnBehaviour = GetComponent<RinkSpawnBehaviour>();
            if (rinkSpawnBehaviour == null || !rinkSpawnBehaviour.SpawnRinkByBundle(bundleFileName, prefabName))
            {
                Debug.LogWarning($"[TinyBarnStubby] Server could not load rink {bundleFileName}/{prefabName}; selection was not broadcast.");
                return;
            }

            currentBundle = bundleFileName;
            currentPrefab = prefabName;
            Debug.Log($"[TinyBarnStubby] Rink applied on authority: {bundleFileName}/{prefabName}; broadcasting to clients.");

            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.CustomMessagingManager == null)
                return;

            BroadcastSelection(networkManager, bundleFileName, prefabName);

            StartCoroutine(RefreshServerEffects());
            Debug.Log($"[TinyBarnStubby] Server selected rink {bundleFileName}/{prefabName}.");
        }

        private void OnSelectionMessage(ulong senderClientId, FastBufferReader reader)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.IsServer || senderClientId != NetworkManager.ServerClientId)
                return;

            try
            {
                reader.ReadValueSafe(out string bundleFileName);
                reader.ReadValueSafe(out string prefabName);
                reader.ReadValueSafe(out byte _);
                if (!TryNormalizeSelection(bundleFileName, prefabName, out string normalizedBundle, out string normalizedPrefab))
                    return;

                MHLScoreboardIntegration.SetRemoteMhlServerDetected(true);
                var rinkSpawnBehaviour = GetComponent<RinkSpawnBehaviour>();
                if (rinkSpawnBehaviour != null)
                {
                    rinkSpawnBehaviour.SpawnRinkByBundle(normalizedBundle, normalizedPrefab);
                    clientStateReceived = true;
                    StartCoroutine(RefreshClientEffects());
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnStubby] Could not apply server rink selection: " + ex.Message);
            }
        }

        private void BroadcastSelection(NetworkManager networkManager, string bundleFileName, string prefabName)
        {
            foreach (ulong clientId in networkManager.ConnectedClientsIds)
            {
                if (clientId == NetworkManager.ServerClientId)
                    continue;

                SendSelection(networkManager, clientId, bundleFileName, prefabName);
                selectionDelivered.Add(clientId);
            }
        }

        private void SendCurrentSelectionToNewClients(NetworkManager networkManager)
        {
            var connectedIds = new HashSet<ulong>(networkManager.ConnectedClientsIds);
            selectionDelivered.RemoveWhere(clientId => !connectedIds.Contains(clientId));

            foreach (ulong clientId in networkManager.ConnectedClientsIds)
            {
                if (clientId == NetworkManager.ServerClientId || selectionDelivered.Contains(clientId))
                    continue;

                SendSelection(networkManager, clientId, currentBundle, currentPrefab);
                selectionDelivered.Add(clientId);
            }
        }

        private static void SendSelection(NetworkManager networkManager, ulong clientId,
            string bundleFileName, string prefabName)
        {
            using (var writer = new FastBufferWriter(256, Allocator.Temp))
            {
                writer.WriteValueSafe(bundleFileName);
                writer.WriteValueSafe(prefabName);
                writer.WriteValueSafe((byte)0);
                networkManager.CustomMessagingManager.SendNamedMessage(
                    SelectionMessage, clientId, writer, NetworkDelivery.ReliableSequenced);
            }
        }

        private IEnumerator RefreshServerEffects()
        {
            yield return null;
            yield return null;
            GetComponent<MinimapTextureSwapper>()?.ReapplyTextures();
        }

        private IEnumerator RefreshClientEffects()
        {
            yield return null;
            yield return null;
            GetComponent<MinimapTextureSwapper>()?.ReapplyTextures();
        }

        private static void ReturnAllPlayersToPositionSelect()
        {
            var players = MHLGameApi.Players?.GetPlayers();
            if (players == null) return;

            foreach (var player in players)
                player?.Client_RequestPositionSelectRpc(default);
        }

        private static void StartWarmupPhase()
        {
            try
            {
                GameModeManager gameModeManager = MHLGameApi.GameModeManager;
                if (gameModeManager == null)
                {
                    Debug.LogWarning("[TinyBarnMHL] Cannot start warmup: GameModeManager is missing.");
                    return;
                }

                FieldInfo selectedGameModeField = typeof(GameModeManager).GetField(
                    "selectedGameMode", BindingFlags.NonPublic | BindingFlags.Instance);
                object selectedGameMode = selectedGameModeField?.GetValue(gameModeManager);
                if (selectedGameMode == null)
                {
                    Debug.LogWarning("[TinyBarnMHL] Cannot start warmup: no game mode is selected.");
                    return;
                }

                MethodInfo startGame = FindGameModeMethod(selectedGameMode.GetType(), "StartGame");
                if (startGame == null)
                {
                    Debug.LogWarning("[TinyBarnMHL] Cannot start warmup: active game mode has no StartGame method.");
                    return;
                }

                startGame.Invoke(selectedGameMode, new object[] { GamePhase.Warmup });

                // /vw normally reaches player preparation through the phase-change
                // event. Force the same preparation here as well, because a rink
                // replacement can happen while the server is already in Warmup and
                // then the phase value does not change.
                MethodInfo preparePlayers = FindGameModeMethod(
                    selectedGameMode.GetType(), "PreparePlayersForGamePhase");
                if (preparePlayers == null)
                {
                    Debug.LogWarning("[TinyBarnMHL] Warmup started, but the active game mode has no player preparation method.");
                }
                else
                {
                    preparePlayers.Invoke(selectedGameMode, new object[] { GamePhase.Warmup });
                }

                Debug.Log("[TinyBarnMHL] Rink prefab changed; forced every player through the /vw Warmup path.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[TinyBarnMHL] Could not start warmup after rink change: " + ex);
            }
        }

        private static void ForceEveryoneToTypeWarmupCommand()
        {
            try
            {
                var players = MHLGameApi.Players?.GetPlayers();
                if (players == null)
                    return;

                foreach (var player in players)
                {
                    if (player == null)
                        continue;

                    EventManager.Trigger(new ChatCommandReceived(
                        player.OwnerClientId, "/vw", Array.Empty<string>()));
                }

                Debug.Log("[TinyBarnMHL] Rink prefab changed; forced every player to type /vw.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[TinyBarnMHL] Could not force /vw for all players: " + ex);
            }
        }

        private static MethodInfo FindGameModeMethod(Type type, string methodName)
        {
            for (Type current = type; current != null; current = current.BaseType)
            {
                MethodInfo method = current.GetMethod(
                    methodName, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance,
                    null, new[] { typeof(GamePhase) }, null);
                if (method != null)
                    return method;
            }

            return null;
        }

        private static bool TryNormalizeSelection(string bundleFileName, string prefabName, out string normalizedBundle, out string normalizedPrefab)
        {
            normalizedBundle = null;
            normalizedPrefab = null;

            if (string.Equals(bundleFileName, DefaultBundle, StringComparison.OrdinalIgnoreCase))
            {
                normalizedBundle = DefaultBundle;
                normalizedPrefab = DefaultPrefab;
            }
            else if ((string.Equals(bundleFileName, SquareBundle, StringComparison.OrdinalIgnoreCase)
                      || string.Equals(bundleFileName, SquareBundleLegacy, StringComparison.OrdinalIgnoreCase))
                     && (string.Equals(prefabName, SquarePrefab, StringComparison.OrdinalIgnoreCase)
                         || string.Equals(prefabName, SquarePrefabLegacy, StringComparison.OrdinalIgnoreCase)))
            {
                normalizedBundle = SquareBundle;
                normalizedPrefab = SquarePrefab;
            }
            else if ((string.Equals(bundleFileName, CircleBundle, StringComparison.OrdinalIgnoreCase)
                      || string.Equals(bundleFileName, CircleBundleLegacy, StringComparison.OrdinalIgnoreCase))
                     && (string.Equals(prefabName, CirclePrefab, StringComparison.OrdinalIgnoreCase)
                         || string.Equals(prefabName, CirclePrefabLegacy, StringComparison.OrdinalIgnoreCase)))
            {
                normalizedBundle = CircleBundle;
                normalizedPrefab = CirclePrefab;
            }

            return normalizedBundle != null;
        }
    }
}
