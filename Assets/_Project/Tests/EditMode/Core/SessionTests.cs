using System;
using System.Numerics;
using MFR.Core.Net;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class SessionTests
    {
        private const float Dt = 0.02f;

        private sealed class Rig
        {
            public LoopbackHub Hub;
            public ServerSession Server;
            public ClientSession[] Clients;
            public PlayerInput[] ClientInputs;

            public Rig(int clients, float latency = 0.05f, float loss = 0f, MatchMode mode = MatchMode.Friends, int seed = 1)
            {
                Hub = new LoopbackHub(latency, loss, seed);
                Server = new ServerSession(Hub.Server, mode, 1, seed, "ABCDEF");
                Clients = new ClientSession[clients];
                ClientInputs = new PlayerInput[clients];
                for (int i = 0; i < clients; i++)
                {
                    Clients[i] = new ClientSession(Hub.NewClient(), "P" + i, 1000 + i, default, 1000, "ABCDEF");
                    Clients[i].Link.Connect();
                }
            }

            public void Run(float seconds, Action<int> perTick = null)
            {
                int n = (int)Math.Round(seconds / Dt);
                for (int t = 0; t < n; t++)
                {
                    perTick?.Invoke(t);
                    for (int i = 0; i < Clients.Length; i++)
                    {
                        Clients[i].SetInput(ClientInputs[i]);
                        Clients[i].Tick(Dt);
                    }
                    Server.Tick(Dt);
                    Hub.Advance(Dt);
                }
            }

            public void ReadyAndStart()
            {
                foreach (var c in Clients) c.SetReady(true);
                Run(0.3f);
                Assert.That(Server.Lobby.CanStart, Is.True);
                Server.StartMatch();
                Run(0.3f);
            }
        }

        [Test]
        public void Clients_JoinLobby_AndSeeEachOther()
        {
            var r = new Rig(2);
            r.Run(0.3f);
            Assert.That(r.Server.Lobby.HumanCount, Is.EqualTo(2));
            foreach (var c in r.Clients)
            {
                Assert.That(c.LobbyState, Is.Not.Null);
                Assert.That(c.LobbyState.RoomCode, Is.EqualTo("ABCDEF"));
                Assert.That(c.LobbyState.Slots[0].Occupied && c.LobbyState.Slots[2].Occupied, Is.True);
            }
            Assert.That(r.Clients[0].MySlot, Is.EqualTo(0));
            Assert.That(r.Clients[1].MySlot, Is.EqualTo(2));
        }

        [Test]
        public void WrongRoomCode_IsRejected()
        {
            var hub = new LoopbackHub(0.02f, 0f, 1);
            var server = new ServerSession(hub.Server, MatchMode.Friends, 3, 1, "ABCDEF");
            var c = new ClientSession(hub.NewClient(), "X", 5, default, 1000, "ZZZZZZ");
            c.Link.Connect();
            for (int i = 0; i < 20; i++) { c.Tick(Dt); server.Tick(Dt); hub.Advance(Dt); }
            Assert.That(server.Lobby.HumanCount, Is.EqualTo(0));
            Assert.That(c.KickReason, Does.Contain("room"));
        }

        [Test]
        public void Match_Starts_AndClientMirrorTracksServer()
        {
            var r = new Rig(2);
            r.Run(0.2f);
            r.ReadyAndStart();
            Assert.That(r.Server.Sim, Is.Not.Null);
            foreach (var c in r.Clients) Assert.That(c.Sim, Is.Not.Null, "client got StartMatch");
            r.ClientInputs[0].Move = Vector2.UnitY;
            r.Run(5f);
            var serverP0 = r.Server.Sim.Players[0].Pos;
            Assert.That(serverP0.Y, Is.GreaterThan(3f), "client 0's input moved its footballer on the server");
            r.ClientInputs[0] = default;
            r.Run(1f);
            var mirror = r.Clients[1].Sim;
            Assert.That(Vector2.Distance(mirror.Players[0].Pos, r.Server.Sim.Players[0].Pos), Is.LessThan(0.6f));
            Assert.That(mirror.ScoreBlue + mirror.ScoreRed, Is.EqualTo(r.Server.Sim.ScoreBlue + r.Server.Sim.ScoreRed));
        }

        [Test]
        public void Prediction_ConvergesToServer_AfterInputStops()
        {
            var r = new Rig(1, latency: 0.1f);
            r.Run(0.3f);
            r.ReadyAndStart();
            r.Run(3.2f); // countdown
            r.ClientInputs[0].Move = Vector2.UnitY;
            r.Run(1f);
            var c = r.Clients[0];
            float lead = c.PredictedPlayer.Pos.Y - c.Sim.Players[c.MySlot].Pos.Y;
            Assert.That(lead, Is.GreaterThan(0.3f), "prediction runs ahead of the last snapshot while moving");
            r.ClientInputs[0] = default;
            r.Run(0.6f);
            Assert.That(Vector2.Distance(c.PredictedPlayer.Pos, r.Server.Sim.Players[c.MySlot].Pos), Is.LessThan(0.1f));
        }

        [Test]
        public void PassPress_SurvivesPacketLoss()
        {
            var r = new Rig(1, latency: 0.06f, loss: 0.3f, seed: 4);
            r.Run(0.5f);
            r.ReadyAndStart();
            r.Run(3.5f);
            var sim = r.Server.Sim;
            sim.Possession.GiveTo(0);
            r.Run(0.1f);
            int before = sim.Stats.Passes[0];
            r.Run(0.02f, t => r.Clients[0].PressPass());
            r.Run(0.5f);
            Assert.That(sim.Stats.Passes[0], Is.EqualTo(before + 1), "exactly one pass, even with 30% loss");
        }

        [Test]
        public void DroppedPlayer_IsPlayedByBot_AndCanRejoin()
        {
            var r = new Rig(2);
            r.Run(0.2f);
            r.ReadyAndStart();
            r.Run(3.5f);
            var c1 = r.Clients[1];
            int slot = c1.MySlot;
            c1.Link.Disconnect();
            r.Run(0.5f);
            Assert.That(r.Server.Lobby.Slots[slot].Connected, Is.False);
            Assert.That(r.Server.Lobby.Slots[slot].Occupied, Is.True, "slot kept for the player");
            Assert.That(r.Server.IsBotControlled(slot), Is.True);

            c1.Link.Connect();
            r.Run(0.5f);
            Assert.That(r.Server.Lobby.Slots[slot].Connected, Is.True);
            Assert.That(c1.MySlot, Is.EqualTo(slot));
            Assert.That(c1.Sim, Is.Not.Null);
            Assert.That(r.Server.IsBotControlled(slot), Is.False);
        }

        [Test]
        public void ClientSeesGoals_AndFullTime()
        {
            var r = new Rig(1);
            r.Run(0.2f);
            r.ReadyAndStart();
            int goals = 0;
            bool fullTime = false;
            r.Clients[0].GoalSeen += _ => goals++;
            r.Clients[0].Sim.FullTime += _ => fullTime = true;
            r.Run(3.5f);
            var sim = r.Server.Sim;
            sim.Possession.Reset();
            sim.Players[Squad.RedKeeper].Pos = new Vector2(sim.Geometry.HalfLength - 4f, -6f); // keeper caught off guard
            sim.Ball.Place(new Vector3(18f, 0.22f, 0f));
            sim.Ball.Kick(new Vector3(20f, 0f, 0f));
            r.Run(1f);
            Assert.That(goals, Is.EqualTo(1));
            for (int i = 0; i < 40 && !fullTime; i++) r.Run(10f); // goals pause the clock, so allow plenty of time
            Assert.That(fullTime, Is.True);
            Assert.That(r.Clients[0].Sim.Result, Is.Not.Null);
        }

        [Test]
        public void BackToLobby_AfterMatch_ResetsReady()
        {
            var r = new Rig(1);
            r.Run(0.2f);
            r.ReadyAndStart();
            r.Server.BackToLobby();
            r.Run(0.3f);
            Assert.That(r.Server.Lobby.InMatch, Is.False);
            Assert.That(r.Clients[0].LobbyState.InMatch, Is.False);
            Assert.That(r.Clients[0].Sim, Is.Null);
            Assert.That(r.Server.Lobby.Slots[0].Ready, Is.False);
        }
    }
}
