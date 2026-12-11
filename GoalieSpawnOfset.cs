using System.Collections.Generic;
using UnityEngine;

namespace TinyBarnMHL
{
    public class RinkBoundsEnforcer : MonoBehaviour
    {
        private const float GoalSpawnDistance = 10f;
        private const float CheckIntervalSeconds = 0.25f;

        private const string SmallRinkName = "Smallrink";
        private const string SquareRinkName = "SqaureRink";
        private const string CircleRinkName = "CircleRInk";

        // FIX: the out-of-bounds trigger distance and the teleport-back-to distance
        // used to be two separate lookups (a single shared 30f trigger for every
        // rink, plus a per-rink clamp target). On the circle rink — the one variant
        // that's actually wider than stock — a player could be legitimately on the
        // ice past the old shared 30f trigger and get repeatedly snapped back to
        // 25f, well short of the real wall. Every rink now carries its own matched
        // (trigger, clamp) pair so this can't drift apart again; when adding a new
        // rink, add its real half-length here rather than reusing another rink's
        // numbers.
        private static readonly Dictionary<string, (float trigger, float clamp)> RinkBounds =
            new Dictionary<string, (float trigger, float clamp)>(System.StringComparer.OrdinalIgnoreCase)
        {
            { SmallRinkName, (37f, 27.5f) },
            { SquareRinkName, (25f, 15f) },
            { CircleRinkName, (35f, 26f) }, // matches the widened circle rink Z extent
        };

        private static readonly (float trigger, float clamp) DefaultBounds = RinkBounds[SmallRinkName];

        private readonly HashSet<EntityId> processedPlayerBodies = new HashSet<EntityId>();
        private float nextCheckTime;

        private void Update()
        {
            // Server-authoritative only — teleporting is a server-side action.
            if (Unity.Netcode.NetworkManager.Singleton == null || !Unity.Netcode.NetworkManager.Singleton.IsServer)
                return;

            if (Time.time < nextCheckTime) return;
            nextCheckTime = Time.time + CheckIntervalSeconds;

            CheckSpawnedPlayerBodies();
        }

        private void CheckSpawnedPlayerBodies()
        {
            var pm = MHLGameApi.Players;
            if (pm == null) return;

            var players = pm.GetPlayers();
            if (players == null) return;

            // FIX: this used to be looked up once PER PLAYER inside the loop below,
            // and GetBoundsForActiveRink() used to run a full-scene
            // FindObjectsByType<Transform> scan every time it was called. With N
            // players on the ice that was N scans every 0.25s tick — with scenery
            // loaded (thousands of Transforms per scan) that added up fast. It's
            // the same bounds for every player on a given tick, so look it up once
            // here and pass it down instead.
            var bounds = GetBoundsForActiveRink();

            var activeIds = new HashSet<EntityId>();
            foreach (var player in players)
            {
                if (player == null) continue;
                if (player.PlayerBody == null) continue;

                EntityId bodyId = player.PlayerBody.GetEntityId();
                activeIds.Add(bodyId);

                // Only the FIRST time we see a body do we treat it as a "spawn" for
                // purposes of the goal-proximity check (a goalie legitimately sitting
                // in their own crease should not get teleported every tick).
                // The hard out-of-bounds check, however, always runs — a body should
                // never be able to sit outside the rink no matter what put it there,
                // including third-party mods (e.g. goalie-switching mods) that
                // teleport an already-processed PlayerBody without respawning it.
                bool isNewBody = !processedPlayerBodies.Contains(bodyId);

                TryTeleportPlayerBody(player.PlayerBody, player, bounds, checkGoalProximity: isNewBody);
                processedPlayerBodies.Add(bodyId);
            }

            processedPlayerBodies.RemoveWhere(id => !activeIds.Contains(id));
        }

        private void TryTeleportPlayerBody(PlayerBody body, Player player, (float trigger, float clamp) bounds, bool checkGoalProximity)
        {
            if (body == null || body.transform == null) return;

            var (triggerDistance, clampDistance) = bounds;

            Vector3 pos = body.transform.position;
            bool shouldTeleport = Mathf.Abs(pos.z) > triggerDistance;
            string reason = "outside bounds";

            if (!shouldTeleport && checkGoalProximity)
            {
                var closestGoal = FindClosestGoal(pos, out float nearestDistanceSq);
                if (closestGoal != null && nearestDistanceSq <= GoalSpawnDistance * GoalSpawnDistance)
                {
                    shouldTeleport = true;
                    reason = "spawned too close to a goal";
                }
            }

            if (!shouldTeleport) return;

            Vector3 target = pos;
            target.z = pos.z < 0f ? -clampDistance : clampDistance;

            string username = GetPlayerUsername(player);
            Debug.Log($"[TinyBarnStubby] Teleporting player '{username ?? "unknown"}' from {pos} to {target} because they were {reason}.");
            body.transform.SetPositionAndRotation(target, body.transform.rotation);
        }

        // Reads the cached RinkContext instead of a full-scene
        // FindObjectsByType<Transform> scan. This used to run once PER PLAYER
        // every 0.25s (see CheckSpawnedPlayerBodies) — the single most
        // expensive scan in the mod when several players were on the ice.
        private static (float trigger, float clamp) GetBoundsForActiveRink()
        {
            if (RinkContext.HasActiveRink)
            {
                string name = RinkContext.ActiveRinkName ?? string.Empty;
                if (RinkBounds.TryGetValue(name, out var bounds))
                    return bounds;
            }

            return DefaultBounds;
        }

        private static string GetPlayerUsername(Player player)
        {
            if (player == null) return null;
            try
            {
                return player.Username.ToString();
            }
            catch
            {
                return null;
            }
        }

        private static Goal FindClosestGoal(Vector3 position, out float closestDistanceSq)
        {
            closestDistanceSq = float.MaxValue;
            Goal closestGoal = null;
            foreach (var goal in UnityEngine.Object.FindObjectsByType<Goal>())
            {
                if (goal == null || goal.transform == null) continue;

                float distanceSq = (goal.transform.position - position).sqrMagnitude;
                if (distanceSq < closestDistanceSq)
                {
                    closestDistanceSq = distanceSq;
                    closestGoal = goal;
                }
            }
            return closestGoal;
        }
    }
}