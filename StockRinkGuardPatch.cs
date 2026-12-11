using System;
using HarmonyLib;
using UnityEngine;

namespace TinyBarnMHL
{
    // ── Fix for the CompetitiveAdjustments incompatibility ──────────────────────
    //
    // RinkSpawnBehaviour.ShouldRemoveBaseArenaObject() decides whether a GameObject
    // is "leftover stock rink debris" using only its Unity layer (Boards/Ice) and
    // name substrings ("barrier", "glass", "ice", "board", "frame", "border", etc).
    // That heuristic can't tell the game's real stock arena apart from another
    // mod's own replacement geometry — so when CompetitiveAdjustments spawns its
    // repositioned goal/arena visuals, they get matched by name/layer and are
    // deleted by DeleteBaseRinkObjects() (and by the watchdog's
    // DetectBaseRinkObjectsPresent(), which then respawns SmallRink at its fixed
    // default position). The goal's Collider is untouched by any of this, so
    // scoring/collisions keep working at the new position while the visuals snap
    // back to default.
    //
    // Fix: gate the whole check on whether the object actually descends from the
    // game's real stock-arena root. Your own log showed the genuine stock goals
    // reporting parent='Level Default' — so anything NOT nested under a
    // "Level Default" ancestor is, by definition, not part of the game's stock
    // arena, and must have been placed there by another mod. We skip those
    // entirely rather than guessing by name.
    [HarmonyPatch(typeof(RinkSpawnBehaviour), "ShouldRemoveBaseArenaObject")]
    public static class RinkSpawnBehaviour_ShouldRemoveBaseArenaObject_StockRootGuard_Patch
    {
        private const string StockRinkRootName = "Level Default";

        static bool Prefix(GameObject go, int boardsLayer, int iceLayer, ref bool __result)
        {
            if (go == null)
            {
                __result = false;
                return false; // skip original — nothing to check
            }

            if (!IsDescendantOfStockRoot(go))
            {
                // Not part of the game's real stock arena hierarchy — most likely
                // geometry placed by a different mod (e.g. CompetitiveAdjustments'
                // repositioned goal/arena bundle). Never treat this as stock rink
                // debris, so our watchdog/delete pass leaves it alone.
                __result = false;
                return false; // skip original name/layer heuristics entirely
            }

            return true; // genuinely under the stock arena root — let the original run
        }

        private static bool IsDescendantOfStockRoot(GameObject go)
        {
            Transform t = go.transform;
            while (t != null)
            {
                if (t.name.Equals(StockRinkRootName, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                t = t.parent;
            }
            return false;
        }
    }

    // The diagnostic postfix that used to live here (logging every time the
    // watchdog detected stock-rink debris) has been removed — it was purely
    // informational and the stock-root guard above already confirmed fixed.
    // Kept only as a comment so it's easy to find in history if ever needed
    // again: it hooked RinkSpawnBehaviour.DetectBaseRinkObjectsPresent via
    // Postfix(bool __result) and logged when __result was true.
}
