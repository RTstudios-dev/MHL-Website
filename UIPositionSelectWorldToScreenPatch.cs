using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;

namespace TinyBarnMHL
{
    // Correct fix: patch the UI projection method itself, not the world positions.
    // The game reads the world position and then calls WorldToScreenPoint -> ScreenToPanel.
    // We only override the final panel placement so the buttons follow the camera correctly.
    [HarmonyPatch(typeof(UIPositionSelect), "PositionWorldToScreen")]
    public static class UIPositionSelectWorldToScreenPatch
    {
        [HarmonyPrefix]
        static bool Prefix(UIPositionSelect __instance, VisualElement positionVisualElement, PlayerPosition playerPosition)
        {
            if (__instance == null || positionVisualElement == null || playerPosition == null)
                return true;

            try
            {
                var root = MHLGameApi.Find<UIManager>()?.RootVisualElement;
                if (root == null || root.panel == null)
                    return true;

                Camera camera = Camera.main;
                if (camera == null)
                {
                    positionVisualElement.style.visibility = Visibility.Hidden;
                    return false;
                }

                Vector3 world = playerPosition.transform.position;
                world = ApplySelectionCameraCompensation(camera, playerPosition, world);

                Vector3 screen = camera.WorldToScreenPoint(world);
                screen.y = Screen.height - screen.y;

                if (screen.z < 0f)
                {
                    positionVisualElement.style.visibility = Visibility.Hidden;
                    return false;
                }

                Vector2 panelPosition = RuntimePanelUtils.ScreenToPanel(root.panel, screen);

                positionVisualElement.style.visibility = Visibility.Visible;
                positionVisualElement.style.left = panelPosition.x;
                positionVisualElement.style.top = panelPosition.y;

                return false;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[TinyBarnMHL] UIPositionSelect prefix patch failed: " + ex.Message);
                return true;
            }
        }

        private static Vector3 ApplySelectionCameraCompensation(Camera camera, PlayerPosition playerPosition, Vector3 world)
        {
            // This compensates for the fact that moving the selection camera forward changes the
            // world-to-screen projection. We do not mutate the PlayerPosition world object itself.
            string key = $"{playerPosition.Team}_{playerPosition.Name}";

            float rinkForwardBoost = GetSquareRinkForwardBoost();
            float extraForwardOffset = 5f + rinkForwardBoost;

            if (string.Equals(key, "Blue_G", StringComparison.OrdinalIgnoreCase)
                || string.Equals(key, "Red_G", StringComparison.OrdinalIgnoreCase))
            {
                extraForwardOffset += 12f;
            }
            else if (string.Equals(key, "Blue_C", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(key, "Red_C", StringComparison.OrdinalIgnoreCase))
            {
                extraForwardOffset += 6f;
            }

            if (extraForwardOffset > 0f)
            {
                Vector3 forward = camera.transform.forward;
                if (forward.sqrMagnitude > 0.0001f)
                {
                    world += forward.normalized * extraForwardOffset;
                }
            }

            return world;
        }

        // Reads the cached RinkContext instead of a full-scene
        // FindObjectsByType<Transform> scan. This patch runs once per visible
        // position-select button EVERY FRAME the selection screen is up (it's
        // the prefix for UIPositionSelect.PositionWorldToScreen), so this scan
        // used to run dozens of times a second right when the game was already
        // loading a rink and scenery.
        private static float GetSquareRinkForwardBoost()
        {
            if (RinkContext.HasActiveRink
                && string.Equals(RinkContext.ActiveRinkName, "SqaureRink", StringComparison.OrdinalIgnoreCase))
            {
                return 18f;
            }

            return 0f;
        }
    }
}
