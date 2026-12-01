using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// A stylised low-poly footballer (big head, team kit, boots, hair variants, four skin tones) assembled from
    /// primitives and animated procedurally from the sim state: run, sprint, kick, tackle, stunned and celebrate.
    /// </summary>
    public sealed class FootballerView : MonoBehaviour
    {
        public int Index { get; private set; }
        public Team Team { get; private set; }
        public bool Controlled { get; set; }

        /// <summary>Cartoon footballers are drawn a bit bigger than their 0.4 m collision radius so they read on phones.</summary>
        public const float VisualScale = 1.3f;

        private IMatchView _runner;
        private Transform _body, _hips, _legL, _legR, _armL, _armR, _head;
        private GameObject _ring;
        private float _stride;
        private float _kickT = -1f, _tackleT = -1f;
        private float _yaw;
        private float _celebrateSeed;

        public static FootballerView Create(IMatchView runner, int index, Team team, int look, Transform parent)
        {
            var go = new GameObject($"Footballer_{index}_{team}");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<FootballerView>();
            v.Build(runner, index, team, look);
            return v;
        }

        private void Build(IMatchView runner, int index, Team team, int look)
        {
            _runner = runner;
            Index = index;
            Team = team;
            _celebrateSeed = look * 1.37f;
            var rng = new System.Random(look * 977 + 13);
            Color kit = Palette.TeamColor(team);
            Color kitDark = Palette.TeamDark(team);
            Color skin = Palette.Skin[rng.Next(Palette.Skin.Length)];
            Color hair = Palette.Hair[rng.Next(Palette.Hair.Length)];
            var mKit = Mat.Lit(kit, 0.35f);
            var mKitDark = Mat.Lit(kitDark, 0.3f);
            var mSkin = Mat.Lit(skin, 0.2f);
            var mHair = Mat.Lit(hair, 0.15f);
            var mBoot = Mat.Lit(index % 2 == 0 ? Palette.Ink : Color.white, 0.6f);
            var mInk = Mat.Lit(Palette.Ink, 0.8f);
            var mSock = Mat.Lit(Color.white, 0.3f);

            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);
            _body.localScale = Vector3.one * VisualScale;

            _hips = new GameObject("Hips").transform;
            _hips.SetParent(_body, false);
            _hips.localPosition = new Vector3(0, 0.74f, 0);

            _legL = Limb(_hips, new Vector3(-0.12f, 0, 0), 0.72f, 0.17f, mSkin, mSock, mBoot, true);
            _legR = Limb(_hips, new Vector3(0.12f, 0, 0), 0.72f, 0.17f, mSkin, mSock, mBoot, true);
            Shapes.Box(_hips, new Vector3(0, 0.04f, 0), new Vector3(0.44f, 0.24f, 0.3f), mKitDark, "Shorts");
            Shapes.Primitive(PrimitiveType.Capsule, _hips, new Vector3(0, 0.34f, 0), new Vector3(0.52f, 0.3f, 0.36f), mKit, "Torso");
            Shapes.Box(_hips, new Vector3(0, 0.4f, -0.17f), new Vector3(0.18f, 0.2f, 0.02f), Mat.Lit(Color.white, 0.2f), "Number");

            _armL = Limb(_hips, new Vector3(-0.31f, 0.52f, 0), 0.5f, 0.13f, mKit, mSkin, mSkin, false);
            _armR = Limb(_hips, new Vector3(0.31f, 0.52f, 0), 0.5f, 0.13f, mKit, mSkin, mSkin, false);

            _head = new GameObject("Head").transform;
            _head.SetParent(_hips, false);
            _head.localPosition = new Vector3(0, 0.9f, 0);
            Shapes.Primitive(PrimitiveType.Sphere, _head, Vector3.zero, Vector3.one * 0.52f, mSkin, "Face");
            Shapes.Primitive(PrimitiveType.Sphere, _head, new Vector3(-0.1f, 0.04f, 0.22f), Vector3.one * 0.08f, mInk, "EyeL");
            Shapes.Primitive(PrimitiveType.Sphere, _head, new Vector3(0.1f, 0.04f, 0.22f), Vector3.one * 0.08f, mInk, "EyeR");
            Shapes.Primitive(PrimitiveType.Sphere, _head, new Vector3(0, -0.06f, 0.25f), new Vector3(0.07f, 0.06f, 0.06f), Mat.Lit(skin * 0.9f, 0.2f), "Nose");
            switch (rng.Next(4))
            {
                case 0: // short crop
                    Shapes.Primitive(PrimitiveType.Sphere, _head, new Vector3(0, 0.1f, -0.03f), new Vector3(0.55f, 0.4f, 0.55f), mHair, "Hair");
                    break;
                case 1: // mohawk
                    Shapes.Box(_head, new Vector3(0, 0.26f, -0.02f), new Vector3(0.1f, 0.16f, 0.44f), mHair, "Hair");
                    break;
                case 2: // curls
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i / 6f * Mathf.PI * 2f;
                        Shapes.Primitive(PrimitiveType.Sphere, _head, new Vector3(Mathf.Cos(a) * 0.16f, 0.2f, Mathf.Sin(a) * 0.16f - 0.03f), Vector3.one * 0.2f, mHair, "Curl");
                    }
                    break;
                default: // headband
                    Shapes.Primitive(PrimitiveType.Sphere, _head, new Vector3(0, 0.08f, -0.04f), new Vector3(0.54f, 0.42f, 0.54f), mHair, "Hair");
                    Shapes.Primitive(PrimitiveType.Cylinder, _head, new Vector3(0, 0.1f, 0), new Vector3(0.55f, 0.03f, 0.55f), mKitDark, "Band");
                    break;
            }

            foreach (var r in GetComponentsInChildren<MeshRenderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                r.receiveShadows = false;
            }

            _ring = Shapes.MeshObject("ControlRing", transform, Shapes.Ring(0.62f, 0.1f), Mat.Unlit(Palette.Gold));
            _ring.transform.localPosition = new Vector3(0, 0.02f, 0);
            _ring.SetActive(false);

            _yaw = team == Team.Blue ? 90f : -90f;
        }

        /// <summary>An arm or leg: a pivot with an upper capsule, a lower capsule and an end piece.</summary>
        private static Transform Limb(Transform parent, Vector3 pivot, float length, float thickness, Material upper, Material lower, Material end, bool leg)
        {
            var p = new GameObject(leg ? "Leg" : "Arm").transform;
            p.SetParent(parent, false);
            p.localPosition = pivot;
            float half = length * 0.5f;
            Shapes.Primitive(PrimitiveType.Capsule, p, new Vector3(0, -half * 0.5f, 0), new Vector3(thickness, half * 0.55f, thickness), upper, "Upper");
            Shapes.Primitive(PrimitiveType.Capsule, p, new Vector3(0, -half * 1.45f, 0), new Vector3(thickness * 0.9f, half * 0.5f, thickness * 0.9f), lower, "Lower");
            if (leg) Shapes.Box(p, new Vector3(0, -length + 0.02f, 0.06f), new Vector3(0.16f, 0.1f, 0.3f), end, "Boot");
            else Shapes.Primitive(PrimitiveType.Sphere, p, new Vector3(0, -length + 0.02f, 0), Vector3.one * 0.12f, end, "Hand");
            return p;
        }

        public void PlayKick() => _kickT = 0f;
        public void PlayTackle() => _tackleT = 0f;

        private void LateUpdate()
        {
            if (_runner == null || _runner.Sim == null) return;
            var sim = _runner.Sim;
            var p = sim.Players[Index];
            float dt = Time.deltaTime;
            transform.position = _runner.PlayerPosition(Index);

            Vector3 facing = new Vector3(p.Facing.X, 0, p.Facing.Y);
            float targetYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            _yaw = Mathf.MoveTowardsAngle(_yaw, targetYaw, 900f * dt);
            _body.localRotation = Quaternion.Euler(0, _yaw, 0);

            float speed = p.Vel.Length();
            float run = Mathf.Clamp01(speed / 6.5f);
            float sprint = p.IsSprinting ? 1f : 0f;
            _stride += dt * speed * 2.1f;
            float swing = Mathf.Sin(_stride) * run * (38f + sprint * 14f);
            float lean = run * 8f + sprint * 8f;
            float bob = Mathf.Abs(Mathf.Cos(_stride)) * run * 0.06f;
            float legL = swing, legR = -swing, armL = -swing * 0.9f, armR = swing * 0.9f, armSpread = 8f;
            float bodyY = bob, bodyPitch = lean, bodyRoll = 0f;

            if (_kickT >= 0f)
            {
                _kickT += dt;
                float k = _kickT / 0.35f;
                legR = k < 0.4f ? Mathf.Lerp(0, 45f, k / 0.4f) : Mathf.Lerp(45f, -75f, (k - 0.4f) / 0.6f);
                armL = -35f;
                if (k >= 1f) _kickT = -1f;
            }
            if (_tackleT >= 0f)
            {
                _tackleT += dt;
                float k = Mathf.Clamp01(_tackleT / 0.45f);
                float s = Mathf.Sin(k * Mathf.PI);
                bodyPitch = -35f * s;
                bodyY = -0.35f * s;
                legR = -70f * s;
                legL = -30f * s;
                if (_tackleT > 0.45f) _tackleT = -1f;
            }
            if (p.IsStunned)
            {
                bodyRoll = Mathf.Sin(Time.time * 30f) * 8f;
                bodyPitch = -10f;
            }

            bool celebrate = sim.Phase == MatchPhase.GoalScored && sim.LastGoalTeam == Team;
            bool sad = sim.Phase == MatchPhase.GoalScored && sim.LastGoalTeam != Team;
            bool won = sim.Phase == MatchPhase.FullTime && sim.Result != null && sim.Result.Winner == Team;
            if (celebrate || won)
            {
                float j = Mathf.Abs(Mathf.Sin(Time.time * 7f + _celebrateSeed));
                bodyY = j * 0.4f;
                armL = armR = -150f + j * 20f;
                armSpread = 25f;
                legL = legR = -j * 15f;
                bodyPitch = -5f;
            }
            else if (sad)
            {
                bodyPitch = 18f;
                armL = armR = 5f;
            }

            _hips.localPosition = new Vector3(0, 0.74f + bodyY, 0);
            _hips.localRotation = Quaternion.Euler(bodyPitch, 0, bodyRoll);
            _legL.localRotation = Quaternion.Euler(legL, 0, 0);
            _legR.localRotation = Quaternion.Euler(legR, 0, 0);
            _armL.localRotation = Quaternion.Euler(armL, 0, -armSpread);
            _armR.localRotation = Quaternion.Euler(armR, 0, armSpread);
            _head.localRotation = Quaternion.Euler(-bodyPitch * 0.5f, 0, 0);

            if (_ring.activeSelf != Controlled) _ring.SetActive(Controlled);
            if (Controlled)
            {
                float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.06f;
                _ring.transform.localScale = new Vector3(pulse, 1f, pulse);
            }
        }
    }
}
