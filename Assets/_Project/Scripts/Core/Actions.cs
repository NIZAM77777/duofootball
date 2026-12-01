using System;
using System.Collections.Generic;
using System.Numerics;

namespace MFR.Core
{
    /// <summary>Pass and shot vectors. Pure functions of the footballers' state and the config.</summary>
    public static class Actions
    {
        /// <summary>Where a kick starts: the ball's dribble spot in front of the kicker.</summary>
        public static Vector2 BallStart(PlayerSim kicker, MatchConfig c) => kicker.Pos + kicker.Facing * c.DribbleOffset;

        /// <summary>The teammate to pass to (2v2 → the only teammate; otherwise the closest).</summary>
        public static int? PickPassTarget(PlayerSim passer, IReadOnlyList<PlayerSim> players)
        {
            PlayerSim best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < players.Count; i++)
            {
                var p = players[i];
                if (p.Id == passer.Id || p.Team != passer.Team) continue;
                float d = Vector2.DistanceSquared(p.Pos, passer.Pos);
                if (d < bestDist) { bestDist = d; best = p; }
            }
            return best?.Id;
        }

        public static Vector3 PassVelocity(PlayerSim passer, PlayerSim target, MatchConfig c) =>
            PassVelocity(passer, target, null, c);

        /// <summary>
        /// A pass that leads a moving teammate. Speed scales with distance (Min→Max over 5→25 m); the travel time
        /// accounts for rolling deceleration. Lobbed (vy = PassLobSpeedY) when an opponent stands in the lane.
        /// </summary>
        public static Vector3 PassVelocity(PlayerSim passer, PlayerSim target, IReadOnlyList<PlayerSim> players, MatchConfig c)
        {
            Vector2 from = BallStart(passer, c);
            Vector2 aim = target.Pos;
            float speed = c.PassSpeedMin;
            for (int iter = 0; iter < 2; iter++)
            {
                float d = Vector2.Distance(from, aim);
                speed = PassSpeedFor(d, c);
                float t = TravelTime(d, speed, c.BallRollDecel);
                aim = target.Pos + target.Vel * t;
            }
            float dist = Vector2.Distance(from, aim);
            speed = PassSpeedFor(dist, c);
            Vector2 dir = VecUtil.SafeNormalize(aim - from, passer.Facing);

            float vy = 0f;
            if (players != null)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    var p = players[i];
                    if (p.Team == passer.Team) continue;
                    if (VecUtil.DistanceToSegment(p.Pos, from, aim) < c.PassLaneBlockDistance) { vy = c.PassLobSpeedY; break; }
                }
            }
            if (vy > 0f)
            {
                // A lob flies over the defender and drops at the receiver: pick the speed that lands it there.
                float flight = 2f * vy / c.Gravity;
                aim = target.Pos + target.Vel * flight;
                dist = Vector2.Distance(from, aim);
                dir = VecUtil.SafeNormalize(aim - from, passer.Facing);
                speed = VecUtil.Clamp(dist / flight, 4f, c.PassSpeedMax * 1.25f);
            }
            return new Vector3(dir.X * speed, vy, dir.Y * speed);
        }

        private static float PassSpeedFor(float distance, MatchConfig c) =>
            VecUtil.Lerp(c.PassSpeedMin, c.PassSpeedMax, (distance - c.PassNearDistance) / (c.PassFarDistance - c.PassNearDistance));

        /// <summary>Time for a ball rolling at <paramref name="v"/> with deceleration <paramref name="a"/> to cover d.</summary>
        private static float TravelTime(float d, float v, float a)
        {
            float disc = v * v - 2f * a * d;
            if (disc <= 0f) return v / a; // stops short; use the stopping time
            return (v - (float)Math.Sqrt(disc)) / a;
        }

        /// <summary>
        /// A shot at the opponent goal. The stick's pitch-Z component bends the aim across the goal mouth (staying a
        /// post margin inside the frame). Speed and lift grow with charge. <paramref name="aimOffset"/> adds bot error.
        /// </summary>
        /// <summary>A shot aimed at a corner curls in from outside the post; a straight shot doesn't curl.</summary>
        public static float ShotCurl(PlayerSim shooter, Vector2 stick, MatchConfig c)
        {
            float side = VecUtil.Clamp(stick.Y, -1f, 1f);
            if (Math.Abs(side) < 0.3f) return 0f;
            var dir = new Vector2(shooter.Team.AttackSign(), 0f);
            var left = new Vector2(-dir.Y, dir.X);
            // Bend back toward the middle of the goal (opposite the aimed side).
            var inward = new Vector2(0f, -Math.Sign(side));
            return Math.Sign(Vector2.Dot(left, inward)) * c.CurlAccel * Math.Abs(side);
        }

        public static Vector3 ShotVelocity(PlayerSim shooter, float chargeSeconds, PitchGeometry g, MatchConfig c,
            Vector2 stick = default, float aimOffset = 0f, float curl = 0f)
        {
            float ratio = VecUtil.Clamp01(chargeSeconds / c.ShotChargeTime);
            Vector2 goal = g.GoalCenter(shooter.Team.Other());
            float maxSide = g.HalfGoalWidth - c.ShotPostMargin;
            float side = VecUtil.Clamp(stick.Y, -1f, 1f) * maxSide + aimOffset;
            Vector2 target = new Vector2(goal.X, side);
            Vector2 from = BallStart(shooter, c);
            Vector2 dir = VecUtil.SafeNormalize(target - from, new Vector2(shooter.Team.AttackSign(), 0f));
            float speed = VecUtil.Lerp(c.ShotSpeedMin, c.ShotSpeedMax, ratio);
            if (curl != 0f)
            {
                // Aim off so the bend brings the ball back onto the target.
                float t = Vector2.Distance(from, target) / speed;
                var left = new Vector2(-dir.Y, dir.X);
                // Sideways drift of a fading curl: a·(t/k − (1 − e^(−kt))/k²).
                float k = c.SpinDecayAir;
                float drift = curl * (t / k - (1f - (float)Math.Exp(-k * t)) / (k * k));
                target -= left * drift;
                dir = VecUtil.SafeNormalize(target - from, dir);
            }
            float vy = c.ShotMaxLift * (0.15f + 0.5f * ratio);
            return new Vector3(dir.X * speed, vy, dir.Y * speed);
        }
    }
}
