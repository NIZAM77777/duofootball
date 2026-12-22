using System;
using System.Collections.Generic;

namespace MFR.Core.Net
{
    /// <summary>
    /// One player's input stream on the server. Inputs arrive by sequence number (with repeats against loss) and are
    /// run one per tick, in order, so the server simulates exactly what the client predicted. A small backlog is
    /// trimmed (keeping any presses in it); a starved stream keeps the last held controls but stops running.
    /// </summary>
    public sealed class InputSlot
    {
        private const int MaxBacklog = 4;

        /// <summary>Highest sequence received.</summary>
        public int LastSeq { get; private set; } = -1;
        /// <summary>Highest sequence actually simulated (what the client should reconcile from).</summary>
        public int LastConsumed { get; private set; } = -1;

        private readonly Queue<SeqInput> _queue = new Queue<SeqInput>();
        private PlayerInput _held;
        private bool _pass, _tackle, _switch, _shootTap;
        private float _starved;

        public void Reset()
        {
            LastSeq = -1;
            LastConsumed = -1;
            _queue.Clear();
            _held = default;
            _pass = _tackle = _switch = _shootTap = false;
            _starved = 0f;
        }

        public void Receive(InputMessage msg)
        {
            foreach (var si in msg.Inputs)
            {
                if (si.Seq <= LastSeq) continue;
                LastSeq = si.Seq;
                _queue.Enqueue(si);
            }
            // Too far behind: fold the oldest inputs into the latches instead of running them late.
            while (_queue.Count > MaxBacklog) Latch(_queue.Dequeue());
        }

        private void Latch(SeqInput si)
        {
            _pass |= si.Input.PassPressed;
            _tackle |= si.Input.TacklePressed;
            _switch |= si.Input.SwitchPressed;
            _shootTap |= si.Input.ShootHeld;
            _held = si.Input;
            LastConsumed = si.Seq;
        }

        public PlayerInput Consume(float dt)
        {
            PlayerInput i;
            if (_queue.Count > 0)
            {
                var si = _queue.Dequeue();
                Latch(si);
                i = si.Input;
                _starved = 0f;
            }
            else
            {
                _starved += dt;
                i = _held;
                // A player whose packets stopped arriving stops running instead of drifting, but a held shot stays held.
                if (_starved > 0.25f) { i.Move = default; i.Sprint = false; }
            }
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
        private readonly InputSlot[] _slots = NewInputSlots();
        private readonly PlayerInput[] _inputs = new PlayerInput[Squad.MaxPlayers];

        private static InputSlot[] NewInputSlots()
        {
            var a = new InputSlot[Squad.OutfieldSlots];
            for (int i = 0; i < a.Length; i++) a[i] = new InputSlot();
            return a;
        }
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

        public bool IsBotControlled(int slot) => Squad.IsKeeperSlot(slot) || !Lobby.IsHuman(slot);

        /// <summary>The match settings every online game uses: goalkeepers on, pitch sized to the format.</summary>
        public static MatchConfig ConfigFor(int teamSize, float seconds)
        {
            var c = MatchConfig.ForFormat(teamSize, keepers: true);
            c.MatchSeconds = seconds;
            return c;
        }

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
                case SetTeamSizeMessage ts:
                    // Only the room's host (its in-process player on the first link) may change the format.
                    if (conn < 1_000_000 && Lobby.SetTeamSize(ts.TeamSize)) BroadcastLobby();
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
            // An empty code is a direct join by address (same Wi-Fi); a wrong code is refused.
            if (!string.IsNullOrEmpty(Lobby.Code) && !string.IsNullOrEmpty(h.RoomCode) && RoomCode.Normalize(h.RoomCode) != Lobby.Code)
            {
                Send(conn, new KickMessage { Reason = "No room with that code" });
                return;
            }
            // The same player signing in from another device takes over; the old connection is told why.
            foreach (var s in Lobby.Slots)
                if (s.Occupied && s.Connected && s.Token == h.Token && h.Token != 0 && s.ConnId != conn)
                    Send(s.ConnId, new KickMessage { Reason = "You joined from another device" });
            int slot = Lobby.Join(conn, h.Name, h.Token, h.Loadout, h.Rating);
            if (slot < 0)
            {
                Send(conn, new KickMessage { Reason = "The room is full" });
                return;
            }
            _slots[slot].Reset();
            if (Lobby.InMatch && Sim != null)
            {
                Send(conn, new StartMatchMessage { Seed = _matchSeed, MatchSeconds = MatchSeconds, Mode = Lobby.Mode, YourSlot = (sbyte)slot, TeamSize = (byte)Lobby.TeamSize });
                SendSnapshotTo(conn, slot);
            }
            BroadcastLobby();
        }

        /// <summary>Starts the match for everyone in the room. Bots play any empty slot.</summary>
        public void StartMatch()
        {
            var config = ConfigFor(Lobby.TeamSize, MatchSeconds);
            _matchSeed = _rng.Next();
            Sim = new MatchSim(config, _matchSeed, new MatchOptions { ResolveDraws = Lobby.Mode == MatchMode.Ranked, TeamSize = Lobby.TeamSize, Keepers = true });
            _bots = new BotBrain[Squad.MaxPlayers];
            for (int i = 0; i < _bots.Length; i++) _bots[i] = new BotBrain(i, DifficultyProfile.For(BotDifficulty), _matchSeed + i * 13);
            foreach (var s in _slots) s.Reset();
            HookEvents(Sim);
            _events.Clear();
            _acc = 0f;
            _sinceSnapshot = 0;
            Lobby.InMatch = true;
            for (int i = 0; i < Lobby.Slots.Length; i++)
            {
                var s = Lobby.Slots[i];
                if (s.Occupied && s.Connected)
                    Send(s.ConnId, new StartMatchMessage { Seed = _matchSeed, MatchSeconds = MatchSeconds, Mode = Lobby.Mode, YourSlot = (sbyte)i, TeamSize = (byte)Lobby.TeamSize });
            }
            BroadcastLobby();
            MatchStarted?.Invoke(Sim);
        }

        /// <summary>The host is leaving: tell everyone before the connection drops.</summary>
        public void CloseRoom()
        {
            foreach (var s in Lobby.Slots)
                if (s.Occupied && s.Connected) Send(s.ConnId, new KickMessage { Reason = "The host closed the room" });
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
            sim.SlideStarted += id => _events.Add(new SimEvent(SimEventType.Slide, id));
            sim.SkillUsed += (id, move) => _events.Add(new SimEvent(SimEventType.Skill, id, (int)move));
            sim.Saved += id => _events.Add(new SimEvent(SimEventType.Save, id));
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
            for (int i = 0; i < _inputs.Length; i++)
                _inputs[i] = !Squad.IsKeeperSlot(i) && Lobby.IsHuman(i) ? _slots[i].Consume(Sim.Config.Dt) : (Sim.Players[i].Active ? _bots[i].Think(Sim, Sim.Config.Dt) : default);
            Sim.Step(_inputs);
            if (++_sinceSnapshot >= SnapshotEveryTicks)
            {
                _sinceSnapshot = 0;
                for (int i = 0; i < Lobby.Slots.Length; i++)
                {
                    var s = Lobby.Slots[i];
                    if (s.Occupied && s.Connected) SendSnapshotTo(s.ConnId, i);
                }
                _events.Clear();
            }
        }

        private void SendSnapshotTo(int conn, int slot)
        {
            var msg = new SnapshotMessage { AckSeq = _slots[slot].LastConsumed };
            Sim.CaptureSnapshot(msg.Snapshot);
            msg.Snapshot.Events.AddRange(_events);
            Send(conn, msg, reliable: false);
        }
    }
}
