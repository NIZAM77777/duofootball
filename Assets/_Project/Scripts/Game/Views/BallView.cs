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
        private Transform _aura;
        private Material _auraMat;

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
            var sphere = Shapes.Primitive(PrimitiveType.Sphere, transform, Vector3.zero, Vector3.one * _radius * 2f,
                Mat.LitTextured(Textures.Ball(), Color.white, 0.55f), "BallMesh");
            sphere.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            _mesh = sphere.transform;

            // DUO LINK aura: the ball glows in the colour of the pair whose link is charged.
            _auraMat = new Material(Mat.Particles(true)) { name = "BallAura" };
            _auraMat.mainTexture = Textures.SoftTexture();
            var aura = Shapes.Primitive(PrimitiveType.Quad, transform, Vector3.zero, Vector3.one * _radius * 6f, _auraMat, "Aura");
            aura.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _aura = aura.transform;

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

        private void UpdateAura()
        {
            var sim = _runner.Sim;
            int? who = sim.Possession.OwnerId ?? sim.Possession.LastTouchId;
            int charge = 0;
            Core.Team team = Core.Team.Blue;
            if (who is int id) { team = sim.Players[id].Team; charge = sim.Links.Charge(team); }
            float level = charge / (float)sim.Config.LinkMaxCharge;
            var cam = Camera.main;
            if (cam != null) _aura.rotation = cam.transform.rotation;
            float pulse = 1f + 0.15f * Mathf.Sin(Time.time * (6f + 8f * level));
            _aura.localScale = Vector3.one * _radius * (3f + 4f * level) * pulse;
            var c = Color.Lerp(Palette.TeamColor(team), Color.white, 0.25f);
            c.a = level * 0.9f;
            _auraMat.SetColor("_BaseColor", c);
            _aura.gameObject.SetActive(charge > 0);
            if (charge >= sim.Config.LinkMaxCharge)
            {
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Palette.TeamColor(team), 1) },
                    new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0f, 1) });
                _trail.colorGradient = g;
                _trail.emitting = speed2(sim) > 6f && sim.Possession.OwnerId == null;
            }
        }

        private static float speed2(Core.MatchSim sim) => new System.Numerics.Vector2(sim.Ball.Velocity.X, sim.Ball.Velocity.Z).Length();

        private void LateUpdate()
        {
            if (_runner == null || _runner.Sim == null) return;
            var pos = _runner.BallPosition;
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
            if (_runner.Sim.Config.LinkEnabled) UpdateAura(); else _aura.gameObject.SetActive(false);
            _lastPos = pos;
        }
    }
}
