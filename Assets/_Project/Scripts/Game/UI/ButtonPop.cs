using UnityEngine;
using UnityEngine.EventSystems;

namespace MFR.Game
{
    /// <summary>A small grow on mouse-over and a squash on press, for tactile UI buttons.</summary>
    public sealed class ButtonPop : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        private bool _over, _down;

        public void OnPointerDown(PointerEventData e) => _down = true;
        public void OnPointerUp(PointerEventData e) => _down = false;
        public void OnPointerEnter(PointerEventData e) => _over = e.pointerId < 0; // mouse only, not touches
        public void OnPointerExit(PointerEventData e) { _over = false; _down = false; }

        private void OnDisable()
        {
            _over = _down = false;
            transform.localScale = Vector3.one;
        }

        private void Update()
        {
            float target = _down ? 0.93f : _over ? 1.04f : 1f;
            float s = Mathf.Lerp(transform.localScale.x, target, 1f - Mathf.Exp(-25f * Time.unscaledDeltaTime));
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
