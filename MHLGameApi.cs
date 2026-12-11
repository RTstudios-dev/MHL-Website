using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using Unity.Netcode;
using UnityEngine;

namespace TinyBarnMHL
{
    internal static class MHLGameApi
    {
        private static readonly PropertyInfo MouseRequiredProperty =
            typeof(UIState).GetProperty("IsMouseRequired");
        private const BindingFlags PlayerMemberFlags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        internal static readonly PlayerDirectory Players = new PlayerDirectory();

        internal static GameManager GameManager => Find<GameManager>();
        internal static GameModeManager GameModeManager => Find<GameModeManager>();

        internal static bool IsLivePlay
        {
            get
            {
                var gameManager = GameManager;
                return gameManager != null
                    && gameManager.Phase == GamePhase.Play;
            }
        }

        internal static T Find<T>() where T : UnityEngine.Object
        {
            return UnityEngine.Object.FindAnyObjectByType<T>(FindObjectsInactive.Include);
        }

        internal static void SetMouseRequired(bool required)
        {
            if (MouseRequiredProperty == null || !MouseRequiredProperty.CanWrite)
                throw new MissingMemberException(typeof(UIState).FullName, "IsMouseRequired");

            object state = GlobalStateManager.UIState;
            MouseRequiredProperty.SetValue(state, required, null);
            GlobalStateManager.UIState = (UIState)state;
        }

        internal static object ReadPlayerNetworkValue(Player player, params string[] memberNames)
        {
            if (player == null || memberNames == null)
                return null;

            Type playerType = player.GetType();
            foreach (string memberName in memberNames)
            {
                FieldInfo field = playerType.GetField(memberName, PlayerMemberFlags);
                object value = field != null
                    ? field.GetValue(player)
                    : playerType.GetProperty(memberName, PlayerMemberFlags)?.GetValue(player, null);
                if (value == null)
                    continue;

                PropertyInfo networkValue = value.GetType().GetProperty("Value", PlayerMemberFlags);
                return networkValue != null
                    ? networkValue.GetValue(value, null)
                    : value;
            }

            return null;
        }

        internal static string GetPlayerSteamId(Player player)
        {
            object value = ReadPlayerNetworkValue(player, "steamId", "SteamId");
            return value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        internal static string GetPlayerUsername(Player player)
        {
            if (player == null)
                return string.Empty;

            try
            {
                return player.Username.ToString();
            }
            catch
            {
                return string.Empty;
            }
        }

        internal static bool TryGetPlayerInt(Player player, out int result, params string[] memberNames)
        {
            object value = ReadPlayerNetworkValue(player, memberNames);
            if (value == null)
            {
                result = 0;
                return false;
            }

            result = Convert.ToInt32(value, CultureInfo.InvariantCulture);
            return true;
        }

        internal sealed class PlayerDirectory
        {
            internal List<Player> GetPlayers()
            {
                return new List<Player>(UnityEngine.Object.FindObjectsByType<Player>());
            }

            internal Player GetLocalPlayer()
            {
                NetworkManager networkManager = NetworkManager.Singleton;
                if (networkManager == null)
                    return null;

                foreach (Player player in GetPlayers())
                {
                    if (player != null && player.OwnerClientId == networkManager.LocalClientId)
                        return player;
                }

                return null;
            }

            internal Player GetPlayerByClientId(ulong clientId)
            {
                foreach (Player player in GetPlayers())
                {
                    if (player != null && player.OwnerClientId == clientId)
                        return player;
                }

                return null;
            }

            internal Player GetPlayerBySteamId(string steamId)
            {
                if (string.IsNullOrEmpty(steamId))
                    return null;

                foreach (Player player in GetPlayers())
                {
                    if (player != null && string.Equals(GetPlayerSteamId(player), steamId, StringComparison.Ordinal))
                        return player;
                }

                return null;
            }
        }
    }
}
