using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>Builds uGUI hierarchies in code with the game's look.</summary>
    public static class Ui
    {
        private static Font _font, _display;
        private static bool _ownFonts;
        /// <summary>Bold text this big or bigger is set in the display face (titles, scores, call-outs).</summary>
        private const int DisplaySize = 56;
        public static readonly Vector2 Reference = new Vector2(1920f, 1080f);

        public static readonly Color ButtonGreen = new Color(0.18f, 0.74f, 0.33f);
        public static readonly Color ButtonBlue = new Color(0.18f, 0.5f, 0.96f);
        public static readonly Color ButtonGrey = new Color(0.3f, 0.34f, 0.48f);
        public static readonly Color ButtonRed = new Color(0.88f, 0.3f, 0.3f);
        public static readonly Color ChipOn = new Color(0.18f, 0.55f, 1f);
        public static readonly Color ChipOff = new Color(0.2f, 0.24f, 0.36f);

        /// <summary>The text face for labels, buttons and body copy: a condensed sports sans.</summary>
        public static Font Font
        {
            get
            {
                if (_font == null) LoadFonts();
                return _font;
            }
        }

        /// <summary>The heavy headline face for titles, the score and call-outs.</summary>
        public static Font Display
        {
            get
            {
                if (_display == null) LoadFonts();
                return _display;
            }
        }

        private static void LoadFonts()
        {
            _font = Resources.Load<Font>("Fonts/Oswald-Bold");
            _display = Resources.Load<Font>("Fonts/Anton");
            _ownFonts = _font != null;
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_display == null) _display = _font;
        }

        public static void EnsureEventSystem()
        {
            if (EventSystem.current != null || UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<InputSystemUIInputModule>();
        }

        public static Canvas Canvas(string name, int sortOrder, bool physicalSize = false)
        {
            EnsureEventSystem();
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            if (physicalSize)
            {
                // Touch controls are sized from the screen height (70 units tall, so 1 unit is about 1 mm on a
                // phone held sideways). Many phones and all browsers report a wrong DPI, which made
                // millimetre-sized buttons far too big on some devices; a share of the screen is the same everywhere.
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(150f, 70f);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 1f;
            }
            else
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                // Expand: the 1920x1080 design box always fits inside the screen, whatever its shape
                // (16:9, 4:3, ultrawide, a browser iframe), so nothing is ever cut off or overlaps.
                scaler.referenceResolution = Reference;
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            }
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>A full-screen child that follows Screen.safeArea (notches, rounded corners).</summary>
        public static RectTransform SafeArea(Transform canvas)
        {
            var rt = Rect("SafeArea", canvas);
            Stretch(rt);
            rt.gameObject.AddComponent<SafeAreaFitter>();
            return rt;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static Image Image(string name, Transform parent, Color color, Sprite sprite = null, bool raycast = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        /// <summary>A framed card: rounded, a faint light rim and a soft drop shadow.</summary>
        public static Image Panel(string name, Transform parent, Color color)
        {
            var img = Image(name, parent, color, Textures.RoundedSprite(), true);
            var rim = img.gameObject.AddComponent<Outline>();
            rim.effectColor = new Color(1f, 1f, 1f, 0.07f);
            rim.effectDistance = new Vector2(3f, -3f);
            var drop = img.gameObject.AddComponent<Shadow>();
            drop.effectColor = new Color(0f, 0f, 0f, 0.35f);
            drop.effectDistance = new Vector2(0f, -12f);
            return img;
        }

        /// <summary>A centred card of a fixed design size with a title bar; returns the card.</summary>
        public static Image Card(string name, Transform parent, string title, Vector2 size, float y = 0f)
        {
            var panel = Panel(name, parent, Palette.Panel);
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, y), size);
            var bar = Image("TitleBar", panel.transform, new Color(1f, 1f, 1f, 0.06f), Textures.RoundedSprite());
            bar.rectTransform.anchorMin = new Vector2(0f, 1f);
            bar.rectTransform.anchorMax = new Vector2(1f, 1f);
            bar.rectTransform.pivot = new Vector2(0.5f, 1f);
            bar.rectTransform.offsetMin = new Vector2(12f, -TitleBarHeight);
            bar.rectTransform.offsetMax = new Vector2(-12f, -12f);
            var t = Text("Title", bar.transform, title, 64, Color.white);
            Stretch(t.rectTransform);
            return panel;
        }

        public const float TitleBarHeight = 130f;

        /// <summary>A labelled row: name on the left, a horizontal group of controls on the right.</summary>
        public static RectTransform LabeledRow(Transform parent, string label, float height, float labelWidth = 330f)
        {
            var row = Rect(label + "Row", parent);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            Size(row, height);
            var l = Text("Label", row, label, 38, Palette.Gold, TextAnchor.MiddleLeft);
            var le = l.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = labelWidth;
            var controls = Rect("Controls", row);
            var cle = controls.gameObject.AddComponent<LayoutElement>();
            cle.flexibleWidth = 1f;
            HStack(controls, 18f);
            return controls;
        }

        public static Text Text(string name, Transform parent, string text, int size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold, bool outline = true)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = size >= DisplaySize && style == FontStyle.Bold ? Display : Font;
            if (_ownFonts)
            {
                // Both faces are already heavy, so asking for bold again would only smear them; and their tall
                // line box is tightened so wrapped text keeps the rhythm the layouts were drawn for.
                style = style == FontStyle.Bold ? FontStyle.Normal : style == FontStyle.BoldAndItalic ? FontStyle.Italic : style;
                t.lineSpacing = 0.82f;
            }
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0f, 0f, 0f, 0.55f);
                o.effectDistance = new Vector2(2f, -2f);
            }
            return t;
        }

        public static Button Button(string name, Transform parent, string label, Color color, Action onClick, int fontSize = 44)
        {
            var img = Image(name, parent, color, Textures.GlossySprite(), true);
            // A darker lip under the face makes it read as a pressable, chunky button.
            var lip = img.gameObject.AddComponent<Shadow>();
            lip.effectColor = new Color(0f, 0f, 0f, 0.38f);
            lip.effectDistance = new Vector2(0f, -7f);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.1f, 1.1f, 1.1f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f);
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
            var nav = btn.navigation;
            nav.mode = Navigation.Mode.None; // no sticky "selected" tint after a mouse click
            btn.navigation = nav;
            var t = Text("Label", img.transform, label, fontSize, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            Stretch(t.rectTransform, 10f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = fontSize;
            t.resizeTextMinSize = Mathf.Max(14, fontSize / 2);
            t.verticalOverflow = VerticalWrapMode.Truncate;
            var ts = t.gameObject.AddComponent<Shadow>();
            ts.effectColor = new Color(0f, 0f, 0f, 0.4f);
            ts.effectDistance = new Vector2(0f, -3f);
            btn.onClick.AddListener(() =>
            {
                AudioDirector.Instance?.PlayClick();
                onClick?.Invoke();
            });
            img.gameObject.AddComponent<ButtonPop>();
            return btn;
        }

        public static void SetLabel(Button b, string text)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.text = text;
        }

        public static InputField Input(string name, Transform parent, string placeholder, int fontSize = 48, int characterLimit = 16)
        {
            var bg = Image(name, parent, new Color(1f, 1f, 1f, 0.92f), Textures.RoundedSprite(), true);
            var field = bg.gameObject.AddComponent<InputField>();
            var text = Text("Text", bg.transform, "", fontSize, Palette.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            Stretch(text.rectTransform, 12f);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ph = Text("Placeholder", bg.transform, placeholder, fontSize, new Color(0.2f, 0.25f, 0.35f, 0.5f), TextAnchor.MiddleCenter, FontStyle.Italic, false);
            Stretch(ph.rectTransform, 12f);
            field.textComponent = text;
            field.placeholder = ph;
            field.characterLimit = characterLimit;
            field.lineType = InputField.LineType.SingleLine;
            return field;
        }

        public static VerticalLayoutGroup VStack(RectTransform rt, float spacing, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childAlignment = align;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return v;
        }

        public static HorizontalLayoutGroup HStack(RectTransform rt, float spacing)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            return h;
        }

        public static LayoutElement Size(Component c, float minHeight, float prefWidth = -1f)
        {
            var le = c.gameObject.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = minHeight;
            le.flexibleHeight = 0f; // a fixed-height row never soaks up spare space in a vertical stack
            if (prefWidth > 0) le.preferredWidth = prefWidth;
            return le;
        }

        /// <summary>A world-space canvas for in-stadium text (boards, scoreboard).</summary>
        public static Canvas WorldCanvas(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(100f, 100f);
            rt.localScale = Vector3.one;
            return c;
        }

        /// <summary>World text: <paramref name="height"/> metres tall, placed by a world-space transform.</summary>
        public static Text WorldText(Canvas canvas, string text, Vector3 pos, Quaternion rot, float width, float height, Color color, int fontSize = 64)
        {
            const float pixelsPerMetre = 100f;
            var t = Text("Text", canvas.transform, text, fontSize, color, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            var rt = t.rectTransform;
            rt.sizeDelta = new Vector2(width * pixelsPerMetre, height * pixelsPerMetre);
            rt.localScale = Vector3.one / pixelsPerMetre;
            rt.position = pos;
            rt.rotation = rot;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 8;
            t.resizeTextMaxSize = fontSize;
            return t;
        }
    }
}
