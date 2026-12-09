using PixelMyth.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PixelMyth.UI
{
    /// <summary>
    /// Code-only uGUI builders. No prefabs, UXML or USS. Screens build their widgets ONCE and toggle visibility,
    /// so click handlers are never registered twice when a panel is reopened.
    /// </summary>
    public static class UiKit
    {
        private static Font _font;
        /// <summary>PLACEHOLDER: Unity's built-in font. Replace with a pixel font asset when one is chosen.</summary>
        public static Font Font
        {
            get
            {
                // Phase 8: a pixel font dropped at Resources/PixelMyth/Fonts/UiFont (.ttf/.otf) replaces the built-in one everywhere.
                if (_font == null) _font = Resources.Load<Font>("PixelMyth/Fonts/UiFont");
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
        }

        public static GameObject FocusTarget { get; private set; }

        // ------------------------------------------------------------ infrastructure

        public static void EnsureEventSystem(Transform parent)
        {
            if (EventSystem.current != null || Object.FindObjectOfType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            var module = go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        public static Canvas CreateCanvas(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            canvas.pixelPerfect = true;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f; // match height: 360 ref px = 1080 screen px = exact 3x
            scaler.referenceResolution = new Vector2(UiTheme.ReferenceWidth, UiTheme.ReferenceHeight);

            go.AddComponent<GraphicRaycaster>();
            go.AddComponent<UiScaleBinder>();
            return canvas;
        }

        // ------------------------------------------------------------ focus helpers

        public static void Focus(GameObject go)
        {
            FocusTarget = go;
            EventSystem es = EventSystem.current;
            if (es != null) es.SetSelectedGameObject(go);
        }

        /// <summary>If the mouse deselected everything, pressing a movement key re-selects the last focus target.</summary>
        public static void RecoverFocus(PixelMyth.Controls.InputService controls)
        {
            EventSystem es = EventSystem.current;
            if (es == null || controls == null) return;
            GameObject sel = es.currentSelectedGameObject;
            bool lost = sel == null || !sel.activeInHierarchy;
            if (lost && controls.Move.sqrMagnitude > 0.25f && FocusTarget != null && FocusTarget.activeInHierarchy)
                es.SetSelectedGameObject(FocusTarget);
        }

        // ------------------------------------------------------------ rect helpers

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static void Center(RectTransform rt, float width, float height = 0f)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, height);
        }

        public static LayoutElement Flex(Component c, float flexibleWidth = 1f)
        {
            var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.flexibleWidth = flexibleWidth;
            return le;
        }

        public static LayoutElement Fixed(Component c, float width, float height = -1f)
        {
            var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width; le.minWidth = width;
            if (height >= 0f) { le.preferredHeight = height; le.minHeight = height; }
            return le;
        }

        public static void Spacer(Transform parent, float height)
        {
            var rt = NewRect("Spacer", parent);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;
        }

        // ------------------------------------------------------------ visual elements

        public static Image Panel(Transform parent, string name, Color color)
        {
            var rt = NewRect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static void AddBorder(Graphic g, Color color)
        {
            var o = g.gameObject.AddComponent<Outline>();
            o.effectColor = color;
            o.effectDistance = new Vector2(1f, -1f);
            var img = g as Image;
            if (img != null && img.sprite == null) { img.sprite = BevelSprite(); img.type = Image.Type.Sliced; }   // Phase 12: bevelled panel
            AddFrame(g.transform);
        }

        // ---------------------------------------------------------------- Phase 12: pixel font sizes + bevel

        /// <summary>
        /// When the Loomscript pixel font is in use, sizes snap to its native multiples (9, 18, 27, 36): with the canvas at
        /// an exact 3x on 1080p every glyph pixel then lands on whole screen pixels. Other fonts keep the requested size.
        /// </summary>
        public static int PixelFontSize(int size)
        {
            if (Font == null || Font.name != "UiFont") return size;
            if (size < 16) return 9;
            return Mathf.Max(18, Mathf.RoundToInt(size / 9f) * 9);
        }

        private static Sprite _bevel;

        /// <summary>White-based sliced sprite: 1 px lighter top edge, 1 px darker bottom edge, faint dither. Tinted by Image.color.</summary>
        private static Sprite BevelSprite()
        {
            if (_bevel != null) return _bevel;
            const int n = 12;
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    byte v = 236;
                    if (y == n - 1) v = 255;                          // top highlight (texture rows are bottom-up)
                    else if (y == 0) v = 170;                         // bottom shade
                    else if (x == 0) v = 248;
                    else if (x == n - 1) v = 200;
                    else if (((x + y * 3) % 5) == 0) v = 224;         // faint weave dither
                    px[y * n + x] = new Color32(v, v, v, 255);
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return _bevel = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(2, 2, 2, 2));
        }

        // ---------------------------------------------------------------- Phase 9: antique-gold pixel frame

        private static Sprite _frame;

        /// <summary>
        /// Overlays the Gothic Loompunk frame (charcoal edge, antique-gold line, gold corner studs) on a bordered panel or
        /// button. A child Image (sliced, transparent centre) that ignores layout and raycasts, so panel fills, button
        /// colour transitions and layouts are untouched.
        /// </summary>
        public static void AddFrame(Transform parent)
        {
            if (parent == null || parent.Find("Frame") != null) return;
            RectTransform rt = NewRect("Frame", parent);
            Stretch(rt, -1f, -1f, -1f, -1f);
            rt.SetAsFirstSibling();
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = FrameSprite();
            img.type = Image.Type.Sliced;
            img.fillCenter = false;
            img.raycastTarget = false;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        }

        private static Sprite FrameSprite()
        {
            if (_frame != null) return _frame;
            const int n = 12, b = 4;
            var ink = new Color32(9, 10, 12, 255);
            var gold = new Color32(96, 72, 40, 255);          // muted antique gold trim
            var goldHi = new Color32(136, 102, 56, 255);
            var clear = new Color32(0, 0, 0, 0);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int edge = Mathf.Min(Mathf.Min(x, y), Mathf.Min(n - 1 - x, n - 1 - y));
                    bool corner = (x < 3 || x > n - 4) && (y < 3 || y > n - 4);
                    Color32 c = clear;
                    if (edge == 0) c = ink;
                    else if (edge == 1) c = gold;
                    if (corner && edge >= 1) c = goldHi;
                    px[y * n + x] = c;
                }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            // 100 px per unit: a 4 px border is 4 UI units at any UI scale
            _frame = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            return _frame;
        }

        public static Text Label(Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var rt = NewRect("Label", parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = PixelFontSize(size);
            if (size >= 16) { var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = UiTheme.Ink; sh.effectDistance = new Vector2(1f, -1f); }
            t.color = color;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            t.raycastTarget = false;
            return t;
        }

        public static VerticalLayoutGroup VStack(Transform parent, string name, float spacing, int padding = 0)
        {
            var rt = NewRect(name, parent);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = new RectOffset(padding, padding, padding, padding);
            v.childControlWidth = true; v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HRow(Transform parent, float height, float spacing = 6f)
        {
            var rt = NewRect("Row", parent);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            h.childAlignment = TextAnchor.MiddleLeft;
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;
            return h;
        }

        public static Button MakeButton(Transform parent, string label, UnityAction onClick, float height = 22f, int fontSize = 14)
        {
            Image img = Panel(parent, "Button_" + label, UiTheme.Button);
            AddBorder(img, UiTheme.Border);
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height; le.minHeight = height;

            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            ColorBlock cb = b.colors;
            cb.normalColor = UiTheme.Button;
            cb.highlightedColor = UiTheme.ButtonFocus;
            cb.selectedColor = UiTheme.ButtonFocus;
            cb.pressedColor = UiTheme.ButtonPressed;
            cb.disabledColor = UiTheme.ButtonDisabled;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.05f;
            b.colors = cb;

            Text t = Label(img.transform, label, fontSize, UiTheme.Text, TextAnchor.MiddleCenter);
            Stretch(t.rectTransform, 4, 0, 4, 0);
            b.onClick.AddListener(() => PixelMyth.Audio.GameAudio.Play(PixelMyth.Audio.Sfx.UiClick));
            if (onClick != null) b.onClick.AddListener(onClick);
            img.gameObject.AddComponent<UiHoverMarker>();          // Phase 12: gold needle marker on hover / selection
            return b;
        }

        public static Text ButtonText(Button b) => b.GetComponentInChildren<Text>();

        public static void SetButton(Button b, string label, bool interactable)
        {
            Text t = ButtonText(b);
            t.text = label;
            t.color = interactable ? UiTheme.Text : UiTheme.TextDim;
            b.interactable = interactable;
        }

        /// <summary>Row-style button: label on the left, value on the right (used by Settings).</summary>
        public static Button ValueButton(Transform parent, string label, out Text value, float height = 18f)
        {
            Button b = MakeButton(parent, label, null, height, 12);
            Text left = ButtonText(b);
            left.alignment = TextAnchor.MiddleLeft;
            Stretch(left.rectTransform, 6, 0, 6, 0);
            value = Label(b.transform, "", 12, UiTheme.Cyan, TextAnchor.MiddleRight);
            Stretch(value.rectTransform, 6, 0, 6, 0);
            return b;
        }

        public static Slider MakeSlider(Transform parent, float min, float max, float value, UnityAction<float> onChanged, float width = 150f)
        {
            RectTransform root = NewRect("Slider", parent);
            Fixed(root, width, 14f);
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.055f, 1f);
            AddBorder(bg, UiTheme.Border);

            RectTransform fillArea = NewRect("Fill Area", root);
            Stretch(fillArea, 2, 2, 2, 2);
            Image fill = Panel(fillArea, "Fill", UiTheme.Gold);
            fill.raycastTarget = false;
            Stretch(fill.rectTransform);

            RectTransform handleArea = NewRect("Handle Slide Area", root);
            Stretch(handleArea, 4, 0, 4, 0);
            Image handle = Panel(handleArea, "Handle", UiTheme.Text);
            RectTransform hrt = handle.rectTransform;
            hrt.anchorMin = new Vector2(0f, 0f);
            hrt.anchorMax = new Vector2(0f, 1f);
            hrt.sizeDelta = new Vector2(8f, 0f);

            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = hrt;
            s.targetGraphic = handle;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = min; s.maxValue = max;
            s.SetValueWithoutNotify(value);
            ColorBlock cb = s.colors;
            cb.highlightedColor = UiTheme.Gold;
            cb.selectedColor = UiTheme.Gold;
            cb.disabledColor = UiTheme.TextDim;
            s.colors = cb;
            if (onChanged != null) s.onValueChanged.AddListener(onChanged);
            return s;
        }
    }
}
