using System.Numerics;
using MFR.Core.Net;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class NetCodecTests
    {
        private static MatchSim PlayedSim(int ticks = 400)
        {
            var m = new MatchSim(MatchConfig.Default, 3);
            var bots = new BotBrain[4];
            for (int i = 0; i < 4; i++) bots[i] = new BotBrain(i, DifficultyProfile.For(Difficulty.Normal), 10 + i);
            var inputs = new PlayerInput[4];
            for (int t = 0; t < ticks; t++)
            {
                for (int i = 0; i < 4; i++) inputs[i] = bots[i].Think(m, m.Config.Dt);
                m.Step(inputs);
            }
            return m;
        }

        [Test]
        public void Input_RoundTrips()
        {
            var input = new PlayerInput { Move = new Vector2(0.6f, -0.8f), Sprint = true, ShootHeld = true, PassPressed = true, TacklePressed = false, SwitchPressed = true };
            var msg = new InputMessage { Seq = 77 };
            msg.Inputs.Add(new SeqInput(75, default));
            msg.Inputs.Add(new SeqInput(76, input));
            var back = (InputMessage)NetCodec.Decode(NetCodec.Encode(msg));
            Assert.That(back.Seq, Is.EqualTo(77));
            Assert.That(back.Inputs.Count, Is.EqualTo(2));
            var i2 = back.Inputs[1].Input;
            Assert.That(back.Inputs[1].Seq, Is.EqualTo(76));
            Assert.That(i2.Move.X, Is.EqualTo(0.6f).Within(0.01f));
            Assert.That(i2.Move.Y, Is.EqualTo(-0.8f).Within(0.01f));
            Assert.That((i2.Sprint, i2.ShootHeld, i2.PassPressed, i2.TacklePressed, i2.SwitchPressed), Is.EqualTo((true, true, true, false, true)));
        }

        [Test]
        public void Snapshot_CaptureApply_ReproducesState()
        {
            var a = PlayedSim();
            var snap = new MatchSnapshot();
            a.CaptureSnapshot(snap);
            snap.Events.Add(new SimEvent(SimEventType.Kick, 1, (int)KickKind.Shot));
            var bytes = NetCodec.Encode(new SnapshotMessage { Snapshot = snap, AckSeq = 12 });
            var decoded = (SnapshotMessage)NetCodec.Decode(bytes);
            Assert.That(decoded.AckSeq, Is.EqualTo(12));
            Assert.That(decoded.Snapshot.Events.Count, Is.EqualTo(1));

            var b = new MatchSim(MatchConfig.Default, 99);
            b.ApplySnapshot(decoded.Snapshot);
            Assert.That(b.Tick, Is.EqualTo(a.Tick));
            Assert.That(b.Phase, Is.EqualTo(a.Phase));
            Assert.That(b.TimeRemaining, Is.EqualTo(a.TimeRemaining));
            Assert.That((b.ScoreBlue, b.ScoreRed), Is.EqualTo((a.ScoreBlue, a.ScoreRed)));
            Assert.That(b.Ball.Position, Is.EqualTo(a.Ball.Position));
            Assert.That(b.Ball.Velocity, Is.EqualTo(a.Ball.Velocity));
            Assert.That(b.Possession.OwnerId, Is.EqualTo(a.Possession.OwnerId));
            for (int i = 0; i < 4; i++)
            {
                Assert.That(b.Players[i].Pos, Is.EqualTo(a.Players[i].Pos));
                Assert.That(b.Players[i].Facing, Is.EqualTo(a.Players[i].Facing));
                Assert.That(b.Players[i].Stamina, Is.EqualTo(a.Players[i].Stamina));
                Assert.That(b.Players[i].ShootCharge, Is.EqualTo(a.Players[i].ShootCharge));
            }
            Assert.That(b.Stats.Passes, Is.EqualTo(a.Stats.Passes));
        }

        [Test]
        public void Snapshot_ContinuesIdentically_AfterApply()
        {
            var a = PlayedSim(300);
            var snap = new MatchSnapshot();
            a.CaptureSnapshot(snap);
            var b = new MatchSim(MatchConfig.Default, 3);
            b.ApplySnapshot((NetCodec.Decode(NetCodec.Encode(new SnapshotMessage { Snapshot = snap })) as SnapshotMessage).Snapshot);
            var inputs = new PlayerInput[4];
            inputs[0].Move = Vector2.UnitX;
            for (int t = 0; t < 100; t++) { a.Step(inputs); b.Step(inputs); }
            Assert.That(b.Ball.Position, Is.EqualTo(a.Ball.Position));
            Assert.That(b.Players[0].Pos, Is.EqualTo(a.Players[0].Pos));
        }

        [Test]
        public void Snapshot_FitsBudget()
        {
            var snap = new MatchSnapshot();
            PlayedSim(50).CaptureSnapshot(snap);
            int size = NetCodec.Encode(new SnapshotMessage { Snapshot = snap }).Length;
            Assert.That(size, Is.LessThan(400), $"snapshot is {size} bytes");
        }

        [Test]
        public void LobbyMessages_RoundTrip()
        {
            var hello = new HelloMessage { Name = "Kai", Token = 0x1234567890L, Rating = 1040, Loadout = new Loadout { HairStyle = 2, HairColor = 3, Skin = 1, KitPattern = 2, Boots = 4, Accessory = 1 }, RoomCode = "K7PQ2M" };
            var h = (HelloMessage)NetCodec.Decode(NetCodec.Encode(hello));
            Assert.That((h.Name, h.Token, h.Rating, h.RoomCode), Is.EqualTo(("Kai", 0x1234567890L, 1040, "K7PQ2M")));
            Assert.That(h.Loadout, Is.EqualTo(hello.Loadout));

            var state = new LobbyStateMessage { RoomCode = "ABCDEF", Mode = MatchMode.Ranked, Minutes = 3, YourSlot = 2 };
            state.Slots[2] = new LobbySlot { Occupied = true, Name = "Kai", Ready = true, Rating = 1040, Loadout = hello.Loadout, Connected = true };
            var s = (LobbyStateMessage)NetCodec.Decode(NetCodec.Encode(state));
            Assert.That((s.RoomCode, s.Mode, s.Minutes, s.YourSlot), Is.EqualTo(("ABCDEF", MatchMode.Ranked, (byte)3, (sbyte)2)));
            Assert.That(s.Slots[2].Name, Is.EqualTo("Kai"));
            Assert.That(s.Slots[2].Ready, Is.True);
            Assert.That(s.Slots[0].Occupied, Is.False);
        }

        [Test]
        public void Garbage_DecodesToNull()
        {
            Assert.That(NetCodec.Decode(new byte[] { 250, 1, 2 }), Is.Null);
            Assert.That(NetCodec.Decode(new byte[0]), Is.Null);
            Assert.That(NetCodec.Decode(new byte[] { (byte)MessageType.Snapshot, 1 }), Is.Null);
        }
    }
}
