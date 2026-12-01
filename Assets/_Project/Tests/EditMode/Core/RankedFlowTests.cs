using System;
using System.Numerics;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class RankedFlowTests
    {
        private static readonly PlayerInput[] Idle = new PlayerInput[4];

        private static MatchSim Ranked(float seconds = 2f, int seed = 1)
        {
            var c = MatchConfig.Default;
            c.MatchSeconds = seconds;
            return new MatchSim(c, seed, new MatchOptions { ResolveDraws = true });
        }

        private static void RunUntil(MatchSim m, Func<MatchSim, bool> done, int maxTicks = 20000, Func<MatchSim, PlayerInput[]> inputs = null)
        {
            for (int i = 0; i < maxTicks && !done(m); i++) m.Step(inputs?.Invoke(m) ?? Idle);
        }

        private static void Score(MatchSim m, Team against)
        {
            float s = against == Team.Blue ? -1f : 1f;
            m.Possession.Reset();
            m.Ball.Place(new Vector3(s * 19.5f, m.Config.BallRadius, 0f));
            m.Ball.Kick(new Vector3(s * 15f, 0f, 0f));
        }

        [Test]
        public void CasualDraw_StaysDraw()
        {
            var c = MatchConfig.Default;
            c.MatchSeconds = 2f;
            var m = new MatchSim(c, 1);
            RunUntil(m, s => s.Phase == MatchPhase.FullTime);
            Assert.That(m.Result.IsDraw, Is.True);
        }

        [Test]
        public void RankedDraw_GoesToGoldenGoalExtraTime()
        {
            var m = Ranked();
            RunUntil(m, s => s.ExtraState == MatchSim.ExtraTime);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Countdown), "kickoff before extra time");
            Assert.That(m.TimeRemaining, Is.EqualTo(60f).Within(1e-3f));
            Assert.That(m.Result, Is.Null);
        }

        [Test]
        public void GoldenGoal_EndsMatchAtOnce()
        {
            var m = Ranked();
            RunUntil(m, s => s.ExtraState == MatchSim.ExtraTime && s.Phase == MatchPhase.Playing);
            Score(m, Team.Red);
            RunUntil(m, s => s.Phase == MatchPhase.FullTime, 50);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.FullTime));
            Assert.That(m.Result.Winner, Is.EqualTo(Team.Blue));
            Assert.That(m.TimeRemaining, Is.GreaterThan(50f));
        }

        [Test]
        public void LevelAfterExtraTime_GoesToShootout()
        {
            var m = Ranked();
            RunUntil(m, s => s.Phase == MatchPhase.Shootout, 10000);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Shootout));
            Assert.That(m.Shootout, Is.Not.Null);
            Assert.That(m.Shootout.KickingTeam, Is.EqualTo(Team.Blue));
            var kicker = m.Players[m.Shootout.KickerId];
            Assert.That(kicker.Team, Is.EqualTo(Team.Blue));
            Assert.That(kicker.Pos.X, Is.EqualTo(m.Geometry.HalfLength - m.Config.PenaltyDistance - m.Config.DribbleOffset).Within(0.01f));
            Assert.That(m.Players[m.Shootout.KeeperId].Team, Is.EqualTo(Team.Red));
        }

        /// <summary>Kicker aims at a corner; keeper dives one way.</summary>
        private static PlayerInput[] Penalty(MatchSim m, float aimZ, float diveZ)
        {
            var inputs = new PlayerInput[4];
            var so = m.Shootout;
            if (so.Stage == ShootoutStage.Aim)
            {
                bool release = m.Players[so.KickerId].ShootCharge >= 0.6f;
                inputs[so.KickerId] = new PlayerInput { Move = new Vector2(0f, aimZ), ShootHeld = !release };
                inputs[so.KeeperId] = new PlayerInput { Move = new Vector2(0f, diveZ) };
            }
            return inputs;
        }

        [Test]
        public void Penalty_KeeperGuessesRight_Saves_WrongWay_Scores()
        {
            var m = Ranked();
            RunUntil(m, s => s.Phase == MatchPhase.Shootout, 10000);
            RunUntil(m, s => s.Shootout.Kicks[0] == 1, 2000, s => Penalty(s, 1f, -1f));
            Assert.That(m.Shootout.Goals[0], Is.EqualTo(1), "keeper dived the wrong way");
            RunUntil(m, s => s.Shootout.Kicks[1] == 1, 2000, s => Penalty(s, 1f, 1f));
            Assert.That(m.Shootout.Goals[1], Is.EqualTo(0), "keeper guessed right");
        }

        [Test]
        public void Shootout_EndsWhenDecided_WithWinner()
        {
            var m = Ranked();
            RunUntil(m, s => s.Phase == MatchPhase.Shootout, 10000);
            // Blue always scores, Red always saved: 2-0 after two rounds... decided once Red can't catch up.
            RunUntil(m, s => s.Phase == MatchPhase.FullTime, 20000,
                s => s.Shootout.KickingTeam == Team.Blue ? Penalty(s, 1f, -1f) : Penalty(s, 1f, 1f));
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.FullTime));
            Assert.That(m.Result.Winner, Is.EqualTo(Team.Blue));
            Assert.That(m.Result.ShootoutBlue, Is.EqualTo(2));
            Assert.That(m.Result.ShootoutRed, Is.EqualTo(0));
            Assert.That(m.Shootout.Kicks[0] + m.Shootout.Kicks[1], Is.EqualTo(4), "decided after 2-0 with Red's 2 kicks taken");
        }

        [Test]
        public void Shootout_SuddenDeath_WhenLevelAfterThree()
        {
            var m = Ranked();
            RunUntil(m, s => s.Phase == MatchPhase.Shootout, 10000);
            // Everyone scores for three rounds, then Red misses.
            RunUntil(m, s => s.Phase == MatchPhase.FullTime, 40000, s =>
            {
                bool redMisses = s.Shootout.Kicks[1] >= 3 && s.Shootout.KickingTeam == Team.Red;
                return redMisses ? Penalty(s, 1f, 1f) : Penalty(s, 1f, -1f);
            });
            Assert.That(m.Result.Winner, Is.EqualTo(Team.Blue));
            Assert.That(m.Shootout.Kicks[0], Is.EqualTo(4));
            Assert.That(m.Shootout.Kicks[1], Is.EqualTo(4));
        }

        [Test]
        public void Shootout_IdleKicker_ShootsAutomaticallyAfterTimeout()
        {
            var m = Ranked();
            RunUntil(m, s => s.Phase == MatchPhase.Shootout, 10000);
            RunUntil(m, s => s.Shootout.Kicks[0] == 1, 1000);
            Assert.That(m.Shootout.Kicks[0], Is.EqualTo(1), "no stall if the kicker does nothing");
        }

        [Test]
        public void BotsFinishRankedShootout()
        {
            var m = Ranked(seed: 9);
            var bots = new BotBrain[4];
            for (int i = 0; i < 4; i++) bots[i] = new BotBrain(i, DifficultyProfile.For(Difficulty.Normal), i + 3);
            var inputs = new PlayerInput[4];
            // Force a level game into the shootout, then let the bots take it.
            RunUntil(m, s => s.Phase == MatchPhase.Shootout, 10000);
            RunUntil(m, s => s.Phase == MatchPhase.FullTime, 40000, s =>
            {
                for (int i = 0; i < 4; i++) inputs[i] = bots[i].Think(s, s.Config.Dt);
                return inputs;
            });
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.FullTime));
            Assert.That(m.Result.Winner, Is.Not.Null);
        }

        [Test]
        public void Snapshot_CarriesShootoutState()
        {
            var m = Ranked();
            RunUntil(m, s => s.Phase == MatchPhase.Shootout, 10000);
            RunUntil(m, s => s.Shootout.Kicks[0] == 1, 2000, s => Penalty(s, 1f, -1f));
            var snap = new Net.MatchSnapshot();
            m.CaptureSnapshot(snap);
            var back = (Net.SnapshotMessage)Net.NetCodec.Decode(Net.NetCodec.Encode(new Net.SnapshotMessage { Snapshot = snap }));
            var c = new MatchSim(MatchConfig.Default, 2, new MatchOptions { ResolveDraws = true });
            c.ApplySnapshot(back.Snapshot);
            Assert.That(c.Phase, Is.EqualTo(MatchPhase.Shootout));
            Assert.That(c.Shootout.Goals[0], Is.EqualTo(1));
            Assert.That(c.Shootout.Kicks[0], Is.EqualTo(1));
            Assert.That(c.Shootout.KickingTeam, Is.EqualTo(m.Shootout.KickingTeam));
            Assert.That(c.Shootout.Stage, Is.EqualTo(m.Shootout.Stage));
        }
    }
}
