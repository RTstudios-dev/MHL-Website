// SocialLogos.cs — draws the Discord (NA / EU) and Instagram footer icons
// entirely in code (procedural textures), so no PNG assets are needed.
//
// Used by MyModUI for the bottom-left icon row of both the UI menu and the
// join popup:  [Discord NA] [Discord EU] [Instagram]
//
// The Discord glyph is a hand-built approximation of the Discord logo and the
// Instagram glyph is the usual rounded-square/gradient camera icon. If you
// ever want pixel-perfect brand logos, drop PNGs in and swap Make*Texture()
// for Texture2D.LoadImage().

using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UITK = UnityEngine.UIElements;

namespace MyMod.UI
{
    public static class SocialLogos
    {
        public const string InstagramUrl =
            "https://www.instagram.com/mhl__official?stkn=MXRrMWN2cTRlaGQ3Ng==";

        private const int TexSize = 128;

        private const string RtLogoFileName = "RT_Studios Logo.png";      // exact name (with the space)
        private const string RtLogoFileNameAlt = "RT_Studios_Logo.png";   // fallback if renamed with an underscore
        private const string MhlLogoFileName = "MHLlogo.png";
        private static Texture2D _discordTex;
        private static Texture2D _rtLogoTex;
        private static Texture2D _mhlLogoTex;
        private static bool _rtLogoTried;
        private static bool _mhlLogoTried;
        private static Texture2D _instagramTex;

        // PNG logos that sit next to the mod DLL. If one is missing the old
        // procedural drawing is used instead, so nothing breaks.
        private static readonly string[] DiscordLogoFiles = { "discord-logo.png", "discord_logo.png", "Discord Logo.png" };
        private static readonly string[] InstagramLogoFiles = { "Instagram Logo.png", "Instagram_Logo.png", "instagram-logo.png" };
        private static bool _discordPngTried, _instagramPngTried;

        // ── Public builder ─────────────────────────────────────────────
        /// <summary>
        /// Builds the bottom-left icon row: Discord NA, Discord EU, Instagram.
        /// </summary>
        public static UITK.VisualElement CreateIconRow(
            string discordNaUrl, string discordEuUrl, float iconSize = 34f)
        {
            var row = new UITK.VisualElement();
            row.style.flexDirection = UITK.FlexDirection.Row;
            row.style.alignItems = UITK.Align.Center;

            row.Add(MakeIconButton(GetDiscordTexture(), "NA", discordNaUrl, iconSize, 0f));
            row.Add(MakeIconButton(GetDiscordTexture(), "EU", discordEuUrl, iconSize, 8f));
            row.Add(MakeIconButton(GetInstagramTexture(), null, InstagramUrl, iconSize, 8f));
            return row;
        }

        public static UITK.Button CreateDiscordLinkButton(string url, string region)
        {
            return MakeLabeledIconButton(
                GetDiscordTexture(), "DISCORD " + region, url, "Discord " + region);
        }

        public static UITK.Button CreateInstagramLinkButton()
        {
            return MakeLabeledIconButton(
                GetInstagramTexture(), "INSTAGRAM", InstagramUrl, "Instagram");
        }

        public static UITK.Button CreateRtStudiosLinkButton(string url)
        {
            return MakeLabeledIconButton(GetRtLogoTexture(), "RT STUDIOS", url, "RT Studios");
        }

        public static UITK.Button CreateMhlWebsiteButton()
        {
            var button = new UITK.Button(OpenMhlWebsite) { name = "MHL_WebsiteButton" };
            button.tooltip = "Open the MHL website";
            button.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
            button.style.height = 84;
            button.style.flexShrink = 0;
            button.style.flexDirection = UITK.FlexDirection.Row;
            button.style.alignItems = UITK.Align.Center;
            button.style.justifyContent = UITK.Justify.Center;
            button.style.paddingLeft = 18;
            button.style.paddingRight = 18;
            button.style.paddingTop = 8;
            button.style.paddingBottom = 8;
            button.style.marginTop = 12;
            button.style.backgroundColor = new UITK.StyleColor((Color)new Color32(201, 163, 92, 255));
            button.style.color = (Color)new Color32(20, 18, 21, 255);
            button.style.borderTopWidth = 0;
            button.style.borderBottomWidth = 0;
            button.style.borderLeftWidth = 0;
            button.style.borderRightWidth = 0;
            button.style.borderTopLeftRadius = 0;
            button.style.borderTopRightRadius = 0;
            button.style.borderBottomLeftRadius = 0;
            button.style.borderBottomRightRadius = 0;

            var logoTexture = GetMhlLogoTexture();
            if (logoTexture != null)
            {
                var logo = new UITK.VisualElement { name = "MHL_WebsiteLogo" };
                logo.style.width = 56;
                logo.style.height = 56;
                logo.style.flexShrink = 0;
                logo.style.marginRight = 14;
                logo.style.backgroundImage = new UITK.StyleBackground(logoTexture);
                logo.style.backgroundSize = new UITK.StyleBackgroundSize(
                    new UITK.BackgroundSize(UITK.BackgroundSizeType.Contain));
                logo.pickingMode = UITK.PickingMode.Ignore;
                button.Add(logo);
            }

            var text = new UITK.VisualElement();
            text.style.flexDirection = UITK.FlexDirection.Column;
            text.style.alignItems = UITK.Align.FlexStart;
            var title = new UITK.Label("MHL Website");
            title.style.fontSize = 18;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.letterSpacing = 1;
            title.style.color = (Color)new Color32(20, 18, 21, 255);
            title.pickingMode = UITK.PickingMode.Ignore;
            text.Add(title);

            var description = new UITK.Label(
                "Player Stats  |  Sign Up For Season 2  |  Track Your In-Game Stats");
            description.style.fontSize = 11;
            description.style.color = (Color)new Color32(48, 40, 29, 255);
            description.style.whiteSpace = UITK.WhiteSpace.Normal;
            description.pickingMode = UITK.PickingMode.Ignore;
            text.Add(description);
            button.Add(text);

            button.RegisterCallback<UITK.PointerEnterEvent>(_ =>
                button.style.backgroundColor = new UITK.StyleColor((Color)new Color32(224, 191, 128, 255)));
            button.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
                button.style.backgroundColor = new UITK.StyleColor((Color)new Color32(201, 163, 92, 255)));
            return button;
        }

        public static UITK.Button CreateUnlockStatsButton()
        {
            var button = new UITK.Button(OpenUnlockStats)
            {
                name = "MHL_UnlockStatsButton",
                text = "Unlock Stats"
            };
            button.tooltip = "Open MHL player stats and link your Steam profile";
            button.style.width = new UITK.Length(100, UITK.LengthUnit.Percent);
            button.style.height = 54;
            button.style.flexShrink = 0;
            button.style.backgroundColor = new UITK.StyleColor((Color)new Color32(21, 20, 24, 255));
            button.style.color = (Color)new Color32(201, 163, 92, 255);
            button.style.fontSize = 16;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.letterSpacing = 1;
            button.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            button.style.borderTopWidth = 1;
            button.style.borderBottomWidth = 1;
            button.style.borderLeftWidth = 1;
            button.style.borderRightWidth = 1;
            button.style.borderTopColor = new UITK.StyleColor((Color)new Color32(125, 104, 64, 255));
            button.style.borderBottomColor = new UITK.StyleColor((Color)new Color32(125, 104, 64, 255));
            button.style.borderLeftColor = new UITK.StyleColor((Color)new Color32(125, 104, 64, 255));
            button.style.borderRightColor = new UITK.StyleColor((Color)new Color32(125, 104, 64, 255));
            button.style.borderTopLeftRadius = 0;
            button.style.borderTopRightRadius = 0;
            button.style.borderBottomLeftRadius = 0;
            button.style.borderBottomRightRadius = 0;
            button.RegisterCallback<UITK.PointerEnterEvent>(_ =>
            {
                button.style.backgroundColor = new UITK.StyleColor((Color)new Color32(201, 163, 92, 255));
                button.style.color = (Color)new Color32(17, 16, 19, 255);
            });
            button.RegisterCallback<UITK.PointerLeaveEvent>(_ =>
            {
                button.style.backgroundColor = new UITK.StyleColor((Color)new Color32(21, 20, 24, 255));
                button.style.color = (Color)new Color32(201, 163, 92, 255);
            });
            return button;
        }

        private static UITK.Button MakeLabeledIconButton(
            Texture2D iconTexture, string label, string url, string tooltip)
        {
            var button = new UITK.Button(() => Application.OpenURL(url));
            button.tooltip = tooltip;
            button.style.flexDirection = UITK.FlexDirection.Row;
            button.style.alignItems = UITK.Align.Center;
            button.style.justifyContent = UITK.Justify.Center;
            button.style.paddingLeft = 8;
            button.style.paddingRight = 8;
            button.style.paddingTop = 4;
            button.style.paddingBottom = 4;

            if (iconTexture != null)
            {
                var icon = new UITK.VisualElement();
                icon.style.width = 24;
                icon.style.height = 24;
                icon.style.flexShrink = 0;
                icon.style.marginRight = 8;
                icon.style.backgroundImage = new UITK.StyleBackground(iconTexture);
                icon.style.backgroundSize = new UITK.StyleBackgroundSize(
                    new UITK.BackgroundSize(UITK.BackgroundSizeType.Contain));
                icon.pickingMode = UITK.PickingMode.Ignore;
                button.Add(icon);
            }

            var text = new UITK.Label(label);
            text.style.color = (Color)new Color32(236, 230, 218, 255);
            text.style.fontSize = 11;
            text.style.unityFontStyleAndWeight = FontStyle.Bold;
            text.style.letterSpacing = 0.5f;
            text.pickingMode = UITK.PickingMode.Ignore;
            button.Add(text);
            return button;
        }

        private static Texture2D GetMhlLogoTexture()
        {
            if (_mhlLogoTried)
                return _mhlLogoTex;

            _mhlLogoTried = true;
            _mhlLogoTex = LoadPngNextToDll(new[] { MhlLogoFileName });
            return _mhlLogoTex;
        }

        private static UITK.Button MakeIconButton(
            Texture2D tex, string overlayText, string url, float size, float marginLeft,
            Action onClick = null, string tooltip = null)
        {
            var btn = new UITK.Button(onClick ?? (() => Application.OpenURL(url)));
            btn.style.width = size;
            btn.style.height = size;
            btn.style.marginLeft = marginLeft;
            btn.style.marginRight = 0;
            btn.style.marginTop = 0;
            btn.style.marginBottom = 0;
            btn.style.paddingLeft = 0; btn.style.paddingRight = 0;
            btn.style.paddingTop = 0; btn.style.paddingBottom = 0;
            btn.style.backgroundColor = new UITK.StyleColor(Color.clear);
            btn.style.backgroundImage = new UITK.StyleBackground(tex);
            btn.style.backgroundSize = new UITK.StyleBackgroundSize(new UITK.BackgroundSize(UITK.BackgroundSizeType.Contain));
            btn.style.borderTopWidth = 0; btn.style.borderBottomWidth = 0;
            btn.style.borderLeftWidth = 0; btn.style.borderRightWidth = 0;
            btn.style.justifyContent = UITK.Justify.Center;
            btn.style.alignItems = UITK.Align.Center;
            btn.tooltip = tooltip ?? (overlayText != null ? "Discord " + overlayText : "Instagram");

            if (!string.IsNullOrEmpty(overlayText))
            {
                // Region text (NA / EU) centred across the logo — translucent black, no background.
                var pill = new UITK.Label(overlayText);
                pill.pickingMode = UITK.PickingMode.Ignore;
                pill.style.position = UITK.Position.Absolute;
                pill.style.left = 0;
                pill.style.right = 0;
                pill.style.top = 0;
                pill.style.bottom = 0;
                pill.style.color = new Color(0f, 0f, 0f, 0.9f); // grey, 70% opaque, no box (lower alpha = fainter)
                pill.style.fontSize = Mathf.Max(14f, size * 0.68f); // big: covers most of the logo
                pill.style.unityFontStyleAndWeight = FontStyle.Bold;
                pill.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
                pill.style.paddingLeft = 0; pill.style.paddingRight = 0;
                pill.style.paddingTop = 0; pill.style.paddingBottom = 0;
                pill.style.marginLeft = 0; pill.style.marginRight = 0;
                pill.style.marginTop = 0; pill.style.marginBottom = 0;
                btn.Add(pill);
            }

            return btn;
        }

        private static void OpenMhlWebsite()
        {
            OpenWebsite(TinyBarnMHL.MHLWebsiteLauncher.WebsiteUrl);
        }

        private static void OpenUnlockStats()
        {
            OpenWebsite(TinyBarnMHL.MHLWebsiteLauncher.PlayerLoginUrl);
        }

        private static void OpenWebsite(string url)
        {
            TinyBarnMHL.MHLWebsiteLauncher.OpenInSteamOverlayOrBrowser(url);
        }


        // ── RT Studios logo button ─────────────────────────────────────
        /// <summary>
        /// Image button for the RT Studios link. Loads RT_Studios_Logo.png from
        /// the same folder as the mod DLL. If the PNG can't be found/loaded,
        /// falls back to a plain "RT STUDIOS" text button so the link still works.
        /// </summary>
        public static UITK.Button CreateRtStudiosButton(string url, float size = 34f)
        {
            var tex = GetRtLogoTexture();

            var btn = new UITK.Button(() => Application.OpenURL(url));
            btn.tooltip = "RT Studios";
            btn.style.marginLeft = 0; btn.style.marginRight = 0;
            btn.style.marginTop = 0; btn.style.marginBottom = 0;
            btn.style.paddingLeft = 0; btn.style.paddingRight = 0;
            btn.style.paddingTop = 0; btn.style.paddingBottom = 0;
            btn.style.borderTopWidth = 0; btn.style.borderBottomWidth = 0;
            btn.style.borderLeftWidth = 0; btn.style.borderRightWidth = 0;

            if (tex != null)
            {
                btn.style.width = size;
                btn.style.height = size;
                btn.style.backgroundColor = new UITK.StyleColor(Color.clear);
                btn.style.backgroundImage = new UITK.StyleBackground(tex);
                btn.style.backgroundSize = new UITK.StyleBackgroundSize(new UITK.BackgroundSize(UITK.BackgroundSizeType.Contain));
                btn.style.borderTopLeftRadius = 6; btn.style.borderTopRightRadius = 6;
                btn.style.borderBottomLeftRadius = 6; btn.style.borderBottomRightRadius = 6;
            }
            else
            {
                btn.text = "RT STUDIOS";
                btn.style.height = size;
                btn.style.paddingLeft = 16; btn.style.paddingRight = 16;
                btn.style.backgroundColor = new UITK.StyleColor((Color)new Color32(35, 105, 210, 255));
                btn.style.color = Color.white;
                btn.style.borderTopLeftRadius = 6; btn.style.borderTopRightRadius = 6;
                btn.style.borderBottomLeftRadius = 6; btn.style.borderBottomRightRadius = 6;
            }
            return btn;
        }

        private static Texture2D GetRtLogoTexture()
        {
            if (_rtLogoTried) return _rtLogoTex;
            _rtLogoTried = true;

            try
            {
                string dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                string[] candidates =
                {
                    Path.Combine(dllDir ?? "", RtLogoFileName),
                    Path.Combine(dllDir ?? "", RtLogoFileNameAlt),
                    Path.Combine(Path.Combine(dllDir ?? "", ".."), RtLogoFileName),
                    Path.Combine(Path.Combine(dllDir ?? "", ".."), RtLogoFileNameAlt)
                };

                foreach (var path in candidates)
                {
                    if (!File.Exists(path)) continue;

                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (tex.LoadImage(File.ReadAllBytes(path)))
                    {
                        tex.wrapMode = TextureWrapMode.Clamp;
                        tex.filterMode = FilterMode.Bilinear;
                        tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                        _rtLogoTex = tex;
                        Debug.Log("[MyMod] Loaded RT Studios logo from " + path);
                        return _rtLogoTex;
                    }
                    UnityEngine.Object.Destroy(tex);
                }
                Debug.LogWarning("[MyMod] " + RtLogoFileName + " not found next to the mod DLL; using text button.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MyMod] Failed to load RT Studios logo: " + ex.Message);
            }
            return null;
        }

        // ── Cached textures ────────────────────────────────────────────
        private static Texture2D GetDiscordTexture()
        {
            if (_discordTex == null)
            {
                if (!_discordPngTried) { _discordPngTried = true; _discordTex = LoadPngNextToDll(DiscordLogoFiles); }
                if (_discordTex == null) _discordTex = MakeDiscordTexture();
            }
            return _discordTex;
        }

        private static Texture2D GetInstagramTexture()
        {
            if (_instagramTex == null)
            {
                if (!_instagramPngTried) { _instagramPngTried = true; _instagramTex = LoadPngNextToDll(InstagramLogoFiles); }
                if (_instagramTex == null) _instagramTex = MakeInstagramTexture();
            }
            return _instagramTex;
        }

        // Looks for the first matching PNG in the mod DLL's folder (or its parent).
        private static Texture2D LoadPngNextToDll(string[] fileNames)
        {
            try
            {
                string dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location) ?? "";
                foreach (var name in fileNames)
                {
                    foreach (var dir in new[] { dllDir, Path.Combine(dllDir, "..") })
                    {
                        string path = Path.Combine(dir, name);
                        if (!File.Exists(path)) continue;

                        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                        if (tex.LoadImage(File.ReadAllBytes(path)))
                        {
                            tex.wrapMode = TextureWrapMode.Clamp;
                            tex.filterMode = FilterMode.Bilinear;
                            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                            Debug.Log("[MyMod] Loaded logo from " + path);
                            return tex;
                        }
                        UnityEngine.Object.Destroy(tex);
                    }
                }
                Debug.LogWarning("[MyMod] " + fileNames[0] + " not found next to the mod DLL; using the built-in drawing.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MyMod] Failed to load logo " + fileNames[0] + ": " + ex.Message);
            }
            return null;
        }

        // ── Link watermark stack ───────────────────────────────────────
        /// <summary>
        /// Faint, click-through list of the menu links near the lower-left corner.
        /// </summary>
        public static UITK.VisualElement CreateLinkWatermarks(
            string discordNaUrl, string discordEuUrl, string rtStudiosUrl, float iconSize = 18f)
        {
            var entries = new System.Collections.Generic.List<WatermarkEntry>
            {
                new WatermarkEntry { Tex = GetRtLogoTexture(),       Overlay = null, Text = DisplayUrl(rtStudiosUrl) },
                new WatermarkEntry { Tex = GetDiscordTexture(),      Overlay = "NA", Text = DisplayUrl(discordNaUrl) },
                new WatermarkEntry { Tex = GetDiscordTexture(),      Overlay = "EU", Text = DisplayUrl(discordEuUrl) },
                new WatermarkEntry { Tex = GetInstagramTexture(),    Overlay = null, Text = DisplayUrl(InstagramUrl) },
            };

            // Stable sort: shortest at the top, longest at the bottom.
            for (int i = 1; i < entries.Count; i++)
            {
                var cur = entries[i];
                int j = i - 1;
                while (j >= 0 && entries[j].Text.Length > cur.Text.Length) { entries[j + 1] = entries[j]; j--; }
                entries[j + 1] = cur;
            }

            var stack = new UITK.VisualElement { name = "MyMod_LinkWatermarks" };
            stack.pickingMode = UITK.PickingMode.Ignore;
            stack.style.position = UITK.Position.Absolute;
            stack.style.left = 16;
            stack.style.bottom = 16;
            stack.style.flexDirection = UITK.FlexDirection.Column;
            stack.style.alignItems = UITK.Align.FlexStart;
            stack.style.opacity = 1f;

            foreach (var e in entries)
            {
                var row = new UITK.VisualElement();
                row.pickingMode = UITK.PickingMode.Ignore;
                row.style.flexDirection = UITK.FlexDirection.Row;
                row.style.alignItems = UITK.Align.Center;
                row.style.marginTop = 3;

                var icon = new UITK.VisualElement();
                icon.pickingMode = UITK.PickingMode.Ignore;
                icon.style.width = iconSize;
                icon.style.height = iconSize;
                icon.style.marginRight = 6;
                if (e.Tex != null)
                {
                    icon.style.backgroundImage = new UITK.StyleBackground(e.Tex);
                    icon.style.backgroundSize = new UITK.StyleBackgroundSize(new UITK.BackgroundSize(UITK.BackgroundSizeType.Contain));
                }
                if (!string.IsNullOrEmpty(e.Overlay))
                {
                    var tag = new UITK.Label(e.Overlay);
                    tag.pickingMode = UITK.PickingMode.Ignore;
                    tag.style.position = UITK.Position.Absolute;
                    tag.style.left = 0; tag.style.right = 0; tag.style.top = 0; tag.style.bottom = 0;
                    tag.style.color = new Color(0f, 0f, 0f, 1f);
                    tag.style.fontSize = Mathf.Max(8f, iconSize * 0.55f);
                    tag.style.unityFontStyleAndWeight = FontStyle.Bold;
                    tag.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
                    tag.style.paddingLeft = 0; tag.style.paddingRight = 0;
                    tag.style.paddingTop = 0; tag.style.paddingBottom = 0;
                    icon.Add(tag);
                }
                row.Add(icon);

                var label = new UITK.Label(e.Text);
                label.pickingMode = UITK.PickingMode.Ignore;
                label.AddToClassList(WatermarkTextClass);
                label.style.color = WatermarkLight;
                label.style.fontSize = 12;
                label.style.paddingLeft = 0; label.style.paddingRight = 0;
                label.style.paddingTop = 0; label.style.paddingBottom = 0;
                label.style.marginLeft = 0; label.style.marginRight = 0;
                label.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleLeft);
                row.Add(label);

                stack.Add(row);
            }
            return stack;
        }

        private const string WatermarkTextClass = "mymod-wm-text";
        public static readonly Color WatermarkLight = new Color(0.94f, 0.94f, 0.96f, 1f);
        public static readonly Color WatermarkDark = new Color(0.04f, 0.04f, 0.05f, 1f);

        /// <summary>Recolours the link text of a stack built by CreateLinkWatermarks (the NA/EU tags are left alone).</summary>
        public static void SetWatermarkTextColor(UITK.VisualElement stack, bool darkText)
        {
            if (stack == null) return;
            var c = darkText ? WatermarkDark : WatermarkLight;
            ApplyWatermarkTextColor(stack, c);
        }

        private static void ApplyWatermarkTextColor(UITK.VisualElement element, Color color)
        {
            if (element == null) return;

            if (element is UITK.Label label && element.ClassListContains(WatermarkTextClass))
                label.style.color = color;

            foreach (var child in element.Children())
                ApplyWatermarkTextColor(child, color);
        }

        private struct WatermarkEntry
        {
            public Texture2D Tex;
            public string Overlay;
            public string Text;
        }

        // "https://www.instagram.com/mhl__official?stkn=..." -> "instagram.com/mhl__official"
        private static string DisplayUrl(string url)
        {
            string t = url ?? "";
            int scheme = t.IndexOf("://", StringComparison.Ordinal);
            if (scheme >= 0) t = t.Substring(scheme + 3);
            if (t.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) t = t.Substring(4);
            int q = t.IndexOf('?');
            if (q >= 0) t = t.Substring(0, q);
            return t.TrimEnd('/');
        }

        // ── Discord ────────────────────────────────────────────────────
        private static Texture2D MakeDiscordTexture()
        {
            var bg = (Color)new Color32(88, 101, 242, 255); // Discord blurple
            return Render((u, v) =>
            {
                // Rounded-square blurple tile.
                float tile = SdRoundBox(u, v, 0.5f, 0.5f, 0.5f, 0.5f, 0.22f);
                float tileA = Cover(tile);
                if (tileA <= 0f) return Color.clear;

                // White "Clyde" face: body + two horns + lower lip, minus eyes.
                float body = SdRoundBox(u, v, 0.5f, 0.52f, 0.27f, 0.17f, 0.10f);
                float hornL = SdCircle(u, v, 0.29f, 0.66f, 0.075f);
                float hornR = SdCircle(u, v, 0.71f, 0.66f, 0.075f);
                float lip = SdRoundBox(u, v, 0.5f, 0.35f, 0.19f, 0.05f, 0.04f);
                float glyph = Mathf.Min(Mathf.Min(body, lip), Mathf.Min(hornL, hornR));

                float eyeL = SdEllipse(u, v, 0.395f, 0.50f, 0.05f, 0.065f);
                float eyeR = SdEllipse(u, v, 0.605f, 0.50f, 0.05f, 0.065f);
                float eyes = Mathf.Min(eyeL, eyeR);

                // glyph minus eyes
                float glyphSd = Mathf.Max(glyph, -eyes);
                float g = Cover(glyphSd);

                Color c = Color.Lerp(bg, Color.white, g);
                c.a = tileA;
                return c;
            });
        }

        // ── Instagram ──────────────────────────────────────────────────
        private static Texture2D MakeInstagramTexture()
        {
            return Render((u, v) =>
            {
                float tile = SdRoundBox(u, v, 0.5f, 0.5f, 0.5f, 0.5f, 0.24f);
                float tileA = Cover(tile);
                if (tileA <= 0f) return Color.clear;

                // Diagonal gradient: yellow/orange (bottom-left) → pink → purple → blue (top-right).
                float t = Mathf.Clamp01((u + v) * 0.5f);
                Color bg = InstagramGradient(t);

                // Outer rounded-square outline.
                float outer = Mathf.Abs(SdRoundBox(u, v, 0.5f, 0.5f, 0.27f, 0.27f, 0.15f)) - 0.028f;
                // Lens ring.
                float ring = Mathf.Abs(SdCircle(u, v, 0.5f, 0.5f, 0.135f)) - 0.028f;
                // Flash dot.
                float dot = SdCircle(u, v, 0.705f, 0.705f, 0.032f);

                float glyph = Mathf.Min(outer, Mathf.Min(ring, dot));
                float g = Cover(glyph);

                Color c = Color.Lerp(bg, Color.white, g);
                c.a = tileA;
                return c;
            });
        }

        private static Color InstagramGradient(float t)
        {
            Color a = (Color)new Color32(254, 218, 117, 255); // yellow
            Color b = (Color)new Color32(250, 126, 30, 255);  // orange
            Color c = (Color)new Color32(214, 41, 118, 255);  // pink
            Color d = (Color)new Color32(150, 47, 191, 255);  // purple
            Color e = (Color)new Color32(79, 91, 213, 255);   // blue

            if (t < 0.25f) return Color.Lerp(a, b, t / 0.25f);
            if (t < 0.50f) return Color.Lerp(b, c, (t - 0.25f) / 0.25f);
            if (t < 0.75f) return Color.Lerp(c, d, (t - 0.50f) / 0.25f);
            return Color.Lerp(d, e, (t - 0.75f) / 0.25f);
        }

        // ── Raster helpers ─────────────────────────────────────────────
        private static Texture2D Render(Func<float, float, Color> shader)
        {
            var tex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;

            var px = new Color[TexSize * TexSize];
            for (int y = 0; y < TexSize; y++)
            {
                float v = 1f - (y + 0.5f) / TexSize; // flipped so it renders upright in UI Toolkit
                for (int x = 0; x < TexSize; x++)
                {
                    float u = (x + 0.5f) / TexSize;
                    px[y * TexSize + x] = shader(u, v);
                }
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            return tex;
        }

        // Signed distance → 0..1 coverage with ~1px anti-aliasing.
        private static float Cover(float sd)
        {
            float aa = 1.2f / TexSize;
            return Mathf.Clamp01(0.5f - sd / aa);
        }

        private static float SdCircle(float u, float v, float cx, float cy, float r)
        {
            float dx = u - cx, dy = v - cy;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        private static float SdRoundBox(float u, float v, float cx, float cy,
                                        float hx, float hy, float r)
        {
            float qx = Mathf.Abs(u - cx) - (hx - r);
            float qy = Mathf.Abs(v - cy) - (hy - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        // Approximate ellipse distance (good enough for small eye cut-outs).
        private static float SdEllipse(float u, float v, float cx, float cy, float rx, float ry)
        {
            float dx = (u - cx) / rx, dy = (v - cy) / ry;
            float k = Mathf.Sqrt(dx * dx + dy * dy);
            return (k - 1f) * Mathf.Min(rx, ry);
        }
    }
}
