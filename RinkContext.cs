// RinkContext.cs — single cached source of truth for "which rink is currently
// spawned, and what's its root Transform/name".
//
// ── Why this exists ──────────────────────────────────────────────────────
// Before this, MinimapBoundsFix, MinimapWidthFix, GoalBackOffsetController,
// CircleRinkArenaScaleController, RinkBoundsEnforcer (GoalieSpawnOfset.cs)
// and UIPositionSelectWorldToScreenPatch each independently answered "which
// rink is spawned right now?" by running their own
// FindObjectsByType<Transform>(...) over the ENTIRE active scene — most of
// them every frame or every 0.25–1.5s, one of them (MinimapBoundsFix) on
// EVERY frame via a Harmony postfix, and one (RinkBoundsEnforcer) once per
// player per tick. With scenery loaded that's thousands of Transforms per
// call, and every call allocates a fresh managed array. That churn — not
// scenery management itself — is what was causing the stutter/frame drop
// reported alongside scenery being active: scenery inflates the cost of
// every one of these unrelated full-scene scans running on top of it.
//
// RinkSpawnBehaviour already knows exactly which rink is spawned — it just
// never told anyone. This class is that single announcement point: set once
// in SpawnSmallRink when a rink finishes spawning, cleared if a rink is torn
// down with nothing to replace it, read (never scanned) by everyone else.
//
// Deliberately dumb: no polling, no Update(), no FindObjectsByType calls of
// its own. Just a cached value, refreshed at the one place rinks actually
// get created.
using UnityEngine;

namespace TinyBarnMHL
{
    public static class RinkContext
    {
        /// <summary>
        /// Root GameObject name of the currently spawned rink (e.g.
        /// "Smallrink", "sqaurerink", "CircleRink", or a custom external
        /// name), or null if no rink is currently spawned.
        /// </summary>
        public static string ActiveRinkName { get; private set; }

        /// <summary>
        /// Root Transform of the currently spawned rink, or null. Unity's
        /// fake-null applies here same as anywhere else — always check
        /// ActiveRoot == null (not ReferenceEquals) before using it.
        /// </summary>
        public static Transform ActiveRoot { get; private set; }

        public static bool HasActiveRink => ActiveRoot != null;

        /// <summary>Called by RinkSpawnBehaviour once a rink has finished spawning.</summary>
        public static void SetActiveRink(string rinkName, Transform root)
        {
            ActiveRinkName = rinkName;
            ActiveRoot = root;
        }

        /// <summary>Called when a rink is torn down with no immediate replacement.</summary>
        public static void ClearActiveRink()
        {
            ActiveRinkName = null;
            ActiveRoot = null;
        }
    }
}
