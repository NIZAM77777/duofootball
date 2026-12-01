using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Broadcast-style camera: angled ~55° down from the near touchline, framing the pitch width, sliding along the
    /// length to follow the action (clamped so each goal area stays readable). Supports punch-in and shake.
    /// </summary>
    public sealed class MatchCamera : MonoBehaviour
    {
        public float Pitch = 55f;
        public float Distance = 34f;
        public float FieldOfView = 40f;
        public float MaxFollowX = 9f;
        public float FollowSharpness = 3.5f;

        /// <summary>Returns the world point to follow (usually the controlled footballer, blended with the ball).</summary>
        public System.Func<Vector3> Target;

        public Camera Cam { get; private set; }

        private float _x;
        private float _punch, _punchTarget;
        private float _shake;
        private Vector3 _focusOverride;
        private float _focusWeight;

        public static MatchCamera Create(Transform parent = null)
        {
            var go = new GameObject("MatchCamera");
            if (parent != null) go.transform.SetParent(parent, false);
            go.tag = "MainCamera";
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Palette.SkyTop;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 200f;
            go.AddComponent<AudioListener>();
            var mc = go.AddComponent<MatchCamera>();
            mc.Cam = cam;
            cam.fieldOfView = mc.FieldOfView;
            mc.Snap();
            return mc;
        }

        private void Awake()
        {
            if (Cam == null) Cam = GetComponent<Camera>();
        }

        public void Punch(float amount = 1f) => _punchTarget = Mathf.Max(_punchTarget, amount);
        public void Shake(float amount = 0.4f) => _shake = Mathf.Max(_shake, amount);

        /// <summary>Pulls the framing toward a point (e.g. the goal just scored) with the given weight 0..1.</summary>
        public void Focus(Vector3 point, float weight)
        {
            _focusOverride = point;
            _focusWeight = Mathf.Clamp01(weight);
        }

        public void Snap()
        {
            _x = DesiredX();
            Apply(0f);
        }

        private float DesiredX()
        {
            var t = Target != null ? Target() : Vector3.zero;
            if (_focusWeight > 0f) t = Vector3.Lerp(t, _focusOverride, _focusWeight);
            return Mathf.Clamp(t.x * 0.7f, -MaxFollowX, MaxFollowX);
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            _x = Mathf.Lerp(_x, DesiredX(), 1f - Mathf.Exp(-FollowSharpness * dt));
            _punch = Mathf.Lerp(_punch, _punchTarget, 1f - Mathf.Exp(-8f * dt));
            _punchTarget = Mathf.MoveTowards(_punchTarget, 0f, dt * 0.7f);
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.5f);
            _focusWeight = Mathf.MoveTowards(_focusWeight, 0f, dt * 0.25f);
            Apply(dt);
        }

        private void Apply(float dt)
        {
            if (Cam == null) Cam = GetComponent<Camera>();
            var rot = Quaternion.Euler(Pitch, 0f, 0f);
            float dist = Distance * (1f - 0.28f * _punch);
            var look = new Vector3(_x, 0f, -0.6f);
            var pos = look - rot * Vector3.forward * dist;
            if (_shake > 0f)
            {
                float t = Time.unscaledTime * 45f;
                pos += new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * _shake;
            }
            transform.SetPositionAndRotation(pos, rot);
            // Keep the whole pitch width in frame on any aspect ratio.
            float aspect = Cam.aspect > 0.1f ? Cam.aspect : 16f / 9f;
            Cam.fieldOfView = FieldOfView * Mathf.Clamp(1.78f / aspect, 0.85f, 1.35f);
        }
    }
}
