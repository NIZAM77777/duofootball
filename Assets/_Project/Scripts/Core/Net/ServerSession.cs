using System;
using System.Collections.Generic;

namespace MFR.Core.Net
{
    /// <summary>
    /// One player's input stream on the server. Inputs arrive by sequence number (with repeats against loss);
    /// one-shot presses are latched until the next simulation tick consumes them.
    /// </summary>
    public sealed class InputSlot
    {
        public int LastSeq { get; private set; } = -1;
        private PlayerInput _current;
        private bool _pass, _tackle, _switch, _shootTap;
        private float _sinceInput;

        public void Reset()
        {
            LastSeq = -1;
            _current = default;
            _pass = _tackle = _switch = _shootTap = false;
            _sinceInput = 0f;
        }

        public void Receive(InputMessage msg)
        {
            foreach (var si in msg.Inputs)
            {
                if (si.Seq <= LastSeq) continue;
                LastSeq = si.Seq;
                var i = si.Input;
                _pass |= i.PassPressed;
                _tackle |= i.TacklePressed;
                _switch |= i.SwitchPressed;
                _shootTap |= i.ShootHeld;
                _current = i;
                _sinceInput = 0f;
            }
        }

        public PlayerInput Consume(float dt)
        {
            _sinceInput += dt;
            var i = _current;
            // A player whose packets stopped arriving stops running instead of drifting forever.
            if (_sinceInput > 0.5f) { i.Move = default; i.Sprint = false; i.ShootHeld = false; }
            i.PassPressed = _pass;
            i.TacklePressed = _tackle;
            i.SwitchPressed = _switch;
            i.ShootHeld = i.ShootHeld || _shootTap;
            i.AimOffset = 0f;
            _pass = _tackle = _switch = _shootTap = false;
            return i;
        }
    }

    /// <summary>
    /// The authoritative host: runs the lobby and the MatchSim, takes inputs from clients, fills empty or dropped
    /// slots with bots and streams snapshots.
    /// </summary>
    public sealed class ServerSession
    {
        public const int SnapshotEveryTicks = 2;

        public readonly Lobby Lobby;
        public MatchSim Sim { get; private set; }
        public float MatchSeconds => Lobby.Minutes * 60f;
        public Difficulty BotDifficulty = Difficulty.Normal;

        public event Action LobbyChanged;
        public event Action<MatchSim> MatchStarted;

        private readonly IServerLink _link;
        private readonly Random _rng;
        private readonly InputSlot[] _slots = { new InputSlot(), new InputSlot(), new InputSlot(), new InputSlot() };
        private readonly PlayerInput[] _inputs = new PlayerInput[4];
        private readonly List<SimEvent> _events = new List<SimEvent>();
        private readonly HashSet<int> _connections = new HashSet<int>();
        private BotBrain[] _bots;
        private float _acc;
        private int _sinceSnapshot;
        private int _matchSeed;

        public ServerSession(IServerLink link, MatchMode mode, int minutes, int seed, string roomCode)
        {
            _link = link;
            _rng = new Random(seed);
            Lobby = new Lobby(mode, minutes) { Code = roomCode ?? "" };
            link.Connected += c => _connections.Add(c);
            link.Disconnected += OnDisconnected;
            link.Received += OnReceived;
        }

        public bool IsBotControlled(int slot) => !Lobby.IsHuman(slot);

        private void Send(int conn, NetMessage m, bool reliable = true) => _link.Send(conn, NetCodec.Encode(m), reliable);

        public void BroadcastLobby()
        {
            foreach (var s in Lobby.Slots)
                if (s.Occupied && s.Connected) Send(s.ConnId, Lobby.ToMessage(s.ConnId));
            LobbyChanged?.Invoke();
        }

        private void OnDisconnected(int conn)
        {
            _connections.Remove(conn);
            int slot = Lobby.SlotOf(conn);
            if (slot < 0) return;
            if (Lobby.InMatch) Lobby.Disconnect(conn);
            else Lobby.Remove(conn);
            _slots[slot].Reset();
            BroadcastLobby();
        }

        private void OnReceived(int conn, byte[] data)
        {
            var msg = NetCodec.Decode(data);
            switch (msg)
            {
                case HelloMessage h: OnHello(conn, h); break;
                case TeamPickMessage t:
                    if (Lobby.PickTeam(conn, t.Team)) BroadcastLobby();
                    break;
                case ReadyMessage r:
                    Lobby.SetReady(conn, r.Ready);
                    BroadcastLobby();
                    break;
                case LeaveMessage _:
                    if (Lobby.InMatch) Lobby.Disconnect(conn); else Lobby.Remove(conn);
                    BroadcastLobby();
                    break;
                case InputMessage im:
                {
                    int slot = Lobby.SlotOf(conn);
                    if (slot >= 0) _slots[slot].Receive(im);
                    break;
                }
            }
        }

        private void OnHello(int conn, HelloMessage h)
        {
            if (!string.IsNullOrEmpty(Lobby.Code) && RoomCode.Normalize(h.RoomCode) != Lobby.Code)
            {
                Send(conn, new KickMessage { Reason = "No room with that code" });
                return;
            }
            int slot = Lobby.Join(conn, h.Name, h.Token, h.Loadout, h.Rating);
            if (slot < 0)
            {
                Send(conn, new KickMessage { Reason = "The room is full" });
                return;
            }
            _slots[slot].Reset();
            if (Lobby.InMatch && Sim != null)
            {
                Send(conn, new StartMatchMessage { Seed = _matchSeed, MatchSeconds = MatchSeconds, Mode = Lobby.Mode, YourSlot = (sbyte)slot });
                SendSnapshotTo(conn, slot);
            }
            BroadcastLobby();
        }

        /// <summary>Starts the match for everyone in the room. Bots play any empty slot.</summary>
        public void StartMatch()
        {
            var config = MatchConfig.Default;
            config.MatchSeconds = MatchSeconds;
            _matchSeed = _rng.Next();
            Sim = new MatchSim(config, _matchSeed, new MatchOptions { ResolveDraws = Lobby.Mode == MatchMode.Ranked });
            _bots = new BotBrain[4];
            for (int i = 0; i < 4; i++) _bots[i] = new BotBrain(i, DifficultyProfile.For(BotDifficulty), _matchSeed + i * 13);
            foreach (var s in _slots) s.Reset();
            HookEvents(Sim);
            _events.Clear();
            _acc = 0f;
            _sinceSnapshot = 0;
            Lobby.InMatch = true;
            for (int i = 0; i < 4; i++)
            {
                var s = Lobby.Slots[i];
                if (s.Occupied && s.Connected)
                    Send(s.ConnId, new StartMatchMessage { Seed = _matchSeed, MatchSeconds = MatchSeconds, Mode = Lobby.Mode, YourSlot = (sbyte)i });
            }
            BroadcastLobby();
            MatchStarted?.Invoke(Sim);
        }

        public void BackToLobby()
        {
            Sim = null;
            Lobby.InMatch = false;
            Lobby.RemoveDisconnected();
            foreach (var s in Lobby.Slots) s.Ready = false;
            foreach (var s in Lobby.Slots)
                if (s.Occupied && s.Connected) Send(s.ConnId, new BackToLobbyMessage());
            BroadcastLobby();
        }

        private void HookEvents(MatchSim sim)
        {
            sim.KickedBy += (id, kind) => _events.Add(new SimEvent(SimEventType.Kick, id, (int)kind));
            sim.Tackled += (t, v) => _events.Add(new SimEvent(SimEventType.Tackle, t, v));
            sim.TackleAttempted += id => _events.Add(new SimEvent(SimEventType.TackleAttempt, id));
            sim.BallHitPost += () => _events.Add(new SimEvent(SimEventType.Post, 0));
            sim.BallHitWall += () => _events.Add(new SimEvent(SimEventType.Wall, 0));
        }

        /// <summary>Advances the server by real time: fixed 50 Hz ticks, at most five per call.</summary>
        public void Tick(float dt)
        {
            if (Sim == null) return;
            float step = Sim.Config.Dt;
            _acc = Math.Min(_acc + dt, step * 5f);
            while (_acc >= step - 1e-6f)
            {
                _acc -= step;
                StepOnce();
            }
        }

        private void StepOnce()
        {
            for (int i = 0; i < 4; i++)
                _inputs[i] = Lobby.IsHuman(i) ? _slots[i].Consume(Sim.Config.Dt) : _bots[i].Think(Sim, Sim.Config.Dt);
            Sim.Step(_inputs);
            if (++_sinceSnapshot >= SnapshotEveryTicks || Sim.Phase == MatchPhase.FullTime)
            {
                _sinceSnapshot = 0;
                for (int i = 0; i < 4; i++)
                {
                    var s = Lobby.Slots[i];
                    if (s.Occupied && s.Connected) SendSnapshotTo(s.ConnId, i);
                }
                _events.Clear();
            }
        }

        private void SendSnapshotTo(int conn, int slot)
        {
            var msg = new SnapshotMessage { AckSeq = _slots[slot].LastSeq };
            Sim.CaptureSnapshot(msg.Snapshot);
            msg.Snapshot.Events.AddRange(_events);
            Send(conn, msg, reliable: false);
        }
    }
}
