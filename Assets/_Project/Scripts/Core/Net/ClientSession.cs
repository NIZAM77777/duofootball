using System;
using System.Collections.Generic;
using System.Numerics;

namespace MFR.Core.Net
{
    /// <summary>
    /// A player's view of an online room: lobby state, a mirror MatchSim fed by snapshots, snapshot interpolation
    /// for drawing everyone else, and prediction of the local footballer so your own controls feel instant.
    /// </summary>
    public sealed class ClientSession
    {
        public const int InterpolationDelayTicks = 5;
        private const int RedundantInputs = 3;

        public readonly IClientLink Link;
        public LobbyStateMessage LobbyState { get; private set; }
        public int MySlot { get; private set; } = -1;
        public MatchSim Sim { get; private set; }
        public MatchMode Mode { get; private set; }
        public PlayerSim PredictedPlayer { get; private set; }
        public string KickReason { get; private set; }
        public int LastAck { get; private set; } = -1;
        public float RenderTick { get; private set; }

        public event Action LobbyUpdated;
        public event Action<MatchSim> MatchStarted;
        public event Action ReturnedToLobby;
        public event Action<SimEvent> SimEventReceived;
        public event Action<Team> GoalSeen;
        public event Action<string> Kicked;

        private readonly string _name;
        private readonly long _token;
        private readonly Loadout _loadout;
        private readonly int _rating;
        private readonly string _roomCode;

        private PlayerInput _held;
        private bool _pass, _tackle, _switch, _shootTap;
        private int _seq;
        private float _acc;
        private float _serverTickEstimate;
        private int _lastSnapTick = -1;
        private readonly List<SeqInput> _pending = new List<SeqInput>();
        private readonly List<MatchSnapshot> _buffer = new List<MatchSnapshot>();

        public ClientSession(IClientLink link, string name, long token, Loadout loadout, int rating, string roomCode)
        {
            Link = link;
            _name = name;
            _token = token;
            _loadout = loadout;
            _rating = rating;
            _roomCode = roomCode ?? "";
            link.Connected += () => Send(new HelloMessage { Name = _name, Token = _token, Loadout = _loadout, Rating = _rating, RoomCode = _roomCode });
            link.Received += OnReceived;
        }

        private void Send(NetMessage m, bool reliable = true) => Link.Send(NetCodec.Encode(m), reliable);

        public void PickTeam(Team t) => Send(new TeamPickMessage { Team = t });
        public void SetReady(bool ready) => Send(new ReadyMessage { Ready = ready });
        public void RequestTeamSize(int size) => Send(new SetTeamSizeMessage { TeamSize = (byte)size });

        public void Leave()
        {
            if (Link.IsConnected) Send(new LeaveMessage());
            Link.Disconnect();
        }

        /// <summary>Held controls for the coming ticks (stick, sprint, shoot held).</summary>
        public void SetInput(PlayerInput held)
        {
            if (held.ShootHeld && !_held.ShootHeld) _shootTap = true;
            _pass |= held.PassPressed;
            _tackle |= held.TacklePressed;
            _switch |= held.SwitchPressed;
            _held = held;
        }

        public void PressPass() => _pass = true;
        public void PressTackle() => _tackle = true;

        private void OnReceived(byte[] data)
        {
            switch (NetCodec.Decode(data))
            {
                case LobbyStateMessage s:
                    LobbyState = s;
                    Mode = s.Mode;
                    if (s.YourSlot >= 0) MySlot = s.YourSlot;
                    LobbyUpdated?.Invoke();
                    break;
                case StartMatchMessage st: StartMatch(st); break;
                case SnapshotMessage sm: OnSnapshot(sm); break;
                case BackToLobbyMessage _:
                    Sim = null;
                    PredictedPlayer = null;
                    _buffer.Clear();
                    ReturnedToLobby?.Invoke();
                    break;
                case KickMessage k:
                    KickReason = k.Reason;
                    Kicked?.Invoke(k.Reason);
                    Link.Disconnect();
                    break;
            }
        }

        private void StartMatch(StartMatchMessage st)
        {
            var config = ServerSession.ConfigFor(st.TeamSize, st.MatchSeconds);
            Sim = new MatchSim(config, st.Seed, new MatchOptions { ResolveDraws = st.Mode == MatchMode.Ranked, TeamSize = st.TeamSize, Keepers = true });
            Mode = st.Mode;
            MySlot = st.YourSlot;
            PredictedPlayer = MySlot >= 0 ? new PlayerSim(MySlot, Sim.Players[MySlot].Team, config) : null;
            if (PredictedPlayer != null) CopyInto(PredictedPlayer, Sim.Players[MySlot]);
            _pending.Clear();
            _buffer.Clear();
            _lastSnapTick = -1;
            _serverTickEstimate = 0f;
            LastAck = -1;
            MatchStarted?.Invoke(Sim);
        }

        private static void CopyInto(PlayerSim dst, PlayerSim src)
        {
            dst.Pos = src.Pos; dst.Vel = src.Vel; dst.Facing = src.Facing;
            dst.Stamina = src.Stamina; dst.StunTimer = src.StunTimer; dst.TackleCooldown = src.TackleCooldown;
            dst.KickLockout = src.KickLockout; dst.ShootCharge = src.ShootCharge;
            dst.IsSprinting = src.IsSprinting; dst.Exhausted = src.Exhausted;
            dst.Action = src.Action; dst.ActionTimer = src.ActionTimer; dst.ActionDir = src.ActionDir;
            dst.SkillCooldown = src.SkillCooldown; dst.EvadeTimer = src.EvadeTimer;
        }

        private void OnSnapshot(SnapshotMessage sm)
        {
            if (Sim == null) return;
            var s = sm.Snapshot;
            if (s.Tick <= _lastSnapTick) return; // late or duplicate
            _lastSnapTick = s.Tick;
            int blue = Sim.ScoreBlue, red = Sim.ScoreRed;
            int pb = Sim.Shootout?.Goals[0] ?? 0, pr = Sim.Shootout?.Goals[1] ?? 0;
            Sim.ApplySnapshot(s);
            if (Sim.ScoreBlue > blue) GoalSeen?.Invoke(Team.Blue);
            if (Sim.ScoreRed > red) GoalSeen?.Invoke(Team.Red);
            if (Sim.Shootout != null && Sim.Shootout.Goals[0] > pb) GoalSeen?.Invoke(Team.Blue);
            if (Sim.Shootout != null && Sim.Shootout.Goals[1] > pr) GoalSeen?.Invoke(Team.Red);
            foreach (var e in s.Events) SimEventReceived?.Invoke(e);

            _buffer.Add(s);
            if (_buffer.Count > 12) _buffer.RemoveAt(0);
            if (s.Tick > _serverTickEstimate) _serverTickEstimate = s.Tick;
            else if (_serverTickEstimate - s.Tick > 8) _serverTickEstimate -= 1f;

            LastAck = sm.AckSeq;
            Reconcile();
        }

        /// <summary>Resets the predicted footballer to the server's word and replays inputs it has not seen yet.</summary>
        private void Reconcile()
        {
            if (PredictedPlayer == null || MySlot < 0) return;
            CopyInto(PredictedPlayer, Sim.Players[MySlot]);
            _pending.RemoveAll(p => p.Seq <= LastAck);
            if (Sim.Phase != MatchPhase.Playing) return;
            foreach (var p in _pending) PredictedPlayer.Step(p.Input, Sim.Config.Dt, Sim.Config, Sim.Geometry);
        }

        /// <summary>Advances client time: sends one input per 50 Hz tick and predicts the local footballer.</summary>
        public void Tick(float dt)
        {
            if (Sim == null || !Link.IsConnected) return;
            float step = Sim.Config.Dt;
            _serverTickEstimate += dt / step;
            RenderTick = _serverTickEstimate - InterpolationDelayTicks;
            _acc = Math.Min(_acc + dt, step * 5f);
            while (_acc >= step - 1e-6f)
            {
                _acc -= step;
                var input = _held;
                input.PassPressed = _pass;
                input.TacklePressed = _tackle;
                input.SwitchPressed = _switch;
                input.ShootHeld = _held.ShootHeld || _shootTap;
                _pass = _tackle = _switch = _shootTap = false;

                _seq++;
                _pending.Add(new SeqInput(_seq, input));
                if (_pending.Count > 120) _pending.RemoveAt(0);
                var msg = new InputMessage { Seq = _seq };
                for (int i = Math.Max(0, _pending.Count - RedundantInputs); i < _pending.Count; i++) msg.Inputs.Add(_pending[i]);
                Send(msg, reliable: false);

                if (PredictedPlayer != null && Sim.Phase == MatchPhase.Playing)
                    PredictedPlayer.Step(input, step, Sim.Config, Sim.Geometry);
            }
        }

        private bool Bracket(out MatchSnapshot a, out MatchSnapshot b, out float t)
        {
            a = b = null;
            t = 0f;
            if (_buffer.Count == 0) return false;
            if (_buffer.Count == 1 || RenderTick <= _buffer[0].Tick)
            {
                a = b = _buffer[0];
                return true;
            }
            for (int i = 0; i < _buffer.Count - 1; i++)
            {
                if (RenderTick >= _buffer[i].Tick && RenderTick <= _buffer[i + 1].Tick)
                {
                    a = _buffer[i];
                    b = _buffer[i + 1];
                    t = (RenderTick - a.Tick) / Math.Max(1, b.Tick - a.Tick);
                    // A kickoff reset teleports everyone; don't slide across it.
                    if (a.KickoffCount != b.KickoffCount) { a = b; t = 0f; }
                    return true;
                }
            }
            a = b = _buffer[_buffer.Count - 1];
            return true;
        }

        /// <summary>Where to draw footballer i (pitch plane), interpolated between snapshots.</summary>
        public Vector2 InterpolatedPlayer(int i)
        {
            if (!Bracket(out var a, out var b, out float t)) return Sim != null ? Sim.Players[i].Pos : Vector2.Zero;
            return Vector2.Lerp(a.Players[i].Pos, b.Players[i].Pos, t);
        }

        public Vector3 InterpolatedBall()
        {
            if (!Bracket(out var a, out var b, out float t)) return Sim != null ? Sim.Ball.Position : Vector3.Zero;
            return Vector3.Lerp(a.BallPos, b.BallPos, t);
        }
    }
}
