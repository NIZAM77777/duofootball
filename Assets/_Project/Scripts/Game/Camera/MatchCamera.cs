using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Broadcast-style camera: angled down from the near touchline, close enough that the footballers read as
    /// characters rather than dots. It follows the action along the pitch and (in a match) across it, leads a
    /// little in the direction of play, and eases back when the ball is far from the player so both stay in view.
    /// Supports punch-in and shake.
    /// </summary>
    public sealed class MatchCamera : MonoBehaviour
    {
        public float Pitch = 40f;
        public float Distance = 22f;
        public float FieldOfView = 40f;
        public float MaxFollowX = 9f;
        /// <summary>How far the framing may slide toward the far touchline; 0 keeps it on the centre line.</summary>
        public float MaxFollowZ = 0f;
        /// <summary>How far it may slide toward the near touchline. The view is foreshortened, so less pitch shows
        /// below the centre of the screen than above it and the near side needs more travel.</summary>
        public float MaxFollowZNear = 0f;
        /// <summary>How much of the target's offset from the centre the camera follows (1 = fully).</summary>
        public float FollowFactor = 0.7f;
        public float FollowSharpness = 3.5f;
        /// <summary>Seconds of travel the framing looks ahead of the target (0 = none).</summary>
        public float LeadSeconds = 0f;
        /// <summary>How much further back the camera sits when the play is fully stretched.</summary>
        public float WideBoost = 0.22f;

        /// <summary>Returns the world point to follow (usually the controlled footballer, blended with the ball).</summary>
        public System.Func<Vector3> Target;
        /// <summary>Returns how stretched the play is, in metres (player to ball); the camera eases back for it.</summary>
        public System.Func<float> Spread;

        public Camera Cam { get; private set; }

        private Vector2 _pos, _vel;
        private Vector3 _lastTarget;
        private Vector2 _lead;
        private bool _hasLast;
        private float _wide;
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
            cam.backgroundColor = new Color(0.03f, 0.05f, 0.1f);
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 400f;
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
            _lead = Vector2.zero;
            _hasLast = false;
            _vel = Vector2.zero;
            _pos = Desired(0f);
            _wide = WideTarget();
            Apply();
        }

        private float WideTarget() => Spread != null ? Mathf.InverseLerp(5f, 18f, Spread()) : 0f;

        private Vector2 Desired(float dt)
        {
            var t = Target != null ? Target() : Vector3.zero;
            if (LeadSeconds > 0f && dt > 1e-5f)
            {
                // Look ahead along the target's travel. A kickoff teleport is not travel: ignore big jumps.
                Vector3 d = _hasLast ? t - _lastTarget : Vector3.zero;
                var v = d.sqrMagnitude > 9f ? Vector2.zero : new Vector2(d.x, d.z) / dt;
                var lead = Vector2.ClampMagnitude(v * LeadSeconds, 3.5f);
                _lead = Vector2.Lerp(_lead, lead, 1f - Mathf.Exp(-3f * dt));
            }
            _lastTarget = t;
            _hasLast = true;
            if (_focusWeight > 0f) t = Vector3.Lerp(t, _focusOverride, _focusWeight);
            float lw = 1f - _focusWeight;
            return new Vector2(
                Mathf.Clamp(t.x * FollowFactor + _lead.x * lw, -MaxFollowX, MaxFollowX),
                Mathf.Clamp(t.z * FollowFactor + _lead.y * lw, -MaxFollowZNear, MaxFollowZ));
        }

        private void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt > 0f)
            {
                var want = Desired(dt);
                _pos = Vector2.SmoothDamp(_pos, want, ref _vel, 1f / Mathf.Max(0.1f, FollowSharpness), Mathf.Infinity, dt);
                _wide = Mathf.Lerp(_wide, WideTarget(), 1f - Mathf.Exp(-1.8f * dt));
            }
            _punch = Mathf.Lerp(_punch, _punchTarget, 1f - Mathf.Exp(-8f * dt));
            _punchTarget = Mathf.MoveTowards(_punchTarget, 0f, dt * 0.7f);
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 1.5f);
            _focusWeight = Mathf.MoveTowards(_focusWeight, 0f, dt * 0.25f);
            Apply();
        }

        private void Apply()
        {
            if (Cam == null) Cam = GetComponent<Camera>();
            var rot = Quaternion.Euler(Pitch, 0f, 0f);
            float dist = Distance * (1f + WideBoost * _wide) * (1f - 0.28f * _punch);
            // Aim at waist height so a footballer at the target sits in the middle of the screen.
            var look = new Vector3(_pos.x, 0.8f, _pos.y);
            var pos = look - rot * Vector3.forward * dist;
            if (_shake > 0f)
            {
                float t = Time.unscaledTime * 45f;
                pos += new Vector3(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f, 0f) * _shake;
            }
            transform.SetPositionAndRotation(pos, rot);
            // Keep the same width of pitch in frame on any aspect ratio.
            float aspect = Cam.aspect > 0.1f ? Cam.aspect : 16f / 9f;
            Cam.fieldOfView = FieldOfView * Mathf.Clamp(1.78f / aspect, 0.85f, 1.35f);
        }
    }
}
