using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace TinyBarnMHL
{
    [HarmonyPatch(typeof(MinimapTextureSwapper), "SwapMinimapUiElements")]
    internal static class MinimapWidthFix_UiPatch
    {
        private static void Prefix(ref Texture2D foregroundTexture, ref Texture2D backgroundTexture)
        {
            if (!MinimapWidthFix.IsCircleRinkActive())
            {
                return;
            }

            foregroundTexture = MinimapWidthFix.GetWidened(foregroundTexture);
            backgroundTexture = MinimapWidthFix.GetWidened(backgroundTexture);
        }
    }

    [HarmonyPatch(typeof(MinimapTextureSwapper), "SwapLegacyGameObjects")]
    internal static class MinimapWidthFix_LegacyPatch
    {
        private static void Prefix(ref Texture2D foregroundTexture, ref Texture2D backgroundTexture)
        {
            if (!MinimapWidthFix.IsCircleRinkActive())
            {
                return;
            }

            foregroundTexture = MinimapWidthFix.GetWidened(foregroundTexture);
            backgroundTexture = MinimapWidthFix.GetWidened(backgroundTexture);
        }
    }

    internal static class MinimapWidthFix
    {
        private const float WidthScale = 1.5f;
        private static readonly Dictionary<Texture2D, Texture2D> Cache = new Dictionary<Texture2D, Texture2D>();

        public static Texture2D GetWidened(Texture2D source)
        {
            if (source == null)
            {
                return null;
            }

            Texture2D cached;
            if (Cache.TryGetValue(source, out cached) && cached != null)
            {
                return cached;
            }

            Texture2D widened = StretchTexture(source, WidthScale);
            Cache[source] = widened;
            Debug.Log(string.Format(
                "[TinyBarnStubby] Circle minimap texture widened: {0}x{1} -> {2}x{3}.",
                source.width, source.height, widened.width, widened.height));
            return widened;
        }

        private static Texture2D StretchTexture(Texture2D source, float scale)
        {
            if (source == null || scale <= 0f)
            {
                return source;
            }

            int width = Mathf.Max(1, Mathf.RoundToInt(source.width * scale));
            int height = Mathf.Max(1, Mathf.RoundToInt(source.height * scale));
            Texture2D stretched = new Texture2D(width, height, source.format, false)
            {
                filterMode = source.filterMode,
                wrapMode = source.wrapMode
            };

            RenderTexture renderTexture = RenderTexture.GetTemporary(
                width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            RenderTexture previousActive = RenderTexture.active;
            try
            {
                Graphics.Blit(source, renderTexture);
                RenderTexture.active = renderTexture;
                stretched.ReadPixels(new Rect(0f, 0f, width, height), 0, 0, false);
                stretched.Apply(false, false);
            }
            finally
            {
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(renderTexture);
            }

            return stretched;
        }

        // Reads the cached RinkContext (set once by RinkSpawnBehaviour when a
        // rink finishes spawning) instead of running its own full-scene scan.
        // This patch only fires on an actual texture swap event, so it was
        // never as hot as MinimapBoundsFix's per-frame version, but there's no
        // reason to keep a second scanning implementation of the same check.
        public static bool IsCircleRinkActive()
        {
            return RinkContext.HasActiveRink
                && string.Equals(RinkContext.ActiveRinkName, "CircleRink", System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
