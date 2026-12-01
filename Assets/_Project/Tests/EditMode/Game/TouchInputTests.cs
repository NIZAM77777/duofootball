using MFR.Game;
using NUnit.Framework;
using UnityEngine;

namespace MFR.Core.Tests
{
    public class TouchInputTests
    {
        [Test]
        public void Joystick_DeadZone_ReturnsZero()
        {
            Assert.That(VirtualJoystick.Map(new Vector2(5f, 3f), 100f), Is.EqualTo(Vector2.zero));
            Assert.That(VirtualJoystick.Map(new Vector2(11f, 0f), 100f), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Joystick_Clamps_ToUnitLength()
        {
            var v = VirtualJoystick.Map(new Vector2(300f, 400f), 100f);
            Assert.That(v.magnitude, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(v.x, Is.EqualTo(0.6f).Within(1e-4f));
        }

        [Test]
        public void Joystick_RescalesPastDeadZone()
        {
            var v = VirtualJoystick.Map(new Vector2(56f, 0f), 100f, 0.12f);
            Assert.That(v.x, Is.EqualTo(0.5f).Within(1e-3f), "halfway between dead zone and rim");
        }

        [Test]
        public void ShootButton_HoldThenRelease_ProducesShootHeldThenFalse()
        {
            var a = new InputAssembler();
            a.SetShootDown(true);
            Assert.That(a.Build().ShootHeld, Is.True);
            Assert.That(a.Build().ShootHeld, Is.True, "still held");
            a.SetShootDown(false);
            Assert.That(a.Build().ShootHeld, Is.False);
        }

        [Test]
        public void ShootTap_BetweenTicks_StillCountsForOneTick()
        {
            var a = new InputAssembler();
            a.SetShootDown(true);
            a.SetShootDown(false);
            Assert.That(a.Build().ShootHeld, Is.True);
            Assert.That(a.Build().ShootHeld, Is.False);
        }

        [Test]
        public void PassPress_IsConsumedOnce()
        {
            var a = new InputAssembler();
            a.PressPass();
            Assert.That(a.Build().PassPressed, Is.True);
            Assert.That(a.Build().PassPressed, Is.False);
        }

        [Test]
        public void StickMapsOntoPitch_ForCameraLookingDownZ()
        {
            var a = new InputAssembler { Stick = new Vector2(1f, 0f) };
            var input = a.Build();
            Assert.That(input.Move.X, Is.EqualTo(1f).Within(1e-5f), "stick right = +X along the pitch");
            a.Stick = new Vector2(0f, 1f);
            Assert.That(a.Build().Move.Y, Is.EqualTo(1f).Within(1e-5f), "stick up = +Z (away from camera)");
        }
    }
}
