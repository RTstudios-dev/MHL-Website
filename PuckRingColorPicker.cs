// PuckRingColorPicker.cs — small popup with a colour wheel (hue + saturation)
// and a brightness slider, built with UI Toolkit in code, matching MyModUI's
// dark MHL look. Used by the Settings tab's "Puck Ring Color" row.
//
// Usage (see MyModUI):
//     var picker = new PuckRingColorPicker(root, sliderFactory, defaultColor);
//     picker.Open(currentColor, c => { /* live colour */ }, () => { /* closed */ });
//
// The wheel is a generated texture drawn at full brightness; the brightness
// slider darkens it with a background tint (HSV value scales RGB linearly, so
// the tint is exact — no texture rebuild while dragging).

using System;
using UnityEngine;
using UnityEngine.UIElements;
using UITK = UnityEngine.UIElements;

namespace MyMod.UI
{
    public sealed class PuckRingColorPicker
    {
        private const float WheelPx = 180f;   // on-screen size of the wheel
        private const int WheelTexSize = 192; // texture resolution
        private const float MarkerSize = 16f;

        // Same palette as MyModUI.
        private static readonly Color PopupBg     = (Color)new Color32(32, 32, 36, 230);
        private static readonly Color Backdrop    = (Color)new Color32(0, 0, 0, 140);
        private static readonly Color ButtonBg    = (Color)new Color32(48, 48, 56, 255);
        private static readonly Color Accent      = (Color)new Color32(64, 196, 160, 255);
        private static readonly Color PopupAccent = (Color)new Color32(201, 163, 92, 255);
        private static readonly Color TextPrimary = (Color)new Color32(240, 240, 245, 255);
        private static readonly Color TextMuted   = (Color)new Color32(155, 155, 165, 255);

        private readonly UITK.VisualElement _backdrop;
        private readonly UITK.VisualElement _popup;
        private readonly UITK.VisualElement _wheel;
        private readonly UITK.VisualElement _marker;
        private readonly UITK.VisualElement _preview;
        private readonly UITK.Label _hexLabel;
        private readonly UITK.Slider _brightness;
        private readonly Texture2D _wheelTexture;
        private readonly Color _defaultColor;

        private float _h, _s, _v = 1f;
        private bool _suppressSlider;
        private Action<Color> _onChanged;
        private Action _onClosed;

        public bool IsOpen { get; private set; }

        /// <param name="root">UIDocument root the popup is attached to.</param>
        /// <param name="sliderFactory">Builds a 0–1 slider in the menu's style: (initialValue, onChange) → Slider.</param>
        /// <param name="defaultColor">Colour the RESET button returns to.</param>
        public PuckRingColorPicker(UITK.VisualElement root,
            Func<float, Action<float>, UITK.Slider> sliderFactory, Color defaultColor)
        {
            _defaultColor = defaultColor;
            _wheelTexture = BuildWheelTexture(WheelTexSize);

            // ── Backdrop — clicking outside the popup closes it ────────
            _backdrop = new UITK.VisualElement { name = "MyMod_RingPickerBackdrop" };
            _backdrop.style.position = UITK.Position.Absolute;
            _backdrop.style.left = 0; _backdrop.style.top = 0;
            _backdrop.style.right = 0; _backdrop.style.bottom = 0;
            _backdrop.style.backgroundColor = new UITK.StyleColor(Backdrop);
            _backdrop.style.display = UITK.DisplayStyle.None;
            _backdrop.pickingMode = UITK.PickingMode.Position;
            _backdrop.RegisterCallback<UITK.PointerUpEvent>(e =>
            {
                e.StopPropagation();
                Close();
            });

            // ── Popup ──────────────────────────────────────────────────
            _popup = new UITK.VisualElement { name = "MyMod_RingPicker" };
            _popup.style.position = UITK.Position.Absolute;
            _popup.style.left = new UITK.Length(50, UITK.LengthUnit.Percent);
            _popup.style.top = new UITK.Length(50, UITK.LengthUnit.Percent);
            _popup.style.translate = new UITK.Translate(
                new UITK.Length(-50, UITK.LengthUnit.Percent),
                new UITK.Length(-50, UITK.LengthUnit.Percent), 0f);
            _popup.style.width = 300;
            _popup.style.flexDirection = UITK.FlexDirection.Column;
            _popup.style.backgroundColor = new UITK.StyleColor(PopupBg);
            _popup.style.paddingLeft = 16; _popup.style.paddingRight = 16;
            _popup.style.paddingTop = 14; _popup.style.paddingBottom = 14;
            RoundCorners(_popup, 0);
            _popup.style.borderTopColor = new UITK.StyleColor(PopupAccent);
            _popup.style.borderTopWidth = 3;
            _popup.style.borderBottomWidth = 0;
            _popup.style.borderLeftWidth = 0;
            _popup.style.borderRightWidth = 0;
            _popup.style.display = UITK.DisplayStyle.None;
            _popup.RegisterCallback<UITK.PointerUpEvent>(e => e.StopPropagation());

            var title = new UITK.Label("PUCK RING COLOR");
            title.style.fontSize = 16;
            title.style.color = TextPrimary;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.letterSpacing = 1;
            _popup.Add(title);

            var hint = new UITK.Label("Click or drag on the wheel to pick a colour.");
            hint.style.fontSize = 11;
            hint.style.color = TextMuted;
            hint.style.whiteSpace = UITK.WhiteSpace.Normal;
            hint.style.marginTop = 2;
            hint.style.marginBottom = 10;
            _popup.Add(hint);

            // ── Wheel ──────────────────────────────────────────────────
            _wheel = new UITK.VisualElement { name = "MyMod_RingPickerWheel" };
            _wheel.style.width = WheelPx;
            _wheel.style.height = WheelPx;
            _wheel.style.alignSelf = UITK.Align.Center;
            _wheel.style.backgroundImage = new UITK.StyleBackground(_wheelTexture);
            _wheel.pickingMode = UITK.PickingMode.Position;
            _popup.Add(_wheel);

            _marker = new UITK.VisualElement { pickingMode = UITK.PickingMode.Ignore };
            _marker.style.position = UITK.Position.Absolute;
            _marker.style.width = MarkerSize;
            _marker.style.height = MarkerSize;
            RoundCorners(_marker, MarkerSize / 2f);
            SetBorderColor(_marker, Color.white);
            SetBorderWidth(_marker, 2f);
            _wheel.Add(_marker);

            _wheel.RegisterCallback<UITK.PointerDownEvent>(e =>
            {
                _wheel.CapturePointer(e.pointerId);
                PickFromWheel(e.localPosition);
                e.StopPropagation();
            });
            _wheel.RegisterCallback<UITK.PointerMoveEvent>(e =>
            {
                if (_wheel.HasPointerCapture(e.pointerId))
                    PickFromWheel(e.localPosition);
            });
            _wheel.RegisterCallback<UITK.PointerUpEvent>(e =>
            {
                if (_wheel.HasPointerCapture(e.pointerId))
                    _wheel.ReleasePointer(e.pointerId);
                e.StopPropagation();
            });

            // ── Brightness ─────────────────────────────────────────────
            var brightRow = new UITK.VisualElement();
            brightRow.style.flexDirection = UITK.FlexDirection.Row;
            brightRow.style.alignItems = UITK.Align.Center;
            brightRow.style.marginTop = 14;

            var brightLabel = new UITK.Label("Brightness");
            brightLabel.style.fontSize = 12;
            brightLabel.style.color = TextMuted;
            brightLabel.style.width = 74;
            brightRow.Add(brightLabel);

            _brightness = sliderFactory(_v, value =>
            {
                if (_suppressSlider) return;
                _v = Mathf.Clamp01(value);
                Refresh(true);
            });
            _brightness.style.flexGrow = 1;
            brightRow.Add(_brightness);
            _popup.Add(brightRow);

            // ── Preview + hex ──────────────────────────────────────────
            var previewRow = new UITK.VisualElement();
            previewRow.style.flexDirection = UITK.FlexDirection.Row;
            previewRow.style.alignItems = UITK.Align.Center;
            previewRow.style.marginTop = 12;

            _preview = new UITK.VisualElement();
            _preview.style.width = 44;
            _preview.style.height = 24;
            RoundCorners(_preview, 6f);
            SetBorderColor(_preview, TextMuted);
            SetBorderWidth(_preview, 1f);
            previewRow.Add(_preview);

            _hexLabel = new UITK.Label("#808080");
            _hexLabel.style.fontSize = 12;
            _hexLabel.style.color = TextPrimary;
            _hexLabel.style.marginLeft = 10;
            previewRow.Add(_hexLabel);
            _popup.Add(previewRow);

            // ── Buttons ────────────────────────────────────────────────
            var buttons = new UITK.VisualElement();
            buttons.style.flexDirection = UITK.FlexDirection.Row;
            buttons.style.justifyContent = UITK.Justify.SpaceBetween;
            buttons.style.marginTop = 14;

            var resetBtn = new UITK.Button(ResetToDefault) { text = "RESET" };
            StyleButton(resetBtn, ButtonBg);
            buttons.Add(resetBtn);

            var doneBtn = new UITK.Button(Close) { text = "DONE" };
            StyleButton(doneBtn, Accent);
            buttons.Add(doneBtn);
            _popup.Add(buttons);

            root.Add(_backdrop);
            root.Add(_popup);
        }

        // ── Public API ─────────────────────────────────────────────────
        public void Open(Color current, Action<Color> onChanged, Action onClosed)
        {
            _onChanged = onChanged;
            _onClosed = onClosed;

            SetFromColor(current);
            Refresh(false);

            _backdrop.style.display = UITK.DisplayStyle.Flex;
            _popup.style.display = UITK.DisplayStyle.Flex;
            _backdrop.BringToFront();
            _popup.BringToFront();
            IsOpen = true;
        }

        public void Close()
        {
            if (!IsOpen) return;

            _backdrop.style.display = UITK.DisplayStyle.None;
            _popup.style.display = UITK.DisplayStyle.None;
            IsOpen = false;

            var closed = _onClosed;
            _onChanged = null;
            _onClosed = null;
            closed?.Invoke();
        }

        /// <summary>Removes the popup from its UI root and frees the wheel texture.</summary>
        public void Destroy()
        {
            IsOpen = false;
            _popup?.RemoveFromHierarchy();
            _backdrop?.RemoveFromHierarchy();
            if (_wheelTexture != null)
                UnityEngine.Object.Destroy(_wheelTexture);
        }

        // ── Internals ──────────────────────────────────────────────────
        private void SetFromColor(Color c)
        {
            Color.RGBToHSV(c, out _h, out _s, out _v);

            _suppressSlider = true;
            _brightness.value = _v;
            _suppressSlider = false;
        }

        private void ResetToDefault()
        {
            SetFromColor(_defaultColor);
            Refresh(true);
        }

        // Pointer position (local to the wheel, y down) → hue + saturation.
        private void PickFromWheel(Vector3 local)
        {
            float r = WheelPx * 0.5f;
            float dx = local.x - r;
            float dy = -(local.y - r); // flip: UI y goes down, hue angle goes counter-clockwise
            float dist = Mathf.Sqrt(dx * dx + dy * dy);

            _s = Mathf.Clamp01(dist / r);
            if (dist > 0.0001f)
            {
                float angle = Mathf.Atan2(dy, dx);
                if (angle < 0f) angle += Mathf.PI * 2f;
                _h = angle / (Mathf.PI * 2f);
            }

            Refresh(true);
        }

        // Repaints marker / preview / hex / wheel brightness from (_h,_s,_v)
        // and optionally reports the new colour.
        private void Refresh(bool notify)
        {
            Color c = Color.HSVToRGB(_h, _s, _v);

            float r = WheelPx * 0.5f;
            float angle = _h * Mathf.PI * 2f;
            float mx = r + Mathf.Cos(angle) * _s * r;
            float my = r - Mathf.Sin(angle) * _s * r;
            _marker.style.left = mx - MarkerSize * 0.5f;
            _marker.style.top = my - MarkerSize * 0.5f;
            _marker.style.backgroundColor = new UITK.StyleColor(c);

            _wheel.style.unityBackgroundImageTintColor = new UITK.StyleColor(new Color(_v, _v, _v, 1f));

            _preview.style.backgroundColor = new UITK.StyleColor(c);
            _hexLabel.text = "#" + ColorUtility.ToHtmlStringRGB(c);

            if (notify)
                _onChanged?.Invoke(c);
        }

        // Full-brightness hue/saturation disc with a 1px anti-aliased edge.
        // Pixel (x, y) uses y-up so it lines up with PickFromWheel's maths.
        private static Texture2D BuildWheelTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                name = "PuckRingColorWheel"
            };

            var pixels = new Color32[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) - r;
                    float dy = (y + 0.5f) - r;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(r - d);
                    if (alpha <= 0f)
                    {
                        pixels[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float angle = Mathf.Atan2(dy, dx);
                    if (angle < 0f) angle += Mathf.PI * 2f;
                    Color c = Color.HSVToRGB(angle / (Mathf.PI * 2f), Mathf.Clamp01(d / r), 1f);
                    pixels[y * size + x] = new Color32(
                        (byte)Mathf.RoundToInt(c.r * 255f),
                        (byte)Mathf.RoundToInt(c.g * 255f),
                        (byte)Mathf.RoundToInt(c.b * 255f),
                        (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        // ── Small style helpers (private copies of MyModUI's) ──────────
        private static void StyleButton(UITK.Button b, Color bg)
        {
            b.style.height = 30;
            b.style.paddingLeft = 16; b.style.paddingRight = 16;
            b.style.fontSize = 11;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.letterSpacing = 1;
            b.style.backgroundColor = new UITK.StyleColor(bg);
            b.style.color = TextPrimary;
            RoundCorners(b, 6f);
            SetBorderWidth(b, 0f);
        }

        private static void RoundCorners(UITK.VisualElement ve, float radius)
        {
            ve.style.borderTopLeftRadius = radius;
            ve.style.borderTopRightRadius = radius;
            ve.style.borderBottomLeftRadius = radius;
            ve.style.borderBottomRightRadius = radius;
        }

        private static void SetBorderWidth(UITK.VisualElement ve, float w)
        {
            ve.style.borderTopWidth = w;
            ve.style.borderBottomWidth = w;
            ve.style.borderLeftWidth = w;
            ve.style.borderRightWidth = w;
        }

        private static void SetBorderColor(UITK.VisualElement ve, Color c)
        {
            var sc = new UITK.StyleColor(c);
            ve.style.borderTopColor = sc;
            ve.style.borderBottomColor = sc;
            ve.style.borderLeftColor = sc;
            ve.style.borderRightColor = sc;
        }
    }
}
