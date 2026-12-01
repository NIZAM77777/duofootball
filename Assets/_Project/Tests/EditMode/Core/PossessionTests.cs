using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class PossessionTests
    {
        private static readonly MatchConfig C = MatchConfig.Default;
        private static readonly PitchGeometry G = new PitchGeometry(C);

        private static List<PlayerSim> Players(params (Team team, float x, float z)[] spec)
        {
            var list = new List<PlayerSim>();
            for (int i = 0; i < spec.Length; i++)
                list.Add(new PlayerSim(i, spec[i].team, C) { Pos = new Vector2(spec[i].x, spec[i].z) });
            return list;
        }

        private static BallSim BallAt(float x, float z, float y = -1f)
        {
            var b = new BallSim();
            b.Place(new Vector3(x, y < 0 ? C.BallRadius : y, z));
            return b;
        }

        private static void Tick(PossessionRules r, BallSim ball, List<PlayerSim> players, int ticks = 1)
        {
            for (int i = 0; i < ticks; i++)
            {
                foreach (var p in players) p.Step(new PlayerInput(), C.Dt, C, G);
                r.Update(ball, players, C, C.Dt);
                if (r.OwnerId == null) r.StepLooseBall(ball, players, G, C, C.Dt);
                r.Update(ball, players, C, C.Dt);
            }
        }

        [Test]
        public void LooseBall_InRange_IsPickedUp()
        {
            var players = Players((Team.Blue, 0f, 0f));
            var ball = BallAt(0.7f, 0f);
            var r = new PossessionRules();
            r.Update(ball, players, C, C.Dt);
            Assert.That(r.OwnerId, Is.EqualTo(0));
        }

        [Test]
        public void LooseBall_OutOfRange_StaysLoose()
        {
            var players = Players((Team.Blue, 0f, 0f));
            var ball = BallAt(1.2f, 0f);
            var r = new PossessionRules();
            r.Update(ball, players, C, C.Dt);
            Assert.That(r.OwnerId, Is.Null);
        }

        [Test]
        public void Kicker_CannotRepickup_DuringLockout()
        {
            var players = Players((Team.Blue, 0f, 0f));
            var ball = BallAt(0.5f, 0f);
            var r = new PossessionRules();
            r.Update(ball, players, C, C.Dt);
            r.Kick(players[0], ball, new Vector3(0.5f, 0f, 0f), C);
            Assert.That(r.OwnerId, Is.Null);
            Tick(r, ball, players, 5);
            Assert.That(r.OwnerId, Is.Null, "locked out");
            Tick(r, ball, players, 10);
            Assert.That(r.OwnerId, Is.EqualTo(0), "can take it back after the lockout");
        }

        [Test]
        public void Dribble_KeepsBallInFront()
        {
            var players = Players((Team.Blue, 0f, 0f));
            var ball = BallAt(0.5f, 0f);
            var r = new PossessionRules();
            r.Update(ball, players, C, C.Dt);
            var p = players[0];
            for (int i = 0; i < 50; i++)
            {
                p.Step(new PlayerInput { Move = new Vector2(0f, 1f) }, C.Dt, C, G);
                r.Update(ball, players, C, C.Dt);
            }
            // Ball sits ahead of the feet along the facing, between a close touch and a pushed one.
            var rel = VecUtil.Flat(ball.Position) - p.Pos;
            float ahead = Vector2.Dot(rel, p.Facing);
            float sideways = System.Math.Abs(rel.X * p.Facing.Y - rel.Y * p.Facing.X);
            Assert.That(ahead, Is.InRange(C.TouchBaseOffset - 1e-3f, C.TouchBaseOffset + C.TouchReach * 1.4f + 1e-3f));
            Assert.That(sideways, Is.LessThan(1e-3f));
            Assert.That(p.Facing.Y, Is.EqualTo(1f).Within(1e-3f));
            Assert.That(r.OwnerId, Is.EqualTo(0));
        }

        [Test]
        public void TwoPlayersReachBall_ClosestGetsIt()
        {
            var players = Players((Team.Blue, -0.8f, 0f), (Team.Red, 0.6f, 0f));
            var ball = BallAt(0f, 0f);
            var r = new PossessionRules();
            r.Update(ball, players, C, C.Dt);
            Assert.That(r.OwnerId, Is.EqualTo(1));

            var tie = Players((Team.Red, 0.5f, 0f), (Team.Blue, -0.5f, 0f));
            var r2 = new PossessionRules();
            r2.Update(BallAt(0f, 0f), tie, C, C.Dt);
            Assert.That(r2.OwnerId, Is.EqualTo(0), "tie goes to the lower player index");
        }

        [Test]
        public void SlowPass_IsIntercepted_ByOpponentInLane()
        {
            var players = Players((Team.Blue, -5f, 0f), (Team.Red, 3f, 0.3f));
            var ball = BallAt(-4.4f, 0f);
            var r = new PossessionRules();
            ball.Kick(new Vector3(15f, 0f, 0f));
            players[0].KickLockout = C.KickLockout;
            Tick(r, ball, players, 60);
            Assert.That(r.OwnerId, Is.EqualTo(1));
        }

        [Test]
        public void FastBall_HitsPlayer_DoesNotPassThrough()
        {
            var players = Players((Team.Red, 3f, 0f));
            var ball = BallAt(0f, 0f);
            var r = new PossessionRules();
            ball.Kick(new Vector3(28f, 0f, 0f));
            bool rebounded = false;
            for (int i = 0; i < 30; i++)
            {
                Tick(r, ball, players);
                Assert.That(ball.Position.X, Is.LessThan(3f), $"tick {i}: ball passed through");
                if (ball.Velocity.X < 0f) rebounded = true;
            }
            Assert.That(rebounded, Is.True);
            Assert.That(r.OwnerId, Is.Null, "a fast shot deflects, it is not caught");
        }

        [Test]
        public void Tackle_InReach_StealsBall_AndStunsVictim()
        {
            var players = Players((Team.Blue, 0f, 0f), (Team.Red, 1.4f, 0.3f));
            var ball = BallAt(0.5f, 0f);
            var r = new PossessionRules();
            r.Update(ball, players, C, C.Dt);
            Assert.That(r.OwnerId, Is.EqualTo(0));
            bool ok = r.TryTackle(players[1], players, ball, C);
            Assert.That(ok, Is.True);
            Assert.That(r.OwnerId, Is.EqualTo(1));
            Assert.That(players[0].StunTimer, Is.EqualTo(C.TackleStun));
            Assert.That(players[1].TackleCooldown, Is.EqualTo(C.TackleCooldown));
            Assert.That(players[1].StunTimer, Is.EqualTo(0f));
        }

        [Test]
        public void Tackle_OnCooldown_DoesNothing()
        {
            var players = Players((Team.Blue, 0f, 0f), (Team.Red, 1.2f, 0f));
            var ball = BallAt(0.5f, 0f);
            var r = new PossessionRules();
            r.Update(ball, players, C, C.Dt);
            players[1].TackleCooldown = 0.5f;
            Assert.That(r.TryTackle(players[1], players, ball, C), Is.False);
            Assert.That(r.OwnerId, Is.EqualTo(0));
            Assert.That(players[0].StunTimer, Is.EqualTo(0f));
            Assert.That(players[1].StunTimer, Is.EqualTo(0f));
            Assert.That(players[1].TackleCooldown, Is.EqualTo(0.5f));
        }

        [Test]
        public void MissedTackle_StunsTackler()
        {
            var players = Players((Team.Blue, 0f, 0f), (Team.Red, 4f, 0f));
            var ball = BallAt(0.5f, 0f);
            var r = new PossessionRules();
            r.Update(ball, players, C, C.Dt);
            Assert.That(r.TryTackle(players[1], players, ball, C), Is.False);
            Assert.That(r.OwnerId, Is.EqualTo(0));
            Assert.That(players[1].StunTimer, Is.EqualTo(C.MissedTackleStun));
            Assert.That(players[1].TackleCooldown, Is.EqualTo(C.TackleCooldown));
        }

        [Test]
        public void Tackle_OnTeammate_IsAMiss()
        {
            var players = Players((Team.Blue, 0f, 0f), (Team.Blue, 1f, 0f));
            var ball = BallAt(0.5f, 0f);
            var r = new PossessionRules();
            r.Update(ball, players, C, C.Dt);
            Assert.That(r.TryTackle(players[1], players, ball, C), Is.False);
            Assert.That(r.OwnerId, Is.EqualTo(0));
        }

        [Test]
        public void HighBall_OverHead_NotPickedUp()
        {
            var players = Players((Team.Blue, 0f, 0f));
            var ball = BallAt(0.5f, 0f, 1.5f);
            var r = new PossessionRules();
            r.Update(ball, players, C, C.Dt);
            Assert.That(r.OwnerId, Is.Null);
        }
    
        [Test]
        public void DefenderInOwnGoalArea_CatchesFastShot()
        {
            // Blue defends -X; a Blue player standing in their own goal area saves a 28 m/s shot.
            var players = Players((Team.Blue, -18.8f, 0.5f));
            var ball = BallAt(-10f, 0f);
            var r = new PossessionRules();
            ball.Kick(new Vector3(-28f, 0.5f, 0f));
            for (int i = 0; i < 30 && r.OwnerId == null; i++) Tick(r, ball, players);
            Assert.That(r.OwnerId, Is.EqualTo(0));
            Assert.That(ball.Position.X, Is.GreaterThan(-20f));
        }

        [Test]
        public void AttackerInOpponentGoalArea_DoesNotGetKeeperReach()
        {
            // Red attacks -X; standing in Blue's goal area gives no extra reach and a fast ball still bounces off.
            var players = Players((Team.Red, -18.8f, 0f));
            var ball = BallAt(-10f, 0f);
            var r = new PossessionRules();
            ball.Kick(new Vector3(-28f, 0f, 0f));
            for (int i = 0; i < 30; i++) Tick(r, ball, players);
            Assert.That(r.OwnerId, Is.Null);
        }
    }
}