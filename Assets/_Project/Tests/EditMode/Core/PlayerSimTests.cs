using System.Numerics;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class PlayerSimTests
    {
        private static readonly MatchConfig C = MatchConfig.Default;
        private static readonly PitchGeometry G = new PitchGeometry(C);

        private static PlayerSim NewPlayer(float x = 0f, float z = 0f) =>
            new PlayerSim(0, Team.Blue, C) { Pos = new Vector2(x, z) };

        private static void Run(PlayerSim p, PlayerInput input, float seconds)
        {
            int ticks = (int)System.Math.Round(seconds / C.Dt);
            for (int i = 0; i < ticks; i++) p.Step(input, C.Dt, C, G);
        }

        [Test]
        public void FullStick_ReachesRunSpeed_InUnderQuarterSecond()
        {
            var p = NewPlayer();
            Run(p, new PlayerInput { Move = Vector2.UnitX }, 0.24f);
            Assert.That(p.Vel.Length(), Is.EqualTo(C.RunSpeed).Within(0.01f));
            Assert.That(p.Facing.X, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void Sprint_IsFaster_UntilStaminaEmpty()
        {
            var p = NewPlayer(-15f);
            var input = new PlayerInput { Move = Vector2.UnitX, Sprint = true };
            Run(p, input, 1f);
            Assert.That(p.Vel.Length(), Is.EqualTo(C.SprintSpeed).Within(0.01f));
            Run(p, input, 1.7f);
            Assert.That(p.Exhausted, Is.True, "stamina ran out");
            Assert.That(p.Stamina, Is.LessThan(0.2f), "only just started refilling");
            Assert.That(p.Vel.Length(), Is.EqualTo(C.RunSpeed).Within(0.01f));
        }

        [Test]
        public void Stamina_Refills_InFourSeconds()
        {
            var p = NewPlayer();
            p.Stamina = 0f;
            Run(p, new PlayerInput(), 3.9f);
            Assert.That(p.Stamina, Is.LessThan(C.SprintStamina));
            Run(p, new PlayerInput(), 0.12f);
            Assert.That(p.Stamina, Is.EqualTo(C.SprintStamina).Within(1e-4f));
        }

        [Test]
        public void Player_ClampedInsidePitch()
        {
            var p = NewPlayer(18f, 11f);
            Run(p, new PlayerInput { Move = Vector2.Normalize(new Vector2(1f, 1f)), Sprint = true }, 3f);
            Assert.That(p.Pos.X, Is.EqualTo(G.HalfLength - C.PlayerRadius).Within(1e-4f));
            Assert.That(p.Pos.Y, Is.EqualTo(G.HalfWidth - C.PlayerRadius).Within(1e-4f));
        }

        [Test]
        public void Stunned_PlayerCannotMove()
        {
            var p = NewPlayer();
            p.StunTimer = 0.4f;
            Run(p, new PlayerInput { Move = Vector2.UnitX }, 0.3f);
            Assert.That(p.Pos, Is.EqualTo(Vector2.Zero));
            Run(p, new PlayerInput { Move = Vector2.UnitX }, 0.3f);
            Assert.That(p.Pos.X, Is.GreaterThan(0f));
        }

        [Test]
        public void PlayersDoNotOverlap()
        {
            var a = NewPlayer(-2f);
            var b = new PlayerSim(1, Team.Red, C) { Pos = new Vector2(2f, 0f) };
            for (int i = 0; i < 100; i++)
            {
                a.Step(new PlayerInput { Move = Vector2.UnitX }, C.Dt, C, G);
                b.Step(new PlayerInput { Move = -Vector2.UnitX }, C.Dt, C, G);
                PlayerSim.Separate(a, b, C, G);
            }
            Assert.That(Vector2.Distance(a.Pos, b.Pos), Is.GreaterThanOrEqualTo(2f * C.PlayerRadius - 1e-4f));
        }
    }
}
