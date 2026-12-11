using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace TinyBarnMHL
{
    [HarmonyPatch(typeof(UIMinimap), "Update")]
    internal static class MinimapBoundsFix
    {
        private const float WidthScale = 1.21f;
        private const float HeightScale = 1.26f;
        private const float Epsilon = 0.5f;

        private static readonly Dictionary<UIMinimap, Bounds> OriginalBounds = new Dictionary<UIMinimap, Bounds>();

        private static void Postfix(UIMinimap __instance)
        {
            if (__instance == null)
            {
                return;
            }

            if (!IsCircleRinkActive())
            {
                Bounds original;
                if (OriginalBounds.TryGetValue(__instance, out original))
                {
                    __instance.Bounds = original;
                    OriginalBounds.Remove(__instance);
                    Debug.Log("[TinyBarnStubby] Circle minimap bounds restored.");
                }
                return;
            }

            Bounds originalBounds;
            if (!OriginalBounds.TryGetValue(__instance, out originalBounds))
            {
                originalBounds = __instance.Bounds;
                OriginalBounds[__instance] = originalBounds;
            }

            Vector3 size = originalBounds.size;
            size.x *= WidthScale;
            size.z *= HeightScale;

            Vector3 center = originalBounds.center;
            center.x *= WidthScale;
            center.z *= HeightScale;
            Bounds widened = new Bounds(center, size);

            Bounds current = __instance.Bounds;
            if (Mathf.Abs(current.center.x - widened.center.x) < Epsilon
                && Mathf.Abs(current.center.y - widened.center.y) < Epsilon
                && Mathf.Abs(current.center.z - widened.center.z) < Epsilon
                && Mathf.Abs(current.size.x - widened.size.x) < Epsilon
                && Mathf.Abs(current.size.y - widened.size.y) < Epsilon
                && Mathf.Abs(current.size.z - widened.size.z) < Epsilon)
            {
                return;
            }

            __instance.Bounds = widened;

            Debug.Log(string.Format(
                "[TinyBarnStubby] Circle minimap bounds widened: {0} -> {1}.",
                originalBounds.size, widened.size));
        }

        // Was a full-scene FindObjectsByType<Transform> scan run from a Harmony
        // postfix on UIMinimap.Update — i.e. every single frame. That's the
        // single biggest cost in the whole mod once scenery is loaded (scenery
        // inflates the number of Transforms in that scan by thousands). Reads
        // the cached RinkContext instead; RinkSpawnBehaviour keeps it current.
        private static bool IsCircleRinkActive()
        {
            return RinkContext.HasActiveRink
                && string.Equals(RinkContext.ActiveRinkName, "CircleRink", System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
