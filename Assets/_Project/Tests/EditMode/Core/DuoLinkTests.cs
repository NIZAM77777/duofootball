using System.Numerics;
using MFR.Core.Net;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class DuoLinkTests
    {
        private static readonly PlayerInput[] Idle = new PlayerInput[4];

        private static MatchSim Playing()
        {
            var c = MatchConfig.Default;
            c.LinkEnabled = true;
            var m = new MatchSim(c, 1);
            while (m.Phase == MatchPhase.Countdown) m.Step(Idle);
            return m;
        }

        /// <summary>Blue players at (0,-5) and (0,5): their link is the segment x = 0 between them.</summary>
        private static void SetUpBlueLink(MatchSim m)
        {
            m.Players[0].Pos = new Vector2(0f, -5f);
            m.Players[1].Pos = new Vector2(0f, 5f);
            m.Players[2].Pos = new Vector2(15f, 10f);
            m.Players[3].Pos = new Vector2(15f, -10f);
        }

        private static void LooseBall(MatchSim m, Vector2 at, Vector2 vel, int? lastTouch)
        {
            m.Possession.Restore(null, lastTouch);
            m.Ball.Place(new Vector3(at.X, m.Config.BallRadius, at.Y));
            m.Ball.Kick(new Vector3(vel.X, 0f, vel.Y));
        }

        [Test]
        public void Link_IsActive_OnlyAtSensibleDistances()
        {
            var m = Playing();
            SetUpBlueLink(m);
            Assert.That(m.Links.IsActive(Team.Blue, m), Is.True);
            m.Players[1].Pos = new Vector2(0f, -3f); // 2 m apart: too close
            Assert.That(m.Links.IsActive(Team.Blue, m), Is.False);
            m.Players[1].Pos = new Vector2(0f, 12f); // 17 m apart: too far
            Assert.That(m.Links.IsActive(Team.Blue, m), Is.False);
        }

        [Test]
        public void ThreadingTheBall_ThroughYourLink_ChargesIt()
        {
            var m = Playing();
            SetUpBlueLink(m);
            int events = 0;
            m.LinkCharged += (t, lvl) => { if (t == Team.Blue) events++; };
            LooseBall(m, new Vector2(-3f, 0f), new Vector2(15f, 0f), lastTouch: 0);
            for (int i = 0; i < 20; i++) m.Step(Idle);
            Assert.That(m.Links.Charge(Team.Blue), Is.EqualTo(1));
            Assert.That(events, Is.EqualTo(1));
        }

        [Test]
        public void Charge_StacksToThree_AndNoFurther()
        {
            var m = Playing();
            SetUpBlueLink(m);
            for (int k = 0; k < 5; k++)
            {
                float dir = k % 2 == 0 ? 1f : -1f;
                LooseBall(m, new Vector2(-2f * dir, 0f), new Vector2(14f * dir, 0f), lastTouch: 1);
                for (int i = 0; i < 40; i++) m.Step(Idle);
                SetUpBlueLink(m);
            }
            Assert.That(m.Links.Charge(Team.Blue), Is.EqualTo(MatchConfig.Default.LinkMaxCharge));
        }

        [Test]
        public void OpponentShot_ThroughYourLink_IsAbsorbed()
        {
            var m = Playing();
            SetUpBlueLink(m);
            bool absorbed = false;
            m.LinkAbsorbed += t => absorbed |= t == Team.Blue;
            LooseBall(m, new Vector2(3f, 0f), new Vector2(-25f, 0f), lastTouch: 2);
            for (int i = 0; i < 12; i++) m.Step(Idle);
            Assert.That(absorbed, Is.True);
            Assert.That(m.Ball.Velocity.X, Is.GreaterThan(-25f * (1f - m.Config.LinkAbsorb) - 0.5f), "slowed down by the link");
            Assert.That(m.Links.Charge(Team.Red), Is.EqualTo(0));
        }

        [Test]
        public void Charge_DropsALevel_WhenOpponentsWinTheBall()
        {
            var m = Playing();
            SetUpBlueLink(m);
            LooseBall(m, new Vector2(-3f, 0f), new Vector2(15f, 0f), lastTouch: 0);
            for (int i = 0; i < 20; i++) m.Step(Idle);
            Assert.That(m.Links.Charge(Team.Blue), Is.EqualTo(1));
            m.Links.SetCharge(Team.Blue, 2);
            // Red wins a loose ball at their feet.
            LooseBall(m, m.Players[2].Pos + new Vector2(0.4f, 0f), Vector2.Zero, lastTouch: 0);
            m.Step(Idle);
            Assert.That(m.Possession.OwnerId, Is.EqualTo(2));
            Assert.That(m.Links.Charge(Team.Blue), Is.EqualTo(1));
        }

        [Test]
        public void Charge_FadesAfterAWhile()
        {
            var m = Playing();
            SetUpBlueLink(m);
            LooseBall(m, new Vector2(-3f, 0f), new Vector2(15f, 0f), lastTouch: 0);
            for (int i = 0; i < 20; i++) m.Step(Idle);
            Assert.That(m.Links.Charge(Team.Blue), Is.EqualTo(1));
            int ticks = (int)(m.Config.LinkChargeLife / m.Config.Dt) + 5;
            for (int i = 0; i < ticks; i++) { m.Step(Idle); SetUpBlueLink(m); }
            Assert.That(m.Links.Charge(Team.Blue), Is.EqualTo(0));
        }

        [Test]
        public void FullyCharged_Goal_IsADuoStrike_WorthTwo()
        {
            var m = Playing();
            m.Links.SetCharge(Team.Blue, m.Config.LinkMaxCharge);
            Team? strike = null;
            m.DuoStrike += t => strike = t;
            LooseBall(m, new Vector2(18f, 0f), new Vector2(20f, 0f), lastTouch: 0);
            for (int i = 0; i < 20; i++) m.Step(Idle);
            Assert.That(m.ScoreBlue, Is.EqualTo(2));
            Assert.That(strike, Is.EqualTo(Team.Blue));
            Assert.That(m.Stats.DuoStrikes[0], Is.EqualTo(1));
            Assert.That(m.Links.Charge(Team.Blue), Is.EqualTo(0), "spent");
        }

        [Test]
        public void PartlyCharged_Goal_CountsOne_ButShotsAreFaster()
        {
            var m = Playing();
            m.Links.SetCharge(Team.Blue, 1);
            LooseBall(m, new Vector2(18f, 0f), new Vector2(20f, 0f), lastTouch: 0);
            for (int i = 0; i < 20; i++) m.Step(Idle);
            Assert.That(m.ScoreBlue, Is.EqualTo(1));

            var m2 = Playing();
            m2.Players[0].Pos = new Vector2(5f, 0f);
            m2.Possession.GiveTo(0);
            m2.Links.SetCharge(Team.Blue, 2);
            var inputs = new PlayerInput[4];
            inputs[0] = new PlayerInput { ShootHeld = true };
            m2.Step(inputs);
            inputs[0] = default;
            m2.Step(inputs);
            float speed = new Vector2(m2.Ball.Velocity.X, m2.Ball.Velocity.Z).Length();
            Assert.That(speed, Is.GreaterThan(m2.Config.ShotSpeedMin * 1.15f));
        }

        [Test]
        public void OwnGoal_DoesNotUseTheConcedersCharge()
        {
            var m = Playing();
            m.Links.SetCharge(Team.Red, m.Config.LinkMaxCharge);
            LooseBall(m, new Vector2(18f, 0f), new Vector2(20f, 0f), lastTouch: 2);
            for (int i = 0; i < 20; i++) m.Step(Idle);
            Assert.That(m.ScoreBlue, Is.EqualTo(1), "Red's charge can't double an own goal for Blue");
        }

        [Test]
        public void Snapshot_CarriesLinkCharges()
        {
            var m = Playing();
            m.Links.SetCharge(Team.Blue, 2);
            m.Links.SetCharge(Team.Red, 1);
            var snap = new MatchSnapshot();
            m.CaptureSnapshot(snap);
            var back = (SnapshotMessage)NetCodec.Decode(NetCodec.Encode(new SnapshotMessage { Snapshot = snap }));
            var c = new MatchSim(MatchConfig.Default, 9);
            c.ApplySnapshot(back.Snapshot);
            Assert.That(c.Links.Charge(Team.Blue), Is.EqualTo(2));
            Assert.That(c.Links.Charge(Team.Red), Is.EqualTo(1));
        }

        [Test]
        public void BotsUseTheLink_InAMatch()
        {
            var lc = MatchConfig.Default;
            lc.LinkEnabled = true;
            var m = new MatchSim(lc, 21);
            var bots = new BotBrain[4];
            for (int i = 0; i < 4; i++) bots[i] = new BotBrain(i, DifficultyProfile.For(Difficulty.Hard), 40 + i);
            int charges = 0, full = 0, absorbs = 0;
            m.LinkCharged += (t, l) => { charges++; if (l == 3) full++; };
            m.LinkAbsorbed += t => absorbs++;
            var inputs = new PlayerInput[4];
            for (int t = 0; t < 50 * 180 && m.Phase != MatchPhase.FullTime; t++)
            {
                for (int i = 0; i < 4; i++) inputs[i] = bots[i].Think(m, m.Config.Dt);
                m.Step(inputs);
            }
            TestContext.WriteLine($"link charges {charges} full {full} absorbs {absorbs} shots {m.Stats.Shots[0]}/{m.Stats.Shots[1]} passes {m.Stats.Passes[0]}/{m.Stats.Passes[1]}, duo strikes {m.Stats.DuoStrikes[0] + m.Stats.DuoStrikes[1]}, score {m.ScoreBlue}-{m.ScoreRed}");
            Assert.That(charges, Is.GreaterThan(5), "bots thread passes through their link");
        }

        [Test]
        public void InviteLink_RoundTrips_AndParsesFromMessages()
        {
            string link = InviteLink.Make("K7PQ2M");
            Assert.That(link, Does.StartWith(InviteLink.Scheme + "://"));
            Assert.That(InviteLink.Parse(link), Is.EqualTo("K7PQ2M"));
            Assert.That(InviteLink.Parse("Join my match! " + link + " see you"), Is.EqualTo("K7PQ2M"));
            Assert.That(InviteLink.Parse("k7pq-2m"), Is.EqualTo("K7PQ2M"), "a bare code still works");
            Assert.That(InviteLink.Parse("hello there"), Is.Null);
            Assert.That(InviteLink.Parse(null), Is.Null);
        }
    
        [Test]
        public void CompletedPass_BetweenTeammates_ChargesTheLink()
        {
            var m = Playing();
            m.Players[0].Pos = new Vector2(-6f, -4f);
            m.Players[1].Pos = new Vector2(-6f, 4f);
            m.Players[2].Pos = new Vector2(15f, 10f);
            m.Players[3].Pos = new Vector2(15f, -10f);
            m.Possession.GiveTo(0);
            m.Step(Idle);
            var inputs = new PlayerInput[4];
            inputs[0] = new PlayerInput { PassPressed = true };
            m.Step(inputs);
            for (int i = 0; i < 60 && m.Possession.OwnerId != 1; i++) m.Step(Idle);
            Assert.That(m.Possession.OwnerId, Is.EqualTo(1));
            Assert.That(m.Links.Charge(Team.Blue), Is.EqualTo(1));
        }

        [Test]
        public void ShotThreadedThroughYourLink_IsBoosted()
        {
            var m = Playing();
            SetUpBlueLink(m);
            LooseBall(m, new Vector2(-2f, 0f), new Vector2(18f, 0f), lastTouch: 0);
            bool boosted = false;
            m.LinkCharged += (t, l) => boosted = true;
            for (int i = 0; i < 12; i++) m.Step(Idle);
            Assert.That(boosted, Is.True);
            Assert.That(m.Ball.Velocity.X, Is.GreaterThan(18f), "the link fires the ball on faster");
        }
    
        [Test]
        public void BallPinnedBetweenTwoPlayersAtTheBoard_IsStillWon()
        {
            // Regression: a slow ball squeezed against the side board between two footballers used to bounce off both
            // bodies every tick, locking both out of taking it, forever.
            var m = Playing();
            m.Players[1].Pos = new Vector2(17.05f, -12.6f);
            m.Players[2].Pos = new Vector2(17.85f, -12.6f);
            m.Players[1].KickLockout = 0.25f;
            m.Players[2].KickLockout = 0.25f;
            LooseBall(m, new Vector2(17.57f, -12.78f), Vector2.Zero, lastTouch: 1);
            for (int i = 0; i < 50 && m.Possession.OwnerId == null; i++) m.Step(Idle);
            Assert.That(m.Possession.OwnerId, Is.Not.Null);
        }
    }
}