using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class RealismTests
    {
        private static readonly MatchConfig C = MatchConfig.Default;
        private static readonly PitchGeometry G = new PitchGeometry(C);
        private static readonly IReadOnlyList<CircleBody> None = Array.Empty<CircleBody>();

        [Test]
        public void Footballer_TurnsWithMomentum_NotInstantly()
        {
            var p = new PlayerSim(0, Team.Blue, C) { Facing = Vector2.UnitX };
            p.Vel = new Vector2(6.5f, 0f);
            p.Step(new PlayerInput { Move = -Vector2.UnitX }, C.Dt, C, G);
            Assert.That(p.Facing.X, Is.GreaterThan(0.5f), "a 180° turn takes a moment");
            for (int i = 0; i < 30; i++) p.Step(new PlayerInput { Move = -Vector2.UnitX }, C.Dt, C, G);
            Assert.That(p.Facing.X, Is.LessThan(-0.95f));
        }

        [Test]
        public void CarryingTheBall_TurnsSlower()
        {
            var free = new PlayerSim(0, Team.Blue, C) { Facing = Vector2.UnitX, Vel = new Vector2(0f, 6.5f) };
            var carrier = new PlayerSim(1, Team.Blue, C) { Facing = Vector2.UnitX, Vel = new Vector2(0f, 6.5f), HasBall = true };
            var up = new PlayerInput { Move = Vector2.UnitY };
            free.Step(up, C.Dt, C, G);
            carrier.Step(up, C.Dt, C, G);
            Assert.That(carrier.Facing.Y, Is.LessThan(free.Facing.Y));
        }

        [Test]
        public void Dribbling_TakesTouches_BallMovesInFrontOfTheFeet()
        {
            var m = new MatchSim(MatchConfig.Default, 1);
            var idle = new PlayerInput[4];
            while (m.Phase == MatchPhase.Countdown) m.Step(idle);
            m.Players[0].Pos = new Vector2(-10f, 0f);
            m.Players[0].Facing = Vector2.UnitX;
            m.Possession.GiveTo(0);
            var inputs = new PlayerInput[4];
            inputs[0] = new PlayerInput { Move = Vector2.UnitX };
            float min = float.MaxValue, max = 0f;
            for (int i = 0; i < 100; i++)
            {
                m.Step(inputs);
                if (i < 20) continue;
                var p = m.Players[0];
                float ahead = Vector2.Dot(VecUtil.Flat(m.Ball.Position) - p.Pos, p.Facing);
                min = Math.Min(min, ahead);
                max = Math.Max(max, ahead);
                Assert.That(m.Possession.OwnerId, Is.EqualTo(0));
            }
            Assert.That(min, Is.GreaterThan(0.35f), "always in front");
            Assert.That(max - min, Is.GreaterThan(0.3f), "pushed ahead with each touch, then caught up");
        }

        [Test]
        public void Tackle_CanPokeABallKnockedTooFarAhead()
        {
            var players = new List<PlayerSim>
            {
                new PlayerSim(0, Team.Blue, C) { Pos = new Vector2(0f, 0f), Facing = Vector2.UnitX },
                new PlayerSim(1, Team.Red, C) { Pos = new Vector2(2.6f, 0.4f) },
            };
            var ball = new BallSim();
            var r = new PossessionRules();
            ball.Place(new Vector3(0.5f, C.BallRadius, 0f));
            r.Update(ball, players, C, C.Dt);
            ball.Place(new Vector3(1.4f, C.BallRadius, 0f)); // a big touch
            Assert.That(r.TryTackle(players[1], players, ball, C), Is.True, "close to the ball though 2.6 m from the carrier");
        }

        [Test]
        public void CurledShot_Bends_AndStillFindsTheCorner()
        {
            var s = new PlayerSim(0, Team.Blue, C) { Pos = new Vector2(6f, -5f), Facing = Vector2.UnitX };
            var stick = new Vector2(0.4f, 1f); // far corner
            float curl = Actions.ShotCurl(s, stick, C);
            Assert.That(Math.Abs(curl), Is.GreaterThan(1f));
            var v = Actions.ShotVelocity(s, C.ShotChargeTime * 0.7f, G, C, stick, 0f, curl);
            var ball = new BallSim();
            var start = Actions.BallStart(s, C);
            ball.Place(new Vector3(start.X, C.BallRadius, start.Y));
            ball.Kick(v);
            ball.Spin = curl;
            Team? goal = null;
            float maxDeviation = 0f;
            var dir = Vector2.Normalize(new Vector2(v.X, v.Z));
            for (int i = 0; i < 150 && goal == null; i++)
            {
                goal = ball.Step(C.Dt, G, C, None).GoalAgainst;
                var off = VecUtil.Flat(ball.Position) - start;
                maxDeviation = Math.Max(maxDeviation, Math.Abs(off.X * dir.Y - off.Y * dir.X));
            }
            Assert.That(goal, Is.EqualTo(Team.Red));
            Assert.That(maxDeviation, Is.GreaterThan(0.3f), "the path visibly bends");
        }

        [Test]
        public void StraightShot_HasNoCurl()
        {
            var s = new PlayerSim(0, Team.Blue, C) { Pos = new Vector2(6f, 0f), Facing = Vector2.UnitX };
            Assert.That(Actions.ShotCurl(s, Vector2.Zero, C), Is.EqualTo(0f));
        }

        [Test]
        public void Spin_FadesAway()
        {
            var ball = new BallSim();
            ball.Place(new Vector3(0f, C.BallRadius, 0f));
            ball.Kick(new Vector3(10f, 0f, 0f));
            ball.Spin = 5f;
            for (int i = 0; i < 200; i++) ball.Step(C.Dt, G, C, None);
            Assert.That(Math.Abs(ball.Spin), Is.LessThan(0.2f));
        }

        [Test]
        public void Snapshot_CarriesSpin()
        {
            var m = new MatchSim(MatchConfig.Default, 1);
            m.Ball.Spin = 3.5f;
            var snap = new Net.MatchSnapshot();
            m.CaptureSnapshot(snap);
            var back = (Net.SnapshotMessage)Net.NetCodec.Decode(Net.NetCodec.Encode(new Net.SnapshotMessage { Snapshot = snap }));
            var c = new MatchSim(MatchConfig.Default, 2);
            c.ApplySnapshot(back.Snapshot);
            Assert.That(c.Ball.Spin, Is.EqualTo(3.5f));
        }
    }
}
