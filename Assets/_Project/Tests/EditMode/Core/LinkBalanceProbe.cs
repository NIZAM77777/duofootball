using System;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    /// <summary>Prints match statistics with and without DUO LINK to keep the bots' play in balance.</summary>
    public class LinkBalanceProbe
    {
        private static bool Trace;

        [Test, Explicit("diagnostic printout")]
        public void TraceSeed21()
        {
            Trace = true;
            TestContext.WriteLine(Play(21, false, Difficulty.Normal));
            Trace = false;
        }

        private static string Play(int seed, bool link, Difficulty d)
        {
            var c = MatchConfig.Default;
            if (!link) c.LinkMinDistance = 999f;
            var m = new MatchSim(c, seed);
            var bots = new BotBrain[4];
            for (int i = 0; i < 4; i++) bots[i] = new BotBrain(i, DifficultyProfile.For(d), seed * 7 + i);
            int charges = 0, full = 0, absorbs = 0, ticks = 0;
            m.LinkCharged += (t, l) => { charges++; if (l == c.LinkMaxCharge) full++; };
            m.LinkAbsorbed += t => absorbs++;
            var inputs = new PlayerInput[4];
            for (; ticks < 50 * 400 && m.Phase != MatchPhase.FullTime; ticks++)
            {
                for (int i = 0; i < 4; i++) inputs[i] = bots[i].Think(m, c.Dt);
                m.Step(inputs);
                if (Trace && ticks % 500 == 0)
                {
                    var b = m.Ball.Position;
                    string ps = "";
                    for (int i = 0; i < 4; i++) ps += $" p{i}({m.Players[i].Pos.X:0.00},{m.Players[i].Pos.Y:0.00} lock{m.Players[i].KickLockout:0.00} stun{m.Players[i].StunTimer:0.00} in({inputs[i].Move.X:0.0},{inputs[i].Move.Y:0.0}))";
                    TestContext.WriteLine($"  t={ticks / 50f:0}s {m.Phase} owner={m.Possession.OwnerId} ball=({b.X:0.00},{b.Y:0.00},{b.Z:0.00}) v=({m.Ball.Velocity.X:0.00},{m.Ball.Velocity.Z:0.00}){ps}");
                }
            }
            return $"link={link} {m.ScoreBlue}-{m.ScoreRed} shots {m.Stats.Shots[0]}/{m.Stats.Shots[1]} passes {m.Stats.Passes[0]}/{m.Stats.Passes[1]} charges {charges} full {full} absorbs {absorbs} duo {m.Stats.DuoStrikes[0]}/{m.Stats.DuoStrikes[1]} ticks {ticks}";
        }

        [Test, Explicit("diagnostic printout")]
        public void Probe()
        {
            foreach (int seed in new[] { 3, 21, 77 })
            {
                TestContext.WriteLine(Play(seed, false, Difficulty.Normal));
                TestContext.WriteLine(Play(seed, true, Difficulty.Normal));
            }
            Assert.Pass();
        }
    }
}
