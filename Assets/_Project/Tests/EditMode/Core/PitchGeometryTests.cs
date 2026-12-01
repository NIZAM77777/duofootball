using System.Numerics;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class PitchGeometryTests
    {
        private static readonly MatchConfig C = MatchConfig.Default;
        private readonly PitchGeometry _g = new PitchGeometry(C);

        [Test]
        public void GoalCenter_Blue_IsNegativeX()
        {
            Assert.That(_g.GoalCenter(Team.Blue), Is.EqualTo(new Vector2(-20f, 0f)));
            Assert.That(_g.GoalCenter(Team.Red), Is.EqualTo(new Vector2(20f, 0f)));
        }

        [Test]
        public void BallPastLineInsideMouth_IsGoal()
        {
            Assert.That(_g.IsInsideGoalMouth(new Vector3(-20.3f, 0.2f, 1f), out var against), Is.True);
            Assert.That(against, Is.EqualTo(Team.Blue));
            Assert.That(_g.IsInsideGoalMouth(new Vector3(20.3f, 0.2f, -1f), out against), Is.True);
            Assert.That(against, Is.EqualTo(Team.Red));
        }

        [Test]
        public void BallPastLineOutsideMouth_NotGoal()
        {
            Assert.That(_g.IsInsideGoalMouth(new Vector3(-20.3f, 0.2f, 3.5f), out _), Is.False);
        }

        [Test]
        public void BallOverCrossbar_NotGoal()
        {
            Assert.That(_g.IsInsideGoalMouth(new Vector3(-20.3f, 2.5f, 0f), out _), Is.False);
        }

        [Test]
        public void BallOnLine_NotGoal()
        {
            Assert.That(_g.IsInsideGoalMouth(new Vector3(-20.0f, 0.2f, 0f), out _), Is.False);
        }

        [Test]
        public void FourPosts_AtGoalMouthEdges()
        {
            Assert.That(_g.PostCenters.Count, Is.EqualTo(4));
            Assert.That(_g.PostCenters, Has.Member(new Vector2(-20f, 3f)));
            Assert.That(_g.PostCenters, Has.Member(new Vector2(20f, -3f)));
        }

        [Test]
        public void PlayerInput_Move_IsClampedToUnitLength()
        {
            var i = new PlayerInput { Move = new Vector2(3f, 4f) };
            Assert.That(i.Move.Length(), Is.EqualTo(1f).Within(1e-5));
            i.Move = new Vector2(0.3f, 0f);
            Assert.That(i.Move.X, Is.EqualTo(0.3f).Within(1e-6));
        }
    }
}
