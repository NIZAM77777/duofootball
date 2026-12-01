using System.Numerics;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class ControlSwitcherTests
    {
        private static readonly PlayerInput[] Idle = new PlayerInput[4];

        private static MatchSim PlayingSim()
        {
            var m = new MatchSim(MatchConfig.Default, 1);
            while (m.Phase == MatchPhase.Countdown) m.Step(Idle);
            return m;
        }

        private static void LooseBallAt(MatchSim m, float x, float z)
        {
            m.Possession.Reset();
            m.Ball.Place(new Vector3(x, m.Config.BallRadius, z));
        }

        [Test]
        public void Switch_FollowsCarrier()
        {
            var m = PlayingSim();
            var s = new ControlSwitcher(0);
            m.Players[1].Pos = new Vector2(3f, 3f);
            m.Possession.GiveTo(1);
            s.Update(m, Team.Blue, false);
            Assert.That(s.ControlledId, Is.EqualTo(1));
        }

        [Test]
        public void Switch_ClosestToLooseBall_WithHysteresis()
        {
            var m = PlayingSim();
            var s = new ControlSwitcher(0);
            m.Players[0].Pos = new Vector2(-10f, 0f);
            m.Players[1].Pos = new Vector2(5f, 5f);
            LooseBallAt(m, 6f, 6f);
            int ticks = (int)(0.3f / m.Config.Dt);
            for (int i = 0; i < ticks; i++) s.Update(m, Team.Blue, false);
            Assert.That(s.ControlledId, Is.EqualTo(0), "not yet: hysteresis");
            for (int i = 0; i < 6; i++) s.Update(m, Team.Blue, false);
            Assert.That(s.ControlledId, Is.EqualTo(1));
        }

        [Test]
        public void Switch_DoesNotFlicker_WhenClosestAlternates()
        {
            var m = PlayingSim();
            var s = new ControlSwitcher(0);
            m.Players[0].Pos = new Vector2(-1f, 0f);
            m.Players[1].Pos = new Vector2(1f, 0f);
            for (int i = 0; i < 100; i++)
            {
                LooseBallAt(m, (i / 10) % 2 == 0 ? 0.6f : -0.6f, 3f); // flips every 0.2 s
                s.Update(m, Team.Blue, false);
                Assert.That(s.ControlledId, Is.EqualTo(0), $"tick {i}");
            }
        }

        [Test]
        public void SwitchButton_ForcesOtherTeammate()
        {
            var m = PlayingSim();
            var s = new ControlSwitcher(0);
            m.Players[0].Pos = new Vector2(0f, 0f);
            m.Players[1].Pos = new Vector2(-15f, 10f);
            LooseBallAt(m, 1.5f, 0f);
            s.Update(m, Team.Blue, true);
            Assert.That(s.ControlledId, Is.EqualTo(1));
            for (int i = 0; i < 70; i++) s.Update(m, Team.Blue, false);
            Assert.That(s.ControlledId, Is.EqualTo(1), "choice held for 1.5 s");
            for (int i = 0; i < 30; i++) s.Update(m, Team.Blue, false);
            Assert.That(s.ControlledId, Is.EqualTo(0), "then auto-switching resumes");
        }

        [Test]
        public void Switch_RedTeam_UsesRedPlayers()
        {
            var m = PlayingSim();
            var s = new ControlSwitcher(2);
            s.Update(m, Team.Red, true);
            Assert.That(s.ControlledId, Is.EqualTo(3));
        }
    }
}
