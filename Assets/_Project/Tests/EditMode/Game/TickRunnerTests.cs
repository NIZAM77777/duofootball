using MFR.Game;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class TickRunnerTests
    {
        [Test]
        public void TickRunner_CapsCatchUpTicks()
        {
            float acc = 0f;
            int n = TickRunner.TicksToRun(ref acc, 1.0f, 0.02f, TickRunner.MaxCatchUpTicks);
            Assert.That(n, Is.EqualTo(5));
            Assert.That(acc, Is.LessThanOrEqualTo(0.02f));
            Assert.That(acc, Is.GreaterThanOrEqualTo(0f));
        }

        [Test]
        public void TickRunner_NormalFrames_KeepRemainder()
        {
            float acc = 0f;
            int total = 0;
            for (int i = 0; i < 60; i++) total += TickRunner.TicksToRun(ref acc, 1f / 60f, 0.02f, TickRunner.MaxCatchUpTicks);
            Assert.That(total, Is.EqualTo(50).Within(1), "one second of 60 fps frames ≈ 50 ticks");
            Assert.That(acc, Is.LessThan(0.02f));
        }

        [Test]
        public void TickRunner_NegativeOrZeroFrame_RunsNothing()
        {
            float acc = 0.01f;
            Assert.That(TickRunner.TicksToRun(ref acc, 0f, 0.02f, 5), Is.EqualTo(0));
            Assert.That(TickRunner.TicksToRun(ref acc, -1f, 0.02f, 5), Is.EqualTo(0));
            Assert.That(acc, Is.EqualTo(0.01f));
        }
    }
}
