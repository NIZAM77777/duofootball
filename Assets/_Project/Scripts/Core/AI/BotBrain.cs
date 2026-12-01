using System;
using System.Numerics;

namespace MFR.Core
{
    /// <summary>
    /// Utility-style practice AI. Each tick it produces the same PlayerInput a human would.
    /// Carrier: shoot in range with an open lane, pass if the teammate is clearly more open, else dribble at goal.
    /// Teammate has it: run to a support spot. Opponent has it: closest presses and tackles, the other marks.
    /// Loose: closest chases, the other holds shape.
    /// </summary>
    public sealed class BotBrain
    {
        private enum Role { Carrier, Support, Press, Mark, Chase, Shape }

        private const float ShootRange = 13f;
        private const float PassOpennessGain = 3f;
        private const float LaneClearance = 1.0f;

        public readonly int PlayerId;
        public readonly DifficultyProfile Profile;

        private readonly Random _rng;
        private Role _role = Role.Chase;
        private float _thinkTimer;
        private float _ownedTime;
        private bool _charging;
        private float _desiredCharge;
        private float _stickZ;
        private float _aimOffset;

        public BotBrain(int playerId, DifficultyProfile profile, int seed)
        {
            PlayerId = playerId;
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _rng = new Random(seed);
        }

        private float Rand(float min, float max) => min + (float)_rng.NextDouble() * (max - min);

        public PlayerInput Think(MatchSim m, float dt)
        {
            if (m.Phase == MatchPhase.Shootout) return ShootoutInput(m, dt);
            if (m.Phase != MatchPhase.Playing)
            {
                _charging = false;
                _ownedTime = 0f;
                _thinkTimer = 0f;
                return default;
            }

            var me = m.Players[PlayerId];
            var c = m.Config;
            int? owner = m.Possession.OwnerId;

            if (owner == PlayerId)
            {
                _ownedTime += dt;
                _role = Role.Carrier;
                return CarrierInput(m, me, c);
            }

            _ownedTime = 0f;
            _charging = false;
            _thinkTimer -= dt;
            if (_thinkTimer <= 0f || _role == Role.Carrier)
            {
                _role = DecideRole(m, me, owner);
                _thinkTimer = Profile.ReactionDelay;
            }
            // A role that no longer fits the facts is dropped at once only for the dangerous case:
            // the ball got loose or changed teams and we are still "supporting".
            return RoleInput(m, me, c, owner, dt);
        }

        private int _penaltyKey = -1;
        private float _penaltyAim, _penaltyCharge, _penaltyDive;

        /// <summary>Penalties: the kicker picks a corner and power; the keeper guesses a side.</summary>
        private PlayerInput ShootoutInput(MatchSim m, float dt)
        {
            var so = m.Shootout;
            if (so == null || so.Stage != ShootoutStage.Aim) return default;
            int key = so.Kicks[0] * 2 + so.Kicks[1];
            if (key != _penaltyKey)
            {
                _penaltyKey = key;
                double r = _rng.NextDouble();
                _penaltyAim = r < 0.42 ? -1f : r < 0.84 ? 1f : 0f;
                _penaltyCharge = Rand(0.35f, 0.8f) * m.Config.ShotChargeTime;
                double d = _rng.NextDouble();
                _penaltyDive = d < 0.4 ? -1f : d < 0.8 ? 1f : 0f;
            }
            if (so.KickerId == PlayerId)
            {
                var me = m.Players[PlayerId];
                // Hesitate for the reaction delay, charge, then release.
                bool charging = me.ShootCharge + 1e-5f < _penaltyCharge;
                return new PlayerInput { Move = new System.Numerics.Vector2(0f, _penaltyAim), ShootHeld = charging, AimOffset = Rand(-Profile.AimError, Profile.AimError) * 0.3f };
            }
            if (so.KeeperId == PlayerId) return new PlayerInput { Move = new System.Numerics.Vector2(0f, _penaltyDive) };
            return default;
        }

        private Role DecideRole(MatchSim m, PlayerSim me, int? owner)
        {
            var mate = Teammate(m, me);
            if (mate == me) return owner != null ? Role.Press : Role.Chase; // 1v1: always go for the ball
            if (owner is int o)
            {
                var carrier = m.Players[o];
                if (carrier.Team == me.Team) return Role.Support;
                float dMe = Vector2.DistanceSquared(me.Pos, carrier.Pos);
                float dMate = Vector2.DistanceSquared(mate.Pos, carrier.Pos);
                bool iPress = dMe < dMate || (dMe == dMate && me.Id < mate.Id);
                return iPress ? Role.Press : Role.Mark;
            }
            var ball = VecUtil.Flat(m.Ball.Position);
            float bMe = Vector2.DistanceSquared(me.Pos, ball);
            float bMate = Vector2.DistanceSquared(mate.Pos, ball);
            return bMe < bMate || (bMe == bMate && me.Id < mate.Id) ? Role.Chase : Role.Shape;
        }

        private PlayerInput RoleInput(MatchSim m, PlayerSim me, MatchConfig c, int? owner, float dt)
        {
            var ballFlat = VecUtil.Flat(m.Ball.Position);
            var ballVel = new Vector2(m.Ball.Velocity.X, m.Ball.Velocity.Z);
            Vector2 ownGoal = m.Geometry.GoalCenter(me.Team);
            float attack = me.Team.AttackSign();

            switch (_role)
            {
                case Role.Support when owner is int o && m.Players[o].Team == me.Team:
                {
                    var carrier = m.Players[o];
                    float x = VecUtil.Clamp(carrier.Pos.X + attack * 6f, -16f, 16f);
                    float z = carrier.Pos.Y > 0f ? -5f : 5f;
                    return MoveTo(me, new Vector2(x, z), 0.5f, sprintBeyond: 8f);
                }
                case Role.Press when owner is int o && m.Players[o].Team != me.Team:
                {
                    var carrier = m.Players[o];
                    Vector2 goalSide = VecUtil.SafeNormalize(ownGoal - carrier.Pos, -Vector2.UnitX * attack);
                    bool alone = Teammate(m, me) == me;
                    float carrierToGoal = Vector2.Distance(carrier.Pos, ownGoal);
                    // Last defender in a 1v1: drop into the goal area when they get close, otherwise jockey goal-side.
                    if (alone && carrierToGoal < 11f && Vector2.Distance(me.Pos, carrier.Pos) > c.TackleReach)
                        return MoveTo(me, KeeperSpot(m, ownGoal, attack, carrier.Pos), 0.2f, sprintBeyond: 3f);
                    float stand = alone ? 1.6f : 0.6f;
                    var input = MoveTo(me, carrier.Pos + goalSide * stand, 0.05f, sprintBeyond: 2f);
                    float dist = Vector2.Distance(me.Pos, carrier.Pos);
                    if (dist <= c.TackleReach * 0.9f && me.TackleCooldown <= 0f &&
                        _rng.NextDouble() < Profile.TackleChancePerSec * dt)
                        input.TacklePressed = true;
                    return input;
                }
                case Role.Mark when owner is int o && m.Players[o].Team != me.Team:
                {
                    var carrier = m.Players[o];
                    // Carrier in our half: drop onto the goal line as a sweeper-keeper and cover the shot.
                    if ((carrier.Pos.X - ownGoal.X) * attack < m.Geometry.HalfLength)
                        return MoveTo(me, KeeperSpot(m, ownGoal, attack, carrier.Pos), 0.2f, sprintBeyond: 4f);
                    var free = FreeOpponent(m, me, o);
                    Vector2 goalSide = VecUtil.SafeNormalize(ownGoal - free.Pos, -Vector2.UnitX * attack);
                    return MoveTo(me, free.Pos + goalSide * 1.5f, 0.3f, sprintBeyond: 6f);
                }
                case Role.Chase:
                case Role.Press:   // ball came loose mid-press: go get it
                case Role.Support when owner == null:
                    return MoveTo(me, ballFlat + ballVel * 0.25f, 0f, sprintBeyond: 3f);
                default:
                {
                    // Ball in our half: guard the goal. Otherwise hold shape between the ball and our goal.
                    if ((ballFlat.X - ownGoal.X) * attack < m.Geometry.HalfLength)
                        return MoveTo(me, KeeperSpot(m, ownGoal, attack, ballFlat), 0.2f, sprintBeyond: 4f);
                    float x = ownGoal.X + (ballFlat.X - ownGoal.X) * 0.45f;
                    float z = ballFlat.Y * 0.4f;
                    return MoveTo(me, new Vector2(x, z), 0.5f, sprintBeyond: 10f);
                }
            }
        }

        private PlayerInput CarrierInput(MatchSim m, PlayerSim me, MatchConfig c)
        {
            Vector2 goal = m.Geometry.GoalCenter(me.Team.Other());
            Vector2 toGoal = goal - me.Pos;
            float distGoal = toGoal.Length();
            Vector2 goalDir = VecUtil.SafeNormalize(toGoal, new Vector2(me.Team.AttackSign(), 0f));

            if (_charging)
            {
                if (me.ShootCharge + 1e-5f < _desiredCharge)
                    return new PlayerInput { Move = goalDir * 0.4f * Profile.SpeedFactor, ShootHeld = true };
                _charging = false;
                return new PlayerInput { Move = new Vector2(goalDir.X * 0.3f, _stickZ), AimOffset = _aimOffset };
            }

            if (_ownedTime >= Profile.ReactionDelay)
            {
                var start = Actions.BallStart(me, c);
                int charge = m.Links.Charge(me.Team);
                bool fullLink = charge >= c.LinkMaxCharge;
                // A full DUO LINK is worth two: take the shot from further out.
                float range = fullLink ? ShootRange + 5f : ShootRange;
                if (distGoal < range && GoodAngle(m, me, distGoal) && LaneOpen(m, me, start, goal))
                {
                    _charging = true;
                    _desiredCharge = VecUtil.Clamp(distGoal / ShootRange, 0.35f, 1f) * c.ShotChargeTime;
                    var nearest = NearestOpponent(m, me);
                    // Aim for the corner away from the nearest defender.
                    _stickZ = nearest != null && nearest.Pos.Y > me.Pos.Y ? Rand(-1f, -0.3f) : Rand(0.3f, 1f);
                    _aimOffset = Rand(-Profile.AimError, Profile.AimError);
                    return new PlayerInput { Move = goalDir * 0.4f * Profile.SpeedFactor, ShootHeld = true };
                }

                var mate = Teammate(m, me);
                float myOpen = Openness(m, me.Pos, me.Team);
                float mateOpen = Openness(m, mate.Pos, me.Team);
                bool mateNotFarBehind = (mate.Pos.X - me.Pos.X) * me.Team.AttackSign() > -8f;
                if (mateOpen - myOpen > PassOpennessGain && mateNotFarBehind && !mate.IsStunned)
                    return new PlayerInput { PassPressed = true };
                // Build the DUO LINK with a safe pass to a free teammate before going for goal.
                bool linkUp = m.Links.IsActive(me.Team, m);
                if (!fullLink && linkUp && mateOpen > 3.5f && distGoal > 9f && !mate.IsStunned && _ownedTime >= Profile.ReactionDelay + 0.35f)
                    return new PlayerInput { PassPressed = true };
            }

            // Dribble at goal, bending away from the nearest opponent.
            Vector2 dir = goalDir;
            var opp = NearestOpponent(m, me);
            if (opp != null)
            {
                Vector2 away = me.Pos - opp.Pos;
                float d = away.Length();
                if (d < 3.5f && d > 1e-4f)
                {
                    Vector2 side = new Vector2(-goalDir.Y, goalDir.X);
                    if (Vector2.Dot(side, away) < 0f) side = -side;
                    dir = VecUtil.SafeNormalize(goalDir + side * (3.5f - d) * 0.6f, goalDir);
                }
            }
            bool sprint = me.Stamina > 0.8f && distGoal > 8f;
            return new PlayerInput { Move = dir * Profile.SpeedFactor, Sprint = sprint };
        }

        /// <summary>A spot just in front of our goal, shuffled toward the threat's side and inside the posts.</summary>
        private static Vector2 KeeperSpot(MatchSim m, Vector2 ownGoal, float attack, Vector2 threat)
        {
            float limit = m.Geometry.HalfGoalWidth - 0.6f;
            float z = VecUtil.Clamp(threat.Y * 0.3f, -limit, limit);
            return new Vector2(ownGoal.X + attack * 1.2f, z);
        }

        private PlayerInput MoveTo(PlayerSim me, Vector2 target, float arriveRadius, float sprintBeyond)
        {
            Vector2 d = target - me.Pos;
            float dist = d.Length();
            if (dist <= arriveRadius) return default;
            float mag = dist < 1f ? Math.Max(0.3f, dist) : 1f;
            return new PlayerInput
            {
                Move = d / dist * mag * Profile.SpeedFactor,
                Sprint = dist > sprintBeyond && me.Stamina > 0.5f,
            };
        }

        /// <summary>Only shoot when enough of the goal is visible (no hopeful shots from the corner).</summary>
        private static bool GoodAngle(MatchSim m, PlayerSim me, float distGoal)
        {
            if (distGoal < 7f) return true;
            var g = m.Geometry;
            float x = g.GoalCenter(me.Team.Other()).X;
            var a = new Vector2(x, -g.HalfGoalWidth) - me.Pos;
            var b = new Vector2(x, g.HalfGoalWidth) - me.Pos;
            float cos = Vector2.Dot(Vector2.Normalize(a), Vector2.Normalize(b));
            return Math.Acos(VecUtil.Clamp(cos, -1f, 1f)) > 14.0 * Math.PI / 180.0;
        }

        private static PlayerSim Teammate(MatchSim m, PlayerSim me)
        {
            for (int i = 0; i < m.Players.Count; i++)
                if (m.Players[i].Active && m.Players[i].Team == me.Team && m.Players[i].Id != me.Id) return m.Players[i];
            return me;
        }

        private static PlayerSim FreeOpponent(MatchSim m, PlayerSim me, int carrierId)
        {
            for (int i = 0; i < m.Players.Count; i++)
                if (m.Players[i].Active && m.Players[i].Team != me.Team && m.Players[i].Id != carrierId) return m.Players[i];
            return m.Players[carrierId];
        }

        private static PlayerSim NearestOpponent(MatchSim m, PlayerSim me)
        {
            PlayerSim best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < m.Players.Count; i++)
            {
                var p = m.Players[i];
                if (!p.Active || p.Team == me.Team) continue;
                float d = Vector2.DistanceSquared(p.Pos, me.Pos);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        private static float Openness(MatchSim m, Vector2 pos, Team team)
        {
            float best = float.MaxValue;
            for (int i = 0; i < m.Players.Count; i++)
            {
                var p = m.Players[i];
                if (!p.Active || p.Team == team) continue;
                best = Math.Min(best, Vector2.Distance(p.Pos, pos));
            }
            return best;
        }

        private static bool LaneOpen(MatchSim m, PlayerSim me, Vector2 from, Vector2 goal)
        {
            for (int i = 0; i < m.Players.Count; i++)
            {
                var p = m.Players[i];
                if (!p.Active || p.Team == me.Team) continue;
                if (VecUtil.DistanceToSegment(p.Pos, from, goal) < LaneClearance) return false;
            }
            return true;
        }
    }
}
