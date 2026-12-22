using UnityEngine;

namespace MFR.Game
{
    /// <summary>The ball: follows the interpolated sim position, rolls with its velocity and trails on fast shots.</summary>
    public sealed class BallView : MonoBehaviour
    {
        private IMatchView _runner;
        private Transform _mesh;
        private TrailRenderer _trail;
        private Vector3 _lastPos;
        private float _radius;

        public static BallView Create(IMatchView runner, Transform parent)
        {
            var go = new GameObject("Ball");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<BallView>();
            v.Build(runner);
            return v;
        }

        private void Build(IMatchView runner)
        {
            _runner = runner;
            _radius = runner.Sim.Config.BallRadius;
            var skin = Mat.LitTextured(Textures.Ball(), Color.white, 0.55f);
            ContentPack.Bind(skin, "ball");
            var sphere = Shapes.Primitive(PrimitiveType.Sphere, transform, Vector3.zero, Vector3.one * _radius * 2f, skin, "BallMesh");
            sphere.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            _mesh = sphere.transform;

            _trail = gameObject.AddComponent<TrailRenderer>();
            _trail.time = 0.22f;
            _trail.minVertexDistance = 0.1f;
            _trail.widthCurve = new AnimationCurve(new Keyframe(0, _radius * 1.6f), new Keyframe(1, 0f));
            _trail.sharedMaterial = Mat.Particles(true);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.95f, 0.7f), 0), new GradientColorKey(new Color(1f, 0.6f, 0.2f), 1) },
                new[] { new GradientAlphaKey(0.8f, 0), new GradientAlphaKey(0f, 1) });
            _trail.colorGradient = g;
            _trail.emitting = false;
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            transform.position = runner.BallPosition;
            _lastPos = transform.position;
        }

        public Vector3 Position => transform.position;

        private void LateUpdate()
        {
            if (_runner == null || _runner.Sim == null) return;
            var pos = _runner.BallPosition;
            var sim = _runner.Sim;
            // A goalkeeper holding the ball carries it in their hands, not at their feet.
            if (sim.Possession.OwnerId is int owner && sim.Players[owner].IsKeeper && Core.PossessionRules.KeeperInBox(sim.Players[owner], sim.Config))
            {
                var k = sim.Players[owner];
                pos = _runner.PlayerPosition(owner) + new Vector3(k.Facing.X, 0f, k.Facing.Y) * 0.32f + Vector3.up * 1.05f;
            }
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 delta = pos - _lastPos;
            if (delta.sqrMagnitude > 25f) { _trail.Clear(); delta = Vector3.zero; } // kickoff teleport
            transform.position = pos;
            Vector3 flat = new Vector3(delta.x, 0, delta.z);
            if (flat.sqrMagnitude > 1e-8f)
            {
                Vector3 axis = Vector3.Cross(Vector3.up, flat.normalized);
                float angle = flat.magnitude / _radius * Mathf.Rad2Deg;
                _mesh.rotation = Quaternion.AngleAxis(angle, axis) * _mesh.rotation;
            }
            var v = _runner.Sim.Ball.Velocity;
            float speed = new System.Numerics.Vector2(v.X, v.Z).Length();
            _trail.emitting = speed > 17f && _runner.Sim.Possession.OwnerId == null;
            _lastPos = pos;
        }
    }
}
