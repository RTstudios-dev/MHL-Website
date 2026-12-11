// RinkVotePopup.cs — popup shown to every player when a rink-swap vote starts.
// Shows the rink's minimap (loaded from the mod folder, same files and naming
// as MinimapTextureSwapper) with a green ACCEPT [Tab] and red DECLINE [Esc].
//
// Owned and ticked by MyModUI (see MyModUI.cs). Not a MonoBehaviour.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace MyMod.UI
{
    public class RinkVotePopup
    {
        private static readonly Color CardBg      = (Color)new Color32(32, 32, 36, 230);
        private static readonly Color Backdrop    = (Color)new Color32(0, 0, 0, 140);
        private static readonly Color Accent      = (Color)new Color32(201, 163, 92, 255);
        private static readonly Color MapBg       = (Color)new Color32(20, 20, 24, 255);
        private static readonly Color AcceptGreen = (Color)new Color32(52, 168, 83, 255);
        private static readonly Color DeclineRed  = (Color)new Color32(190, 52, 52, 255);
        private static readonly Color TextPrimary = (Color)new Color32(240, 240, 245, 255);
        private static readonly Color TextMuted   = (Color)new Color32(155, 155, 165, 255);

        private class MinimapPair { public Texture2D Foreground; public Texture2D Background; }

        // suffix ("Stubby"/"Circle"/"Square") -> loaded textures (null entry = files missing)
        private readonly Dictionary<string, MinimapPair> _cache = new Dictionary<string, MinimapPair>();

        private UITK.VisualElement _backdrop;
        private UITK.VisualElement _card;
        private UITK.Label _titleLabel;
        private UITK.Label _subtitleLabel;
        private UITK.VisualElement _mapHolder;
        private UITK.Image _bgImage;
        private UITK.Image _fgImage;
        private UITK.Label _missingLabel;
        private UITK.Label _acceptLabel;
        private UITK.Label _declineLabel;

        private Action _onAccept;
        private Action _onDecline;

        public bool IsVisible { get; private set; }

        public RinkVotePopup(UITK.VisualElement root)
        {
            Build(root);
        }

        // ── Minimap lookup (mirrors MinimapTextureSwapper.SwapTextures) ─────
        // Swapper maps Smallrink -> Stubby, CircleRink -> Circle, else Square.
        private static string SuffixForPrefab(string prefabName)
        {
            string n = (prefabName ?? string.Empty).ToLowerInvariant();
            if (n == "smallrink") return "Stubby";
            if (n == "circlerink") return "Circle";
            return "Square"; // sqaurerink / squarerink
        }

        // Own loader (same lookup rules as MinimapTextureSwapper: tries each name
        // as-is, then with ".png"), so the swapper file is never touched.
        private static Texture2D LoadTexture(string modDir, params string[] possibleNames)
        {
            foreach (string name in possibleNames)
            {
                string path = Path.Combine(modDir, name);
                if (!File.Exists(path))
                    path = Path.Combine(modDir, name + ".png");
                if (!File.Exists(path))
                    continue;

                try
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (tex.LoadImage(File.ReadAllBytes(path)))
                    {
                        tex.name = Path.GetFileNameWithoutExtension(path);
                        return tex;
                    }
                    UnityEngine.Object.Destroy(tex);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[MyMod] RinkVotePopup: failed to load texture '" + path + "': " + ex.Message);
                }
            }
            return null;
        }

        private MinimapPair GetMinimap(string suffix)
        {
            if (_cache.TryGetValue(suffix, out var cached))
                return cached;

            MinimapPair pair = null;
            string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
            if (!string.IsNullOrEmpty(dir))
            {
                var fg = suffix == "Square"
                    ? LoadTexture(dir, "minimap_foreground_Square", "minimap_foreground_Sqaure")
                    : LoadTexture(dir, "minimap_foreground_" + suffix);
                var bg = LoadTexture(dir, "minimap_background_" + suffix);
                if (fg != null && bg != null)
                    pair = new MinimapPair { Foreground = fg, Background = bg };
                else
                    Debug.LogWarning("[MyMod] RinkVotePopup: minimap textures missing for '" + suffix + "' in " + dir);
            }

            _cache[suffix] = pair;
            return pair;
        }

        // ── UI ──────────────────────────────────────────────────────────────
        private void Build(UITK.VisualElement root)
        {
            _backdrop = new UITK.VisualElement { name = "MyMod_VotePopupBackdrop" };
            _backdrop.style.position = UITK.Position.Absolute;
            _backdrop.style.left = 0; _backdrop.style.top = 0;
            _backdrop.style.right = 0; _backdrop.style.bottom = 0;
            _backdrop.style.backgroundColor = new UITK.StyleColor(Backdrop);
            _backdrop.style.display = DisplayStyle.None;
            _backdrop.pickingMode = UITK.PickingMode.Ignore;

            _card = new UITK.VisualElement { name = "MyMod_VotePopup" };
            _card.style.position = UITK.Position.Absolute;
            _card.style.left = new UITK.Length(50, UITK.LengthUnit.Percent);
            _card.style.top = new UITK.Length(50, UITK.LengthUnit.Percent);
            _card.style.translate = new UITK.Translate(
                new UITK.Length(-50, UITK.LengthUnit.Percent),
                new UITK.Length(-50, UITK.LengthUnit.Percent), 0f);
            _card.style.width = 420;
            _card.style.flexDirection = UITK.FlexDirection.Column;
            _card.style.alignItems = UITK.Align.Center;
            _card.style.backgroundColor = new UITK.StyleColor(CardBg);
            _card.style.paddingLeft = 18; _card.style.paddingRight = 18;
            _card.style.paddingTop = 16; _card.style.paddingBottom = 16;
            SetRadius(_card, 0);
            SetTopAccentBorder(_card, Accent, 3f);
            _card.style.display = DisplayStyle.None;
            _card.pickingMode = UITK.PickingMode.Ignore;

            _titleLabel = new UITK.Label("Rink Vote");
            _titleLabel.style.fontSize = 24;
            _titleLabel.style.color = TextPrimary;
            _titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _titleLabel.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            _card.Add(_titleLabel);

            _subtitleLabel = new UITK.Label("");
            _subtitleLabel.style.fontSize = 13;
            _subtitleLabel.style.color = TextMuted;
            _subtitleLabel.style.marginTop = 2;
            _subtitleLabel.style.marginBottom = 12;
            _subtitleLabel.style.whiteSpace = UITK.WhiteSpace.Normal;
            _subtitleLabel.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            _card.Add(_subtitleLabel);

            // Minimap: background image with foreground stacked on top.
            _mapHolder = new UITK.VisualElement();
            _mapHolder.style.width = 300;
            _mapHolder.style.height = 300;
            _mapHolder.style.backgroundColor = new UITK.StyleColor(MapBg);
            _mapHolder.style.justifyContent = UITK.Justify.Center;
            _mapHolder.style.alignItems = UITK.Align.Center;
            SetRadius(_mapHolder, 8);
            _mapHolder.style.overflow = UITK.Overflow.Hidden;

            _bgImage = MakeFillImage();
            _fgImage = MakeFillImage();
            _mapHolder.Add(_bgImage);
            _mapHolder.Add(_fgImage);

            _missingLabel = new UITK.Label("Minimap preview unavailable");
            _missingLabel.style.color = TextMuted;
            _missingLabel.style.fontSize = 12;
            _missingLabel.style.display = DisplayStyle.None;
            _mapHolder.Add(_missingLabel);
            _card.Add(_mapHolder);

            var buttons = new UITK.VisualElement();
            buttons.style.flexDirection = UITK.FlexDirection.Row;
            buttons.style.marginTop = 12;

            _acceptLabel = MakeChoiceLabel("ACCEPT [Tab]", AcceptGreen);
            _acceptLabel.style.marginRight = 10;
            _declineLabel = MakeChoiceLabel("DECLINE [Esc]", DeclineRed);
            buttons.Add(_acceptLabel);
            buttons.Add(_declineLabel);
            _card.Add(buttons);

            SetPickingModeIgnoreRecursively(_backdrop);
            SetPickingModeIgnoreRecursively(_card);
            root.Add(_backdrop);
            root.Add(_card);
        }

        private static UITK.Image MakeFillImage()
        {
            var img = new UITK.Image { scaleMode = ScaleMode.ScaleToFit };
            img.pickingMode = UITK.PickingMode.Ignore;
            img.style.position = UITK.Position.Absolute;
            img.style.left = 0; img.style.top = 0;
            img.style.right = 0; img.style.bottom = 0;
            return img;
        }

        private static UITK.Label MakeChoiceLabel(string text, Color bg)
        {
            var label = new UITK.Label(text);
            label.style.height = 36;
            label.style.minWidth = 150;
            label.style.fontSize = 13;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.letterSpacing = 1;
            label.style.unityTextAlign = new UITK.StyleEnum<TextAnchor>(TextAnchor.MiddleCenter);
            label.style.justifyContent = UITK.Justify.Center;
            label.style.alignItems = UITK.Align.Center;
            label.style.paddingLeft = 12; label.style.paddingRight = 12;
            label.style.paddingTop = 0; label.style.paddingBottom = 0;
            label.style.backgroundColor = new UITK.StyleColor(bg);
            label.style.color = TextPrimary;
            SetRadius(label, 6);
            label.style.borderTopWidth = 0; label.style.borderBottomWidth = 0;
            label.style.borderLeftWidth = 0; label.style.borderRightWidth = 0;
            return label;
        }

        // ── Show / hide ─────────────────────────────────────────────────────
        public void Show(string rinkLabel, string prefabName, bool isInitiator, Action onAccept, Action onDecline)
        {
            if (_card == null) return;

            _onAccept = onAccept;
            _onDecline = onDecline;

            _titleLabel.text = "Rink Vote";
            _subtitleLabel.text = $"Would You Like To Swap To {rinkLabel}\nTab accepts · Esc declines · Any other key closes";

            var pair = GetMinimap(SuffixForPrefab(prefabName));
            bool has = pair != null;
            _bgImage.image = has ? pair.Background : null;
            _fgImage.image = has ? pair.Foreground : null;
            _bgImage.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            _fgImage.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            _missingLabel.style.display = has ? DisplayStyle.None : DisplayStyle.Flex;

            _backdrop.style.display = DisplayStyle.Flex;
            _card.style.display = DisplayStyle.Flex;
            _backdrop.BringToFront();
            _card.BringToFront();
            IsVisible = true;
        }

        public void Hide()
        {
            if (_card != null) _card.style.display = DisplayStyle.None;
            if (_backdrop != null) _backdrop.style.display = DisplayStyle.None;
            IsVisible = false;
        }

        private void Accept()
        {
            if (!IsVisible) return;
            var cb = _onAccept;
            Hide();
            try { cb?.Invoke(); } catch (Exception ex) { Debug.LogError("[MyMod] Vote accept failed: " + ex); }
        }

        private void Decline()
        {
            if (!IsVisible) return;
            var cb = _onDecline;
            Hide();
            try { cb?.Invoke(); } catch (Exception ex) { Debug.LogError("[MyMod] Vote decline failed: " + ex); }
        }

        // Call every frame from MyModUI.Update so popup keys don't trigger menu hotkeys.
        public bool Tick(Keyboard kb)
        {
            if (!IsVisible) return false;

            if (kb != null && kb.anyKey.wasPressedThisFrame)
            {
                if (kb.tabKey.wasPressedThisFrame) Accept();
                else if (kb.escapeKey.wasPressedThisFrame) Decline();
                else Hide();
            }
            return true;
        }

        public void Destroy()
        {
            Hide();
            _backdrop?.RemoveFromHierarchy();
            _card?.RemoveFromHierarchy();
            foreach (var pair in _cache.Values)
            {
                if (pair == null) continue;
                if (pair.Foreground != null) UnityEngine.Object.Destroy(pair.Foreground);
                if (pair.Background != null) UnityEngine.Object.Destroy(pair.Background);
            }
            _cache.Clear();
        }

        private static void SetPickingModeIgnoreRecursively(UITK.VisualElement element)
        {
            element.pickingMode = UITK.PickingMode.Ignore;
            foreach (UITK.VisualElement child in element.Children())
                SetPickingModeIgnoreRecursively(child);
        }

        // ── Style helpers ───────────────────────────────────────────────────
        private static void SetRadius(UITK.VisualElement ve, float r)
        {
            ve.style.borderTopLeftRadius = r; ve.style.borderTopRightRadius = r;
            ve.style.borderBottomLeftRadius = r; ve.style.borderBottomRightRadius = r;
        }

        private static void SetTopAccentBorder(UITK.VisualElement ve, Color c, float w)
        {
            ve.style.borderTopColor = new UITK.StyleColor(c);
            ve.style.borderTopWidth = w;
            ve.style.borderBottomWidth = 0;
            ve.style.borderLeftWidth = 0;
            ve.style.borderRightWidth = 0;
        }
    }
}
