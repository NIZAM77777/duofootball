using System;
using System.Collections.Generic;
using System.Numerics;

namespace MFR.Core
{
    public struct BallStepResult
    {
        public int? HitPlayerId;
        public Team? GoalAgainst;
        public bool HitPost;
        public bool HitWall;
    }

    /// <summary>
    /// Ball flight, bounce and rolling with swept collision. Each step is split into sub-steps that move the
    /// ball at most half a radius, so it cannot skip over a post (0.1 m), a player (0.4 m) or a board.
    /// </summary>
    public sealed class BallSim
    {
        public Vector3 Position;
        public Vector3 Velocity;
        /// <summary>Sideways curl (m/s², + bends to the left of travel); fades in the air and fast on the ground.</summary>
        public float Spin;

        private const int MaxSubSteps = 64;

        public void Kick(Vector3 velocity) => Velocity = velocity;

        public void Place(Vector3 position)
        {
            Position = position;
            Velocity = Vector3.Zero;
            Spin = 0f;
        }

        public BallStepResult Step(float dt, PitchGeometry g, MatchConfig c, IReadOnlyList<CircleBody> players)
        {
            var result = new BallStepResult();
            float maxMove = c.BallRadius * 0.5f;
            float travel = Velocity.Length() * dt;
            int n = Math.Min(MaxSubSteps, Math.Max(1, (int)Math.Ceiling(travel / maxMove)));
            float h = dt / n;

            for (int s = 0; s < n; s++)
            {
                SubStep(h, g, c, players, ref result);
                if (result.GoalAgainst == null && g.IsInsideGoalMouth(Position, out var against))
                    result.GoalAgainst = against;
            }
            return result;
        }

        private void SubStep(float h, PitchGeometry g, MatchConfig c, IReadOnlyList<CircleBody> players, ref BallStepResult result)
        {
            float r = c.BallRadius;
            var p = Position;
            var v = Velocity;

            // Vertical motion and ground bounce.
            if (p.Y > r + 1e-4f || v.Y > 0f)
            {
                v.Y -= c.Gravity * h;
                p.Y += v.Y * h;
                if (p.Y <= r)
                {
                    p.Y = r;
                    v.Y = v.Y < 0f ? -v.Y * c.GroundRestitution : v.Y;
                    if (v.Y < c.BounceStopSpeed) v.Y = 0f;
                }
            }
            else
            {
                p.Y = r;
                v.Y = 0f;
                // Rolling friction.
                var flat = new Vector2(v.X, v.Z);
                float speed = flat.Length();
                if (speed > 0f)
                {
                    float ns = Math.Max(0f, speed - c.BallRollDecel * h);
                    flat = ns <= 1e-4f ? Vector2.Zero : flat * (ns / speed);
                    v.X = flat.X;
                    v.Z = flat.Y;
                }
            }

            if (Spin != 0f)
            {
                float fs = (float)Math.Sqrt(v.X * v.X + v.Z * v.Z);
                if (fs > 0.5f)
                {
                    float lx = -v.Z / fs, lz = v.X / fs; // unit vector to the left of travel
                    v.X += lx * Spin * h;
                    v.Z += lz * Spin * h;
                }
                bool airborne = p.Y > r + 1e-3f;
                Spin *= (float)Math.Exp(-(airborne ? c.SpinDecayAir : c.SpinDecayGround) * h);
                if (Math.Abs(Spin) < 0.01f) Spin = 0f;
            }

            p.X += v.X * h;
            p.Z += v.Z * h;

            // Posts (vertical cylinders up to the bar).
            if (p.Y < g.GoalHeight + r)
            {
                foreach (var post in g.PostCenters)
                {
                    if (CollideCircle(ref p, ref v, post, c.PostRadius + r, c.WallRestitution))
                        result.HitPost = true;
                }
            }

            // Footballer bodies.
            if (players != null && p.Y < c.PlayerHeight)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    var body = players[i];
                    if (CollideCircle(ref p, ref v, body.Pos, body.Radius + r, c.PlayerRestitution))
                        result.HitPlayerId ??= body.Id;
                }
            }

            // Side boards.
            float zMax = g.HalfWidth - r;
            if (p.Z > zMax) { p.Z = zMax; if (v.Z > 0f) { v.Z = -v.Z * c.WallRestitution; result.HitWall = true; } }
            if (p.Z < -zMax) { p.Z = -zMax; if (v.Z < 0f) { v.Z = -v.Z * c.WallRestitution; result.HitWall = true; } }

            bool inGoal = Math.Abs(p.X) > g.HalfLength;
            if (inGoal)
            {
                // Inside a goal: the net soaks up speed, then side nets, roof and back net.
                float damp = Math.Max(0f, 1f - c.NetDrag * h);
                v.X *= damp; v.Z *= damp;
                float side = g.HalfGoalWidth - r;
                if (p.Z > side) { p.Z = side; if (v.Z > 0f) v.Z = -v.Z * c.NetRestitution; }
                if (p.Z < -side) { p.Z = -side; if (v.Z < 0f) v.Z = -v.Z * c.NetRestitution; }
                float roof = g.GoalHeight - r;
                if (p.Y > roof) { p.Y = roof; if (v.Y > 0f) v.Y = -v.Y * c.NetRestitution; }
                float back = g.GoalBackX - r;
                if (p.X > back) { p.X = back; if (v.X > 0f) { v.X = -v.X * c.NetRestitution; v.Z *= 0.5f; } }
                if (p.X < -back) { p.X = -back; if (v.X < 0f) { v.X = -v.X * c.NetRestitution; v.Z *= 0.5f; } }
            }
            else
            {
                // End boards, open only through the goal mouth.
                float xMax = g.HalfLength - r;
                bool throughMouth = Math.Abs(p.Z) < g.HalfGoalWidth && p.Y < g.GoalHeight;
                if (!throughMouth)
                {
                    if (p.X > xMax) { p.X = xMax; if (v.X > 0f) { v.X = -v.X * c.WallRestitution; result.HitWall = true; } }
                    if (p.X < -xMax) { p.X = -xMax; if (v.X < 0f) { v.X = -v.X * c.WallRestitution; result.HitWall = true; } }
                }
            }

            Position = p;
            Velocity = v;
        }

        /// <summary>Pushes the ball out of a vertical cylinder and reflects the approaching velocity.</summary>
        private static bool CollideCircle(ref Vector3 p, ref Vector3 v, Vector2 center, float minDist, float restitution)
        {
            var d = new Vector2(p.X - center.X, p.Z - center.Y);
            float distSq = d.LengthSquared();
            if (distSq >= minDist * minDist) return false;
            float dist = (float)Math.Sqrt(distSq);
            Vector2 n = dist > 1e-6f ? d / dist : new Vector2(v.X > 0 ? -1f : 1f, 0f);
            p.X = center.X + n.X * minDist;
            p.Z = center.Y + n.Y * minDist;
            float vn = v.X * n.X + v.Z * n.Y;
            if (vn < 0f)
            {
                float k = (1f + restitution) * vn;
                v.X -= k * n.X;
                v.Z -= k * n.Y;
            }
            return true;
        }
    }
}
