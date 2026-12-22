using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>A round on-screen action button sized in millimetres (the HUD canvas uses physical units).</summary>
    public sealed class ActionButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool Held { get; private set; }
        public event Action Pressed;
        public event Action Released;

        public Image Fill { get; private set; }
        public Image Face { get; private set; }
        private Color _color;

        public static ActionButton Create(RectTransform parent, string label, Color color, float diameterMm, Vector2 posMm)
        {
            var face = Ui.Image(label + "Button", parent, new Color(color.r, color.g, color.b, 0.78f), Textures.CircleSprite(), true);
            Ui.Place(face.rectTransform, new Vector2(1f, 0f), posMm, Vector2.one * diameterMm, new Vector2(0.5f, 0.5f));
            // Invisible touch margin: the buttons look small but stay easy to hit with a thumb.
            var hit = Ui.Image("Hit", face.transform, new Color(0f, 0f, 0f, 0f), null, true);
            Ui.Stretch(hit.rectTransform, -1.3f);
            var ring = Ui.Image("Ring", face.transform, new Color(1f, 1f, 1f, 0.6f), Textures.RingSprite());
            Ui.Stretch(ring.rectTransform);
            var fill = Ui.Image("Charge", face.transform, Palette.Gold, Textures.RingSprite());
            Ui.Stretch(fill.rectTransform, -1.2f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillAmount = 0f;
            var text = Ui.Text("Label", face.transform, label, 3, Color.white);
            Ui.Stretch(text.rectTransform);
            text.fontSize = Mathf.RoundToInt(Mathf.Clamp(diameterMm * 0.21f, 1.7f, 3.2f) * 10f);
            text.rectTransform.localScale = Vector3.one * 0.1f;
            text.rectTransform.sizeDelta = new Vector2(diameterMm * 9f, diameterMm * 9f);
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            text.rectTransform.anchoredPosition = Vector2.zero;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.raycastTarget = false;
            var outline = text.GetComponent<Outline>();
            if (outline != null) outline.effectDistance = new Vector2(1.5f, -1.5f);

            var b = face.gameObject.AddComponent<ActionButton>();
            b.Face = face;
            b.Fill = fill;
            b._color = color;
            return b;
        }

        public void OnPointerDown(PointerEventData e)
        {
            Held = true;
            Face.color = new Color(_color.r, _color.g, _color.b, 1f);
            transform.localScale = Vector3.one * 0.92f;
            Pressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData e) => Up();
        public void OnPointerExit(PointerEventData e)
        {
            // Keep a held button held if the thumb slides a little; release only on lift.
        }

        private void Up()
        {
            if (!Held) return;
            Held = false;
            Face.color = new Color(_color.r, _color.g, _color.b, 0.78f);
            transform.localScale = Vector3.one;
            Released?.Invoke();
        }

        private void OnDisable() => Up();
    }
}
