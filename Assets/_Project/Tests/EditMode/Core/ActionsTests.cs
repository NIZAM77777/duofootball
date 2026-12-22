using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class ActionsTests
    {
        private static readonly MatchConfig C = MatchConfig.Default;
        private static readonly PitchGeometry G = new PitchGeometry(C);
        private static readonly IReadOnlyList<CircleBody> None = Array.Empty<CircleBody>();

        private static PlayerSim P(int id, Team t, float x, float z) =>
            new PlayerSim(id, t, C) { Pos = new Vector2(x, z), Facing = new Vector2(t.AttackSign(), 0f) };

        private static float FlatSpeed(Vector3 v) => new Vector2(v.X, v.Z).Length();

        private static BallSim BallFrom(PlayerSim kicker, Vector3 vel)
        {
            var b = new BallSim();
            var s = Actions.BallStart(kicker, C);
            b.Place(new Vector3(s.X, C.BallRadius, s.Y));
            b.Kick(vel);
            return b;
        }

        [Test]
        public void Pass_TargetsTeammate()
        {
            var players = new List<PlayerSim> { P(0, Team.Blue, 0, 0), P(1, Team.Blue, -5, 6), P(2, Team.Red, 2, 0), P(3, Team.Red, 4, 4) };
            Assert.That(Actions.PickPassTarget(players[0], players), Is.EqualTo(1));
            Assert.That(Actions.PickPassTarget(players[3], players), Is.EqualTo(2));
        }

        [Test]
        public void Pass_LeadsMovingTeammate()
        {
            var passer = P(0, Team.Blue, -10, 0);
            var mate = P(1, Team.Blue, 2, 8);
            mate.Vel = new Vector2(3f, -4f);
            var players = new List<PlayerSim> { passer, mate };
            var ball = BallFrom(passer, Actions.PassVelocity(passer, mate, players, C));
            float best = float.MaxValue;
            for (int i = 0; i < 150; i++)
            {
                ball.Step(C.Dt, G, C, None);
                mate.Pos += mate.Vel * C.Dt;
                best = Math.Min(best, Vector2.Distance(VecUtil.Flat(ball.Position), mate.Pos));
            }
            Assert.That(best, Is.LessThan(1f));
        }

        [Test]
        public void Pass_Speed_ScalesWithDistance()
        {
            var passer = P(0, Team.Blue, -15, 0);
            var near = P(1, Team.Blue, -15 + 0.6f + 4f, 0);
            var mid = P(1, Team.Blue, -15 + 0.6f + 15f, 0);
            var far = P(1, Team.Blue, -15 + 0.6f + 30f, 0);
            float sNear = FlatSpeed(Actions.PassVelocity(passer, near, C));
            float sMid = FlatSpeed(Actions.PassVelocity(passer, mid, C));
            float sFar = FlatSpeed(Actions.PassVelocity(passer, far, C));
            // Weighted: the ball arrives at about PassArriveSpeedMin over 4 m after rolling, and long passes are firmer.
            float arriveNear = (float)System.Math.Sqrt(sNear * sNear - 2f * C.BallRollDecel * 4f);
            Assert.That(arriveNear, Is.EqualTo(C.PassArriveSpeedMin).Within(0.05f));
            Assert.That(sFar, Is.LessThanOrEqualTo(C.PassSpeedMax + 1e-3f));
            Assert.That(sMid, Is.GreaterThan(sNear).And.LessThan(sFar));
        }

        [Test]
        public void Pass_IsFlat_WhenLaneClear()
        {
            var passer = P(0, Team.Blue, -10, 0);
            var mate = P(1, Team.Blue, 5, 0);
            var opp = P(2, Team.Red, 0, 5);
            var v = Actions.PassVelocity(passer, mate, new List<PlayerSim> { passer, mate, opp }, C);
            Assert.That(v.Y, Is.EqualTo(0f));
        }

        [Test]
        public void Pass_Lobs_WhenOpponentBlocksLane()
        {
            var passer = P(0, Team.Blue, -10, 0);
            var mate = P(1, Team.Blue, 5, 0);
            var opp = P(2, Team.Red, -2, 0.5f);
            var v = Actions.PassVelocity(passer, mate, new List<PlayerSim> { passer, mate, opp }, C);
            Assert.That(v.Y, Is.EqualTo(C.PassLobSpeedY));
        }

        [Test]
        public void Shot_TapVsFullCharge_SpeedMinMax()
        {
            var s = P(0, Team.Blue, 0, 0);
            Assert.That(FlatSpeed(Actions.ShotVelocity(s, 0f, G, C)), Is.EqualTo(C.ShotSpeedMin).Within(1e-3f));
            Assert.That(FlatSpeed(Actions.ShotVelocity(s, C.ShotChargeTime, G, C)), Is.EqualTo(C.ShotSpeedMax).Within(1e-3f));
        }

        [Test]
        public void Shot_ChargeClampsAtMax()
        {
            var s = P(0, Team.Blue, 0, 0);
            var full = Actions.ShotVelocity(s, C.ShotChargeTime, G, C);
            var over = Actions.ShotVelocity(s, 5f, G, C);
            Assert.That(over, Is.EqualTo(full));
            Assert.That(full.Y, Is.EqualTo(C.ShotMaxLift * 0.65f).Within(1e-4f));
        }

        [Test]
        public void Shot_RedAttacksNegativeX()
        {
            var s = P(2, Team.Red, 0, 0);
            Assert.That(Actions.ShotVelocity(s, 0.4f, G, C).X, Is.LessThan(0f));
        }

        [Test]
        public void Shot_FromPenaltySpot_FullCharge_EntersGoalUnderBar()
        {
            var s = P(0, Team.Blue, 5f, 0f);
            var ball = BallFrom(s, Actions.ShotVelocity(s, C.ShotChargeTime, G, C));
            Team? against = null;
            float maxY = 0f;
            for (int i = 0; i < 100 && against == null; i++)
            {
                against = ball.Step(C.Dt, G, C, None).GoalAgainst;
                maxY = Math.Max(maxY, ball.Position.Y);
            }
            Assert.That(against, Is.EqualTo(Team.Red));
            Assert.That(maxY, Is.LessThan(C.GoalHeight));
        }

        [Test]
        public void Shot_AimBiasedByStick_StaysOnFrame()
        {
            foreach (var (x, z) in new[] { (5f, 0f), (10f, 8f), (12f, -10f), (0f, 0f) })
            foreach (float stickZ in new[] { -1f, -0.5f, 0.5f, 1f })
            foreach (float charge in new[] { 0f, 0.4f, 0.8f })
            {
                var s = P(0, Team.Blue, x, z);
                var v = Actions.ShotVelocity(s, charge, G, C, new Vector2(0.3f, stickZ));
                // The aim line crosses the goal line inside the post margin...
                var start = Actions.BallStart(s, C);
                float zAtLine = start.Y + v.Z / v.X * (G.HalfLength - start.X);
                Assert.That(Math.Abs(zAtLine), Is.LessThanOrEqualTo(G.HalfGoalWidth - C.ShotPostMargin + 1e-3f));
                // ...and the simulated shot is a goal or, at the tightest angles, rattles a post.
                var ball = BallFrom(s, v);
                Team? against = null;
                bool post = false;
                for (int i = 0; i < 200 && against == null && !post; i++)
                {
                    var r = ball.Step(C.Dt, G, C, None);
                    against = r.GoalAgainst;
                    post = r.HitPost;
                }
                Assert.That(against == Team.Red || post, Is.True, $"from ({x},{z}) stick {stickZ} charge {charge}");
            }
        }

        [Test]
        public void Shot_StickBias_MovesAimTowardStickSide()
        {
            var s = P(0, Team.Blue, 5f, 0f);
            var left = Actions.ShotVelocity(s, 0.8f, G, C, new Vector2(0f, -1f));
            var right = Actions.ShotVelocity(s, 0.8f, G, C, new Vector2(0f, 1f));
            Assert.That(left.Z, Is.LessThan(0f));
            Assert.That(right.Z, Is.GreaterThan(0f));
        }
    }
}
