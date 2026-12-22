using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>
    /// Floating joystick: put your thumb down anywhere in its zone (left 45% of the screen) and drag.
    /// </summary>
    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public Vector2 Value { get; private set; }
        public bool Active { get; private set; }

        private RectTransform _zone, _base, _knob;
        private Vector2 _origin;
        private Vector2 _restPos;
        private Canvas _canvas;
        private const float RadiusUnits = 9f; // canvas units: the controls canvas is 70 units tall

        /// <summary>Maps a drag in pixels to a stick value: zero inside the dead zone, rescaled outside, unit-clamped.</summary>
        public static Vector2 Map(Vector2 dragPixels, float radiusPixels, float deadZone = 0.12f)
        {
            if (radiusPixels <= 0f) return Vector2.zero;
            Vector2 v = dragPixels / radiusPixels;
            float mag = v.magnitude;
            if (mag < deadZone || mag < 1e-6f) return Vector2.zero;
            float clamped = Mathf.Min(mag, 1f);
            float scaled = (clamped - deadZone) / (1f - deadZone);
            return v / mag * scaled;
        }

        public static VirtualJoystick Create(RectTransform parent)
        {
            var zone = Ui.Rect("JoystickZone", parent);
            zone.anchorMin = new Vector2(0f, 0f);
            zone.anchorMax = new Vector2(0.45f, 0.78f);
            zone.offsetMin = zone.offsetMax = Vector2.zero;
            var hit = zone.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var js = zone.gameObject.AddComponent<VirtualJoystick>();
            js._zone = zone;

            var b = Ui.Image("Base", zone, new Color(1f, 1f, 1f, 0.18f), Textures.CircleSprite());
            js._base = Ui.Place(b.rectTransform, new Vector2(0f, 0f), new Vector2(17f, 16f), Vector2.one * RadiusUnits * 2f, new Vector2(0.5f, 0.5f));
            var ring = Ui.Image("Ring", b.transform, new Color(1f, 1f, 1f, 0.45f), Textures.RingSprite());
            Ui.Stretch(ring.rectTransform);
            var k = Ui.Image("Knob", b.transform, new Color(1f, 1f, 1f, 0.75f), Textures.CircleSprite());
            js._knob = Ui.Place(k.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * RadiusUnits * 0.95f);
            js._restPos = js._base.anchoredPosition;
            return js;
        }

        private float RadiusPixels()
        {
            if (_canvas == null) _canvas = GetComponentInParent<Canvas>();
            // Canvas scale times the BUTTON SIZE setting (the zone sits inside a ScaledFill).
            return RadiusUnits * Mathf.Abs(_zone.lossyScale.x);
        }

        public void OnPointerDown(PointerEventData e)
        {
            Active = true;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_zone, e.position, e.pressEventCamera, out var local);
            _origin = e.position;
            _base.anchoredPosition = local - _zone.rect.min;
            _knob.anchoredPosition = Vector2.zero;
            _base.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.28f);
            Value = Vector2.zero;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!Active) return;
            Vector2 drag = e.position - _origin;
            float r = RadiusPixels();
            Value = Map(drag, r);
            Vector2 knob = Vector2.ClampMagnitude(drag, r) / Mathf.Max(0.001f, Mathf.Abs(_zone.lossyScale.x));
            _knob.anchoredPosition = knob;
        }

        public void OnPointerUp(PointerEventData e) => Release();

        public void Release()
        {
            Active = false;
            Value = Vector2.zero;
            if (_knob != null) _knob.anchoredPosition = Vector2.zero;
            if (_base != null)
            {
                _base.anchoredPosition = _restPos;
                _base.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.18f);
            }
        }

        private void OnDisable() => Release();
    }
}
