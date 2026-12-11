// PassPractice.cs — warmup-only puck-passing practice abilities, ported from
// an older single-player build of this mod (uploaded as reference Class1.cs,
// namespace MyPuckMod, class PuckAttackBehaviour). That build predates this
// mod's current rink/multiplayer architecture, so the surrounding scaffolding
// here is new, but every piece of gameplay MATH below — angles, distances,
// forces, prediction/lead calculations — is copied verbatim from the
// reference FirePuck() and AirPass() methods. Nothing was retuned.
//
// Reference mapping (old key → old method → this file):
//   G → FirePuck(true)               → GroundPassFront
//   F → FirePuck(false)              → GroundPassBack
//   C → AirPass(true, 180f, 0.65f)   → HighPassFront
//   X → AirPass(false, 100f, 1f)     → HighPassBack
//
// Deliberately NOT ported: SpawnPuckInFront (Middle Mouse), LiftPuck (Z),
// RandomHitPuck (R), and everything else in the old file (zigzag/targets/
// gates/open-world/slow-mo). Those either don't spawn a puck at all, or
// don't send it toward the player — outside what was asked for here.
//
// ── Warmup gating ──────────────────────────────────────────────────────
// Two-tier check, per instructions: prefer a confirmed reference if this
// mod's own code already relies on one, else fall back conservatively.
//
//   1. GamePhase.Warmup, read from GamePhaseTracker below. This taps the
//      exact same Harmony target RinkVoteManager.cs already patches —
//      GameManager.Server_SetGameState(GamePhase?) — confirmed via Discord
//      (see RinkVoteWarmupPatch's comment in RinkVoteManager.cs). That patch
//      is documented as only ever firing on the server/host process, so
//      GamePhaseTracker only ever knows the phase there too; on a
//      non-host client it never fires, and CurrentPhase simply stays null.
//   2. Puck-count fallback (CountPucks() > 1), used whenever the phase
//      hasn't been observed yet — i.e. always on non-host clients, and
//      briefly on the host before the first Server_SetGameState call. This
//      is the exact same heuristic the reference file used everywhere
//      (IsWarmupByPuckCount(): puckCount > 1), so nothing here is weaker
//      than what was already shipped and tested.
//
// ── Puck / local-player lookup ──────────────────────────────────────────
// Puck: found by Rigidbody name containing "puck" — same heuristic the
// reference file used (InitializeIfNeeded). No stronger networked-puck API
// is confirmed elsewhere in this codebase, so this is kept as-is. Only runs
// on an actual key press, never per-frame, so it isn't a scanning-cost
// concern the way the RinkContext fixes elsewhere in this mod were.
//
// Local player: unlike the reference file (which grabbed the first
// Rigidbody merely named "player", a single-player-only assumption), this
// finds the LOCAL client's own PlayerBody via PlayerBody.IsOwner — the same
// pattern ModMenuHub.cs already uses in IsLocalPlayerOnIce().
//
// ── Known limitation (inherited from the reference file) ────────────────
// Like the reference file, key checks here are global (Keyboard.current),
// not scoped to whether the chat box has focus.
// documents why that focus can't be reliably detected from a BepInEx mod.
// Practically: typing a message that contains one of these bound letters
// while chat is open will also fire that ability. Rebinding to a key you'd
// never type in chat (numpad, function keys, etc.) avoids this.

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace TinyBarnMHL
{
    public enum PassPracticeAbility
    {
        GroundPassFront,
        GroundPassBack,
        HighPassFront,
        HighPassBack,
        CustomPass1,
        CustomPass2,
        CustomPass3,
        CustomPass = CustomPass1,
    }

    // ── Cached GamePhase, mirroring RinkContext.cs's pattern ────────────
    // Set only by the Harmony postfix below — never polled/scanned.
    public static class GamePhaseTracker
    {
        public static GamePhase? CurrentPhase { get; private set; }
        public static bool HasKnownPhase => CurrentPhase.HasValue;
        public static bool IsWarmup => CurrentPhase.HasValue && CurrentPhase.Value == GamePhase.Warmup;

        internal static void SetPhase(GamePhase phase)
        {
            CurrentPhase = phase;
        }
    }

    // Confirmed call site — same one RinkVoteWarmupPatch in RinkVoteManager.cs
    // already patches (via Discord, halios_ 2026-08-26). Harmony allows
    // multiple postfixes on the same method, so this stacks safely alongside
    // that existing patch rather than conflicting with it.
    [HarmonyPatch(typeof(GameManager), "Server_SetGameState")]
    internal static class GamePhaseTracker_Patch
    {
        private static void Postfix(GamePhase? __0)
        {
            if (__0.HasValue)
                GamePhaseTracker.SetPhase(__0.Value);
        }
    }

    public class PassPractice : MonoBehaviour
    {
        private const string PassRequestMessage = "TinyBarnMHL/PassRequest";
        private const float PassCooldownSeconds = 1f;

        public static PassPractice Instance { get; private set; }

        private NetworkManager _registeredNetworkManager;
        private CustomMessagingManager _registeredMessaging;
        private bool _serverHandlerRegistered;
        private readonly Dictionary<ulong, Puck> _serverPucks = new Dictionary<ulong, Puck>();
        private readonly Dictionary<ulong, float> _serverNextPassTime = new Dictionary<ulong, float>();
        private float _localNextPassTime;

        // ── Default keybinds — match the reference file's original keys ──
        private static readonly Dictionary<PassPracticeAbility, Key> DefaultKeybinds =
            new Dictionary<PassPracticeAbility, Key>
        {
            { PassPracticeAbility.GroundPassFront, Key.G },
            { PassPracticeAbility.GroundPassBack,  Key.H },
            { PassPracticeAbility.HighPassFront,   Key.C },
            { PassPracticeAbility.HighPassBack,    Key.X },
            { PassPracticeAbility.CustomPass1,     Key.None },
            { PassPracticeAbility.CustomPass2,     Key.None },
            { PassPracticeAbility.CustomPass3,     Key.None },
        };

        public static Key GetDefaultKeybind(PassPracticeAbility ability) => DefaultKeybinds[ability];

        public static string GetAbilityDisplayName(PassPracticeAbility ability)
        {
            switch (ability)
            {
                case PassPracticeAbility.GroundPassFront: return "Ground Pass Front";
                case PassPracticeAbility.GroundPassBack: return "Ground Pass Back";
                case PassPracticeAbility.HighPassFront: return "High Pass Front";
                case PassPracticeAbility.HighPassBack: return "High Pass Back";
                case PassPracticeAbility.CustomPass1: return "Custom Pass 1";
                case PassPracticeAbility.CustomPass2: return "Custom Pass 2";
                case PassPracticeAbility.CustomPass3: return "Custom Pass 3";
                default: return ability.ToString();
            }
        }

        private readonly Dictionary<PassPracticeAbility, Key> _keybinds =
            new Dictionary<PassPracticeAbility, Key>(DefaultKeybinds);

        // ── Player-tunable Power/Height/Randomness multipliers ───────────
        // 1.0 = the original, untouched baseline math below (nothing here
        // retunes the defaults — these just scale them). Power scales the
        // forward force in both FirePuck (ground passes) and AirPass (high
        // passes); Height scales AirPass's lift force and is meaningless
        // for ground passes, which have no lift component.
        public const float MinPowerMultiplier = 0.5f;
        public const float MaxPowerMultiplier = 2f;
        public const float MinHeightMultiplier = 0.5f;
        public const float MaxHeightMultiplier = 2f;
        public const float MinRandomnessMultiplier = 0f;
        public const float MaxRandomnessMultiplier = 2f;

        public const float DefaultCustomDistance = 5f;
        public const float DefaultCustomPower = 1f;
        public const float DefaultCustomRandomDirectionRange = 0f;
        public const float DefaultCustomHeight = 0f;
        public const float DefaultCustomSpawnHeight = 0.2f;
        public const float DefaultCustomSpawnDirection = 0f;
        public const float DefaultCustomLeadDistance = 2.5f;
        public const float DefaultSpinForce = 0.001f;
        public const float CustomSpinForceScale = 0.001f;
        public const float MaxCustomPassPower = 10f;
        public const float MaxCustomPassDirectionDegrees = 360f;
        public const float MaxCustomPassValue = MaxCustomPassPower;

        private sealed class CustomPassSettings
        {
            public float Distance = DefaultCustomDistance;
            public float Power = DefaultCustomPower;
            public float RandomDirectionRange = DefaultCustomRandomDirectionRange;
            public float Height = DefaultCustomHeight;
            public float SpawnHeight = DefaultCustomSpawnHeight;
            public float SpawnDirection = DefaultCustomSpawnDirection;
            public float LeadDistance = DefaultCustomLeadDistance;
        }

        private sealed class CustomPassRequestSettings
        {
            public CustomPassSettings PassSettings;
            public float SpinForce;
        }

        private readonly Dictionary<PassPracticeAbility, CustomPassSettings> _customPassSettings =
            new Dictionary<PassPracticeAbility, CustomPassSettings>
        {
            { PassPracticeAbility.CustomPass1, new CustomPassSettings() },
            { PassPracticeAbility.CustomPass2, new CustomPassSettings() },
            { PassPracticeAbility.CustomPass3, new CustomPassSettings() },
        };

        private CustomPassSettings GetCustomSettings(PassPracticeAbility ability)
        {
            return _customPassSettings.TryGetValue(ability, out var settings)
                ? settings : _customPassSettings[PassPracticeAbility.CustomPass1];
        }

        public float CustomDistance => GetCustomDistance(PassPracticeAbility.CustomPass1);
        public float CustomPower => GetCustomPower(PassPracticeAbility.CustomPass1);
        public float CustomRandomDirectionRange => GetCustomRandomDirectionRange(PassPracticeAbility.CustomPass1);
        public float CustomHeight => GetCustomHeight(PassPracticeAbility.CustomPass1);
        public float CustomSpawnHeight => GetCustomSpawnHeight(PassPracticeAbility.CustomPass1);
        public float CustomSpawnDirection => GetCustomSpawnDirection(PassPracticeAbility.CustomPass1);
        public float CustomLeadDistance => GetCustomLeadDistance(PassPracticeAbility.CustomPass1);

        public float GetCustomDistance(PassPracticeAbility ability) => GetCustomSettings(ability).Distance;
        public float GetCustomPower(PassPracticeAbility ability) => GetCustomSettings(ability).Power;
        public float GetCustomRandomDirectionRange(PassPracticeAbility ability) => GetCustomSettings(ability).RandomDirectionRange;
        public float GetCustomHeight(PassPracticeAbility ability) => GetCustomSettings(ability).Height;
        public float GetCustomSpawnHeight(PassPracticeAbility ability) => GetCustomSettings(ability).SpawnHeight;
        public float GetCustomSpawnDirection(PassPracticeAbility ability) => GetCustomSettings(ability).SpawnDirection;
        public float GetCustomLeadDistance(PassPracticeAbility ability) => GetCustomSettings(ability).LeadDistance;

        public void SetCustomDistance(float value) => SetCustomDistance(PassPracticeAbility.CustomPass1, value);
        public void SetCustomPower(float value) => SetCustomPower(PassPracticeAbility.CustomPass1, value);
        public void SetCustomRandomDirectionRange(float value) => SetCustomRandomDirectionRange(PassPracticeAbility.CustomPass1, value);
        public void SetCustomHeight(float value) => SetCustomHeight(PassPracticeAbility.CustomPass1, value);
        public void SetCustomSpawnHeight(float value) => SetCustomSpawnHeight(PassPracticeAbility.CustomPass1, value);
        public void SetCustomSpawnDirection(float value) => SetCustomSpawnDirection(PassPracticeAbility.CustomPass1, value);
        public void SetCustomLeadDistance(float value) => SetCustomLeadDistance(PassPracticeAbility.CustomPass1, value);

        public void SetCustomDistance(PassPracticeAbility ability, float value) => GetCustomSettings(ability).Distance = value;
        public void SetCustomPower(PassPracticeAbility ability, float value) => GetCustomSettings(ability).Power = Mathf.Min(value, MaxCustomPassPower);
        public void SetCustomRandomDirectionRange(PassPracticeAbility ability, float value) => GetCustomSettings(ability).RandomDirectionRange = Mathf.Min(value, MaxCustomPassDirectionDegrees);
        public void SetCustomHeight(PassPracticeAbility ability, float value) => GetCustomSettings(ability).Height = Mathf.Min(value, MaxCustomPassValue);
        public void SetCustomSpawnHeight(PassPracticeAbility ability, float value) => GetCustomSettings(ability).SpawnHeight = Mathf.Min(value, MaxCustomPassValue);
        public void SetCustomSpawnDirection(PassPracticeAbility ability, float value) => GetCustomSettings(ability).SpawnDirection = Mathf.Min(value, MaxCustomPassDirectionDegrees);
        public void SetCustomLeadDistance(PassPracticeAbility ability, float value) => GetCustomSettings(ability).LeadDistance = Mathf.Min(value, MaxCustomPassValue);

        private readonly Dictionary<PassPracticeAbility, float> _powerMultipliers =
            new Dictionary<PassPracticeAbility, float>
        {
            { PassPracticeAbility.GroundPassFront, 1f },
            { PassPracticeAbility.GroundPassBack,  1f },
            { PassPracticeAbility.HighPassFront,   1f },
            { PassPracticeAbility.HighPassBack,    1f },
        };

        private readonly Dictionary<PassPracticeAbility, float> _heightMultipliers =
            new Dictionary<PassPracticeAbility, float>
        {
            { PassPracticeAbility.HighPassFront, 1f },
            { PassPracticeAbility.HighPassBack,  1f },
        };

        private readonly Dictionary<PassPracticeAbility, float> _randomnessMultipliers =
            new Dictionary<PassPracticeAbility, float>
        {
            { PassPracticeAbility.GroundPassFront, 1f },
            { PassPracticeAbility.GroundPassBack,  1f },
            { PassPracticeAbility.HighPassFront,   1f },
            { PassPracticeAbility.HighPassBack,    1f },
        };

        private readonly Dictionary<PassPracticeAbility, float> _spinForces =
            new Dictionary<PassPracticeAbility, float>
        {
            { PassPracticeAbility.GroundPassFront, DefaultSpinForce },
            { PassPracticeAbility.GroundPassBack,  DefaultSpinForce },
            { PassPracticeAbility.HighPassFront,   DefaultSpinForce },
            { PassPracticeAbility.HighPassBack,    DefaultSpinForce },
            { PassPracticeAbility.CustomPass1,     1f },
            { PassPracticeAbility.CustomPass2,     1f },
            { PassPracticeAbility.CustomPass3,     1f },
        };

        public float GetPowerMultiplier(PassPracticeAbility ability) =>
            _powerMultipliers.TryGetValue(ability, out var v) ? v : 1f;

        /// <summary>Applies a Power multiplier without persisting — used by SettingsSave.LoadAndApply().</summary>
        public void SetPowerMultiplier(PassPracticeAbility ability, float value)
        {
            _powerMultipliers[ability] = Mathf.Clamp(value, MinPowerMultiplier, MaxPowerMultiplier);
        }

        public float GetHeightMultiplier(PassPracticeAbility ability) =>
            _heightMultipliers.TryGetValue(ability, out var v) ? v : 1f;

        /// <summary>Applies a Height multiplier without persisting — used by SettingsSave.LoadAndApply(). No-op for ground passes.</summary>
        public void SetHeightMultiplier(PassPracticeAbility ability, float value)
        {
            if (!_heightMultipliers.ContainsKey(ability)) return; // ground passes have no lift to scale
            _heightMultipliers[ability] = Mathf.Clamp(value, MinHeightMultiplier, MaxHeightMultiplier);
        }

        public float GetRandomnessMultiplier(PassPracticeAbility ability) =>
            _randomnessMultipliers.TryGetValue(ability, out var v) ? v : 1f;

        public void SetRandomnessMultiplier(PassPracticeAbility ability, float value)
        {
            _randomnessMultipliers[ability] = Mathf.Clamp(value, MinRandomnessMultiplier, MaxRandomnessMultiplier);
        }

        public float GetSpinForce(PassPracticeAbility ability) =>
            _spinForces.TryGetValue(ability, out var v) ? v : DefaultSpinForce;

        public void SetSpinForce(PassPracticeAbility ability, float value)
        {
            _spinForces[ability] = IsCustomPass(ability)
                ? Mathf.Min(value, MaxCustomPassValue)
                : value;
        }

        // ── Rebind capture state ─────────────────────────────────────────
        private PassPracticeAbility? _awaitingRebindFor;
        private Action<Key> _rebindCallback;
        public bool IsAwaitingRebind => _awaitingRebindFor.HasValue;

        private void Awake()
        {
            Instance = this;
        }

        private void EnsureNetworkHandler()
        {
            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.CustomMessagingManager == null)
                return;

            if (_registeredNetworkManager == networkManager && _serverHandlerRegistered == networkManager.IsServer)
                return;

            RemoveNetworkHandler();
            _registeredNetworkManager = networkManager;
            _registeredMessaging = networkManager.CustomMessagingManager;

            if (networkManager.IsServer)
            {
                _registeredMessaging.RegisterNamedMessageHandler(PassRequestMessage, OnPassRequestMessage);
                _serverHandlerRegistered = true;
                Debug.Log("[TinyBarnMHL] PassPractice server request handler registered.");
            }
        }

        private void RemoveNetworkHandler()
        {
            if (_registeredMessaging != null && _serverHandlerRegistered)
            {
                try { _registeredMessaging.UnregisterNamedMessageHandler(PassRequestMessage); }
                catch { }
            }

            _registeredNetworkManager = null;
            _registeredMessaging = null;
            _serverHandlerRegistered = false;
        }

        private void OnDestroy()
        {
            RemoveNetworkHandler();
            _serverPucks.Clear();
            _serverNextPassTime.Clear();
            if (Instance == this) Instance = null;
        }

        public Key GetKeybind(PassPracticeAbility ability) =>
            _keybinds.TryGetValue(ability, out var key) ? key : DefaultKeybinds[ability];

        /// <summary>Applies a keybind without persisting — used by SettingsSave.LoadAndApply().</summary>
        public void SetKeybind(PassPracticeAbility ability, Key key)
        {
            _keybinds[ability] = key;
        }

        /// <summary>
        /// Puts this component into "waiting for a key press" mode for the
        /// given ability. The very next key pressed (other than Escape, which
        /// cancels) becomes its new binding. onCaptured is invoked exactly
        /// once, either with the newly captured key or — on cancel — the
        /// unchanged existing key, so the caller (MyModUI) can always safely
        /// refresh its button label from it.
        /// </summary>
        public void BeginRebind(PassPracticeAbility ability, Action<Key> onCaptured)
        {
            _awaitingRebindFor = ability;
            _rebindCallback = onCaptured;
        }

        private void Update()
        {
            using (MHLPerformanceDiagnostics.Measure(MHLPerformanceMetric.PassPracticeUpdate))
                UpdateCore();
        }

        private void UpdateCore()
        {
            EnsureNetworkHandler();

            if (Keyboard.current == null) return;

            if (_awaitingRebindFor.HasValue)
            {
                CaptureRebindKeyIfPressed();
                return; // swallow this frame entirely — don't also fire an ability off the same keypress
            }

            if (IsWarmupAllowed())
            {
                // Cheap: 4 property reads per frame, not a scan — nothing
                // like the RinkContext-class perf issues fixed elsewhere.
                foreach (var kvp in _keybinds)
                {
                    if (kvp.Value == Key.None)
                        continue;

                    if (Keyboard.current[kvp.Value].wasPressedThisFrame)
                    {
                        TriggerAbility(kvp.Key);
                    }
                }
            }

        }

        private void CaptureRebindKeyIfPressed()
        {
            var keyboard = Keyboard.current;

            if (keyboard.escapeKey.wasPressedThisFrame)
            {
                var cancelledAbility = _awaitingRebindFor.Value;
                var callback = _rebindCallback;
                _awaitingRebindFor = null;
                _rebindCallback = null;
                callback?.Invoke(GetKeybind(cancelledAbility)); // report the unchanged key so the UI can restore its label
                return;
            }

            foreach (var control in keyboard.allKeys)
            {
                if (control == null || !control.wasPressedThisFrame)
                    continue;

                Key pressedKey = control.keyCode;
                var ability = _awaitingRebindFor.Value;

                _keybinds[ability] = pressedKey;
                SettingsSave.Instance?.SetPassPracticeKeybind(ability, pressedKey);

                var callback = _rebindCallback;
                _awaitingRebindFor = null;
                _rebindCallback = null;
                callback?.Invoke(pressedKey);

                Debug.Log($"[TinyBarnMHL] PassPractice: '{GetAbilityDisplayName(ability)}' rebound to {pressedKey}.");
                return;
            }
        }

        // ── Warmup gating ─────────────────────────────────────────────────
        private static bool IsWarmupAllowed()
        {
            if (GamePhaseTracker.HasKnownPhase)
                return GamePhaseTracker.IsWarmup;

            return CountPucks() > 1;
        }

        private static int CountPucks()
        {
            Rigidbody[] bodies = UnityEngine.Object.FindObjectsByType<Rigidbody>();
            int count = 0;
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] != null && bodies[i].gameObject.name.IndexOf("puck", StringComparison.OrdinalIgnoreCase) >= 0)
                    count++;
            }
            return count;
        }

        // ── Ability dispatch ─────────────────────────────────────────────
        private void TriggerAbility(PassPracticeAbility ability)
        {
            if (!IsWarmupAllowed())
                return; // re-checked defensively — Update() already gates this, but abilities are also called from just one place, so keep it cheap and simple

            if (Time.unscaledTime < _localNextPassTime)
                return;

            _localNextPassTime = Time.unscaledTime + PassCooldownSeconds;

            var networkManager = NetworkManager.Singleton;
            if (networkManager == null || networkManager.CustomMessagingManager == null)
            {
                Debug.LogWarning("[TinyBarnMHL] PassPractice: networking is not ready — ability ignored.");
                return;
            }

            if (networkManager.IsServer)
            {
                ExecuteServerAbility(MHLGameApi.Players?.GetLocalPlayer(), ability);
                return;
            }

            bool isCustomPass = IsCustomPass(ability);
            using (var writer = new FastBufferWriter(isCustomPass ? 33 : 1, Allocator.Temp))
            {
                writer.WriteValueSafe((byte)ability);
                if (isCustomPass)
                    WriteCustomPassSettings(writer, ability);
                networkManager.CustomMessagingManager.SendNamedMessage(
                    PassRequestMessage, NetworkManager.ServerClientId, writer, NetworkDelivery.ReliableSequenced);
            }
        }

        private void OnPassRequestMessage(ulong senderClientId, FastBufferReader reader)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer)
                return;

            try
            {
                reader.ReadValueSafe(out byte abilityValue);
                if (abilityValue > (byte)PassPracticeAbility.CustomPass3)
                    return;

                var ability = (PassPracticeAbility)abilityValue;
                CustomPassRequestSettings requestSettings = null;
                if (IsCustomPass(ability))
                {
                    requestSettings = ReadCustomPassSettings(reader);
                    if (requestSettings == null)
                    {
                        Debug.LogWarning("[TinyBarnStubby] PassPractice: rejected custom pass request with invalid settings.");
                        return;
                    }
                }

                ExecuteServerAbility(
                    MHLGameApi.Players?.GetPlayerByClientId(senderClientId),
                    ability,
                    requestSettings);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnMHL] PassPractice: couldn't read pass request: " + ex.Message);
            }
        }

        private static bool IsCustomPass(PassPracticeAbility ability)
        {
            return ability == PassPracticeAbility.CustomPass1
                || ability == PassPracticeAbility.CustomPass2
                || ability == PassPracticeAbility.CustomPass3;
        }

        private void WriteCustomPassSettings(FastBufferWriter writer, PassPracticeAbility ability)
        {
            var settings = GetCustomSettings(ability);
            writer.WriteValueSafe(settings.Distance);
            writer.WriteValueSafe(settings.Power);
            writer.WriteValueSafe(settings.RandomDirectionRange);
            writer.WriteValueSafe(settings.Height);
            writer.WriteValueSafe(settings.SpawnHeight);
            writer.WriteValueSafe(settings.SpawnDirection);
            writer.WriteValueSafe(settings.LeadDistance);
            writer.WriteValueSafe(GetSpinForce(ability));
        }

        private static CustomPassRequestSettings ReadCustomPassSettings(FastBufferReader reader)
        {
            reader.ReadValueSafe(out float distance);
            reader.ReadValueSafe(out float power);
            reader.ReadValueSafe(out float randomDirectionRange);
            reader.ReadValueSafe(out float height);
            reader.ReadValueSafe(out float spawnHeight);
            reader.ReadValueSafe(out float spawnDirection);
            reader.ReadValueSafe(out float leadDistance);
            reader.ReadValueSafe(out float spinForce);

            if (!IsFinite(distance) || !IsFinite(power) || !IsFinite(randomDirectionRange)
                || !IsFinite(height) || !IsFinite(spawnHeight) || !IsFinite(spawnDirection)
                || !IsFinite(leadDistance) || !IsFinite(spinForce))
                return null;

            return new CustomPassRequestSettings
            {
                PassSettings = new CustomPassSettings
                {
                    Distance = distance,
                    Power = Mathf.Min(power, MaxCustomPassPower),
                    RandomDirectionRange = Mathf.Min(randomDirectionRange, MaxCustomPassDirectionDegrees),
                    Height = Mathf.Min(height, MaxCustomPassValue),
                    SpawnHeight = Mathf.Min(spawnHeight, MaxCustomPassValue),
                    SpawnDirection = Mathf.Min(spawnDirection, MaxCustomPassDirectionDegrees),
                    LeadDistance = Mathf.Min(leadDistance, MaxCustomPassValue)
                },
                SpinForce = Mathf.Min(spinForce, MaxCustomPassValue)
            };
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private void ExecuteServerAbility(
            Player player,
            PassPracticeAbility ability,
            CustomPassRequestSettings requestSettings = null)
        {
            if (!IsWarmupAllowed() || player == null || player.PlayerBody == null)
                return;

            ulong clientId = player.OwnerClientId;
            if (_serverNextPassTime.TryGetValue(clientId, out float nextPassTime)
                && Time.unscaledTime < nextPassTime)
                return;

            _serverNextPassTime[clientId] = Time.unscaledTime + PassCooldownSeconds;

            Puck puck = EnsureServerPuck(player);
            Rigidbody playerBody = player.PlayerBody.GetComponent<Rigidbody>()
                ?? player.PlayerBody.GetComponentInChildren<Rigidbody>();
            if (puck == null || puck.Rigidbody == null || playerBody == null)
                return;

            switch (ability)
            {
                case PassPracticeAbility.GroundPassFront:
                    FirePuck(playerBody, puck, spawnInFront: true, GetPowerMultiplier(ability), GetRandomnessMultiplier(ability));
                    break;
                case PassPracticeAbility.GroundPassBack:
                    FirePuck(playerBody, puck, spawnInFront: false, GetPowerMultiplier(ability), GetRandomnessMultiplier(ability));
                    break;
                case PassPracticeAbility.HighPassFront:
                    AirPass(playerBody, puck, fromFront: true, toleranceDegrees: 180f, forceMultiplier: 0.65f,
                        powerMultiplier: GetPowerMultiplier(ability), heightMultiplier: GetHeightMultiplier(ability),
                        randomnessMultiplier: GetRandomnessMultiplier(ability));
                    break;
                case PassPracticeAbility.HighPassBack:
                    AirPass(playerBody, puck, fromFront: false, toleranceDegrees: 100f, forceMultiplier: 1f,
                        powerMultiplier: GetPowerMultiplier(ability), heightMultiplier: GetHeightMultiplier(ability),
                        randomnessMultiplier: GetRandomnessMultiplier(ability));
                    break;
                case PassPracticeAbility.CustomPass1:
                case PassPracticeAbility.CustomPass2:
                case PassPracticeAbility.CustomPass3:
                    CustomPass(playerBody, puck, ability, requestSettings?.PassSettings);
                    break;
            }

            StartCoroutine(ApplyDelayedSpin(puck, ability, requestSettings?.SpinForce));
            SetReplayCameraTarget(puck.Rigidbody);
        }

        private System.Collections.IEnumerator ApplyDelayedSpin(Puck puck, PassPracticeAbility ability, float? spinForceOverride)
        {
            yield return new WaitForSeconds(0.1f);

            if (puck == null || puck.Rigidbody == null || NetworkManager.Singleton == null
                || !NetworkManager.Singleton.IsServer)
                yield break;

            if (!PrepareServerPuck(puck, out Rigidbody puckBody))
                yield break;

            float spinForce = spinForceOverride ?? GetSpinForce(ability);
            if (ability == PassPracticeAbility.CustomPass1
                || ability == PassPracticeAbility.CustomPass2
                || ability == PassPracticeAbility.CustomPass3)
            {
                spinForce *= CustomSpinForceScale;
            }
            float randomness = GetRandomnessMultiplier(ability);
            Vector3 spin = new Vector3(
                RandomizedRange(-2f, 2f, randomness),
                RandomizedRange(-5f, 5f, randomness),
                RandomizedRange(-2f, 2f, randomness)
            );

            puckBody.AddTorque(spin * spinForce, ForceMode.Impulse);
        }

        private Puck EnsureServerPuck(Player player)
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer || player == null)
                return null;

            ulong clientId = player.OwnerClientId;
            if (_serverPucks.TryGetValue(clientId, out Puck existing) && existing != null)
                return existing;

            PuckManager puckManager = MHLGameApi.Find<PuckManager>();
            if (puckManager == null)
                return null;

            Vector3 spawnPosition = player.PlayerBody.transform.position;
            Puck puck = null;
            EventManager.Trigger(new PuckSpawnRequested(
                spawnPosition,
                Quaternion.identity,
                false,
                spawnedPuck => puck = spawnedPuck));
            if (puck == null)
                return null;

            if (puck.Rigidbody != null)
            {
                puck.Rigidbody.linearVelocity = Vector3.zero;
                puck.Rigidbody.angularVelocity = Vector3.zero;
            }

            _serverPucks[clientId] = puck;
            return puck;
        }

        private static bool TryGetLocalPlayerRigidbody(out Rigidbody playerRigidbody)
        {
            playerRigidbody = null;

            var players = MHLGameApi.Players?.GetPlayers();
            if (players == null) return false;

            foreach (var player in players)
            {
                if (player == null || player.PlayerBody == null) continue;
                if (!player.PlayerBody.IsOwner) continue; // same pattern as ModMenuHub.IsLocalPlayerOnIce()

                playerRigidbody = player.PlayerBody.GetComponent<Rigidbody>()
                    ?? player.PlayerBody.GetComponentInChildren<Rigidbody>(); // fallback in case the Rigidbody lives on a child rather than PlayerBody itself
                return playerRigidbody != null;
            }

            return false;
        }

        private static Rigidbody FindPuckRigidbody()
        {
            Rigidbody[] bodies = UnityEngine.Object.FindObjectsByType<Rigidbody>();
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] != null && bodies[i].gameObject.name.IndexOf("puck", StringComparison.OrdinalIgnoreCase) >= 0)
                    return bodies[i];
            }
            return null;
        }

        private static void SetReplayCameraTarget(Rigidbody puckBody)
        {
            ReplayCamera replayCamera = CameraManager.GetActiveCamera() as ReplayCamera;
            if (replayCamera == null)
                return;

            replayCamera.Target = puckBody.transform;
        }

        // ══════════════════════════════════════════════════════════════
        //  Below this line: ported verbatim from the reference file's
        //  PuckAttackBehaviour.FirePuck / AirPass / ClampToRink. Every
        //  numeric constant is unchanged — only the puckBody/playerBody
        //  fields became parameters.
        // ══════════════════════════════════════════════════════════════

        private static Vector3 ClampToRink(Vector3 pos)
        {
            const float minX = -25f, maxX = 25f, minZ = -50f, maxZ = 50f;
            pos.x = Mathf.Clamp(pos.x, minX, maxX);
            pos.z = Mathf.Clamp(pos.z, minZ, maxZ);
            return pos;
        }

        private static float RandomizedRange(float min, float max, float randomnessMultiplier)
        {
            float midpoint = (min + max) * 0.5f;
            float halfRange = (max - min) * 0.5f * randomnessMultiplier;
            return UnityEngine.Random.Range(midpoint - halfRange, midpoint + halfRange);
        }

        private static void FirePuck(Rigidbody playerBody, Puck puck, bool spawnInFront, float powerMultiplier,
            float randomnessMultiplier)
        {
            if (!PrepareServerPuck(puck, out Rigidbody puckBody))
                return;

            Vector3 playerForward = playerBody.transform.forward;
            playerForward.y = 0f;
            playerForward.Normalize();

            float randomAngle = RandomizedRange(-90f, 90f, randomnessMultiplier);
            if (!spawnInFront)
                randomAngle += 180f;

            Quaternion rotation = Quaternion.Euler(0f, randomAngle, 0f);
            Vector3 direction = rotation * playerForward;

            float distance = 10f;
            Vector3 spawnPos = playerBody.position + direction * distance;
            spawnPos = ClampToRink(spawnPos);
            spawnPos.y += 0.2f;

            puckBody.position = spawnPos;

            float playerSpeed = playerBody.linearVelocity.magnitude;

            float predictionTime = 0.8f + (playerSpeed * 0.22f);
            predictionTime = Mathf.Clamp(predictionTime, 0.65f, 1.1f);

            float forwardSpeed = Vector3.Dot(playerBody.linearVelocity, playerBody.transform.forward);
            Vector3 forwardVelocity = playerBody.transform.forward * forwardSpeed;

            Vector3 leadOffset = forwardVelocity * predictionTime;

            float minLeadDistance = 2.5f;
            float maxLeadDistance = 6.5f;

            float leadMagnitude = Mathf.Clamp(leadOffset.magnitude, minLeadDistance, maxLeadDistance);
            leadOffset = playerBody.transform.forward * leadMagnitude;

            Vector3 predictedPosition = playerBody.position + leadOffset;

            Vector3 finalDirection = (predictedPosition - spawnPos).normalized;
            finalDirection.y = 0f; // ensure ground only

            puckBody.linearVelocity = Vector3.zero;
            puckBody.angularVelocity = Vector3.zero;

            float force = RandomizedRange(5f, 7.5f, randomnessMultiplier) * powerMultiplier;
            puckBody.AddForce(finalDirection * force, ForceMode.Impulse);

            Debug.Log("[TinyBarnMHL] PassPractice: FirePuck spawnInFront=" + spawnInFront);
        }

        private static void AirPass(Rigidbody playerBody, Puck puck, bool fromFront, float toleranceDegrees, float forceMultiplier,
            float powerMultiplier, float heightMultiplier, float randomnessMultiplier)
        {
            if (!PrepareServerPuck(puck, out Rigidbody puckBody))
                return;

            Vector3 playerForward = playerBody.transform.forward;
            playerForward.y = 0f;
            playerForward.Normalize();

            float halfTolerance = toleranceDegrees / 2f;
            float randomAngle = RandomizedRange(-halfTolerance, halfTolerance, randomnessMultiplier);

            if (!fromFront)
                randomAngle += 180f;
            else
                randomAngle += RandomizedRange(-20f, 20f, randomnessMultiplier);

            Quaternion rotation = Quaternion.Euler(0f, randomAngle, 0f);
            Vector3 direction = rotation * playerForward;

            // Forward force (4–8)
            float forwardForce = RandomizedRange(4f, 8f, randomnessMultiplier);

            float playerSpeed = playerBody.linearVelocity.magnitude;

            float liftForce;

            if (fromFront)
            {
                liftForce = RandomizedRange(2f, 4f, randomnessMultiplier);

                float normalized = Mathf.InverseLerp(4f, 8f, forwardForce);
                float dynamicMinLift = Mathf.Lerp(2f, 1f, normalized);

                liftForce = Mathf.Max(liftForce, dynamicMinLift);
            }
            else
            {
                liftForce = RandomizedRange(3f, 4f, randomnessMultiplier);
            }

            liftForce *= heightMultiplier;

            // Backpass speed boost (unchanged)
            if (!fromFront)
                forwardForce += playerSpeed * 0.3f;

            forwardForce *= forceMultiplier;
            forwardForce *= powerMultiplier;

            // Forward spawn distance scaling (front only)
            float spawnDistance = 10f;

            if (fromFront)
            {
                float normalizedForward = Mathf.InverseLerp(4f, 8f, forwardForce);
                float normalizedLift = Mathf.InverseLerp(1f, 3f, liftForce);

                float combined = (normalizedForward + normalizedLift) * 0.2f;

                spawnDistance = Mathf.Lerp(1f, 16f, combined);
            }

            // Separate forward and sideways components
            Vector3 forwardComponent;

            if (fromFront)
                forwardComponent = playerForward * spawnDistance;   // front pass
            else
                forwardComponent = -playerForward * spawnDistance;  // back pass

            Vector3 sideDirection = Vector3.ProjectOnPlane(direction, playerForward).normalized;
            Vector3 sideComponent = sideDirection * 10f;

            Vector3 spawnPos = playerBody.position + forwardComponent + sideComponent;

            // first clamp
            spawnPos = ClampToRink(spawnPos);

            // Add forward-only speed bonus
            if (fromFront)
            {
                float speedBonus = playerSpeed * 0.75f;
                spawnPos += playerForward * speedBonus;
            }

            // set height
            spawnPos.y = 0.2f;

            // final clamp
            spawnPos = ClampToRink(spawnPos);

            puckBody.position = spawnPos;

            // same prediction logic as FirePuck
            float predictionTime = 0.8f + (playerSpeed * 0.22f);
            predictionTime = Mathf.Clamp(predictionTime, 0.65f, 1.1f);

            float forwardSpeed = Vector3.Dot(playerBody.linearVelocity, playerForward);
            Vector3 forwardVelocity = playerForward * forwardSpeed;

            Vector3 leadOffset = forwardVelocity * predictionTime;

            float minLeadDistance = 1f;
            float maxLeadDistance = 6f;

            float leadMagnitude = Mathf.Clamp(leadOffset.magnitude, minLeadDistance, maxLeadDistance);
            leadOffset = playerForward * leadMagnitude;

            Vector3 predictedPosition = playerBody.position + leadOffset;

            // extra lead for air passes
            float extraLead = 1.75f + playerBody.linearVelocity.magnitude * 0.25f;

            predictedPosition += playerForward * extraLead;

            // horizontal direction only
            Vector3 flatTarget = predictedPosition;
            flatTarget.y = spawnPos.y;

            Vector3 flatDirection = (flatTarget - spawnPos).normalized;

            puckBody.linearVelocity = Vector3.zero;
            puckBody.angularVelocity = Vector3.zero;

            Vector3 finalForce = flatDirection * forwardForce + Vector3.up * liftForce;

            // random starting rotation
            puckBody.rotation = UnityEngine.Random.rotation;

            puckBody.AddForce(finalForce, ForceMode.Impulse);

            Debug.Log("[TinyBarnMHL] PassPractice: AirPass fromFront=" + fromFront);
        }

        private void CustomPass(
            Rigidbody playerBody,
            Puck puck,
            PassPracticeAbility ability,
            CustomPassSettings settingsOverride)
        {
            if (!PrepareServerPuck(puck, out Rigidbody puckBody))
                return;

            CustomPassSettings settings = settingsOverride ?? GetCustomSettings(ability);

            Vector3 playerForward = playerBody.transform.forward;
            playerForward.y = 0f;
            playerForward.Normalize();

            float randomOffset = RandomizedRange(-settings.RandomDirectionRange, settings.RandomDirectionRange, 1f);
            float angle = settings.SpawnDirection + randomOffset;
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * playerForward;

            Vector3 spawnPos = playerBody.position + direction * settings.Distance;
            spawnPos.y = settings.SpawnHeight;

            Vector3 target = playerBody.position + playerForward * settings.LeadDistance;
            target.y = spawnPos.y;
            Vector3 finalDirection = (target - spawnPos).normalized;

            puckBody.position = spawnPos;
            puckBody.linearVelocity = Vector3.zero;
            puckBody.angularVelocity = Vector3.zero;
            puckBody.AddForce(finalDirection * settings.Power + Vector3.up * settings.Height, ForceMode.Impulse);

            Debug.Log("[TinyBarnMHL] PassPractice: " + GetAbilityDisplayName(ability));
        }

        private static bool PrepareServerPuck(Puck puck, out Rigidbody puckBody)
        {
            puckBody = puck != null ? puck.Rigidbody : null;
            if (puckBody == null)
                return false;

            // Open World releases the marker added by DartBoardSticker here.
            // Reflection keeps that optional mod separate from this mod's
            // compile-time dependencies.
            Component stuckMarker = puck.GetComponent("StuckPuckMarker") as Component;
            if (stuckMarker != null)
            {
                MethodInfo release = stuckMarker.GetType().GetMethod("Release",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                release?.Invoke(stuckMarker, null);
            }

            if (puckBody.isKinematic)
                puckBody.isKinematic = false;
            if (puckBody.transform.parent != null)
                puckBody.transform.SetParent(null, true);

            return true;
        }

    }
}
