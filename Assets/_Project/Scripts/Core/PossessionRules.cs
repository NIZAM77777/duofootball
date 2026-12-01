using System;
using System.Collections.Generic;
using System.Numerics;

namespace MFR.Core
{
    /// <summary>
    /// Who has the ball. A loose, low, not-too-fast ball within control radius is taken by the closest eligible
    /// footballer (ties go to the lower index). The owner's ball sits in front of their feet. Fast balls bounce
    /// off bodies instead of being caught.
    /// </summary>
    public sealed class PossessionRules
    {
        public int? OwnerId { get; private set; }
        public int? LastTouchId { get; private set; }

        private readonly List<CircleBody> _solids = new List<CircleBody>(4);

        public void Release() => OwnerId = null;

        /// <summary>Gives the ball to a player directly (kickoff setup, tests).</summary>
        public void GiveTo(int id)
        {
            OwnerId = id;
            LastTouchId = id;
        }

        /// <summary>Sets possession directly from a network snapshot.</summary>
        public void Restore(int? owner, int? lastTouch)
        {
            OwnerId = owner;
            LastTouchId = lastTouch;
        }

        public void Reset()
        {
            OwnerId = null;
            LastTouchId = null;
        }

        private static bool Eligible(PlayerSim p) => p.KickLockout <= 0f && !p.IsStunned;

        /// <summary>True when the footballer stands inside the goal area in front of the goal their team defends.</summary>
        public static bool InOwnGoalArea(PlayerSim p, MatchConfig c)
        {
            float half = c.PitchLength * 0.5f;
            float depthFromLine = p.Team == Team.Blue ? p.Pos.X + half : half - p.Pos.X;
            return depthFromLine <= c.GoalAreaDepth && Math.Abs(p.Pos.Y) <= c.GoalAreaWidth * 0.5f;
        }

        /// <summary>
        /// Can this footballer take this ball? Out in the field: a low ball slower than InterceptMaxSpeed within
        /// ControlRadius. In their own goal area they act as a sweeper-keeper: any speed, up to the bar, within KeeperReach.
        /// </summary>
        private static bool CanTake(PlayerSim p, BallSim ball, MatchConfig c, out float reach)
        {
            float flatSpeed = new Vector2(ball.Velocity.X, ball.Velocity.Z).Length();
            if (InOwnGoalArea(p, c))
            {
                reach = c.KeeperReach;
                return ball.Position.Y < c.GoalHeight;
            }
            reach = c.ControlRadius;
            return ball.Position.Y < c.PickupMaxHeight && flatSpeed < c.InterceptMaxSpeed;
        }

        /// <summary>A moving ball already heading away from a footballer can't be grabbed by them.</summary>
        private static bool MovingAway(BallSim ball, PlayerSim p, MatchConfig c)
        {
            var v = new Vector2(ball.Velocity.X, ball.Velocity.Z);
            if (v.LengthSquared() < c.PickupAwaySpeed * c.PickupAwaySpeed) return false;
            return Vector2.Dot(v, p.Pos - VecUtil.Flat(ball.Position)) < 0f;
        }

        public void Update(BallSim ball, IReadOnlyList<PlayerSim> players, MatchConfig c, float dt)
        {
            if (OwnerId is int id)
            {
                var owner = FindPlayer(players, id);
                if (owner == null || owner.IsStunned) { OwnerId = null; return; }
                PlaceAtFeet(owner, ball, c);
                return;
            }

            var flat = VecUtil.Flat(ball.Position);
            PlayerSim best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (!Eligible(p) || !CanTake(p, ball, c, out float reach)) continue;
                float d = Vector2.Distance(p.Pos, flat);
                if (d >= reach) continue;
                if (MovingAway(ball, p, c)) continue;
                if (d < bestDist - 1e-6f || (Math.Abs(d - bestDist) <= 1e-6f && best != null && p.Id < best.Id))
                {
                    best = p;
                    bestDist = d;
                }
            }
            if (best == null) return;
            OwnerId = best.Id;
            LastTouchId = best.Id;
            best.ShootCharge = 0f;
            PlaceAtFeet(best, ball, c);
        }

        private static void PlaceAtFeet(PlayerSim owner, BallSim ball, MatchConfig c)
        {
            // Dribble touches: the ball is pushed ahead and the player catches up, more so at speed.
            float speedN = Math.Min(1.4f, owner.Vel.Length() / c.RunSpeed);
            float touch = (float)Math.Sin(Math.PI * owner.TouchPhase);
            float offset = c.TouchBaseOffset + c.TouchReach * speedN * touch;
            Vector2 at = owner.Pos + owner.Facing * offset;
            float halfW = c.PitchWidth * 0.5f - c.BallRadius;
            float halfL = c.PitchLength * 0.5f - c.BallRadius;
            at.Y = VecUtil.Clamp(at.Y, -halfW, halfW);
            // The ball may be carried into the goal mouth (a walk-in goal), but never through a board.
            bool inMouth = Math.Abs(at.Y) < c.GoalWidth * 0.5f;
            if (!inMouth) at.X = VecUtil.Clamp(at.X, -halfL, halfL);
            ball.Position = new Vector3(at.X, c.BallRadius, at.Y);
            ball.Velocity = new Vector3(owner.Vel.X, 0f, owner.Vel.Y);
        }

        /// <summary>The footballers the loose ball bounces off: everyone who would not simply take it.</summary>
        public IReadOnlyList<CircleBody> SolidBodies(BallSim ball, IReadOnlyList<PlayerSim> players, MatchConfig c)
        {
            _solids.Clear();
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (Eligible(p) && CanTake(p, ball, c, out _)) continue;
                // The ball leaves the kicker's feet from inside their body circle: never bounce it off them.
                if (p.Id == LastTouchId && p.KickLockout > 0f) continue;
                _solids.Add(new CircleBody(p.Pos, c.PlayerRadius, p.Id));
            }
            return _solids;
        }

        /// <summary>Advances a loose ball; a footballer it bounces off cannot grab it for the kick lockout.</summary>
        public BallStepResult StepLooseBall(BallSim ball, IReadOnlyList<PlayerSim> players, PitchGeometry g, MatchConfig c, float dt)
        {
            float speedBefore = new Vector2(ball.Velocity.X, ball.Velocity.Z).Length();
            var result = ball.Step(dt, g, c, SolidBodies(ball, players, c));
            // Only a fast ball that cannons off a body locks that player out; a slow ball merely resting against
            // someone must stay winnable (otherwise two players pinning it at a board lock each other out forever).
            if (result.HitPlayerId is int hit && speedBefore >= c.InterceptMaxSpeed)
            {
                var p = FindPlayer(players, hit);
                if (p != null) p.KickLockout = Math.Max(p.KickLockout, c.KickLockout);
            }
            if (result.HitPlayerId is int touched) LastTouchId = touched;
            return result;
        }

        /// <summary>The kicker releases the ball with the given velocity and cannot re-take it for a moment.</summary>
        public void Kick(PlayerSim kicker, BallSim ball, Vector3 velocity, MatchConfig c)
        {
            OwnerId = null;
            LastTouchId = kicker.Id;
            kicker.KickLockout = c.KickLockout;
            kicker.ShootCharge = 0f;
            ball.Position = new Vector3(ball.Position.X, c.BallRadius, ball.Position.Z);
            ball.Kick(velocity);
        }

        /// <summary>
        /// Attempts a tackle. On cooldown or stunned → nothing. In reach of an opposing carrier → steal and stun them.
        /// Otherwise a miss that briefly stuns the tackler. Always starts the cooldown when attempted.
        /// </summary>
        public bool TryTackle(PlayerSim tackler, IReadOnlyList<PlayerSim> players, BallSim ball, MatchConfig c)
        {
            if (tackler.TackleCooldown > 0f || tackler.IsStunned) return false;
            tackler.TackleCooldown = c.TackleCooldown;

            if (OwnerId is int id && id != tackler.Id)
            {
                var victim = FindPlayer(players, id);
                // Reach the carrier, or reach a ball they've knocked too far ahead.
                if (victim != null && victim.Team != tackler.Team &&
                    (Vector2.Distance(victim.Pos, tackler.Pos) <= c.TackleReach ||
                     Vector2.Distance(VecUtil.Flat(ball.Position), tackler.Pos) <= c.TackleReach * 0.8f))
                {
                    victim.StunTimer = c.TackleStun;
                    victim.Vel = Vector2.Zero;
                    victim.ShootCharge = 0f;
                    Vector2 toVictim = victim.Pos - tackler.Pos;
                    if (toVictim.LengthSquared() > 1e-6f) tackler.Facing = Vector2.Normalize(toVictim);
                    OwnerId = tackler.Id;
                    LastTouchId = tackler.Id;
                    PlaceAtFeet(tackler, ball, c);
                    return true;
                }
            }

            tackler.StunTimer = c.MissedTackleStun;
            tackler.Vel = Vector2.Zero;
            return false;
        }

        private static PlayerSim FindPlayer(IReadOnlyList<PlayerSim> players, int id)
        {
            for (int i = 0; i < players.Count; i++)
                if (players[i].Id == id) return players[i];
            return null;
        }
    }
}
