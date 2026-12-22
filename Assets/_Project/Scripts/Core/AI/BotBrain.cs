using System;
using System.Collections.Generic;
using System.Numerics;

namespace MFR.Core
{
    /// <summary>
    /// Utility-style AI for any squad size. Each tick it produces the same PlayerInput a human would.
    /// Carrier: shoot in range with an open lane, pass if a teammate is clearly more open, beat a close defender
    /// with a skill move, else dribble at goal. Teammate has it: spread into support spots. Opponent has it: the
    /// closest presses (standing tackle in reach, a slide when just out of reach), the rest mark. Loose: the
    /// closest chases, the rest hold their formation. Goalkeepers have their own brain.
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
        private int _rank;
        private float _thinkTimer;
        private float _ownedTime;
        private bool _charging;
        private float _desiredCharge;
        private float _stickZ;
        private float _aimOffset;
        private readonly List<PlayerSim> _scratch = new List<PlayerSim>(8);
        private float _shotSeen;

        public BotBrain(int playerId, DifficultyProfile profile, int seed)
        {
            PlayerId = playerId;
            Profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _rng = new Random(seed);
        }

        private float Rand(float min, float max) => min + (float)_rng.NextDouble() * (max - min);

        private bool Chance(float perSecond, float dt) => _rng.NextDouble() < perSecond * dt;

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

            if (owner == PlayerId) _ownedTime += dt;
            else { _ownedTime = 0f; _charging = false; }

            if (me.IsKeeper) return KeeperInput(m, me, c, owner);

            if (owner == PlayerId)
            {
                _role = Role.Carrier;
                return CarrierInput(m, me, c, dt);
            }

            // A pass meant for me is on its way: run onto it.
            if (owner == null && m.Possession.PassTargetId == PlayerId)
            {
                Vector2 to = Actions.ReceivePoint(m.Ball, me, c) - me.Pos;
                float d = to.Length();
                var recv = new PlayerInput();
                if (d > 0.2f) recv.Move = to / d * Math.Min(1f, d / 1.2f + 0.35f);
                return recv;
            }

            _thinkTimer -= dt;
            if (_thinkTimer <= 0f || _role == Role.Carrier)
            {
                _role = DecideRole(m, me, owner, out _rank);
                _thinkTimer = Profile.ReactionDelay;
            }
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
                return new PlayerInput { Move = new Vector2(0f, _penaltyAim), ShootHeld = charging, AimOffset = Rand(-Profile.AimError, Profile.AimError) * 0.3f };
            }
            if (so.KeeperId == PlayerId) return new PlayerInput { Move = new Vector2(0f, _penaltyDive) };
            return default;
        }

        // ------------------------------------------------------------------ goalkeeper

        private PlayerInput KeeperInput(MatchSim m, PlayerSim me, MatchConfig c, int? owner)
        {
            Vector2 goal = m.Geometry.GoalCenter(me.Team);
            float attack = me.Team.AttackSign();
            var ball = VecUtil.Flat(m.Ball.Position);
            var vel = new Vector2(m.Ball.Velocity.X, m.Ball.Velocity.Z);

            if (owner == PlayerId)
            {
                // Settle, then roll it out to the most open teammate.
                if (_ownedTime < Profile.ReactionDelay + 0.6f) return new PlayerInput { Move = new Vector2(attack * 0.2f, 0f) };
                var target = MostOpenMate(m, me, mustBeAhead: false);
                if (target == null) return new PlayerInput { PassPressed = true };
                return new PlayerInput { PassPressed = true, Move = VecUtil.SafeNormalize(target.Pos - me.Pos, new Vector2(attack, 0f)) };
            }

            // A shot or cross coming at goal: get across to where it will cross our line.
            float lineX = goal.X + attack * 0.9f;
            if (owner == null && vel.X * attack < -5f)
                _shotSeen += m.Config.Dt;
            else
                _shotSeen = 0f;
            // Reading the shot takes a moment.
            if (_shotSeen >= Profile.ReactionDelay * 0.8f)
            {
                float t = (lineX - ball.X) / vel.X;
                if (t > 0f && t < 1.6f)
                {
                    float z = VecUtil.Clamp(ball.Y + vel.Y * t, -m.Geometry.HalfGoalWidth - 0.3f, m.Geometry.HalfGoalWidth + 0.3f);
                    return MoveTo(me, new Vector2(lineX, z), 0.05f, sprintBeyond: 0f, full: true);
                }
            }

            // A loose ball in our area that we reach first: come and claim it.
            float depth = (ball.X - goal.X) * attack;
            if (owner == null && depth < c.KeeperBoxDepth && Math.Abs(ball.Y) < c.KeeperBoxHalfWidth && vel.Length() < 10f)
            {
                float mine = Vector2.Distance(me.Pos, ball);
                var opp = NearestOpponentTo(m, me.Team, ball);
                if (opp == null || mine < Vector2.Distance(opp.Pos, ball) + 0.5f)
                    return MoveTo(me, ball + vel * 0.15f, 0f, sprintBeyond: 0f, full: true);
            }

            // Otherwise narrow the angle: off the line toward the ball, further out the closer the threat.
            Vector2 threat = owner is int o ? m.Players[o].Pos : ball;
            var toThreat = VecUtil.SafeNormalize(threat - goal, new Vector2(attack, 0f));
            float distThreat = Vector2.Distance(threat, goal);
            float off = VecUtil.Clamp(3.2f - distThreat * 0.08f, 0.8f, 2.6f);
            var spot = goal + toThreat * off;
            float limit = m.Geometry.HalfGoalWidth - 0.4f;
            spot.Y = VecUtil.Clamp(spot.Y, -limit, limit);
            if ((spot.X - goal.X) * attack < 0.6f) spot.X = goal.X + attack * 0.6f;
            return MoveTo(me, spot, 0.12f, sprintBeyond: 0f, full: true);
        }

        // ------------------------------------------------------------------ outfield roles

        /// <summary>The active outfield teammates other than me (never the keeper).</summary>
        private List<PlayerSim> Mates(MatchSim m, PlayerSim me)
        {
            _scratch.Clear();
            var live = m.LivePlayers;
            for (int i = 0; i < live.Count; i++)
            {
                var p = live[i];
                if (p.Team == me.Team && p.Id != me.Id && !p.IsKeeper) _scratch.Add(p);
            }
            return _scratch;
        }

        /// <summary>How many teammates are closer to <paramref name="target"/> than me (ties broken by id).</summary>
        private int RankTo(MatchSim m, PlayerSim me, Vector2 target)
        {
            float dMe = Vector2.DistanceSquared(me.Pos, target);
            int rank = 0;
            foreach (var mate in Mates(m, me))
            {
                float d = Vector2.DistanceSquared(mate.Pos, target);
                if (d < dMe || (d == dMe && mate.Id < me.Id)) rank++;
            }
            return rank;
        }

        private Role DecideRole(MatchSim m, PlayerSim me, int? owner, out int rank)
        {
            rank = 0;
            if (Mates(m, me).Count == 0) return owner != null ? Role.Press : Role.Chase; // alone: always go for the ball
            if (owner is int o)
            {
                var carrier = m.Players[o];
                if (carrier.Team == me.Team)
                {
                    // Support spots are handed out by id among the players without the ball.
                    foreach (var mate in Mates(m, me)) if (mate.Id != o && mate.Id < me.Id) rank++;
                    return Role.Support;
                }
                rank = RankTo(m, me, carrier.Pos);
                return rank == 0 ? Role.Press : Role.Mark;
            }
            rank = RankTo(m, me, VecUtil.Flat(m.Ball.Position));
            return rank == 0 ? Role.Chase : Role.Shape;
        }

        private PlayerInput RoleInput(MatchSim m, PlayerSim me, MatchConfig c, int? owner, float dt)
        {
            var ballFlat = VecUtil.Flat(m.Ball.Position);
            var ballVel = new Vector2(m.Ball.Velocity.X, m.Ball.Velocity.Z);
            Vector2 ownGoal = m.Geometry.GoalCenter(me.Team);
            float attack = me.Team.AttackSign();
            var g = m.Geometry;
            float widthScale = g.HalfWidth / 13f;

            switch (_role)
            {
                case Role.Support when owner is int o && m.Players[o].Team == me.Team:
                {
                    var carrier = m.Players[o];
                    float xLimit = g.HalfLength - 4f;
                    float side = carrier.Pos.Y > 0f ? -1f : 1f;
                    Vector2 spot;
                    switch (_rank)
                    {
                        case 0: spot = new Vector2(carrier.Pos.X + attack * 6f, side * 5f * widthScale); break;   // ahead, far side
                        case 1: spot = new Vector2(carrier.Pos.X + attack * 2f, -side * g.HalfWidth * 0.7f); break; // wide, near side
                        default: spot = new Vector2(carrier.Pos.X - attack * 7f, 0f); break;                       // safe outlet behind
                    }
                    spot.X = VecUtil.Clamp(spot.X, -xLimit, xLimit);
                    spot.Y = VecUtil.Clamp(spot.Y, -g.HalfWidth + 1.5f, g.HalfWidth - 1.5f);
                    return MoveTo(me, spot, 0.5f, sprintBeyond: 8f);
                }
                case Role.Press when owner is int o && m.Players[o].Team != me.Team:
                {
                    var carrier = m.Players[o];
                    if (carrier.IsKeeper && PossessionRules.KeeperInBox(carrier, c))
                        return HoldShape(m, me, ballFlat, ownGoal, attack); // can't take it off a keeper's hands
                    Vector2 goalSide = VecUtil.SafeNormalize(ownGoal - carrier.Pos, -Vector2.UnitX * attack);
                    bool alone = Mates(m, me).Count == 0;
                    float carrierToGoal = Vector2.Distance(carrier.Pos, ownGoal);
                    float dist = Vector2.Distance(me.Pos, carrier.Pos);
                    // Last defender with no keeper behind: drop into the goal area when they get close.
                    if (alone && !m.HasKeepers && carrierToGoal < 11f && dist > c.TackleReach)
                        return MoveTo(me, KeeperSpot(m, ownGoal, attack, carrier.Pos), 0.2f, sprintBeyond: 3f);
                    float stand = alone ? 1.6f : 0.6f;
                    var input = MoveTo(me, carrier.Pos + goalSide * stand, 0.05f, sprintBeyond: 2f);
                    if (dist <= c.TackleReach * 0.9f && me.TackleCooldown <= 0f && Chance(Profile.TackleChancePerSec, dt))
                    {
                        input.TacklePressed = true;
                    }
                    else if (dist > c.TackleReach * 1.1f && dist < 3.2f && me.TackleCooldown <= 0f &&
                             me.Vel.Length() > c.RunSpeed * 0.6f && !InOwnBox(m, me) && Chance(Profile.SlideChancePerSec, dt))
                    {
                        // Just out of reach on the run: slide in at the ball.
                        var ballAhead = ballFlat + ballVel * 0.15f;
                        input.Move = VecUtil.SafeNormalize(ballAhead - me.Pos, me.Facing);
                        input.TacklePressed = true;
                    }
                    return input;
                }
                case Role.Mark when owner is int o && m.Players[o].Team != me.Team:
                {
                    var carrier = m.Players[o];
                    // No keeper: the deepest marker drops onto the line as a sweeper-keeper when the carrier is in our half.
                    if (!m.HasKeepers && _rank == 1 && (carrier.Pos.X - ownGoal.X) * attack < g.HalfLength)
                        return MoveTo(me, KeeperSpot(m, ownGoal, attack, carrier.Pos), 0.2f, sprintBeyond: 4f);
                    var free = FreeOpponent(m, me, o, _rank - 1);
                    if (free == null) return HoldShape(m, me, ballFlat, ownGoal, attack);
                    Vector2 goalSide = VecUtil.SafeNormalize(ownGoal - free.Pos, -Vector2.UnitX * attack);
                    return MoveTo(me, free.Pos + goalSide * 1.5f, 0.3f, sprintBeyond: 6f);
                }
                case Role.Chase:
                case Role.Press:   // ball came loose mid-press: go get it
                case Role.Support when owner == null:
                    return MoveTo(me, ballFlat + ballVel * 0.25f, 0f, sprintBeyond: 3f);
                default:
                    return HoldShape(m, me, ballFlat, ownGoal, attack);
            }
        }

        /// <summary>Off the ball: keep our formation spot, drawn toward the ball.</summary>
        private PlayerInput HoldShape(MatchSim m, PlayerSim me, Vector2 ballFlat, Vector2 ownGoal, float attack)
        {
            if (!m.HasKeepers)
            {
                // Ball in our half: guard the goal. Otherwise hold shape between the ball and our goal.
                if ((ballFlat.X - ownGoal.X) * attack < m.Geometry.HalfLength)
                    return MoveTo(me, KeeperSpot(m, ownGoal, attack, ballFlat), 0.2f, sprintBeyond: 4f);
                float x = ownGoal.X + (ballFlat.X - ownGoal.X) * 0.45f;
                float z = ballFlat.Y * 0.4f;
                return MoveTo(me, new Vector2(x, z), 0.5f, sprintBeyond: 10f);
            }
            var spot = m.FormationSpot(Math.Max(0, Squad.OutfieldIndex(me.Id)));
            var home = new Vector2(-attack * spot.X, spot.Y);
            var target = home + (ballFlat - home) * 0.4f;
            target.Y = VecUtil.Clamp(target.Y, -m.Geometry.HalfWidth + 1.5f, m.Geometry.HalfWidth - 1.5f);
            return MoveTo(me, target, 0.6f, sprintBeyond: 9f);
        }

        // ------------------------------------------------------------------ carrier

        private PlayerInput CarrierInput(MatchSim m, PlayerSim me, MatchConfig c, float dt)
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

            var opp = NearestOpponent(m, me);
            if (_ownedTime >= Profile.ReactionDelay)
            {
                var start = Actions.BallStart(me, c);
                if (distGoal < ShootRange && GoodAngle(m, me, distGoal) && LaneOpen(m, me, start, goal))
                {
                    _charging = true;
                    _desiredCharge = VecUtil.Clamp(distGoal / ShootRange, 0.35f, 1f) * c.ShotChargeTime;
                    // Aim for the corner away from the keeper (or the nearest defender with no keeper).
                    var guard = KeeperOf(m, me.Team.Other()) ?? opp;
                    _stickZ = guard != null && guard.Pos.Y > me.Pos.Y ? Rand(-1f, -0.3f) : Rand(0.3f, 1f);
                    _aimOffset = Rand(-Profile.AimError, Profile.AimError);
                    return new PlayerInput { Move = goalDir * 0.4f * Profile.SpeedFactor, ShootHeld = true };
                }

                var mate = MostOpenMate(m, me, mustBeAhead: true);
                if (mate != null)
                {
                    float myOpen = Openness(m, me.Pos, me.Team);
                    float mateOpen = Openness(m, mate.Pos, me.Team);
                    if (mateOpen - myOpen > PassOpennessGain && !mate.IsStunned)
                        return new PlayerInput { PassPressed = true, Move = VecUtil.SafeNormalize(mate.Pos - me.Pos, goalDir) };
                }

                // A defender right in front: beat them with a skill move.
                if (opp != null && me.SkillCooldown <= 0f)
                {
                    var toOpp = opp.Pos - me.Pos;
                    float d = toOpp.Length();
                    if (d < 2.4f && d > 1e-4f && Vector2.Dot(toOpp / d, me.Facing) > 0.4f && Chance(Profile.SkillChancePerSec, dt))
                    {
                        var side = new Vector2(-me.Facing.Y, me.Facing.X);
                        float across = Vector2.Dot(side, toOpp);
                        // Straight in front and standing → flick it over; otherwise step across, away from them.
                        bool rainbow = Math.Abs(across) < 0.5f && opp.Vel.Length() < c.RunSpeed * 0.5f && _rng.NextDouble() < 0.5;
                        var stick = rainbow ? me.Facing : (across > 0f ? -side : side);
                        return new PlayerInput { SkillPressed = true, Move = stick };
                    }
                }
            }

            // Dribble at goal, bending away from the nearest opponent.
            Vector2 dir = goalDir;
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

        // ------------------------------------------------------------------ helpers

        /// <summary>A spot just in front of our goal, shuffled toward the threat's side and inside the posts.</summary>
        private static Vector2 KeeperSpot(MatchSim m, Vector2 ownGoal, float attack, Vector2 threat)
        {
            float limit = m.Geometry.HalfGoalWidth - 0.6f;
            float z = VecUtil.Clamp(threat.Y * 0.3f, -limit, limit);
            return new Vector2(ownGoal.X + attack * 1.2f, z);
        }

        private static bool InOwnBox(MatchSim m, PlayerSim me)
        {
            float depth = (me.Pos.X - m.Geometry.GoalCenter(me.Team).X) * me.Team.AttackSign();
            return depth < m.Config.KeeperBoxDepth && Math.Abs(me.Pos.Y) < m.Config.KeeperBoxHalfWidth;
        }

        private PlayerInput MoveTo(PlayerSim me, Vector2 target, float arriveRadius, float sprintBeyond, bool full = false)
        {
            Vector2 d = target - me.Pos;
            float dist = d.Length();
            if (dist <= arriveRadius) return default;
            float mag = dist < 1f ? Math.Max(0.3f, dist) : 1f;
            return new PlayerInput
            {
                Move = d / dist * mag * (full ? Math.Max(0.9f, Profile.SpeedFactor) : Profile.SpeedFactor),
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

        /// <summary>The outfield teammate with the most space (optionally not far behind me), or null.</summary>
        private PlayerSim MostOpenMate(MatchSim m, PlayerSim me, bool mustBeAhead)
        {
            PlayerSim best = null;
            float bestOpen = float.MinValue;
            foreach (var mate in Mates(m, me))
            {
                if (mate.IsStunned) continue;
                if (mustBeAhead && (mate.Pos.X - me.Pos.X) * me.Team.AttackSign() <= -8f) continue;
                float open = Openness(m, mate.Pos, me.Team);
                if (open > bestOpen) { bestOpen = open; best = mate; }
            }
            return best;
        }

        private static PlayerSim KeeperOf(MatchSim m, Team team)
        {
            var k = m.Players[Squad.KeeperId(team)];
            return k.Active ? k : null;
        }

        /// <summary>The n-th opponent without the ball (most dangerous first: nearest our goal), or null.</summary>
        private PlayerSim FreeOpponent(MatchSim m, PlayerSim me, int carrierId, int n)
        {
            var ownGoal = m.Geometry.GoalCenter(me.Team);
            var list = new List<PlayerSim>(4);
            var live = m.LivePlayers;
            for (int i = 0; i < live.Count; i++)
            {
                var p = live[i];
                if (p.Team != me.Team && p.Id != carrierId && !p.IsKeeper) list.Add(p);
            }
            list.Sort((a, b) =>
            {
                int byDist = Vector2.DistanceSquared(a.Pos, ownGoal).CompareTo(Vector2.DistanceSquared(b.Pos, ownGoal));
                return byDist != 0 ? byDist : a.Id.CompareTo(b.Id);
            });
            return n >= 0 && n < list.Count ? list[n] : null;
        }

        private static PlayerSim NearestOpponent(MatchSim m, PlayerSim me) => NearestOpponentTo(m, me.Team, me.Pos, skipKeepers: true);

        private static PlayerSim NearestOpponentTo(MatchSim m, Team team, Vector2 pos, bool skipKeepers = false)
        {
            PlayerSim best = null;
            float bestD = float.MaxValue;
            var live = m.LivePlayers;
            for (int i = 0; i < live.Count; i++)
            {
                var p = live[i];
                if (p.Team == team || (skipKeepers && p.IsKeeper)) continue;
                float d = Vector2.DistanceSquared(p.Pos, pos);
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
        }

        private static float Openness(MatchSim m, Vector2 pos, Team team)
        {
            float best = float.MaxValue;
            var live = m.LivePlayers;
            for (int i = 0; i < live.Count; i++)
            {
                var p = live[i];
                if (p.Team == team) continue;
                best = Math.Min(best, Vector2.Distance(p.Pos, pos));
            }
            return best;
        }

        /// <summary>No outfield opponent standing in the shooting lane (the keeper is expected to be there).</summary>
        private static bool LaneOpen(MatchSim m, PlayerSim me, Vector2 from, Vector2 goal)
        {
            var live = m.LivePlayers;
            for (int i = 0; i < live.Count; i++)
            {
                var p = live[i];
                if (p.Team == me.Team || p.IsKeeper) continue;
                if (VecUtil.DistanceToSegment(p.Pos, from, goal) < LaneClearance) return false;
            }
            return true;
        }
    }
}
