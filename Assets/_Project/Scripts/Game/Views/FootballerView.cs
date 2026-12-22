using MFR.Core;
using MFR.Core.Net;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// A stylised cartoon footballer: big head, team kit with a pattern, boots, hair, skin tone and an accessory,
    /// all chosen by a Loadout. Body parts come from the Blender-made part library when present (BodyParts), and are
    /// animated procedurally from the sim state: run, sprint, kick, tackle, stunned, celebrate.
    /// </summary>
    public sealed class FootballerView : MonoBehaviour
    {
        public int Index { get; private set; }
        public Team Team { get; private set; }
        public bool Controlled { get; set; }
        public Loadout Loadout { get; private set; }

        /// <summary>Cartoon footballers are drawn a bit bigger than their 0.4 m collision radius so they read on phones.</summary>
        public const float VisualScale = 1.08f;

        private IMatchView _runner;
        private Transform _body, _hips, _legL, _legR, _armL, _armR, _head, _headRoot, _torso;
        private Transform _kneeL, _kneeR, _elbowL, _elbowR;
        private GameObject _ring;
        private float _stride;
        private float _kickT = -1f, _tackleT = -1f;
        private float _yaw;
        private float _celebrateSeed;
        private float _settle;

        public static FootballerView Create(IMatchView runner, int index, Team team, Loadout loadout, Transform parent)
        {
            var go = new GameObject($"Footballer_{index}_{team}");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<FootballerView>();
            v.Build(runner, index, team, loadout);
            return v;
        }

        /// <summary>A varied look for bots: free items only.</summary>
        public static Loadout RandomLoadout(int seed)
        {
            var rng = new System.Random(seed * 977 + 13);
            return new Loadout
            {
                HairStyle = (byte)rng.Next(4),
                HairColor = (byte)rng.Next(5),
                Skin = (byte)rng.Next(Palette.Skin.Length),
                KitPattern = 0,
                Boots = (byte)rng.Next(2),
                Accessory = 0,
            };
        }

        private void Build(IMatchView runner, int index, Team team, Loadout l)
        {
            _runner = runner;
            Index = index;
            Team = team;
            Loadout = l = Core.Progress.CosmeticCatalog.Sanitize(l);
            _celebrateSeed = index * 1.37f + l.HairStyle;
            bool keeper = Squad.IsKeeperSlot(index);
            Color kit = keeper ? Palette.KeeperKit(team) : Palette.TeamColor(team);
            Color kitDark = keeper ? Palette.KeeperKitDark(team) : Palette.TeamDark(team);
            Color skin = Palette.Skin[l.Skin % Palette.Skin.Length];
            Color hair = Palette.HairColors[l.HairColor % Palette.HairColors.Length];
            var mKit = Mat.Lit(kit, 0.35f);
            var mKitDark = Mat.Lit(kitDark, 0.3f);
            var mSkin = Mat.Lit(skin, 0.2f);
            var mHair = Mat.Lit(hair, 0.15f);
            var mBoot = Mat.Lit(Palette.Boots[l.Boots % Palette.Boots.Length], l.Boots == 5 ? 0.9f : 0.6f);
            var mInk = Mat.Lit(Palette.Ink, 0.8f);
            var mSock = Mat.Lit(Color.white, 0.3f);
            var mGold = Mat.Lit(Palette.Gold, 0.85f);

            _body = new GameObject("Body").transform;
            _body.SetParent(transform, false);
            _body.localScale = Vector3.one * VisualScale;

            _hips = new GameObject("Hips").transform;
            _hips.SetParent(_body, false);
            _hips.localPosition = new Vector3(0, HipHeight, 0);

            // Athletic proportions: ~1.8 m tall, legs about half the height, a head about 1/7.5 of it.
            var mSockTeam = Mat.Lit(Color.Lerp(kitDark, Color.white, 0.15f), 0.3f);
            _legL = Limb(_hips, new Vector3(-0.1f, 0, 0), 0.92f, 0.15f, mSkin, mSockTeam, mBoot, true, out _kneeL);
            _legR = Limb(_hips, new Vector3(0.1f, 0, 0), 0.92f, 0.15f, mSkin, mSockTeam, mBoot, true, out _kneeR);
            BodyParts.Part("Shorts", _hips, new Vector3(0, -0.02f, 0), new Vector3(0.38f, 0.26f, 0.24f), mKitDark);

            // Shirt, pattern and number live under one transform scaled from the original design to a slimmer torso.
            _torso = new GameObject("TorsoRoot").transform;
            _torso.SetParent(_hips, false);
            _torso.localScale = new Vector3(0.81f, 0.93f, 0.72f);
            _torso.localPosition = new Vector3(0f, 0.004f, 0f);
            BodyParts.Part("Torso", _torso, new Vector3(0, 0.34f, 0), new Vector3(0.52f, 0.3f, 0.36f), mKit);
            KitPattern(l.KitPattern, mKitDark, kit);
            Shapes.Box(_torso, new Vector3(0, 0.4f, -0.175f), new Vector3(0.18f, 0.2f, 0.02f), Mat.Lit(Color.white, 0.2f), "Number");

            // Keepers: long sleeves and big white gloves.
            var mLowerArm = keeper ? mKit : mSkin;
            var mHand = keeper ? Mat.Lit(new Color(0.96f, 0.96f, 0.92f), 0.3f) : mSkin;
            _armL = Limb(_hips, new Vector3(-0.25f, 0.55f, 0), 0.62f, 0.1f, mKit, mLowerArm, mHand, false, out _elbowL);
            _armR = Limb(_hips, new Vector3(0.25f, 0.55f, 0), 0.62f, 0.1f, mKit, mLowerArm, mHand, false, out _elbowR);
            if (keeper)
            {
                _elbowL.Find("Hand").localScale = Vector3.one * 0.13f;
                _elbowR.Find("Hand").localScale = Vector3.one * 0.13f;
            }
            Shapes.Primitive(PrimitiveType.Cylinder, _hips, new Vector3(0, 0.66f, 0), new Vector3(0.1f, 0.05f, 0.1f), mSkin, "Neck");

            _head = new GameObject("Head").transform;
            _head.SetParent(_hips, false);
            _head.localPosition = new Vector3(0, 0.8f, 0);
            // Head features were designed on a 0.52 m sphere; scale the whole head to a realistic ~0.24 m.
            _headRoot = new GameObject("HeadRoot").transform;
            _headRoot.SetParent(_head, false);
            _headRoot.localScale = Vector3.one * 0.47f;
            BodyParts.Part("Head", _headRoot, Vector3.zero, new Vector3(0.5f, 0.54f, 0.52f), mSkin);
            Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(-0.09f, 0.04f, 0.225f), new Vector3(0.06f, 0.045f, 0.04f), mInk, "EyeL");
            Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(0.09f, 0.04f, 0.225f), new Vector3(0.06f, 0.045f, 0.04f), mInk, "EyeR");
            Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(0, -0.04f, 0.25f), new Vector3(0.07f, 0.1f, 0.08f), Mat.Lit(skin * 0.93f, 0.2f), "Nose");
            Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(-0.25f, 0f, 0f), new Vector3(0.06f, 0.12f, 0.1f), mSkin, "EarL");
            Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(0.25f, 0f, 0f), new Vector3(0.06f, 0.12f, 0.1f), mSkin, "EarR");
            Hair(l.HairStyle, mHair, mKitDark);
            Accessory(l.Accessory, mInk, mGold, mKitDark);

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

        private void KitPattern(byte pattern, Material dark, Color kit)
        {
            var light = Mat.Lit(Color.Lerp(kit, Color.white, 0.55f), 0.3f);
            switch (pattern)
            {
                case 1: // stripes
                    for (int i = -1; i <= 1; i++)
                        Shapes.Box(_torso, new Vector3(i * 0.13f, 0.34f, 0f), new Vector3(0.06f, 0.5f, 0.375f), light, "Stripe");
                    break;
                case 2: // hoops
                    for (int i = 0; i < 2; i++)
                        Shapes.Primitive(PrimitiveType.Cylinder, _torso, new Vector3(0, 0.25f + i * 0.17f, 0), new Vector3(0.54f, 0.035f, 0.38f), light, "Hoop");
                    break;
                case 3: // sash
                {
                    var s = Shapes.Box(_torso, new Vector3(0, 0.36f, 0f), new Vector3(0.1f, 0.62f, 0.385f), light, "Sash");
                    s.transform.localRotation = Quaternion.Euler(0, 0, 38f);
                    break;
                }
                case 4: // halves
                    Shapes.Box(_torso, new Vector3(0.13f, 0.34f, 0f), new Vector3(0.27f, 0.5f, 0.375f), dark, "Half");
                    break;
                case 5: // lightning
                {
                    var gold = Mat.Lit(Palette.Gold, 0.7f);
                    var a = Shapes.Box(_torso, new Vector3(-0.04f, 0.42f, 0.17f), new Vector3(0.05f, 0.2f, 0.03f), gold, "Bolt");
                    a.transform.localRotation = Quaternion.Euler(0, 0, -25f);
                    var b = Shapes.Box(_torso, new Vector3(0.04f, 0.26f, 0.17f), new Vector3(0.05f, 0.2f, 0.03f), gold, "Bolt");
                    b.transform.localRotation = Quaternion.Euler(0, 0, -25f);
                    Shapes.Box(_torso, new Vector3(0f, 0.34f, 0.17f), new Vector3(0.12f, 0.04f, 0.03f), gold, "Bolt");
                    break;
                }
            }
        }

        private void Hair(byte style, Material hair, Material band)
        {
            switch (style)
            {
                case 0: BodyParts.Part("HairCrop", _headRoot, new Vector3(0, 0.1f, -0.03f), new Vector3(0.55f, 0.4f, 0.55f), hair); break;
                case 1: Shapes.Box(_headRoot, new Vector3(0, 0.26f, -0.02f), new Vector3(0.1f, 0.16f, 0.44f), hair, "Mohawk"); break;
                case 2:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i / 6f * Mathf.PI * 2f;
                        Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(Mathf.Cos(a) * 0.16f, 0.2f, Mathf.Sin(a) * 0.16f - 0.03f), Vector3.one * 0.2f, hair, "Curl");
                    }
                    break;
                case 3:
                    Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(0, 0.08f, -0.04f), new Vector3(0.54f, 0.42f, 0.54f), hair, "Mop");
                    Shapes.Primitive(PrimitiveType.Cylinder, _headRoot, new Vector3(0, 0.1f, 0), new Vector3(0.55f, 0.03f, 0.55f), band, "Band");
                    break;
                case 4: // buzz cut
                    Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(0, 0.05f, -0.01f), new Vector3(0.535f, 0.46f, 0.535f), hair, "Buzz");
                    break;
                case 5: // spikes
                    BodyParts.Part("HairSpikes", _headRoot, new Vector3(0, 0.2f, -0.02f), new Vector3(0.5f, 0.3f, 0.5f), hair);
                    break;
                case 6: // top knot
                    Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(0, 0.08f, -0.03f), new Vector3(0.54f, 0.4f, 0.54f), hair, "Hair");
                    Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(0, 0.3f, -0.08f), Vector3.one * 0.18f, hair, "Knot");
                    break;
                default: // afro
                    Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(0, 0.16f, -0.04f), new Vector3(0.72f, 0.6f, 0.7f), hair, "Afro");
                    break;
            }
        }

        private void Accessory(byte acc, Material ink, Material gold, Material dark)
        {
            switch (acc)
            {
                case 1: // wristbands
                    foreach (var arm in new[] { _elbowL, _elbowR })
                        Shapes.Primitive(PrimitiveType.Cylinder, arm, new Vector3(0, -0.22f, 0), new Vector3(0.095f, 0.025f, 0.095f), Mat.Lit(Color.white, 0.3f), "Wristband");
                    break;
                case 2: // sports glasses
                    Shapes.Box(_headRoot, new Vector3(0, 0.05f, 0.245f), new Vector3(0.34f, 0.07f, 0.03f), Mat.Lit(new Color(0.1f, 0.12f, 0.2f), 0.95f), "Glasses");
                    break;
                case 3: // captain armband
                    Shapes.Primitive(PrimitiveType.Cylinder, _armL, new Vector3(0, -0.1f, 0), new Vector3(0.11f, 0.035f, 0.11f), gold, "Armband");
                    break;
                case 4: // bandana
                    Shapes.Primitive(PrimitiveType.Sphere, _headRoot, new Vector3(0, 0.13f, -0.02f), new Vector3(0.56f, 0.36f, 0.56f), dark, "Bandana");
                    break;
                case 5: // crown
                    Shapes.Primitive(PrimitiveType.Cylinder, _headRoot, new Vector3(0, 0.33f, 0), new Vector3(0.3f, 0.06f, 0.3f), gold, "Crown");
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i / 5f * Mathf.PI * 2f;
                        Shapes.Box(_headRoot, new Vector3(Mathf.Cos(a) * 0.13f, 0.43f, Mathf.Sin(a) * 0.13f), new Vector3(0.05f, 0.1f, 0.05f), gold, "CrownSpike");
                    }
                    break;
            }
        }

        /// <summary>
        /// An arm or leg with a joint halfway (knee/elbow): pivot → upper part → joint → lower part → boot/hand.
        /// </summary>
        private static Transform Limb(Transform parent, Vector3 pivot, float length, float thickness, Material upper, Material lower, Material end, bool leg, out Transform joint)
        {
            var p = new GameObject(leg ? "Leg" : "Arm").transform;
            p.SetParent(parent, false);
            p.localPosition = pivot;
            float half = length * 0.5f;
            BodyParts.Part("Limb", p, new Vector3(0, -half * 0.5f, 0), new Vector3(thickness, half * 0.55f, thickness), upper);
            joint = new GameObject(leg ? "Knee" : "Elbow").transform;
            joint.SetParent(p, false);
            joint.localPosition = new Vector3(0, -half, 0);
            BodyParts.Part("Limb", joint, new Vector3(0, -half * 0.5f, 0), new Vector3(thickness * 0.82f, half * 0.55f, thickness * 0.82f), lower);
            if (leg) BodyParts.Part("Boot", joint, new Vector3(0, -half + 0.03f, 0.05f), new Vector3(0.11f, 0.08f, 0.27f), end);
            else Shapes.Primitive(PrimitiveType.Sphere, joint, new Vector3(0, -half + 0.01f, 0), Vector3.one * 0.085f, end, "Hand");
            return p;
        }
        private const float HipHeight = 0.95f;

        public void PlayKick() => _kickT = 0f;
        public void PlayTackle() => _tackleT = 0f;

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (_runner == null || _runner.Sim == null)
            {
                // Locker-room preview: idle bounce and a slow turn.
                _yaw += dt * 30f;
                _body.localRotation = Quaternion.Euler(0, _yaw, 0);
                float idle = Mathf.Sin(Time.time * 2.4f);
                _hips.localPosition = new Vector3(0, HipHeight + Mathf.Abs(idle) * 0.01f, 0);
                _armL.localRotation = Quaternion.Euler(idle * 6f, 0, -10f);
                _armR.localRotation = Quaternion.Euler(-idle * 6f, 0, 10f);
                return;
            }
            var sim = _runner.Sim;
            var p = sim.Players[Index];
            transform.position = _runner.PlayerPosition(Index);

            Vector3 facing = new Vector3(p.Facing.X, 0, p.Facing.Y);
            float targetYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            _yaw = Mathf.MoveTowardsAngle(_yaw, targetYaw, 900f * dt);
            _body.localRotation = Quaternion.Euler(0, _yaw, 0);

            float speed = p.Vel.Length();
            float run = Mathf.Clamp01(speed / 6.5f);
            float sprint = p.IsSprinting ? 1f : 0f;
            // A real running stride: ~1.4 strides/s jogging, longer and faster sprinting.
            _stride += dt * speed * 1.55f;
            _settle = Mathf.MoveTowards(_settle, run, dt * 3f); // blend gait out over ~0.3 s, never a hard stop
            float g = _settle;
            float swing = Mathf.Sin(_stride) * g * (32f + sprint * 16f);
            float lean = g * 7f + sprint * 7f;
            float bob = Mathf.Abs(Mathf.Cos(_stride)) * g * 0.045f;
            float breathe = Mathf.Sin(Time.time * 2.2f + _celebrateSeed) * 0.006f * (1f - g);
            float legL = swing, legR = -swing, armL = -swing * 0.8f, armR = swing * 0.8f, armSpread = 6f;
            // Knees bend on the back-swing (recovery), elbows bend more the faster you run.
            float kneeL = Mathf.Max(0f, Mathf.Sin(_stride + 1.3f)) * g * (55f + sprint * 30f) + 6f;
            float kneeR = Mathf.Max(0f, Mathf.Sin(_stride + 1.3f + Mathf.PI)) * g * (55f + sprint * 30f) + 6f;
            float elbow = -(25f + 55f * g + sprint * 15f);
            float bodyY = bob + breathe, bodyPitch = lean, bodyRoll = Mathf.Sin(_stride) * g * 2f;

            if (_kickT >= 0f)
            {
                _kickT += dt;
                float k = _kickT / 0.35f;
                // Wind up (knee cocked), strike through with a straight leg, follow through.
                legR = k < 0.4f ? Mathf.Lerp(0, 50f, k / 0.4f) : Mathf.Lerp(50f, -70f, (k - 0.4f) / 0.6f);
                kneeR = k < 0.4f ? Mathf.Lerp(10f, 95f, k / 0.4f) : Mathf.Lerp(95f, 5f, Mathf.Clamp01((k - 0.4f) / 0.25f));
                armL = -40f;
                armSpread = 30f;
                bodyPitch = -6f;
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

            switch (p.Action)
            {
                case PlayerAction.Slide:
                {
                    // Down on one hip, leading leg straight out at the ball, the other tucked under.
                    float k = 1f - Mathf.Clamp01(p.ActionTimer / sim.Config.SlideSeconds);
                    float down = Mathf.Clamp01(k * 6f);
                    bodyY = -0.6f * down;
                    bodyPitch = -58f * down;
                    bodyRoll = 12f * down;
                    legR = -88f * down; kneeR = 4f;
                    legL = -20f * down; kneeL = 95f * down;
                    armL = 35f; armR = -50f; armSpread = 35f;
                    break;
                }
                case PlayerAction.Rainbow:
                {
                    // Heel flick: the back leg whips up behind and lifts the ball over the head.
                    float k = 1f - Mathf.Clamp01(p.ActionTimer / 0.45f);
                    float s = Mathf.Sin(Mathf.Clamp01(k * 1.6f) * Mathf.PI);
                    legR = 75f * s; kneeR = 120f * s + 6f;
                    bodyPitch = 12f * s; armSpread = 28f;
                    break;
                }
                case PlayerAction.DoubleTouch:
                {
                    // Quick shift of weight across the ball.
                    float side = Mathf.Sign(p.Facing.X * p.ActionDir.Y - p.Facing.Y * p.ActionDir.X);
                    bodyRoll = -side * 16f;
                    float q = Mathf.Sin((1f - p.ActionTimer / Mathf.Max(0.01f, sim.Config.DoubleTouchSeconds)) * Mathf.PI * 2f);
                    legL = 25f * q; legR = -25f * q; armSpread = 30f;
                    break;
                }
                case PlayerAction.DragBack:
                    // Sole on the ball, rolling it back.
                    legR = -28f; kneeR = 12f; bodyPitch = -10f; armSpread = 22f;
                    break;
            }

            if (p.IsKeeper && sim.Phase == MatchPhase.Playing && p.Action == PlayerAction.None && !p.IsStunned)
            {
                float lateral = p.Vel.Y;
                if (sim.Possession.OwnerId == Index)
                {
                    armL = armR = -78f; armSpread = 10f; elbow = -35f; // ball held to the chest
                }
                else if (Mathf.Abs(lateral) > 4.6f)
                {
                    // Diving across goal.
                    bodyRoll = -Mathf.Sign(lateral) * 48f * Mathf.Sign(-facing.x == 0f ? 1f : -facing.x);
                    bodyY = -0.22f;
                    armL = armR = -160f; armSpread = 20f;
                }
                else if (speed < 2.5f)
                {
                    // Ready stance: knees bent, gloves out.
                    bodyY -= 0.08f; bodyPitch = 12f; kneeL = kneeR = 30f;
                    armL = armR = -30f; armSpread = 30f; elbow = -40f;
                }
            }

            // Penalty keeper: a dive to the chosen side once the ball is struck.
            var so = sim.Shootout;
            if (sim.Phase == MatchPhase.Shootout && so != null && so.KeeperId == Index && so.Stage >= ShootoutStage.Flight && so.DiveSide != 0)
            {
                bodyRoll = -so.DiveSide * 60f * Mathf.Sign(facing.x == 0 ? 1f : -facing.x);
                bodyY = -0.25f;
                armL = armR = -160f;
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

            _hips.localPosition = new Vector3(0, HipHeight + bodyY, 0);
            _hips.localRotation = Quaternion.Euler(bodyPitch, 0, bodyRoll);
            _legL.localRotation = Quaternion.Euler(legL, 0, 0);
            _legR.localRotation = Quaternion.Euler(legR, 0, 0);
            _kneeL.localRotation = Quaternion.Euler(kneeL, 0, 0);
            _kneeR.localRotation = Quaternion.Euler(kneeR, 0, 0);
            _elbowL.localRotation = Quaternion.Euler(elbow, 0, 0);
            _elbowR.localRotation = Quaternion.Euler(elbow, 0, 0);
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
