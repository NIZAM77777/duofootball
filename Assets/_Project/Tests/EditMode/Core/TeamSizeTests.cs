using System.Numerics;
using MFR.Core.Net;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class TeamSizeTests
    {
        private static readonly PlayerInput[] Idle = new PlayerInput[4];

        private static MatchSim OneVsOne(int seed = 1, float seconds = 180f)
        {
            var c = MatchConfig.Default;
            c.MatchSeconds = seconds;
            return new MatchSim(c, seed, new MatchOptions { TeamSize = 1 });
        }

        [Test]
        public void OneVsOne_HasOnePlayerPerSide_AtKickoffSpots()
        {
            var m = OneVsOne();
            Assert.That(m.Players[0].Active && m.Players[2].Active, Is.True);
            Assert.That(m.Players[1].Active || m.Players[3].Active, Is.False);
            Assert.That(m.Players[0].Pos, Is.EqualTo(new Vector2(-1f, 0f)), "Blue kicks off");
            Assert.That(m.Players[2].Pos, Is.EqualTo(new Vector2(6f, 0f)));
        }

        [Test]
        public void InactivePlayers_NeverTouchTheBall_OrMove()
        {
            var m = OneVsOne();
            var start = m.Players[1].Pos;
            var bots = new[] { new BotBrain(0, DifficultyProfile.For(Difficulty.Normal), 1), null, new BotBrain(2, DifficultyProfile.For(Difficulty.Normal), 2), null };
            var inputs = new PlayerInput[4];
            for (int t = 0; t < 3000; t++)
            {
                for (int i = 0; i < 4; i++) inputs[i] = bots[i]?.Think(m, m.Config.Dt) ?? new PlayerInput { Move = Vector2.UnitX, PassPressed = true, TacklePressed = true };
                m.Step(inputs);
                Assert.That(m.Possession.OwnerId, Is.Not.EqualTo(1).And.Not.EqualTo(3));
            }
            Assert.That(m.Players[1].Pos, Is.EqualTo(start));
        }

        [Test]
        public void OneVsOne_PassButton_KnocksTheBallOn()
        {
            var m = OneVsOne();
            while (m.Phase == MatchPhase.Countdown) m.Step(Idle);
            m.Players[0].Pos = new Vector2(0f, 0f);
            m.Players[0].Facing = Vector2.UnitX;
            m.Possession.GiveTo(0);
            m.Step(Idle);
            var inputs = new PlayerInput[4];
            inputs[0] = new PlayerInput { PassPressed = true };
            m.Step(inputs);
            Assert.That(m.Possession.OwnerId, Is.Null);
            Assert.That(m.Ball.Velocity.X, Is.GreaterThan(5f), "knocked ahead into space");
        }

        [Test]
        public void OneVsOne_BotsPlayAFullMatch_WithGoals()
        {
            var m = OneVsOne(seed: 5);
            var bots = new[] { new BotBrain(0, DifficultyProfile.For(Difficulty.Normal), 1), null, new BotBrain(2, DifficultyProfile.For(Difficulty.Normal), 2), null };
            var inputs = new PlayerInput[4];
            for (int t = 0; t < 50 * 1500 && m.Phase != MatchPhase.FullTime; t++)
            {
                for (int i = 0; i < 4; i++) inputs[i] = bots[i]?.Think(m, m.Config.Dt) ?? default;
                m.Step(inputs);
            }
            TestContext.WriteLine($"1v1 {m.ScoreBlue}-{m.ScoreRed} shots {m.Stats.Shots[0]}/{m.Stats.Shots[1]} tackles {m.Stats.Tackles[0]}/{m.Stats.Tackles[1]}");
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.FullTime));
            Assert.That(m.ScoreBlue + m.ScoreRed, Is.GreaterThan(0));
        }

        [Test]
        public void OneVsOne_Shootout_UsesTheOnlyPlayers()
        {
            var c = MatchConfig.Default;
            c.MatchSeconds = 1f;
            var m = new MatchSim(c, 1, new MatchOptions { TeamSize = 1, ResolveDraws = true });
            for (int i = 0; i < 20000 && m.Phase != MatchPhase.Shootout; i++) m.Step(Idle);
            Assert.That(m.Phase, Is.EqualTo(MatchPhase.Shootout));
            Assert.That(m.Shootout.KickerId, Is.EqualTo(0));
            Assert.That(m.Shootout.KeeperId, Is.EqualTo(2));
        }

        [Test]
        public void Lobby_OneVsOne_OpensOnlyTwoSlots()
        {
            var l = new Lobby(MatchMode.Friends, 3) { TeamSize = 1 };
            Assert.That(l.Join(1, "A", 11, default, 1000), Is.EqualTo(0));
            Assert.That(l.Join(2, "B", 12, default, 1000), Is.EqualTo(2));
            Assert.That(l.Join(3, "C", 13, default, 1000), Is.EqualTo(-1), "1v1 room is full with two");
            Assert.That(l.PickTeam(1, Team.Red), Is.False, "Red's only spot is taken");
        }

        [Test]
        public void Lobby_ChangingToOneVsOne_IsRefusedWhenTooManyPlayers()
        {
            var l = new Lobby(MatchMode.Friends, 3);
            l.Join(1, "A", 11, default, 1000);
            l.Join(2, "B", 12, default, 1000);
            l.Join(3, "C", 13, default, 1000);
            Assert.That(l.SetTeamSize(1), Is.False);
            l.Remove(3);
            Assert.That(l.SetTeamSize(1), Is.True);
            Assert.That(l.SlotOf(1), Is.EqualTo(0));
            Assert.That(l.SlotOf(2), Is.EqualTo(2));
        }

        [Test]
        public void TeamSize_TravelsInLobbyAndStartMessages()
        {
            var s = new LobbyStateMessage { RoomCode = "ABCDEF", TeamSize = 1 };
            Assert.That(((LobbyStateMessage)NetCodec.Decode(NetCodec.Encode(s))).TeamSize, Is.EqualTo(1));
            var st = new StartMatchMessage { Seed = 4, TeamSize = 1 };
            Assert.That(((StartMatchMessage)NetCodec.Decode(NetCodec.Encode(st))).TeamSize, Is.EqualTo(1));
        }

        [Test]
        public void OnlineOneVsOne_Session_RunsWithTwoPlayers()
        {
            var hub = new LoopbackHub(0.03f, 0f, 1);
            var server = new ServerSession(hub.Server, MatchMode.Friends, 1, 1, "ABCDEF");
            server.Lobby.TeamSize = 1;
            var a = new ClientSession(hub.NewClient(), "A", 1, default, 1000, "ABCDEF");
            var b = new ClientSession(hub.NewClient(), "B", 2, default, 1000, "ABCDEF");
            a.Link.Connect();
            b.Link.Connect();
            for (int i = 0; i < 20; i++) { a.Tick(0.02f); b.Tick(0.02f); server.Tick(0.02f); hub.Advance(0.02f); }
            server.StartMatch();
            for (int i = 0; i < 20; i++) { a.Tick(0.02f); b.Tick(0.02f); server.Tick(0.02f); hub.Advance(0.02f); }
            Assert.That(a.Sim.Options.TeamSize, Is.EqualTo(1));
            Assert.That(b.MySlot, Is.EqualTo(2));
            Assert.That(a.Sim.Players[1].Active, Is.False);
        }
    }
}
