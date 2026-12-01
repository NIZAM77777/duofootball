using UnityEngine;

namespace MFR.Game
{
    /// <summary>Makes the back net billow when the ball hits it.</summary>
    public sealed class GoalNet : MonoBehaviour
    {
        private Transform _back;
        private Vector3 _restScale;
        private float _wobble;

        public void Init(Transform back)
        {
            _back = back;
            _restScale = back.localScale;
        }

        public void Billow(float strength = 1f) => _wobble = Mathf.Max(_wobble, strength);

        private void Update()
        {
            if (_back == null || _wobble <= 0.001f) return;
            _wobble = Mathf.MoveTowards(_wobble, 0f, Time.deltaTime * 1.6f);
            float s = 1f + Mathf.Sin(Time.time * 28f) * 0.06f * _wobble;
            _back.localScale = new Vector3(_restScale.x * s, _restScale.y * (2f - s), _restScale.z);
        }
    }
}
