using System;
using System.Collections.Generic;
using System.Numerics;

namespace MFR.Core
{
    public enum KickKind { Pass, Shot }

    public sealed class MatchStats
    {
        /// <summary>Indexed by (int)Team.</summary>
        public readonly int[] Shots = new int[2];
        public readonly int[] Passes = new int[2];
        public readonly int[] Tackles = new int[2];
    }

    public sealed class MatchResult
    {
        public Team? Winner;
        public int ScoreBlue;
        public int ScoreRed;
        public MatchStats Stats;
        public bool IsDraw => Winner == null;
    }

    /// <summary>
    /// The whole match: Countdown → Playing → (GoalScored → Countdown)* → FullTime, ticked at a fixed 50 Hz.
    /// Players 0,1 are Blue (defend −X), 2,3 are Red (defend +X).
    /// </summary>
    public sealed class MatchSim
    {
        public readonly MatchConfig Config;
        public readonly PitchGeometry Geometry;
        public readonly BallSim Ball = new BallSim();
        public readonly PossessionRules Possession = new PossessionRules();
        public readonly MatchStats Stats = new MatchStats();
        public readonly int Seed;

        private readonly PlayerSim[] _players;
        private int _ticksRemaining;

        public IReadOnlyList<PlayerSim> Players => _players;
        public MatchPhase Phase { get; private set; }
        public float PhaseTimer { get; private set; }
        public float TimeRemaining => _ticksRemaining * Config.Dt;
        public int ScoreBlue { get; private set; }
        public int ScoreRed { get; private set; }
        public int Tick { get; private set; }
        public Team KickoffTeam { get; private set; }
        public int? LastScorerId { get; private set; }
        public Team? LastGoalTeam { get; private set; }
        public MatchResult Result { get; private set; }
        /// <summary>Increments every time the footballers are reset to kickoff spots.</summary>
        public int KickoffCount { get; private set; }

        public event Action<Team> GoalScored;
        public event Action Kicked;
        public event Action<int, KickKind> KickedBy;
        /// <summary>(tackler id, victim id) on a successful tackle.</summary>
        public event Action<int, int> Tackled;
        /// <summary>Tackler id on any attempted tackle (hit or miss).</summary>
        public event Action<int> TackleAttempted;
        public event Action BallHitPost;
        public event Action BallHitWall;
        public event Action<MatchPhase> PhaseChanged;
        public event Action<MatchResult> FullTime;

        public MatchSim(MatchConfig c, int seed)
        {
            Config = c ?? throw new ArgumentNullException(nameof(c));
            Geometry = new PitchGeometry(c);
            Seed = seed;
            _players = new[]
            {
                new PlayerSim(0, Team.Blue, c),
                new PlayerSim(1, Team.Blue, c),
                new PlayerSim(2, Team.Red, c),
                new PlayerSim(3, Team.Red, c),
            };
            _ticksRemaining = (int)Math.Round(c.MatchSeconds / c.Dt);
            SetupKickoff(Team.Blue);
        }

        /// <summary>Drops any shot being charged (used when the game is paused mid-hold).</summary>
        public void CancelCharges()
        {
            for (int i = 0; i < _players.Length; i++) _players[i].ShootCharge = 0f;
        }

        /// <summary>Copies the full match state into a snapshot (server side).</summary>
        public void CaptureSnapshot(Net.MatchSnapshot s)
        {
            s.Tick = Tick;
            s.Phase = Phase;
            s.PhaseTimer = PhaseTimer;
            s.TicksRemaining = _ticksRemaining;
            s.ScoreBlue = (byte)ScoreBlue;
            s.ScoreRed = (byte)ScoreRed;
            s.KickoffTeam = KickoffTeam;
            s.KickoffCount = KickoffCount;
            s.Owner = (sbyte)(Possession.OwnerId ?? -1);
            s.LastTouch = (sbyte)(Possession.LastTouchId ?? -1);
            s.LastScorer = (sbyte)(LastScorerId ?? -1);
            s.LastGoalTeam = (sbyte)(LastGoalTeam.HasValue ? (int)LastGoalTeam.Value : -1);
            s.BallPos = Ball.Position;
            s.BallVel = Ball.Velocity;
            s.Extra = ExtraState;
            for (int i = 0; i < _players.Length; i++)
            {
                var p = _players[i];
                var d = s.Players[i];
                d.Pos = p.Pos; d.Vel = p.Vel; d.Facing = p.Facing;
                d.Stamina = p.Stamina; d.StunTimer = p.StunTimer; d.TackleCooldown = p.TackleCooldown;
                d.KickLockout = p.KickLockout; d.ShootCharge = p.ShootCharge;
                d.Sprinting = p.IsSprinting; d.Exhausted = p.Exhausted;
            }
            for (int t = 0; t < 2; t++)
            {
                s.Shots[t] = (short)Stats.Shots[t];
                s.Passes[t] = (short)Stats.Passes[t];
                s.Tackles[t] = (short)Stats.Tackles[t];
            }
        }

        /// <summary>Overwrites this sim with a snapshot (client mirror). Raises PhaseChanged/FullTime if they changed.</summary>
        public void ApplySnapshot(Net.MatchSnapshot s)
        {
            var oldPhase = Phase;
            Tick = s.Tick;
            Phase = s.Phase;
            PhaseTimer = s.PhaseTimer;
            _ticksRemaining = s.TicksRemaining;
            ScoreBlue = s.ScoreBlue;
            ScoreRed = s.ScoreRed;
            KickoffTeam = s.KickoffTeam;
            KickoffCount = s.KickoffCount;
            Possession.Restore(s.Owner >= 0 ? s.Owner : (int?)null, s.LastTouch >= 0 ? s.LastTouch : (int?)null);
            LastScorerId = s.LastScorer >= 0 ? s.LastScorer : (int?)null;
            LastGoalTeam = s.LastGoalTeam >= 0 ? (Team)s.LastGoalTeam : (Team?)null;
            Ball.Position = s.BallPos;
            Ball.Velocity = s.BallVel;
            ExtraState = s.Extra;
            for (int i = 0; i < _players.Length; i++)
            {
                var p = _players[i];
                var d = s.Players[i];
                p.Pos = d.Pos; p.Vel = d.Vel; p.Facing = d.Facing;
                p.Stamina = d.Stamina; p.StunTimer = d.StunTimer; p.TackleCooldown = d.TackleCooldown;
                p.KickLockout = d.KickLockout; p.ShootCharge = d.ShootCharge;
                p.IsSprinting = d.Sprinting; p.Exhausted = d.Exhausted;
            }
            for (int t = 0; t < 2; t++)
            {
                Stats.Shots[t] = s.Shots[t];
                Stats.Passes[t] = s.Passes[t];
                Stats.Tackles[t] = s.Tackles[t];
            }
            if (Phase == MatchPhase.FullTime && Result == null) EndMatchFromSnapshot();
            if (Phase != oldPhase) PhaseChanged?.Invoke(Phase);
        }

        private void EndMatchFromSnapshot()
        {
            Team? winner = ScoreBlue > ScoreRed ? Team.Blue : ScoreRed > ScoreBlue ? Team.Red : (Team?)null;
            Result = new MatchResult { Winner = winner, ScoreBlue = ScoreBlue, ScoreRed = ScoreRed, Stats = Stats };
            FullTime?.Invoke(Result);
        }

        /// <summary>Extra state for ranked draw resolution (phase 3), carried in snapshots.</summary>
        public byte ExtraState { get; private set; }

        public int ScoreOf(Team t) => t == Team.Blue ? ScoreBlue : ScoreRed;

        /// <summary>Puts everyone on their kickoff spots and starts the countdown.</summary>
        private void SetupKickoff(Team kicking)
        {
            KickoffTeam = kicking;
            KickoffCount++;
            Ball.Place(new Vector3(0f, Config.BallRadius, 0f));
            Possession.Reset();
            for (int i = 0; i < _players.Length; i++)
            {
                var p = _players[i];
                float side = p.Team == Team.Blue ? -1f : 1f;
                bool first = i % 2 == 0;
                p.Pos = new Vector2(side * Config.KickoffDistance, first ? -Config.KickoffSideOffset : Config.KickoffSideOffset);
                if (first && p.Team == kicking) p.Pos = new Vector2(side * Config.KickoffTakerDistance, 0f);
                p.Vel = Vector2.Zero;
                p.Facing = new Vector2(p.Team.AttackSign(), 0f);
                p.StunTimer = 0f;
                p.KickLockout = 0f;
                p.TackleCooldown = 0f;
                p.ShootCharge = 0f;
                p.IsSprinting = false;
            }
            SetPhase(MatchPhase.Countdown, Config.KickoffCountdown);
        }

        private void SetPhase(MatchPhase phase, float timer)
        {
            Phase = phase;
            PhaseTimer = timer;
            PhaseChanged?.Invoke(phase);
        }

        public void Step(PlayerInput[] inputs)
        {
            if (inputs == null || inputs.Length != _players.Length)
                throw new ArgumentException("one input per footballer", nameof(inputs));
            Tick++;
            float dt = Config.Dt;
            switch (Phase)
            {
                case MatchPhase.Countdown:
                    PhaseTimer -= dt;
                    if (PhaseTimer <= 1e-5f) SetPhase(MatchPhase.Playing, 0f);
                    break;

                case MatchPhase.Playing:
                    PlayTick(inputs, dt);
                    break;

                case MatchPhase.GoalScored:
                    PhaseTimer -= dt;
                    // Let the ball settle in the net; footballers coast to a stop.
                    Ball.Step(dt, Geometry, Config, Array.Empty<CircleBody>());
                    for (int i = 0; i < _players.Length; i++) _players[i].Step(default, dt, Config, Geometry);
                    if (PhaseTimer <= 1e-5f) SetupKickoff(KickoffTeam);
                    break;

                case MatchPhase.FullTime:
                    break;
            }
        }

        private void PlayTick(PlayerInput[] inputs, float dt)
        {
            _ticksRemaining = Math.Max(0, _ticksRemaining - 1);

            for (int i = 0; i < _players.Length; i++) _players[i].Step(inputs[i], dt, Config, Geometry);
            for (int i = 0; i < _players.Length; i++)
                for (int j = i + 1; j < _players.Length; j++)
                    PlayerSim.Separate(_players[i], _players[j], Config, Geometry);

            // Put a carried ball at the carrier's feet for this tick before anyone kicks it.
            if (Possession.OwnerId != null) Possession.Update(Ball, _players, Config, dt);
            for (int i = 0; i < _players.Length; i++) DoActions(_players[i], inputs[i], dt);

            Possession.Update(Ball, _players, Config, dt);
            Team? goalAgainst = null;
            if (Possession.OwnerId == null)
            {
                var r = Possession.StepLooseBall(Ball, _players, Geometry, Config, dt);
                if (r.HitPost) BallHitPost?.Invoke();
                if (r.HitWall) BallHitWall?.Invoke();
                goalAgainst = r.GoalAgainst;
                if (goalAgainst == null) Possession.Update(Ball, _players, Config, dt);
            }
            if (goalAgainst == null && Geometry.IsInsideGoalMouth(Ball.Position, out var walkedIn))
                goalAgainst = walkedIn;

            if (goalAgainst is Team against)
            {
                Possession.Release();
                Team scorer = against.Other();
                if (scorer == Team.Blue) ScoreBlue++; else ScoreRed++;
                LastScorerId = Possession.LastTouchId;
                LastGoalTeam = scorer;
                KickoffTeam = against;
                GoalScored?.Invoke(scorer);
                if (_ticksRemaining <= 0) EndMatch();
                else SetPhase(MatchPhase.GoalScored, Config.CelebrationSeconds);
                return;
            }

            if (_ticksRemaining <= 0) EndMatch();
        }

        private void DoActions(PlayerSim p, in PlayerInput input, float dt)
        {
            if (p.IsStunned) { p.ShootCharge = 0f; return; }

            if (Possession.OwnerId == p.Id)
            {
                if (input.PassPressed)
                {
                    var targetId = Actions.PickPassTarget(p, _players);
                    if (targetId is int t)
                    {
                        Kick(p, Actions.PassVelocity(p, _players[t], _players, Config), KickKind.Pass);
                        return;
                    }
                }
                if (input.ShootHeld)
                {
                    p.ShootCharge = Math.Min(Config.ShotChargeTime, p.ShootCharge + dt);
                }
                else if (p.ShootCharge > 0f)
                {
                    var v = Actions.ShotVelocity(p, p.ShootCharge, Geometry, Config, input.Move, input.AimOffset);
                    Kick(p, v, KickKind.Shot);
                }
                return;
            }

            p.ShootCharge = 0f;
            if (input.TacklePressed && p.TackleCooldown <= 0f)
            {
                int? victim = Possession.OwnerId;
                TackleAttempted?.Invoke(p.Id);
                if (Possession.TryTackle(p, _players, Ball, Config) && victim is int v)
                {
                    Stats.Tackles[(int)p.Team]++;
                    Tackled?.Invoke(p.Id, v);
                }
            }
        }

        private void Kick(PlayerSim p, Vector3 velocity, KickKind kind)
        {
            Possession.Kick(p, Ball, velocity, Config);
            if (kind == KickKind.Pass) Stats.Passes[(int)p.Team]++; else Stats.Shots[(int)p.Team]++;
            Kicked?.Invoke();
            KickedBy?.Invoke(p.Id, kind);
        }

        private void EndMatch()
        {
            Team? winner = ScoreBlue > ScoreRed ? Team.Blue : ScoreRed > ScoreBlue ? Team.Red : (Team?)null;
            Result = new MatchResult { Winner = winner, ScoreBlue = ScoreBlue, ScoreRed = ScoreRed, Stats = Stats };
            SetPhase(MatchPhase.FullTime, 0f);
            FullTime?.Invoke(Result);
        }
    }
}
