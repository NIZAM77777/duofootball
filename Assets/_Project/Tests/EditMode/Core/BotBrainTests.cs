using System;
using System.Numerics;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class BotBrainTests
    {
        private static readonly PlayerInput[] Idle = new PlayerInput[4];

        private static MatchSim PlayingSim(int seed = 1, Action<MatchConfig> tweak = null)
        {
            var c = MatchConfig.Default;
            tweak?.Invoke(c);
            var m = new MatchSim(c, seed);
            while (m.Phase == MatchPhase.Countdown) m.Step(Idle);
            return m;
        }

        private static BotBrain[] Bots(Difficulty blue, Difficulty red, int seed)
        {
            var b = new BotBrain[4];
            for (int i = 0; i < 4; i++)
                b[i] = new BotBrain(i, DifficultyProfile.For(i < 2 ? blue : red), seed * 31 + i);
            return b;
        }

        /// <summary>Runs the sim with the given brains; null brains stand still.</summary>
        private static void Run(MatchSim m, BotBrain[] brains, float seconds, Func<MatchSim, bool> stop = null)
        {
            var inputs = new PlayerInput[4];
            int n = (int)Math.Round(seconds / m.Config.Dt);
            for (int t = 0; t < n; t++)
            {
                for (int i = 0; i < 4; i++) inputs[i] = brains[i]?.Think(m, m.Config.Dt) ?? default;
                m.Step(inputs);
                if (stop != null && stop(m)) return;
            }
        }

        [Test]
        public void DifficultyProfiles_MatchSpec()
        {
            var e = DifficultyProfile.For(Difficulty.Easy);
            var n = DifficultyProfile.For(Difficulty.Normal);
            var h = DifficultyProfile.For(Difficulty.Hard);
            Assert.That((e.ReactionDelay, e.SpeedFactor, e.AimError, e.TackleChancePerSec), Is.EqualTo((0.45f, 0.8f, 2.0f, 0.5f)));
            Assert.That((n.ReactionDelay, n.SpeedFactor, n.AimError, n.TackleChancePerSec), Is.EqualTo((0.25f, 0.92f, 1.0f, 1.2f)));
            Assert.That((h.ReactionDelay, h.SpeedFactor, h.AimError, h.TackleChancePerSec), Is.EqualTo((0.07f, 1.0f, 0.3f, 3.0f)));
        }

        [Test]
        public void Bot_Carrier_ShootsInRange()
        {
            var m = PlayingSim();
            m.Players[0].Pos = new Vector2(8f, 0f);
            m.Players[1].Pos = new Vector2(-10f, 5f);
            m.Players[2].Pos = new Vector2(-15f, -8f);
            m.Players[3].Pos = new Vector2(-15f, 8f);
            m.Possession.GiveTo(0);
            var brains = new BotBrain[4];
            brains[0] = new BotBrain(0, DifficultyProfile.For(Difficulty.Normal), 5);
            Run(m, brains, 2f, s => s.Stats.Shots[0] > 0);
            Assert.That(m.Stats.Shots[(int)Team.Blue], Is.EqualTo(1));
            Assert.That(m.Ball.Velocity.X, Is.GreaterThan(10f));
        }

        [Test]
        public void Bot_Chases_LooseBall()
        {
            var m = PlayingSim();
            m.Players[2].Pos = new Vector2(0f, -10f);
            m.Players[3].Pos = new Vector2(15f, 10f);
            m.Possession.Reset();
            m.Ball.Place(new Vector3(0f, m.Config.BallRadius, 0f));
            var brains = new BotBrain[4];
            brains[2] = new BotBrain(2, DifficultyProfile.For(Difficulty.Easy), 3);
            m.Players[0].Pos = new Vector2(-12f, 10f);
            m.Players[1].Pos = new Vector2(-15f, -10f);
            Run(m, brains, 3f, s => s.Possession.OwnerId != null);
            Assert.That(m.Possession.OwnerId, Is.EqualTo(2));
        }

        [Test]
        public void Bot_Presses_Carrier_AndTackles()
        {
            var m = PlayingSim();
            m.Players[2].Pos = new Vector2(0f, 0f);
            m.Players[0].Pos = new Vector2(-8f, 3f);
            m.Players[1].Pos = new Vector2(-15f, -10f);
            m.Players[3].Pos = new Vector2(15f, 10f);
            m.Possession.GiveTo(2);
            var brains = new BotBrain[4];
            brains[0] = new BotBrain(0, DifficultyProfile.For(Difficulty.Hard), 9);
            brains[1] = new BotBrain(1, DifficultyProfile.For(Difficulty.Hard), 10);
            Run(m, brains, 4f, s => s.Stats.Tackles[0] > 0);
            Assert.That(m.Stats.Tackles[(int)Team.Blue], Is.EqualTo(1));
            Assert.That(m.Possession.OwnerId, Is.EqualTo(0));
        }

        [Test]
        public void MatchSim_IdleBall_IsReachable()
        {
            foreach (var corner in new[] { new Vector2(-1f, 1f), new Vector2(1f, -1f) })
            {
                var m = PlayingSim();
                var g = m.Geometry;
                m.Possession.Reset();
                m.Ball.Place(new Vector3(corner.X * (g.HalfLength - m.Config.BallRadius), m.Config.BallRadius,
                    corner.Y * (g.HalfWidth - m.Config.BallRadius)));
                Run(m, Bots(Difficulty.Normal, Difficulty.Normal, 4), 5f, s => s.Possession.OwnerId != null);
                Assert.That(m.Possession.OwnerId, Is.Not.Null, $"corner {corner}");
            }
        }

        [Test]
        public void BotMatch_HasGoals_AndNoStall()
        {
            // A single match can end 0-0, so judge three.
            int goals = 0, passes = 0, tackles = 0;
            for (int seed = 77; seed < 80; seed++)
            {
                var m = new MatchSim(MatchConfig.Default, seed);
                Run(m, Bots(Difficulty.Normal, Difficulty.Normal, seed), 900f, s => s.Phase == MatchPhase.FullTime);
                TestContext.WriteLine($"Normal v Normal {m.ScoreBlue}-{m.ScoreRed} shots {m.Stats.Shots[0]}/{m.Stats.Shots[1]} passes {m.Stats.Passes[0]}/{m.Stats.Passes[1]} tackles {m.Stats.Tackles[0]}/{m.Stats.Tackles[1]}");
                Assert.That(m.Phase, Is.EqualTo(MatchPhase.FullTime));
                goals += m.ScoreBlue + m.ScoreRed;
                passes += m.Stats.Passes[0] + m.Stats.Passes[1];
                tackles += m.Stats.Tackles[0] + m.Stats.Tackles[1];
            }
            Assert.That(goals, Is.GreaterThan(0));
            Assert.That(passes, Is.GreaterThan(0));
            Assert.That(tackles, Is.GreaterThan(0));
        }

        [Test]
        public void HardBeatsEasy_OverTenMatches()
        {
            int hardWins = 0, goalsHard = 0, goalsEasy = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                var m = new MatchSim(MatchConfig.Default, seed);
                Run(m, Bots(Difficulty.Hard, Difficulty.Easy, seed), 900f, s => s.Phase == MatchPhase.FullTime);
                Assert.That(m.Phase, Is.EqualTo(MatchPhase.FullTime));
                if (m.Result.Winner == Team.Blue) hardWins++;
                goalsHard += m.ScoreBlue;
                goalsEasy += m.ScoreRed;
            }
            TestContext.WriteLine($"Hard wins {hardWins}/10, goals {goalsHard}-{goalsEasy}");
            Assert.That(hardWins, Is.GreaterThanOrEqualTo(7), $"goals {goalsHard}-{goalsEasy}");
        }
    }
}
