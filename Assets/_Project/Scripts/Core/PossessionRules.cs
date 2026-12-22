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

        /// <summary>The teammate the last pass was meant for, while it is still on its way (else null).</summary>
        public int? PassTargetId { get; private set; }
        private float _passTimer;
        public float PassTimer => _passTimer;

        /// <summary>Sets the pass-in-flight state from a network snapshot.</summary>
        public void RestorePass(int? target, float timer)
        {
            PassTargetId = target;
            _passTimer = timer;
        }

        /// <summary>Marks the ball just kicked as a pass meant for <paramref name="targetId"/>.</summary>
        public void MarkPass(int targetId, MatchConfig c)
        {
            PassTargetId = targetId;
            _passTimer = c.PassAssistSeconds;
        }

        /// <summary>
        /// True when each side has a real goalkeeper: then only keepers use their hands, and outfield footballers
        /// lose the old "sweeper-keeper" catch in their own goal area.
        /// </summary>
        public bool DedicatedKeepers;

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
            PassTargetId = null;
        }

        private static bool Eligible(PlayerSim p) => p.KickLockout <= 0f && !p.IsStunned && !p.IsSliding;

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
        /// <summary>True when a goalkeeper stands inside the area they may handle the ball in.</summary>
        public static bool KeeperInBox(PlayerSim p, MatchConfig c)
        {
            if (!p.IsKeeper) return false;
            float half = c.PitchLength * 0.5f;
            float depthFromLine = p.Team == Team.Blue ? p.Pos.X + half : half - p.Pos.X;
            return depthFromLine <= c.KeeperBoxDepth + 0.3f && Math.Abs(p.Pos.Y) <= c.KeeperBoxHalfWidth + 0.3f;
        }

        private bool CanTake(PlayerSim p, BallSim ball, MatchConfig c, out float reach)
        {
            float flatSpeed = new Vector2(ball.Velocity.X, ball.Velocity.Z).Length();
            if (KeeperInBox(p, c))
            {
                // Hands: any speed, up to just over the bar. A hard shot can only be held close to the body;
                // one further out cannons off them instead (a parry), like a real keeper.
                float hard = VecUtil.Clamp01((flatSpeed - c.KeeperEasyCatchSpeed) / 14f);
                reach = c.KeeperCatchReach * (1f - 0.55f * hard);
                return ball.Position.Y < c.GoalHeight + 0.3f;
            }
            if (!DedicatedKeepers && InOwnGoalArea(p, c))
            {
                reach = c.KeeperReach;
                return ball.Position.Y < c.GoalHeight;
            }
            reach = p.Id == PassTargetId ? c.PassReceiveReach : c.ControlRadius;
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
            if (PassTargetId != null)
            {
                _passTimer -= dt;
                if (_passTimer <= 0f || OwnerId != null) PassTargetId = null;
            }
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
            PassTargetId = null;
            best.ShootCharge = 0f;
            PlaceAtFeet(best, ball, c);
        }

        private static void PlaceAtFeet(PlayerSim owner, BallSim ball, MatchConfig c)
        {
            // Dribble touches: a quick push takes the ball ahead, then the player runs onto it again (out fast in the
            // first third of the stride, caught up over the rest), more so at speed.
            float speed = owner.Vel.Length();
            float speedN = Math.Min(1.4f, speed / c.RunSpeed);
            float x = owner.TouchPhase;
            // Half a smooth arc, half a quick-push curve (peak 1 at x = 1/3): out briskly, back gently.
            float touch = 0.5f * (float)Math.Sin(Math.PI * x) + 3.375f * x * (1f - x) * (1f - x);
            float dTouch = 0.5f * (float)(Math.PI * Math.Cos(Math.PI * x)) + 3.375f * (1f - x) * (1f - 3f * x);
            float offset = c.TouchBaseOffset + c.TouchReach * speedN * touch;
            float offsetRate = VecUtil.Clamp(c.TouchReach * speedN * dTouch * speed / PlayerSim.TouchStrideAt(speed, c), -4f, 4f);
            Vector2 at = owner.Pos + owner.Facing * offset;
            float halfW = c.PitchWidth * 0.5f - c.BallRadius;
            float halfL = c.PitchLength * 0.5f - c.BallRadius;
            at.Y = VecUtil.Clamp(at.Y, -halfW, halfW);
            // The ball may be carried into the goal mouth (a walk-in goal), but never through a board.
            bool inMouth = Math.Abs(at.Y) < c.GoalWidth * 0.5f;
            if (!inMouth) at.X = VecUtil.Clamp(at.X, -halfL, halfL);
            ball.Position = new Vector3(at.X, c.BallRadius, at.Y);
            // The ball's own pace: the player's run plus the touch pushing it out / the player catching it.
            Vector2 bv = owner.Vel + owner.Facing * offsetRate;
            ball.Velocity = new Vector3(bv.X, 0f, bv.Y);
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
            PassTargetId = null;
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
                // A double touch or drag-back slips the challenge; a keeper with the ball in their hands is untouchable.
                if (victim != null && (victim.EvadeTimer > 0f || KeeperInBox(victim, c))) victim = null;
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

        /// <summary>
        /// A sliding footballer's boot meets the ball: an opponent carrying it is tripped and the ball squirts away
        /// along the slide (like a real slide tackle, it is knocked loose rather than won cleanly). A loose ball is
        /// poked the same way. Returns true on contact; <paramref name="victimId"/> is the tripped carrier, if any.
        /// </summary>
        public bool SlideContact(PlayerSim slider, IReadOnlyList<PlayerSim> players, BallSim ball, MatchConfig c, out int? victimId)
        {
            victimId = null;
            if (!slider.IsSliding || ball.Position.Y > 0.8f) return false;
            var foot = slider.Pos + slider.ActionDir * 0.55f;
            if (Vector2.Distance(foot, VecUtil.Flat(ball.Position)) > c.SlideFootReach) return false;
            if (OwnerId is int id)
            {
                var carrier = FindPlayer(players, id);
                if (carrier == null || carrier.Team == slider.Team) return false;
                if (carrier.EvadeTimer > 0f || KeeperInBox(carrier, c)) return false;
                carrier.StunTimer = c.SlideTripStun;
                carrier.Vel = Vector2.Zero;
                carrier.ShootCharge = 0f;
                carrier.ClearAction();
                victimId = carrier.Id;
            }
            OwnerId = null;
            LastTouchId = slider.Id;
            var dir = VecUtil.SafeNormalize(slider.ActionDir + slider.Vel * 0.02f, slider.ActionDir);
            float speed = c.SlidePokeSpeed + slider.Vel.Length() * 0.25f;
            ball.Position = new Vector3(ball.Position.X, c.BallRadius, ball.Position.Z);
            ball.Kick(new Vector3(dir.X * speed, 0.6f, dir.Y * speed));
            slider.KickLockout = Math.Max(slider.KickLockout, 0.25f);
            return true;
        }

        private static PlayerSim FindPlayer(IReadOnlyList<PlayerSim> players, int id)
        {
            for (int i = 0; i < players.Count; i++)
                if (players[i].Id == id) return players[i];
            return null;
        }
    }
}
