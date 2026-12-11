using System;
using System.Collections.Generic;
using UnityEngine;

namespace TinyBarnMHL
{
    /// <summary>
    /// Disables every collider belonging to the game's stock arena while the
    /// replacement rink is active. The replacement rink is spawned outside
    /// the stock "Level Default" hierarchy, so its colliders are preserved.
    /// </summary>
    public class BaseRinkCollisionRemoval : MonoBehaviour
    {
        private const float CheckIntervalSeconds = 0.25f;
        private const string StockRinkRootName = "Level Default";

        private readonly HashSet<EntityId> disabledColliderIds = new HashSet<EntityId>();
        private readonly List<Collider> disabledColliders = new List<Collider>();
        private float nextCheckTime;

        private void OnEnable()
        {
            nextCheckTime = 0f;
            DisableStockRinkCollisions();
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheckTime)
                return;

            nextCheckTime = Time.unscaledTime + CheckIntervalSeconds;
            DisableStockRinkCollisions();
        }

        private void OnDisable()
        {
            RestoreDisabledCollisions();
        }

        private void DisableStockRinkCollisions()
        {
            Transform stockRoot = FindStockRinkRoot();
            if (stockRoot == null)
                return;

            Collider[] colliders = stockRoot.GetComponentsInChildren<Collider>(true);
            int newlyDisabled = 0;
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (collider == null || !collider.enabled)
                    continue;
                if (IsGoalOrFrameCollider(collider))
                    continue;

                EntityId instanceId = collider.GetEntityId();
                if (!disabledColliderIds.Add(instanceId))
                    continue;

                collider.enabled = false;
                disabledColliders.Add(collider);
                newlyDisabled++;
            }

            if (newlyDisabled > 0)
            {
                Debug.Log("[TinyBarnMHL] Disabled " + newlyDisabled
                    + " collider(s) from the stock rink.");
            }
        }

        private static bool IsGoalOrFrameCollider(Collider collider)
        {
            for (Transform transform = collider.transform; transform != null; transform = transform.parent)
            {
                string name = transform.name ?? string.Empty;
                if (name.IndexOf("Goal", StringComparison.OrdinalIgnoreCase) >= 0
                    || name.IndexOf("Frame", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private void RestoreDisabledCollisions()
        {
            int restored = 0;
            for (int i = 0; i < disabledColliders.Count; i++)
            {
                Collider collider = disabledColliders[i];
                if (collider == null)
                    continue;

                collider.enabled = true;
                restored++;
            }

            disabledColliders.Clear();
            disabledColliderIds.Clear();

            if (restored > 0)
                Debug.Log("[TinyBarnMHL] Restored " + restored + " stock rink collider(s).");
        }

        private static Transform FindStockRinkRoot()
        {
            Transform[] transforms = FindObjectsByType<Transform>();
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform transform = transforms[i];
                if (transform != null
                    && string.Equals(transform.name, StockRinkRootName, StringComparison.OrdinalIgnoreCase))
                {
                    return transform;
                }
            }

            return null;
        }
    }
}