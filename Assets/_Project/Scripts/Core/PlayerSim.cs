using System;
using System.Numerics;

namespace MFR.Core
{
    /// <summary>What a footballer's body is busy with (moves that take over their legs for a moment).</summary>
    public enum PlayerAction : byte { None, Slide, Rainbow, DoubleTouch, DragBack }

    /// <summary>One footballer: arcade movement with near-instant acceleration, sprint stamina and timers.</summary>
    public sealed class PlayerSim
    {
        public readonly int Id;
        public readonly Team Team;

        public Vector2 Pos;
        public Vector2 Vel;
        public Vector2 Facing;
        public float Stamina;
        public float TackleCooldown;
        public float StunTimer;
        public float KickLockout;
        public float ShootCharge;
        public bool IsSprinting;
        /// <summary>False for the footballer who sits out in a 1v1.</summary>
        public bool Active = true;
        /// <summary>Set by the match each tick: carrying the ball turns slower and takes dribble touches.</summary>
        public bool HasBall;
        /// <summary>Dribble touch cycle, 0..1 per touch.</summary>
        public float TouchPhase;
        /// <summary>Set when stamina runs out; sprint stays off until it refills past SprintRecoverFraction.</summary>
        public bool Exhausted;
        /// <summary>The goalkeeper: stays in their area, uses hands there, can't be tackled while holding the ball.</summary>
        public bool IsKeeper;

        /// <summary>A slide or skill move in progress, and how long it has left.</summary>
        public PlayerAction Action;
        public float ActionTimer;
        /// <summary>Direction locked in for the current slide or skill move.</summary>
        public Vector2 ActionDir;
        public float SkillCooldown;
        /// <summary>Tackles miss while this runs (a double touch or drag-back beats the challenge).</summary>
        public float EvadeTimer;
        /// <summary>Seconds a keeper has held the ball in their hands.</summary>
        public float HoldTime;

        public bool IsSliding => Action == PlayerAction.Slide;

        public PlayerSim(int id, Team team, MatchConfig c)
        {
            Id = id;
            Team = team;
            Stamina = c.SprintStamina;
            Facing = new Vector2(team.AttackSign(), 0f);
        }

        public bool IsStunned => StunTimer > 0f;

        public void Step(in PlayerInput input, float dt, MatchConfig c, PitchGeometry g)
        {
            TackleCooldown = Math.Max(0f, TackleCooldown - dt);
            KickLockout = Math.Max(0f, KickLockout - dt);
            SkillCooldown = Math.Max(0f, SkillCooldown - dt);
            EvadeTimer = Math.Max(0f, EvadeTimer - dt);

            Vector2 target;
            IsSprinting = false;
            if (Action != PlayerAction.None)
            {
                StepAction(dt, c, g);
                return;
            }
            if (StunTimer > 0f)
            {
                StunTimer = Math.Max(0f, StunTimer - dt);
                Vel = Vector2.Zero;
                target = Vector2.Zero;
            }
            else
            {
                Vector2 move = input.Move;
                IsSprinting = input.Sprint && !Exhausted && Stamina > 0f && move.LengthSquared() > 0.01f;
                float maxSpeed = IsKeeper ? c.KeeperSpeed : IsSprinting ? c.SprintSpeed : c.RunSpeed;
                if (HasBall && !IsKeeper) maxSpeed *= c.DribbleSpeedFactor;
                target = move * maxSpeed;
                Vel = VecUtil.MoveTowards(Vel, target, (HasBall ? c.PlayerAccelWithBall : c.PlayerAccel) * dt);
            }

            if (IsSprinting)
            {
                Stamina = Math.Max(0f, Stamina - c.StaminaDrain * dt);
                if (Stamina <= 0f) Exhausted = true;
            }
            else
            {
                Stamina = Math.Min(c.SprintStamina, Stamina + c.SprintStamina / c.StaminaRefill * dt);
                if (Exhausted && Stamina >= c.SprintStamina * c.SprintRecoverFraction) Exhausted = false;
            }

            Pos += Vel * dt;
            Clamp(c, g);

            float speed = Vel.Length();
            if (speed > 0.2f)
            {
                // Turn with momentum: a capped turn rate, slower with the ball at your feet.
                var heading = Vel / speed;
                float rate = (HasBall ? c.TurnRateWithBall : c.TurnRate) * (float)Math.PI / 180f * dt;
                Facing = RotateTowards(Facing, heading, rate);
            }
            // Dribble rhythm: tight touches when slow, longer pushes at a sprint.
            if (HasBall) TouchPhase = (TouchPhase + speed * dt / TouchStrideAt(speed, c)) % 1f;
            else TouchPhase = 0f;
        }

        /// <summary>Metres run per dribble touch at <paramref name="speed"/>.</summary>
        public static float TouchStrideAt(float speed, MatchConfig c) =>
            c.TouchStride * (0.75f + 0.35f * Math.Min(1.5f, speed / c.RunSpeed));

        /// <summary>Starts a sliding tackle along <paramref name="dir"/> (the stick, or straight ahead).</summary>
        public void StartSlide(Vector2 dir, MatchConfig c)
        {
            ActionDir = VecUtil.SafeNormalize(dir, Facing);
            Facing = ActionDir;
            Action = PlayerAction.Slide;
            ActionTimer = c.SlideSeconds;
            float carry = Math.Max(Vel.Length(), c.RunSpeed);
            Vel = ActionDir * Math.Max(c.SlideSpeed, carry);
            TackleCooldown = c.SlideCooldown;
            ShootCharge = 0f;
        }

        /// <summary>Starts a skill move: its own timer, direction and (for some) a moment where tackles miss.</summary>
        public void StartSkill(PlayerAction skill, Vector2 dir, float seconds, MatchConfig c)
        {
            Action = skill;
            ActionTimer = seconds;
            ActionDir = dir;
            SkillCooldown = c.SkillCooldown;
            ShootCharge = 0f;
        }

        private void StepAction(float dt, MatchConfig c, PitchGeometry g)
        {
            ActionTimer -= dt;
            switch (Action)
            {
                case PlayerAction.Slide:
                {
                    // Committed: no steering, the slide loses speed along the grass.
                    float speed = Math.Max(0f, Vel.Length() - c.SlideDecel * dt);
                    Vel = ActionDir * speed;
                    break;
                }
                case PlayerAction.DoubleTouch:
                    // A quick sideways shift: carries on along the run while stepping across.
                    Vel = VecUtil.MoveTowards(Vel, Facing * c.RunSpeed * 0.7f + ActionDir * (c.DoubleTouchShift / c.DoubleTouchSeconds), c.PlayerAccel * 3f * dt);
                    break;
                case PlayerAction.DragBack:
                    Vel = VecUtil.MoveTowards(Vel, Vector2.Zero, c.PlayerAccel * 2f * dt);
                    break;
                case PlayerAction.Rainbow:
                    // Keep running under the ball as it drops in front.
                    Vel = VecUtil.MoveTowards(Vel, ActionDir * c.RunSpeed * 0.95f, c.PlayerAccel * dt);
                    break;
            }
            Pos += Vel * dt;
            Clamp(c, g);
            Stamina = Math.Min(c.SprintStamina, Stamina + c.SprintStamina / c.StaminaRefill * dt * 0.5f);
            if (ActionTimer > 0f) return;
            if (Action == PlayerAction.Slide)
            {
                StunTimer = c.SlideRecovery; // getting back up
                Vel = Vector2.Zero;
            }
            else if (Action == PlayerAction.DragBack)
            {
                Facing = ActionDir;
            }
            Action = PlayerAction.None;
            ActionTimer = 0f;
        }

        /// <summary>Cancels a move in progress (kickoff resets, a trip).</summary>
        public void ClearAction()
        {
            Action = PlayerAction.None;
            ActionTimer = 0f;
            EvadeTimer = 0f;
        }

        private static Vector2 RotateTowards(Vector2 from, Vector2 to, float maxRadians)
        {
            float a = (float)Math.Atan2(from.Y, from.X);
            float b = (float)Math.Atan2(to.Y, to.X);
            float d = b - a;
            while (d > Math.PI) d -= 2f * (float)Math.PI;
            while (d < -Math.PI) d += 2f * (float)Math.PI;
            if (Math.Abs(d) <= maxRadians) return to;
            float n = a + Math.Sign(d) * maxRadians;
            return new Vector2((float)Math.Cos(n), (float)Math.Sin(n));
        }

        public void Clamp(MatchConfig c, PitchGeometry g)
        {
            float xMax = g.HalfLength - c.PlayerRadius;
            float zMax = g.HalfWidth - c.PlayerRadius;
            if (IsKeeper)
            {
                // A keeper stays in their area: between their goal line and KeeperBoxDepth out.
                float line = Team == Team.Blue ? -g.HalfLength : g.HalfLength;
                float inner = line; // goal line
                float outer = line + Team.AttackSign() * c.KeeperBoxDepth;
                float lo = Math.Min(inner, outer), hi = Math.Max(inner, outer);
                lo = Math.Max(lo, -xMax); hi = Math.Min(hi, xMax);
                if (Pos.X < lo) { Pos.X = lo; if (Vel.X < 0f) Vel.X = 0f; }
                if (Pos.X > hi) { Pos.X = hi; if (Vel.X > 0f) Vel.X = 0f; }
                zMax = Math.Min(zMax, c.KeeperBoxHalfWidth);
            }
            if (Pos.X > xMax) { Pos.X = xMax; if (Vel.X > 0f) Vel.X = 0f; }
            if (Pos.X < -xMax) { Pos.X = -xMax; if (Vel.X < 0f) Vel.X = 0f; }
            if (Pos.Y > zMax) { Pos.Y = zMax; if (Vel.Y > 0f) Vel.Y = 0f; }
            if (Pos.Y < -zMax) { Pos.Y = -zMax; if (Vel.Y < 0f) Vel.Y = 0f; }
        }

        /// <summary>Pushes two overlapping footballers apart equally, staying inside the pitch.</summary>
        public static void Separate(PlayerSim a, PlayerSim b, MatchConfig c, PitchGeometry g)
        {
            float minDist = 2f * c.PlayerRadius;
            Vector2 d = b.Pos - a.Pos;
            float dist = d.Length();
            if (dist >= minDist) return;
            Vector2 n = dist > 1e-5f ? d / dist : new Vector2(a.Id < b.Id ? 1f : -1f, 0f);
            float push = (minDist - dist) * 0.5f;
            a.Pos -= n * push;
            b.Pos += n * push;
            a.Clamp(c, g);
            b.Clamp(c, g);
            // If a board stopped one of them, push the other the rest of the way.
            dist = Vector2.Distance(a.Pos, b.Pos);
            if (dist < minDist - 1e-5f)
            {
                Vector2 d2 = VecUtil.SafeNormalize(b.Pos - a.Pos, n);
                b.Pos = a.Pos + d2 * minDist;
                b.Clamp(c, g);
                if (Vector2.Distance(a.Pos, b.Pos) < minDist - 1e-5f)
                {
                    a.Pos = b.Pos - d2 * minDist;
                    a.Clamp(c, g);
                }
            }
        }
    }
}
