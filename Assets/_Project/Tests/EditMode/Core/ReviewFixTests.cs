using System.Numerics;
using MFR.Core.Net;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    /// <summary>Regression tests for the phases 2-4 review findings.</summary>
    public class ReviewFixTests
    {
        private const float Dt = 0.02f;

        private static InputMessage Msg(params (int seq, PlayerInput input)[] inputs)
        {
            var m = new InputMessage { Seq = inputs[inputs.Length - 1].seq };
            foreach (var (seq, input) in inputs) m.Inputs.Add(new SeqInput(seq, input));
            return m;
        }

        [Test]
        public void InputSlot_RunsEachInputOnce_InOrder_EvenWhenTheyArriveTogether()
        {
            var slot = new InputSlot();
            slot.Receive(Msg((1, new PlayerInput { Move = Vector2.UnitX }), (2, new PlayerInput { Move = Vector2.UnitY })));
            Assert.That(slot.Consume(Dt).Move, Is.EqualTo(Vector2.UnitX));
            Assert.That(slot.LastConsumed, Is.EqualTo(1));
            Assert.That(slot.Consume(Dt).Move, Is.EqualTo(Vector2.UnitY));
            Assert.That(slot.LastConsumed, Is.EqualTo(2));
            // Starved: keep the last held state, no repeated presses.
            var held = slot.Consume(Dt);
            Assert.That(held.Move, Is.EqualTo(Vector2.UnitY));
            Assert.That(slot.LastConsumed, Is.EqualTo(2));
        }

        [Test]
        public void InputSlot_PressInADroppedBacklogInput_IsKept()
        {
            var slot = new InputSlot();
            var msg = new InputMessage { Seq = 20 };
            for (int s = 1; s <= 20; s++) msg.Inputs.Add(new SeqInput(s, new PlayerInput { PassPressed = s == 3 }));
            slot.Receive(msg);
            var first = slot.Consume(Dt);
            Assert.That(first.PassPressed, Is.True, "a press in old, skipped inputs still happens");
            int presses = first.PassPressed ? 1 : 0;
            for (int i = 0; i < 30; i++) presses += slot.Consume(Dt).PassPressed ? 1 : 0;
            Assert.That(presses, Is.EqualTo(1), "exactly once");
        }

        [Test]
        public void InputSlot_ShortStall_DoesNotReleaseAHeldShot()
        {
            var slot = new InputSlot();
            slot.Receive(Msg((1, new PlayerInput { ShootHeld = true, Move = Vector2.UnitX })));
            PlayerInput last = default;
            for (int i = 0; i < 40; i++) last = slot.Consume(Dt); // 0.8 s without packets
            Assert.That(last.ShootHeld, Is.True);
            Assert.That(last.Move, Is.EqualTo(Vector2.Zero), "but the footballer stops running");
        }

        [Test]
        public void DirectJoin_WithoutRoomCode_IsAccepted()
        {
            var hub = new LoopbackHub(0.02f, 0f, 1);
            var server = new ServerSession(hub.Server, MatchMode.Friends, 3, 1, "ABCDEF");
            var c = new ClientSession(hub.NewClient(), "X", 5, default, 1000, "");
            c.Link.Connect();
            for (int i = 0; i < 20; i++) { c.Tick(Dt); server.Tick(Dt); hub.Advance(Dt); }
            Assert.That(server.Lobby.HumanCount, Is.EqualTo(1));
            Assert.That(c.KickReason, Is.Null);
        }

        [Test]
        public void SameToken_OnASecondDevice_KicksTheFirst()
        {
            var hub = new LoopbackHub(0.02f, 0f, 1);
            var server = new ServerSession(hub.Server, MatchMode.Friends, 3, 1, "ABCDEF");
            var a = new ClientSession(hub.NewClient(), "A", 77, default, 1000, "ABCDEF");
            var b = new ClientSession(hub.NewClient(), "A", 77, default, 1000, "ABCDEF");
            a.Link.Connect();
            for (int i = 0; i < 10; i++) { a.Tick(Dt); server.Tick(Dt); hub.Advance(Dt); }
            b.Link.Connect();
            for (int i = 0; i < 10; i++) { a.Tick(Dt); b.Tick(Dt); server.Tick(Dt); hub.Advance(Dt); }
            Assert.That(server.Lobby.HumanCount, Is.EqualTo(1));
            Assert.That(a.KickReason, Is.Not.Null);
            Assert.That(b.MySlot, Is.EqualTo(0));
        }

        [Test]
        public void HostClosingRoom_TellsClients()
        {
            var hub = new LoopbackHub(0.02f, 0f, 1);
            var server = new ServerSession(hub.Server, MatchMode.Friends, 3, 1, "ABCDEF");
            var c = new ClientSession(hub.NewClient(), "X", 5, default, 1000, "ABCDEF");
            c.Link.Connect();
            for (int i = 0; i < 10; i++) { c.Tick(Dt); server.Tick(Dt); hub.Advance(Dt); }
            server.CloseRoom();
            for (int i = 0; i < 10; i++) { c.Tick(Dt); hub.Advance(Dt); }
            Assert.That(c.KickReason, Does.Contain("host"));
        }

        [Test]
        public void ShootoutGoal_IsSeenByClients()
        {
            var c = MatchConfig.Default;
            c.MatchSeconds = 1f;
            var server = new MatchSim(c, 1, new MatchOptions { ResolveDraws = true });
            var mirror = new MatchSim(c, 1, new MatchOptions { ResolveDraws = true });
            var idle = new PlayerInput[4];
            for (int i = 0; i < 20000 && server.Phase != MatchPhase.Shootout; i++) server.Step(idle);
            var snap = new MatchSnapshot();
            server.CaptureSnapshot(snap);
            mirror.ApplySnapshot(snap);
            int seen = 0;
            mirror.GoalScored += _ => seen++;
            var inputs = new PlayerInput[4];
            for (int i = 0; i < 2000 && server.Shootout.Kicks[0] == 0; i++)
            {
                var so = server.Shootout;
                inputs[so.KickerId] = new PlayerInput { Move = new Vector2(0f, 1f), ShootHeld = server.Players[so.KickerId].ShootCharge < 0.6f && so.Stage == ShootoutStage.Aim };
                inputs[so.KeeperId] = new PlayerInput { Move = new Vector2(0f, -1f) };
                server.Step(inputs);
                server.CaptureSnapshot(snap = new MatchSnapshot());
                mirror.ApplySnapshot(snap);
            }
            Assert.That(server.Shootout.Goals[0], Is.EqualTo(1));
            Assert.That(seen, Is.EqualTo(1), "the client mirror raises a goal for the penalty");
        }
    }
}
