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
        public readonly int[] DuoStrikes = new int[2];
    }

    public sealed class MatchResult
    {
        public Team? Winner;
        public int ScoreBlue;
        public int ScoreRed;
        public MatchStats Stats;
        /// <summary>Penalty shootout goals when a ranked draw went to penalties, else null.</summary>
        public int? ShootoutBlue, ShootoutRed;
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
        public readonly MatchOptions Options;
        public Shootout Shootout { get; private set; }

        public const byte NormalTime = 0, ExtraTime = 1, Penalties = 2;

        private readonly PlayerSim[] _players;
        /// <summary>The footballers actually on the pitch (all four in 2v2, two in 1v1).</summary>
        private readonly PlayerSim[] _live;
        public IReadOnlyList<PlayerSim> LivePlayers => _live;
        public int TeamSize => Options.TeamSize <= 1 ? 1 : 2;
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
        /// <summary>DUO LINK: (team, new charge level) when a team's link charges up.</summary>
        public event Action<Team, int> LinkCharged;
        /// <summary>DUO LINK: a team's link absorbed an opponent's ball.</summary>
        public event Action<Team> LinkAbsorbed;
        /// <summary>DUO LINK: a goal scored at full charge — it counts double.</summary>
        public event Action<Team> DuoStrike;

        public readonly DuoLinks Links = new DuoLinks();
        private int _passFrom = -1;
        /// <summary>Seeded randomness for shot accuracy under pressure (deterministic per seed).</summary>
        private readonly Random _rng;

        public MatchSim(MatchConfig c, int seed, MatchOptions options = null)
        {
            Options = options ?? new MatchOptions();
            _rng = new Random(seed);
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
            // 1v1: the second footballer of each side sits out (kept in the arrays so slot numbers never change).
            if (Options.TeamSize <= 1) _players[1].Active = _players[3].Active = false;
            var live = new List<PlayerSim>();
            foreach (var p in _players) if (p.Active) live.Add(p);
            _live = live.ToArray();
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
            s.BallSpin = Ball.Spin;
            s.Extra = ExtraState;
            s.LinkBlue = (byte)Links.Charge(Team.Blue);
            s.LinkRed = (byte)Links.Charge(Team.Red);
            if (Shootout != null)
            {
                var so = Shootout;
                s.SoGoalsBlue = (byte)so.Goals[0]; s.SoGoalsRed = (byte)so.Goals[1];
                s.SoKicksBlue = (byte)so.Kicks[0]; s.SoKicksRed = (byte)so.Kicks[1];
                s.SoKickingTeam = (byte)so.KickingTeam; s.SoStage = (byte)so.Stage;
                s.SoKicker = (byte)so.KickerId; s.SoKeeper = (byte)so.KeeperId;
                s.SoDive = (sbyte)so.DiveSide; s.SoLastScored = so.LastScored; s.SoTimer = so.StageTimer;
            }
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
                s.DuoStrikes[t] = (short)Stats.DuoStrikes[t];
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
            Ball.Spin = s.BallSpin;
            ExtraState = s.Extra;
            Links.Restore(s.LinkBlue, s.LinkRed);
            if (ExtraState == Penalties)
            {
                if (Shootout == null) Shootout = new Shootout();
                var so = Shootout;
                int oldB = so.Goals[0], oldR = so.Goals[1];
                so.Goals[0] = s.SoGoalsBlue; so.Goals[1] = s.SoGoalsRed;
                so.Kicks[0] = s.SoKicksBlue; so.Kicks[1] = s.SoKicksRed;
                so.KickingTeam = (Team)s.SoKickingTeam; so.Stage = (ShootoutStage)s.SoStage;
                so.KickerId = s.SoKicker; so.KeeperId = s.SoKeeper; so.DiveSide = s.SoDive;
                so.LastScored = s.SoLastScored; so.StageTimer = s.SoTimer;
                if (so.Goals[0] > oldB) GoalScored?.Invoke(Team.Blue);
                if (so.Goals[1] > oldR) GoalScored?.Invoke(Team.Red);
            }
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
                Stats.DuoStrikes[t] = s.DuoStrikes[t];
            }
            if (Phase == MatchPhase.FullTime && Result == null) EndMatchFromSnapshot();
            if (Phase != oldPhase) PhaseChanged?.Invoke(Phase);
        }

        private void EndMatchFromSnapshot()
        {
            Team? winner = ScoreBlue > ScoreRed ? Team.Blue : ScoreRed > ScoreBlue ? Team.Red : (Team?)null;
            if (Shootout != null && Shootout.Decided(Config.ShootoutKicks) is Team so) winner = so;
            Result = new MatchResult { Winner = winner, ScoreBlue = ScoreBlue, ScoreRed = ScoreRed, Stats = Stats, ShootoutBlue = Shootout?.Goals[0], ShootoutRed = Shootout?.Goals[1] };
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
                if (!p.Active)
                {
                    p.Pos = new Vector2(side * 30f, -30f); // off the pitch, never simulated
                    p.Vel = Vector2.Zero;
                    continue;
                }
                float z = TeamSize == 1 ? 0f : (first ? -Config.KickoffSideOffset : Config.KickoffSideOffset);
                p.Pos = new Vector2(side * Config.KickoffDistance, z);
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
                    for (int i = 0; i < _live.Length; i++) _live[i].Step(default, dt, Config, Geometry);
                    if (PhaseTimer <= 1e-5f) SetupKickoff(KickoffTeam);
                    break;

                case MatchPhase.Shootout:
                    StepShootout(inputs, dt);
                    break;

                case MatchPhase.FullTime:
                    break;
            }
        }

        private void PlayTick(PlayerInput[] inputs, float dt)
        {
            _ticksRemaining = Math.Max(0, _ticksRemaining - 1);

            for (int i = 0; i < _live.Length; i++) _live[i].HasBall = Possession.OwnerId == _live[i].Id;
            for (int i = 0; i < _live.Length; i++) _live[i].Step(inputs[_live[i].Id], dt, Config, Geometry);
            for (int i = 0; i < _live.Length; i++)
                for (int j = i + 1; j < _live.Length; j++)
                    PlayerSim.Separate(_live[i], _live[j], Config, Geometry);

            Links.Tick(dt);
            int? ownerBefore = Possession.OwnerId;

            // Put a carried ball at the carrier's feet for this tick before anyone kicks it.
            if (Possession.OwnerId != null) Possession.Update(Ball, _live, Config, dt);
            for (int i = 0; i < _live.Length; i++) DoActions(_live[i], inputs[_live[i].Id], dt);

            Possession.Update(Ball, _live, Config, dt);
            Team? goalAgainst = null;
            if (Possession.OwnerId == null)
            {
                var before = VecUtil.Flat(Ball.Position);
                var r = Possession.StepLooseBall(Ball, _live, Geometry, Config, dt);
                CheckLinkCrossings(before, VecUtil.Flat(Ball.Position));
                if (r.HitPost) BallHitPost?.Invoke();
                if (r.HitWall) BallHitWall?.Invoke();
                goalAgainst = r.GoalAgainst;
                if (goalAgainst == null) Possession.Update(Ball, _live, Config, dt);
            }
            if (goalAgainst == null && Geometry.IsInsideGoalMouth(Ball.Position, out var walkedIn))
                goalAgainst = walkedIn;
            UpdateLinkPossession(ownerBefore);

            if (goalAgainst is Team against)
            {
                Possession.Release();
                Team scorer = against.Other();
                // DUO STRIKE: scored by the attacking pair at full charge — worth two.
                bool duo = Links.Charge(scorer) >= Config.LinkMaxCharge && Possession.LastTouchId is int lt && _players[lt].Team == scorer;
                int value = duo ? 2 : 1;
                if (scorer == Team.Blue) ScoreBlue += value; else ScoreRed += value;
                if (duo) { Stats.DuoStrikes[(int)scorer]++; DuoStrike?.Invoke(scorer); }
                Links.Clear();
                LastScorerId = Possession.LastTouchId;
                LastGoalTeam = scorer;
                KickoffTeam = against;
                GoalScored?.Invoke(scorer);
                if (ExtraState == ExtraTime) EndMatch(); // golden goal
                else if (_ticksRemaining <= 0) TimeUp();
                else SetPhase(MatchPhase.GoalScored, Config.CelebrationSeconds);
                return;
            }

            if (_ticksRemaining <= 0) TimeUp();
        }

        /// <summary>The clock ran out in open play: full time, or (ranked, level) extra time, then penalties.</summary>
        private void TimeUp()
        {
            bool level = ScoreBlue == ScoreRed;
            if (!Options.ResolveDraws || !level) { EndMatch(); return; }
            if (ExtraState == NormalTime)
            {
                ExtraState = ExtraTime;
                _ticksRemaining = (int)Math.Round(Config.ExtraTimeSeconds / Config.Dt);
                SetupKickoff(KickoffTeam.Other());
                return;
            }
            StartShootout();
        }

        private void DoActions(PlayerSim p, in PlayerInput input, float dt)
        {
            if (p.IsStunned) { p.ShootCharge = 0f; return; }

            if (Possession.OwnerId == p.Id)
            {
                if (input.PassPressed)
                {
                    var targetId = Actions.PickPassTarget(p, _live);
                    if (targetId is int t)
                    {
                        Kick(p, Actions.PassVelocity(p, _players[t], _live, Config), KickKind.Pass);
                        return;
                    }
                    // No teammate (1v1): knock the ball on into space and chase it.
                    var dir = p.Facing;
                    Kick(p, new Vector3(dir.X * Config.KnockOnSpeed, 0f, dir.Y * Config.KnockOnSpeed), KickKind.Pass);
                    p.KickLockout = Config.KickLockout * 0.6f;
                    return;
                }
                if (input.ShootHeld)
                {
                    p.ShootCharge = Math.Min(Config.ShotChargeTime, p.ShootCharge + dt);
                }
                else if (p.ShootCharge > 0f)
                {
                    float curl = Actions.ShotCurl(p, input.Move, Config);
                    float error = ShotError(p);
                    var v = Actions.ShotVelocity(p, p.ShootCharge, Geometry, Config, input.Move, input.AimOffset + error, curl);
                    Kick(p, v, KickKind.Shot);
                    Ball.Spin = curl;
                }
                return;
            }

            p.ShootCharge = 0f;
            if (input.TacklePressed && p.TackleCooldown <= 0f)
            {
                int? victim = Possession.OwnerId;
                TackleAttempted?.Invoke(p.Id);
                if (Possession.TryTackle(p, _live, Ball, Config) && victim is int v)
                {
                    Stats.Tackles[(int)p.Team]++;
                    Tackled?.Invoke(p.Id, v);
                }
            }
        }

        /// <summary>
        /// Realistic finishing: shots drift off target more from distance, under a close defender, and when the
        /// shooter is running across the goal rather than facing it. Returned in metres on the goal line.
        /// </summary>
        private float ShotError(PlayerSim p)
        {
            var goal = Geometry.GoalCenter(p.Team.Other());
            float dist = Vector2.Distance(p.Pos, goal);
            float pressure = 0f;
            foreach (var o in _live)
                if (o.Team != p.Team) pressure = Math.Max(pressure, 1f - Vector2.Distance(o.Pos, p.Pos) / Config.ShotPressureRadius);
            var toGoal = VecUtil.SafeNormalize(goal - p.Pos, p.Facing);
            float bodyOff = 1f - Math.Max(0f, Vector2.Dot(p.Facing, toGoal)); // 0 facing goal .. 1 side-on or worse
            float spread = (Config.ShotErrorBase + Config.ShotErrorPressure * pressure + Config.ShotErrorBody * bodyOff) * dist / 12f;
            return (float)(_rng.NextDouble() * 2.0 - 1.0) * spread;
        }

        private void Kick(PlayerSim p, Vector3 velocity, KickKind kind)
        {
            if (kind == KickKind.Shot)
            {
                float boost = 1f + Config.LinkShotBonus * Links.Charge(p.Team);
                velocity = new Vector3(velocity.X * boost, velocity.Y, velocity.Z * boost);
            }
            _passFrom = kind == KickKind.Pass ? p.Id : -1;
            Possession.Kick(p, Ball, velocity, Config);
            if (kind == KickKind.Pass) Stats.Passes[(int)p.Team]++; else Stats.Shots[(int)p.Team]++;
            Kicked?.Invoke();
            KickedBy?.Invoke(p.Id, kind);
        }

        /// <summary>DUO LINK: a loose ball crossing a team's active link either charges it (own ball, "threading") or is absorbed (opponents' ball).</summary>
        private void CheckLinkCrossings(Vector2 from, Vector2 to)
        {
            if (Ball.Position.Y > Config.LinkMaxBallHeight || Possession.LastTouchId == null) return;
            Team toucher = _players[Possession.LastTouchId.Value].Team;
            for (int t = 0; t < 2; t++)
            {
                var team = (Team)t;
                if (!Links.IsActive(team, this)) continue;
                DuoLinks.Endpoints(team, this, out var a, out var b);
                if (!DuoLinks.Crosses(from, to, a, b)) continue;
                if (team == toucher)
                {
                    var v = Ball.Velocity;
                    Ball.Velocity = new Vector3(v.X * Config.LinkThreadBoost, v.Y, v.Z * Config.LinkThreadBoost);
                    if (Links.Add(team, Config)) LinkCharged?.Invoke(team, Links.Charge(team));
                }
                else
                {
                    var v = Ball.Velocity;
                    float k = 1f - Config.LinkAbsorb;
                    Ball.Velocity = new Vector3(v.X * k, v.Y, v.Z * k);
                    LinkAbsorbed?.Invoke(team);
                }
            }
        }

        /// <summary>DUO LINK: a completed pass charges the link; losing the ball to the opponents breaks it.</summary>
        private void UpdateLinkPossession(int? ownerBefore)
        {
            int? owner = Possession.OwnerId;
            if (owner == null || owner == ownerBefore) return;
            var p = _players[owner.Value];
            // Winning the ball weakens the other pair's link by one level.
            if (Links.Charge(p.Team.Other()) > 0) Links.Weaken(p.Team.Other());
            if (_passFrom >= 0 && _passFrom != p.Id && _players[_passFrom].Team == p.Team && Links.IsActive(p.Team, this))
            {
                if (Links.Add(p.Team, Config)) LinkCharged?.Invoke(p.Team, Links.Charge(p.Team));
            }
            _passFrom = -1;
        }

        private void StartShootout()
        {
            ExtraState = Penalties;
            Shootout = new Shootout { KickingTeam = Team.Blue };
            Possession.Reset();
            SetPhase(MatchPhase.Shootout, 0f);
            SetupPenalty();
        }

        /// <summary>Places the kicker behind the ball on the spot, the keeper on the line and everyone else aside.</summary>
        private void SetupPenalty()
        {
            var so = Shootout;
            Team kicking = so.KickingTeam;
            Team keeping = kicking.Other();
            int nth = TeamSize == 1 ? 0 : so.Kicks[(int)kicking];
            so.KickerId = Shootout.PlayerFor(kicking, nth);
            so.KeeperId = Shootout.PlayerFor(keeping, nth);
            so.Stage = ShootoutStage.Setup;
            so.StageTimer = Config.ShootoutSetupSeconds;
            so.DiveSide = 0;
            float attack = kicking.AttackSign();
            float spotX = attack * (Geometry.HalfLength - Config.PenaltyDistance);
            for (int i = 0; i < _players.Length; i++)
            {
                var p = _players[i];
                p.Vel = Vector2.Zero;
                p.StunTimer = 0f;
                p.KickLockout = 0f;
                p.ShootCharge = 0f;
                p.TackleCooldown = Config.TackleCooldown;
                if (i == so.KickerId)
                {
                    p.Pos = new Vector2(spotX - attack * Config.DribbleOffset, 0f);
                    p.Facing = new Vector2(attack, 0f);
                }
                else if (i == so.KeeperId)
                {
                    p.Pos = new Vector2(attack * (Geometry.HalfLength - 0.5f), 0f);
                    p.Facing = new Vector2(-attack, 0f);
                }
                else
                {
                    p.Pos = new Vector2(-attack * 2f + (i % 2 == 0 ? -1f : 1f), p.Team == Team.Blue ? -Geometry.HalfWidth + 1f : Geometry.HalfWidth - 1f);
                    p.Facing = new Vector2(attack, 0f);
                }
            }
            Ball.Place(new Vector3(spotX, Config.BallRadius, 0f));
            Possession.GiveTo(so.KickerId);
            KickoffCount++; // views snap instead of sliding
        }

        private void StepShootout(PlayerInput[] inputs, float dt)
        {
            var so = Shootout;
            var kicker = _players[so.KickerId];
            var keeper = _players[so.KeeperId];
            so.StageTimer -= dt;
            switch (so.Stage)
            {
                case ShootoutStage.Setup:
                    if (so.StageTimer <= 0f) { so.Stage = ShootoutStage.Aim; so.StageTimer = Config.ShootoutAimSeconds; }
                    break;

                case ShootoutStage.Aim:
                {
                    var input = inputs[so.KickerId];
                    bool timeout = so.StageTimer <= 0f;
                    if (input.ShootHeld && !timeout)
                    {
                        kicker.ShootCharge = Math.Min(Config.ShotChargeTime, kicker.ShootCharge + dt);
                        break;
                    }
                    if (kicker.ShootCharge <= 0f && !timeout) break;
                    if (timeout) kicker.ShootCharge = Math.Max(kicker.ShootCharge, Config.ShotChargeTime * 0.4f);
                    // The keeper commits to a side as the ball is struck.
                    float dive = inputs[so.KeeperId].Move.Y;
                    so.DiveSide = dive > 0.3f ? 1 : dive < -0.3f ? -1 : 0;
                    keeper.Pos = new Vector2(keeper.Pos.X, so.DiveSide * Config.KeeperDive);
                    var v = Actions.ShotVelocity(kicker, kicker.ShootCharge, Geometry, Config, input.Move, input.AimOffset);
                    Possession.Kick(kicker, Ball, v, Config);
                    kicker.KickLockout = Config.ShootoutFlightSeconds;
                    Stats.Shots[(int)kicker.Team]++;
                    Kicked?.Invoke();
                    KickedBy?.Invoke(kicker.Id, KickKind.Shot);
                    so.Stage = ShootoutStage.Flight;
                    so.StageTimer = Config.ShootoutFlightSeconds;
                    break;
                }

                case ShootoutStage.Flight:
                {
                    var r = Possession.StepLooseBall(Ball, _live, Geometry, Config, dt);
                    if (r.HitPost) BallHitPost?.Invoke();
                    Possession.Update(Ball, _live, Config, dt);
                    bool saved = Possession.OwnerId == keeper.Id;
                    bool scored = r.GoalAgainst == keeper.Team;
                    float speed = new Vector2(Ball.Velocity.X, Ball.Velocity.Z).Length();
                    if (scored || saved || so.StageTimer <= 0f || (speed < 0.5f && Ball.Position.Y <= Config.BallRadius + 0.01f))
                    {
                        Possession.Release();
                        so.LastScored = scored;
                        so.Kicks[(int)so.KickingTeam]++;
                        if (scored)
                        {
                            so.Goals[(int)so.KickingTeam]++;
                            LastGoalTeam = so.KickingTeam;
                            GoalScored?.Invoke(so.KickingTeam);
                        }
                        so.Stage = ShootoutStage.Result;
                        so.StageTimer = Config.ShootoutResultSeconds;
                    }
                    break;
                }

                case ShootoutStage.Result:
                    if (so.StageTimer > 0f) break;
                    if (so.Decided(Config.ShootoutKicks) != null) { EndMatch(); break; }
                    so.KickingTeam = so.KickingTeam.Other();
                    SetupPenalty();
                    break;
            }
        }

        private void EndMatch()
        {
            Team? winner = ScoreBlue > ScoreRed ? Team.Blue : ScoreRed > ScoreBlue ? Team.Red : (Team?)null;
            if (Shootout != null && Shootout.Decided(Config.ShootoutKicks) is Team so) winner = so;
            Result = new MatchResult { Winner = winner, ScoreBlue = ScoreBlue, ScoreRed = ScoreRed, Stats = Stats, ShootoutBlue = Shootout?.Goals[0], ShootoutRed = Shootout?.Goals[1] };
            SetPhase(MatchPhase.FullTime, 0f);
            FullTime?.Invoke(Result);
        }
    }
}
