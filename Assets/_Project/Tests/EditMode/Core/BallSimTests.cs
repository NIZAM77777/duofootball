using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class BallSimTests
    {
        private static readonly MatchConfig C = MatchConfig.Default;
        private static readonly PitchGeometry G = new PitchGeometry(C);
        private static readonly IReadOnlyList<CircleBody> NoPlayers = Array.Empty<CircleBody>();

        private static BallSim Ball(float x, float z, Vector3 vel, float y = -1f)
        {
            var b = new BallSim();
            b.Position = new Vector3(x, y < 0 ? C.BallRadius : y, z);
            b.Kick(vel);
            return b;
        }

        [Test]
        public void RollingBall_SlowsToStop()
        {
            var b = Ball(-10f, 0f, new Vector3(10f, 0f, 0f));
            for (int i = 0; i < 200; i++) b.Step(C.Dt, G, C, NoPlayers);
            Assert.That(b.Velocity.Length(), Is.LessThan(1e-4f));
            Assert.That(b.Position.X - -10f, Is.EqualTo(100f / (2f * C.BallRollDecel)).Within(0.3f)); // v²/2a
        }

        [Test]
        public void Ball_BouncesOffSideWall_WithRestitution()
        {
            var b = Ball(0f, 12f, new Vector3(0f, 0f, 10f));
            float vzOut = 0f;
            for (int i = 0; i < 20; i++)
            {
                b.Step(C.Dt, G, C, NoPlayers);
                if (b.Velocity.Z < 0f) { vzOut = b.Velocity.Z; break; }
            }
            Assert.That(vzOut, Is.EqualTo(-7f).Within(0.3f));
            Assert.That(b.Position.Z, Is.LessThanOrEqualTo(G.HalfWidth - C.BallRadius + 1e-4f));
        }

        [Test]
        public void Shot_AtPost_Rebounds_NoTunnel()
        {
            // Aim straight down the post's line at 30 m/s.
            var b = Ball(-15f, G.HalfGoalWidth, new Vector3(-30f, 0f, 0f));
            bool reversed = false;
            for (int i = 0; i < 50; i++)
            {
                b.Step(C.Dt, G, C, NoPlayers);
                Assert.That(b.Position.X, Is.GreaterThan(-G.HalfLength), $"tick {i}: ball passed the post line");
                if (b.Velocity.X > 0f) reversed = true;
            }
            Assert.That(reversed, Is.True, "ball should rebound off the post");
        }

        [Test]
        public void Shot_GrazingPost_NeverInsidePost()
        {
            var b = Ball(-15f, G.HalfGoalWidth + 0.15f, new Vector3(-30f, 0f, 0f));
            for (int i = 0; i < 50; i++)
            {
                b.Step(C.Dt, G, C, NoPlayers);
                var flat = VecUtil.Flat(b.Position);
                foreach (var post in G.PostCenters)
                    Assert.That(Vector2.Distance(flat, post), Is.GreaterThanOrEqualTo(C.PostRadius + C.BallRadius - 1e-3f));
            }
        }

        [Test]
        public void Ball_InCorner_NeverLeavesPitch()
        {
            var rng = new Random(1234);
            for (int k = 0; k < 1000; k++)
            {
                float sx = rng.Next(2) == 0 ? -1f : 1f, sz = rng.Next(2) == 0 ? -1f : 1f;
                var b = Ball(sx * (G.HalfLength - 0.5f), sz * (G.HalfWidth - 0.5f),
                    new Vector3((float)(rng.NextDouble() * 60 - 30), (float)(rng.NextDouble() * 8), (float)(rng.NextDouble() * 60 - 30)));
                for (int i = 0; i < 250; i++)
                {
                    b.Step(C.Dt, G, C, NoPlayers);
                    var p = b.Position;
                    Assert.That(Math.Abs(p.Z), Is.LessThanOrEqualTo(G.HalfWidth), $"kick {k} tick {i} z {p}");
                    Assert.That(Math.Abs(p.X), Is.LessThanOrEqualTo(G.GoalBackX), $"kick {k} tick {i} x {p}");
                    if (Math.Abs(p.X) > G.HalfLength)
                        Assert.That(Math.Abs(p.Z), Is.LessThan(G.HalfGoalWidth), $"kick {k} tick {i} outside mouth {p}");
                    Assert.That(p.Y, Is.GreaterThanOrEqualTo(C.BallRadius - 1e-4f));
                }
            }
        }

        [Test]
        public void LoftedBall_LandsAndBounces()
        {
            var b = Ball(0f, 0f, new Vector3(2f, 4f, 0f));
            float peak = 0f;
            int landedTick = -1;
            for (int i = 0; i < 50; i++)
            {
                b.Step(C.Dt, G, C, NoPlayers);
                if (b.Velocity.Y > 0f && landedTick >= 0) { landedTick = i; break; }
                if (landedTick < 0) peak = Math.Max(peak, b.Position.Y);
                if (landedTick < 0 && b.Position.Y <= C.BallRadius + 1e-4f) landedTick = i;
            }
            Assert.That(landedTick, Is.GreaterThanOrEqualTo(0));
            Assert.That(landedTick * C.Dt, Is.LessThan(1f));
            float bouncePeak = 0f;
            for (int i = 0; i < 50; i++)
            {
                b.Step(C.Dt, G, C, NoPlayers);
                bouncePeak = Math.Max(bouncePeak, b.Position.Y);
            }
            Assert.That(bouncePeak, Is.LessThan(peak));
        }

        [Test]
        public void BallEntersGoal_ReportsGoalAgainst()
        {
            var b = Ball(-15f, 0.5f, new Vector3(-15f, 0f, 0f));
            Team? against = null;
            for (int i = 0; i < 100 && against == null; i++)
                against = b.Step(C.Dt, G, C, NoPlayers).GoalAgainst;
            Assert.That(against, Is.EqualTo(Team.Blue));
        }

        [Test]
        public void BallIntoNet_StopsAtBackNet()
        {
            var b = Ball(-15f, 0f, new Vector3(-30f, 1f, 0f));
            for (int i = 0; i < 150; i++)
            {
                b.Step(C.Dt, G, C, NoPlayers);
                Assert.That(b.Position.X, Is.GreaterThanOrEqualTo(-G.GoalBackX));
            }
            Assert.That(b.Position.X, Is.LessThan(-G.HalfLength), "ball should stay in the net");
            Assert.That(b.Velocity.Length(), Is.LessThan(1f));
        }

        [Test]
        public void FastBall_HitsPlayerBody_Rebounds()
        {
            var bodies = new[] { new CircleBody(new Vector2(-3f, 0f), C.PlayerRadius, 7) };
            var b = Ball(0f, 0f, new Vector3(-30f, 0f, 0f));
            int? hit = null;
            for (int i = 0; i < 20; i++)
            {
                var r = b.Step(C.Dt, G, C, bodies);
                hit ??= r.HitPlayerId;
                Assert.That(b.Position.X, Is.GreaterThan(-3f), "ball passed through the player");
            }
            Assert.That(hit, Is.EqualTo(7));
            Assert.That(b.Velocity.X, Is.GreaterThan(0f));
        }
    }
}
