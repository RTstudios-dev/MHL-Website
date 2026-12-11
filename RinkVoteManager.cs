using System;
using System.Collections.Generic;
using HarmonyLib;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace TinyBarnMHL
{
    // ── Rink change voting, riding on the base game's REAL /vw vote ─────
    //
    // Previous design was a fully self-contained vote counter that never
    // touched the base game's own Vote/VoteManager. This version instead:
    //
    //   1. Clicking SPAWN on a rink in the UI queues that rink as "pending"
    //      and submits the CLICKING player's own "/vw" chat command — the
    //      exact same command players already type to vote for warmup.
    //      This only counts as THEIR one vote; it does not force anyone
    //      else's vote and does not force the phase change itself.
    //   2. Other players still have to type /vw themselves, same as ever.
    //      We never reimplement or guess at the base game's own vote
    //      tallying logic.
    //   3. To find out when the vote actually passes, RinkVoteWarmupPatch
    //      (below) Harmony-postfixes GameManager.Server_SetGameState and
    //      watches for a transition into GamePhase.Warmup — confirmed via
    //      Discord (halios_) as the real call the base game's own vote
    //      pass path ends up hitting. If a rink is queued at that moment,
    //      it gets spawned right there via RinkNetworkAuthority.
    //
    // IMPORTANT — same assumption as
    // RinkNetworkAuthority.ForceEveryoneToTypeWarmupCommand: Event_Server_
    // OnChatCommand and Server_SetGameState are only meaningful on the
    // process running as server/host. Everything here that reacts to the
    // vote passing (the Harmony postfix) explicitly checks IsServer before
    // doing anything. Clients only ever queue their request over the network
    // to the server — they never spawn anything locally.
    //
    // This component MUST be added alongside the mod's other components in
    // Class1.cs — see the AddComponent<RinkVoteManager>() call there.
    public class RinkVoteManager : MonoBehaviour
    {
        public static RinkVoteManager Instance { get; private set; }

        private const string VoteChatCommand = "/vw";
        private const string QueueRinkMessage = "TinyBarnStubby/QueueRinkVote";
        private const string VoteStartedMessage = "TinyBarnStubby/RinkVoteStarted";
        private const string VoteEndedMessage = "TinyBarnStubby/RinkVoteEnded";

        // ── Pending rink — only ever meaningful on the server ───────────
        private string _pendingLabel;
        private string _pendingBundle;
        private string _pendingPrefab;
        private bool _hasPending;

        private bool _messagingRegistered;
        private bool _queueMessagingRegistered;
        private NetworkManager _registeredNetworkManager;
        private CustomMessagingManager _registeredMessaging;

        // ── Read-only status, handy if the UI ever wants to show progress ──
        public bool HasPendingRinkVote => _hasPending;
        public string PendingRinkLabel => _pendingLabel;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.CustomMessagingManager == null)
                return;

            // FIX: NGO throws away its CustomMessagingManager (and every named
            // handler on it) whenever the network session shuts down, but the
            // NetworkManager.Singleton object itself survives. Comparing only the
            // NetworkManager meant that after leaving/rejoining a server (or the
            // host restarting) the flags below stayed true, the handlers were
            // never re-registered, and vote messages were silently dropped.
            // Compare the messaging manager instance instead.
            var messaging = networkManager.CustomMessagingManager;
            if (_registeredNetworkManager != networkManager || _registeredMessaging != messaging)
            {
                _registeredNetworkManager = networkManager;
                _registeredMessaging = messaging;
                _messagingRegistered = false;
                _queueMessagingRegistered = false;
            }

            if (!_messagingRegistered)
            {
                messaging.RegisterNamedMessageHandler(VoteStartedMessage, OnVoteStartedMessage);
                messaging.RegisterNamedMessageHandler(VoteEndedMessage, OnVoteEndedMessage);
                _messagingRegistered = true;
                Debug.Log("[TinyBarnStubby] Rink vote client handlers registered.");
            }

            // Only the server needs to receive queue requests — clients only
            // ever send them.
            if (networkManager.IsServer && !_queueMessagingRegistered)
            {
                messaging.RegisterNamedMessageHandler(QueueRinkMessage, OnQueueRinkMessage);
                _queueMessagingRegistered = true;
                Debug.Log("[TinyBarnStubby] Rink vote queue handler registered.");
            }
        }

        private void OnDisable()
        {
            try
            {
                if (_messagingRegistered && _registeredMessaging != null)
                {
                    _registeredMessaging.UnregisterNamedMessageHandler(VoteStartedMessage);
                    _registeredMessaging.UnregisterNamedMessageHandler(VoteEndedMessage);
                }

                if (_queueMessagingRegistered && _registeredMessaging != null)
                    _registeredMessaging.UnregisterNamedMessageHandler(QueueRinkMessage);
            }
            catch { /* best effort */ }

            _messagingRegistered = false;
            _queueMessagingRegistered = false;
            _registeredMessaging = null;

            // Don't leave a stale queued rink hanging if the mod gets
            // disabled mid-vote (e.g. everyone heads to the locker room).
            ClearPending("Rink vote cancelled (rink voting was disabled).");
        }


        // ── Warmup check (server side) ──────────────────────────────────
        // GamePhaseTracker only learns the phase from the Server_SetGameState
        // postfix, so it is null until that has fired once on this process.
        // A strict "IsWarmup" therefore rejected every click in that window.
        // Same two-tier approach PassPractice already uses: trust the tracker
        // when it knows the phase, otherwise fall back to the puck-count
        // heuristic (more than one puck on the ice = warmup).
        internal static bool IsWarmupNow()
        {
            if (GamePhaseTracker.HasKnownPhase)
                return GamePhaseTracker.IsWarmup;

            int pucks = 0;
            foreach (var body in UnityEngine.Object.FindObjectsByType<Rigidbody>())
            {
                if (body != null && body.gameObject.name.IndexOf("puck", StringComparison.OrdinalIgnoreCase) >= 0)
                    pucks++;
            }
            return pucks > 1;
        }

        // ── Accept button: really type "/vw" ────────────────────────────
        // Sends the same chat message the player would type themselves, so the
        // base game counts it as their own vote through its normal path and it
        // does not depend on this mod's custom messages reaching the server.
        public static bool SendVwChatCommand()
        {
            try
            {
                var chatManager = UnityEngine.Object.FindAnyObjectByType<ChatManager>();
                if (chatManager == null)
                {
                    Debug.LogWarning("[TinyBarnStubby] Could not send /vw because ChatManager was not found.");
                    return false;
                }

                EventManager.Trigger(new ChatMessageSendRequested(VoteChatCommand, false));
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnStubby] Could not send /vw: " + ex.Message);
                return false;
            }
        }

        // ── Called by the UI when a player clicks SPAWN ─────────────────
        // rinkLabel: display name of the rink, just for logging.
        // bundleFileName / prefabName: passed straight through to
        // RinkNetworkAuthority.RequestRinkChange once the vote passes.
        public bool RequestVote(string rinkLabel, string bundleFileName, string prefabName)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.CustomMessagingManager == null)
            {
                Debug.LogWarning("[TinyBarnStubby] Cannot start a rink vote before networking is ready.");
                return false;
            }

            if (networkManager.IsServer)
            {
                if (!IsWarmupNow())
                {
                    Debug.LogWarning("[TinyBarnStubby] Cannot start a rink vote outside warmup.");
                    return false;
                }

                // Host clicked SPAWN — queue directly and submit their vote.
                bool voteStarted = QueuePendingRink(rinkLabel, bundleFileName, prefabName);
                SubmitVw(networkManager.LocalClientId);
                if (voteStarted && IsWarmupNow())
                {
                    AnnounceRinkVote(rinkLabel);
                    BroadcastVoteStarted(networkManager, rinkLabel, networkManager.LocalClientId);
                }
                return true;
            }

            // Non-host client — ask the server to queue it and count our vote.
            try
            {
                using (var writer = new FastBufferWriter(256, Allocator.Temp))
                {
                    writer.WriteValueSafe(rinkLabel);
                    writer.WriteValueSafe(bundleFileName);
                    writer.WriteValueSafe(prefabName);
                    networkManager.CustomMessagingManager.SendNamedMessage(
                        QueueRinkMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
                }
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError("[TinyBarnStubby] Could not send rink vote request to the server: " + ex);
                return false;
            }
        }

        // ── Server-side: a client asked to queue a rink + cast their vote ──
        private void OnQueueRinkMessage(ulong senderClientId, FastBufferReader reader)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || !networkManager.IsServer)
                return;

            try
            {
                reader.ReadValueSafe(out string rinkLabel);
                reader.ReadValueSafe(out string bundleFileName);
                reader.ReadValueSafe(out string prefabName);


                if (!IsWarmupNow())
                {
                    Debug.LogWarning("[TinyBarnStubby] Rejected rink vote request outside warmup from client "
                                     + senderClientId + ".");
                    return;
                }

                bool voteStarted = QueuePendingRink(rinkLabel, bundleFileName, prefabName);
                SubmitVw(senderClientId);
                if (voteStarted)
                {
                    AnnounceRinkVote(rinkLabel);
                    if (IsWarmupNow())
                    {
                        BroadcastVoteStarted(networkManager, rinkLabel, senderClientId);
                        MyMod.UI.MyModUI.NotifyRinkVoteStarted(rinkLabel, false);
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnStubby] Could not read rink vote queue request: " + ex.Message);
            }
        }

        private static void BroadcastVoteStarted(NetworkManager networkManager, string rinkLabel, ulong initiatorClientId)
        {
            if (networkManager == null || networkManager.CustomMessagingManager == null)
                return;

            foreach (ulong clientId in networkManager.ConnectedClientsIds)
            {
                // The server is notified locally when a client starts the
                // vote. Neither the host nor the initiating client should
                // receive a popup for their own vote.
                if (clientId == NetworkManager.ServerClientId || clientId == initiatorClientId)
                    continue;

                try
                {
                    using (var writer = new FastBufferWriter(256, Allocator.Temp))
                    {
                        writer.WriteValueSafe(rinkLabel);
                        writer.WriteValueSafe(initiatorClientId);
                        networkManager.CustomMessagingManager.SendNamedMessage(
                            VoteStartedMessage, clientId, writer, NetworkDelivery.ReliableSequenced);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError("[TinyBarnStubby] Could not notify client " + clientId
                                   + " that rink vote started: " + ex);
                }
            }
        }

        private bool QueuePendingRink(string rinkLabel, string bundleFileName, string prefabName)
        {
            if (_hasPending)
            {
                if (!string.Equals(_pendingLabel, rinkLabel, StringComparison.OrdinalIgnoreCase))
                {
                    // A different rink is already queued for the vote in
                    // progress — don't overwrite it. The click still submits
                    // the player's own /vw vote toward that vote (see caller).
                    Debug.Log($"[TinyBarnStubby] \"{_pendingLabel}\" is already queued for the current vote — \"{rinkLabel}\" click still counted as your /vw vote.");
                }
                return false;
            }

            _pendingLabel = rinkLabel;
            _pendingBundle = bundleFileName;
            _pendingPrefab = prefabName;
            _hasPending = true;

            Debug.Log($"[TinyBarnStubby] \"{rinkLabel}\" queued — will spawn once the /vw warmup vote passes.");
            return true;
        }

        private void OnVoteStartedMessage(ulong senderClientId, FastBufferReader reader)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.IsServer || senderClientId != NetworkManager.ServerClientId)
                return;

            try
            {
                reader.ReadValueSafe(out string rinkLabel);
                reader.ReadValueSafe(out ulong initiatorClientId);
                MyMod.UI.MyModUI.NotifyRinkVoteStarted(
                    rinkLabel, initiatorClientId == networkManager.LocalClientId);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnStubby] Could not read rink vote announcement: " + ex.Message);
            }
        }

        private void OnVoteEndedMessage(ulong senderClientId, FastBufferReader reader)
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.IsServer || senderClientId != NetworkManager.ServerClientId)
                return;

            MyMod.UI.MyModUI.NotifyRinkVoteEnded();
        }

        internal static void BroadcastVoteEnded(NetworkManager networkManager)
        {
            if (networkManager == null || networkManager.CustomMessagingManager == null)
                return;

            foreach (ulong clientId in networkManager.ConnectedClientsIds)
            {
                if (clientId == NetworkManager.ServerClientId) continue;
                try
                {
                    using (var writer = new FastBufferWriter(1, Allocator.Temp))
                        networkManager.CustomMessagingManager.SendNamedMessage(
                            VoteEndedMessage, clientId, writer, NetworkDelivery.ReliableSequenced);
                }
                catch (Exception ex)
                {
                    Debug.LogError("[TinyBarnStubby] Could not notify client " + clientId
                                   + " that the rink vote ended: " + ex);
                }
            }
        }

        private static void AnnounceRinkVote(string rinkLabel)
        {
            try
            {
                var chatManager = UnityEngine.Object.FindAnyObjectByType<ChatManager>();
                if (chatManager == null)
                {
                    Debug.LogWarning("[TinyBarnStubby] Could not announce rink vote because ChatManager was not found.");
                    return;
                }

                chatManager.Server_BroadcastChatMessage(
                    $"Vote Started ({rinkLabel}) Type /vw To Vote.",
                    "#C9A35C");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnStubby] Could not announce rink vote in chat: " + ex.Message);
            }
        }

        // Consumed by RinkVoteWarmupPatch once GamePhase.Warmup actually
        // takes effect. Returns true (and the queued bundle/prefab) exactly
        // once per queued rink.
        internal bool TryConsumePendingRink(out string bundleFileName, out string prefabName)
        {
            if (!_hasPending)
            {
                bundleFileName = null;
                prefabName = null;
                return false;
            }

            bundleFileName = _pendingBundle;
            prefabName = _pendingPrefab;
            Debug.Log($"[TinyBarnStubby] /vw vote passed — spawning queued rink \"{_pendingLabel}\".");
            ClearPending(null);
            return true;
        }

        internal void CancelPendingRinkVote(string reason)
        {
            ClearPending(reason);
        }

        private void ClearPending(string reason)
        {
            if (!_hasPending)
                return;

            _hasPending = false;
            _pendingLabel = null;
            _pendingBundle = null;
            _pendingPrefab = null;

            if (!string.IsNullOrEmpty(reason))
                Debug.Log("[TinyBarnStubby] " + reason);
        }

        // ── Submitting a real "/vw" as if the given client typed it ─────
        // Same technique RinkNetworkAuthority.ForceEveryoneToTypeWarmupCommand
        // already uses (confirmed working) — but for ONE client at a time,
        // since this is meant to be their own single vote, not a forced pass.
        private static void SubmitVw(ulong clientId)
        {
            try
            {
                EventManager.Trigger(new ChatCommandReceived(
                    clientId, VoteChatCommand, Array.Empty<string>()));

                Debug.Log($"[TinyBarnStubby] Submitted {VoteChatCommand} on behalf of client {clientId} for the rink vote.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[TinyBarnStubby] Could not submit {VoteChatCommand} for client {clientId}: " + ex);
            }
        }
    }

    // ── Detect the real vote actually passing ────────────────────────────
    // The base game doesn't expose a "vote passed" event we can see from a
    // BepInEx mod, but every path that actually enters Warmup — including a
    // genuinely passed /vw vote — has to end up here. Reacting to this
    // instead of trying to read the base game's own vote tally means we
    // never have to guess at (or keep up with) its internal implementation.
    //
    // Confirmed call site (via Discord, halios_ 2026-08-26):
    //   NetworkBehaviourSingleton<GameManager>.Instance.Server_SetGameState(GamePhase.Warmup);
    [HarmonyPatch(typeof(GameManager), "Server_SetGameState")]
    internal static class RinkVoteWarmupPatch
    {
        // __0 = the nullable GamePhase argument, matched positionally so this still
        // works regardless of what the decompiled parameter name actually is.
        private static void Postfix(GamePhase? __0)
        {
            if (!__0.HasValue)
                return;

            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || !networkManager.IsServer)
                return; // only the server/host process should ever act on this

            var voteManager = RinkVoteManager.Instance;
            if (voteManager == null)
                return;

            if (__0.Value != GamePhase.Warmup)
            {
                bool voteWasPending = voteManager.HasPendingRinkVote;
                voteManager.CancelPendingRinkVote("Rink vote cancelled because warmup ended.");
                if (voteWasPending)
                    RinkVoteManager.BroadcastVoteEnded(networkManager);
                return;
            }

            if (!voteManager.TryConsumePendingRink(out string bundleFileName, out string prefabName))
                return; // Warmup started for some other reason — nothing queued.

            var authority = UnityEngine.Object.FindAnyObjectByType<RinkNetworkAuthority>();
            if (authority == null)
            {
                Debug.LogError("[TinyBarnStubby] /vw vote passed but RinkNetworkAuthority was not found; queued rink was not spawned.");
                return;
            }

            authority.RequestRinkChange(bundleFileName, prefabName);
        }
    }
}
