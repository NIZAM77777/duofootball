using System;
using System.Numerics;

namespace MFR.Core
{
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
        /// <summary>Set when stamina runs out; sprint stays off until it refills past SprintRecoverFraction.</summary>
        public bool Exhausted;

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

            Vector2 target;
            IsSprinting = false;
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
                float maxSpeed = IsSprinting ? c.SprintSpeed : c.RunSpeed;
                target = move * maxSpeed;
                Vel = VecUtil.MoveTowards(Vel, target, c.PlayerAccel * dt);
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

            if (Vel.Length() > 0.2f) Facing = Vector2.Normalize(Vel);
        }

        public void Clamp(MatchConfig c, PitchGeometry g)
        {
            float xMax = g.HalfLength - c.PlayerRadius;
            float zMax = g.HalfWidth - c.PlayerRadius;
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
