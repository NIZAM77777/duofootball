using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Fills its parent while drawing everything inside at <see cref="GameSettings.TouchControlScale"/>: the
    /// on-screen controls keep their layout (joystick bottom-left, buttons bottom-right) at any chosen size.
    /// </summary>
    [ExecuteAlways]
    public sealed class ScaledFill : MonoBehaviour
    {
        private RectTransform _rt;

        private void LateUpdate()
        {
            if (_rt == null) _rt = (RectTransform)transform;
            var parent = _rt.parent as RectTransform;
            if (parent == null) return;
            float s = GameSettings.TouchControlScale;
            _rt.anchorMin = Vector2.zero;
            _rt.anchorMax = Vector2.one;
            _rt.pivot = new Vector2(0.5f, 0f);
            _rt.localScale = new Vector3(s, s, 1f);
            // A rect 1/s the parent's size, so after scaling it covers the parent exactly.
            _rt.sizeDelta = parent.rect.size * (1f / s - 1f);
            _rt.anchoredPosition = Vector2.zero;
        }
    }
}
