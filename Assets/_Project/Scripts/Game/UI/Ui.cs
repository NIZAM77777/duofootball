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
        private static Font _font;

        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                return _font;
            }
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
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPhysicalSize;
                scaler.physicalUnit = CanvasScaler.Unit.Millimeters;
                scaler.fallbackScreenDPI = 160f;
                scaler.defaultSpriteDPI = 160f;
            }
            else
            {
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 1f;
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

        public static Image Panel(string name, Transform parent, Color color) =>
            Image(name, parent, color, Textures.RoundedSprite(), true);

        public static Text Text(string name, Transform parent, string text, int size, Color color,
            TextAnchor align = TextAnchor.MiddleCenter, FontStyle style = FontStyle.Bold, bool outline = true)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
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
            var img = Image(name, parent, color, Textures.RoundedSprite(), true);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            colors.fadeDuration = 0.05f;
            btn.colors = colors;
            var t = Text("Label", img.transform, label, fontSize, Color.white);
            Stretch(t.rectTransform);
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
