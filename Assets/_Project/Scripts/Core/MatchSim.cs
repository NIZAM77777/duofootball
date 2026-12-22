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
        public readonly int[] Saves = new int[2];
        public readonly int[] Skills = new int[2];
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
    /// Ten footballer slots (see <see cref="Squad"/>): up to four outfielders a side plus a goalkeeper each.
    /// Blue defends −X, Red defends +X.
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
        /// <summary>The footballers actually on the pitch.</summary>
        private readonly PlayerSim[] _live;
        public IReadOnlyList<PlayerSim> LivePlayers => _live;
        /// <summary>Outfield footballers per side (1-4).</summary>
        public int TeamSize { get; }
        public bool HasKeepers { get; }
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
        /// <summary>(tackler id, victim id) on a successful tackle (standing or sliding).</summary>
        public event Action<int, int> Tackled;
        /// <summary>Tackler id on any attempted tackle (hit or miss).</summary>
        public event Action<int> TackleAttempted;
        /// <summary>A footballer went to ground in a sliding tackle.</summary>
        public event Action<int> SlideStarted;
        /// <summary>(footballer id, move) when a skill move is pulled off.</summary>
        public event Action<int, PlayerAction> SkillUsed;
        /// <summary>A goalkeeper caught or stopped an opponent's shot.</summary>
        public event Action<int> Saved;
        public event Action BallHitPost;
        public event Action BallHitWall;
        public event Action<MatchPhase> PhaseChanged;
        public event Action<MatchResult> FullTime;

        /// <summary>The footballer whose shot is in flight (for save detection), else -1.</summary>
        private int _shotBy = -1;
        /// <summary>Seeded randomness for shot accuracy under pressure (deterministic per seed).</summary>
        private readonly Random _rng;

        public MatchSim(MatchConfig c, int seed, MatchOptions options = null)
        {
            Options = options ?? new MatchOptions();
            _rng = new Random(seed);
            Config = c ?? throw new ArgumentNullException(nameof(c));
            Geometry = new PitchGeometry(c);
            Seed = seed;
            TeamSize = Squad.ClampTeamSize(Options.TeamSize);
            HasKeepers = Options.Keepers;
            Possession.DedicatedKeepers = HasKeepers;
            _players = new PlayerSim[Squad.MaxPlayers];
            var live = new List<PlayerSim>();
            for (int i = 0; i < _players.Length; i++)
            {
                var p = new PlayerSim(i, Squad.TeamOf(i), c);
                p.IsKeeper = Squad.IsKeeperSlot(i);
                // Unused slots stay in the arrays (so slot numbers never change) but sit off the pitch.
                p.Active = p.IsKeeper ? HasKeepers : Squad.OutfieldIndex(i) < TeamSize;
                _players[i] = p;
                if (p.Active) live.Add(p);
            }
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
            s.PassTarget = (sbyte)(Possession.PassTargetId ?? -1);
            s.PassTimer = Possession.PassTimer;
            s.LastScorer = (sbyte)(LastScorerId ?? -1);
            s.LastGoalTeam = (sbyte)(LastGoalTeam.HasValue ? (int)LastGoalTeam.Value : -1);
            s.BallPos = Ball.Position;
            s.BallVel = Ball.Velocity;
            s.BallSpin = Ball.Spin;
            s.Extra = ExtraState;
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
                d.Active = p.Active;
                d.Pos = p.Pos; d.Vel = p.Vel; d.Facing = p.Facing;
                d.Stamina = p.Stamina; d.StunTimer = p.StunTimer; d.TackleCooldown = p.TackleCooldown;
                d.KickLockout = p.KickLockout; d.ShootCharge = p.ShootCharge;
                d.Sprinting = p.IsSprinting; d.Exhausted = p.Exhausted;
                d.Action = p.Action; d.ActionTimer = p.ActionTimer; d.ActionDir = p.ActionDir;
                d.SkillCooldown = p.SkillCooldown; d.EvadeTimer = p.EvadeTimer; d.HoldTime = p.HoldTime; d.TouchPhase = p.TouchPhase;
            }
            for (int t = 0; t < 2; t++)
            {
                s.Shots[t] = (short)Stats.Shots[t];
                s.Passes[t] = (short)Stats.Passes[t];
                s.Tackles[t] = (short)Stats.Tackles[t];
                s.Saves[t] = (short)Stats.Saves[t];
                s.Skills[t] = (short)Stats.Skills[t];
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
            Possession.RestorePass(s.PassTarget >= 0 ? s.PassTarget : (int?)null, s.PassTimer);
            LastScorerId = s.LastScorer >= 0 ? s.LastScorer : (int?)null;
            LastGoalTeam = s.LastGoalTeam >= 0 ? (Team)s.LastGoalTeam : (Team?)null;
            Ball.Position = s.BallPos;
            Ball.Velocity = s.BallVel;
            Ball.Spin = s.BallSpin;
            ExtraState = s.Extra;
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
                if (!p.Active) continue; // benched: stays parked off the pitch
                p.Pos = d.Pos; p.Vel = d.Vel; p.Facing = d.Facing;
                p.Stamina = d.Stamina; p.StunTimer = d.StunTimer; p.TackleCooldown = d.TackleCooldown;
                p.KickLockout = d.KickLockout; p.ShootCharge = d.ShootCharge;
                p.IsSprinting = d.Sprinting; p.Exhausted = d.Exhausted;
                p.Action = d.Action; p.ActionTimer = d.ActionTimer; p.ActionDir = d.ActionDir;
                p.SkillCooldown = d.SkillCooldown; p.EvadeTimer = d.EvadeTimer; p.HoldTime = d.HoldTime; p.TouchPhase = d.TouchPhase;
            }
            for (int t = 0; t < 2; t++)
            {
                Stats.Shots[t] = s.Shots[t];
                Stats.Passes[t] = s.Passes[t];
                Stats.Tackles[t] = s.Tackles[t];
                Stats.Saves[t] = s.Saves[t];
                Stats.Skills[t] = s.Skills[t];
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

        /// <summary>
        /// Where a team's k-th outfielder lines up for kickoff, as (metres back from halfway, sideways).
        /// 1v1 and 2v2 keep their original spots; bigger squads add a second line.
        /// </summary>
        public Vector2 FormationSpot(int k)
        {
            float d = Config.KickoffDistance, s = Config.KickoffSideOffset;
            switch (TeamSize)
            {
                case 1: return new Vector2(d, 0f);
                case 2: return new Vector2(d, k == 0 ? -s : s);
                case 3: return k == 0 ? new Vector2(d, 0f) : new Vector2(d + 5f, k == 1 ? -6f : 6f);
                default:
                    if (k < 2) return new Vector2(d, k == 0 ? -s : s);
                    return new Vector2(d + 6f, k == 2 ? -7f : 7f);
            }
        }

        /// <summary>Puts everyone on their kickoff spots and starts the countdown.</summary>
        private void SetupKickoff(Team kicking)
        {
            KickoffTeam = kicking;
            KickoffCount++;
            Ball.Place(new Vector3(0f, Config.BallRadius, 0f));
            Possession.Reset();
            _shotBy = -1;
            for (int i = 0; i < _players.Length; i++)
            {
                var p = _players[i];
                float side = p.Team == Team.Blue ? -1f : 1f;
                ResetBody(p);
                if (!p.Active)
                {
                    p.Pos = new Vector2(side * (Geometry.HalfLength + 8f), -(Geometry.HalfWidth + 8f)); // never simulated
                    continue;
                }
                if (p.IsKeeper)
                {
                    p.Pos = new Vector2(side * (Geometry.HalfLength - 1.2f), 0f);
                }
                else
                {
                    int k = Squad.OutfieldIndex(i);
                    var spot = FormationSpot(k);
                    p.Pos = new Vector2(side * spot.X, spot.Y);
                    if (k == 0 && p.Team == kicking) p.Pos = new Vector2(side * Config.KickoffTakerDistance, 0f);
                }
                p.Facing = new Vector2(p.Team.AttackSign(), 0f);
            }
            SetPhase(MatchPhase.Countdown, Config.KickoffCountdown);
        }

        private static void ResetBody(PlayerSim p)
        {
            p.Vel = Vector2.Zero;
            p.StunTimer = 0f;
            p.KickLockout = 0f;
            p.TackleCooldown = 0f;
            p.ShootCharge = 0f;
            p.IsSprinting = false;
            p.SkillCooldown = 0f;
            p.HoldTime = 0f;
            p.ClearAction();
        }

        private void SetPhase(MatchPhase phase, float timer)
        {
            Phase = phase;
            PhaseTimer = timer;
            PhaseChanged?.Invoke(phase);
        }

        /// <summary>The input for a slot; slots past the end of a short array get no input.</summary>
        private static PlayerInput InputFor(PlayerInput[] inputs, int id) => id < inputs.Length ? inputs[id] : default;

        /// <summary>
        /// Advances one tick. <paramref name="inputs"/> is indexed by slot id; it may be shorter than
        /// <see cref="Squad.MaxPlayers"/> (missing slots get no input).
        /// </summary>
        public void Step(PlayerInput[] inputs)
        {
            if (inputs == null) throw new ArgumentNullException(nameof(inputs));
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
            for (int i = 0; i < _live.Length; i++) _live[i].Step(ReceiveAssist(_live[i], InputFor(inputs, _live[i].Id)), dt, Config, Geometry);
            for (int i = 0; i < _live.Length; i++)
                for (int j = i + 1; j < _live.Length; j++)
                    PlayerSim.Separate(_live[i], _live[j], Config, Geometry);

            int? ownerBefore = Possession.OwnerId;

            // Put a carried ball at the carrier's feet for this tick before anyone kicks it.
            if (Possession.OwnerId != null) Possession.Update(Ball, _live, Config, dt);
            for (int i = 0; i < _live.Length; i++) DoActions(_live[i], InputFor(inputs, _live[i].Id), dt);
            StepSlides();

            Possession.Update(Ball, _live, Config, dt);
            Team? goalAgainst = null;
            if (Possession.OwnerId == null)
            {
                var r = Possession.StepLooseBall(Ball, _live, Geometry, Config, dt);
                if (r.HitPost) BallHitPost?.Invoke();
                if (r.HitWall) BallHitWall?.Invoke();
                goalAgainst = r.GoalAgainst;
                if (goalAgainst == null) Possession.Update(Ball, _live, Config, dt);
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
                _shotBy = -1;
                GoalScored?.Invoke(scorer);
                if (ExtraState == ExtraTime) EndMatch(); // golden goal
                else if (_ticksRemaining <= 0) TimeUp();
                else SetPhase(MatchPhase.GoalScored, Config.CelebrationSeconds);
                return;
            }

            UpdateKeepers(ownerBefore, dt);
            if (_ticksRemaining <= 0) TimeUp();
        }

        /// <summary>Saves, and a keeper may only hold the ball so long before it is played out automatically.</summary>
        private void UpdateKeepers(int? ownerBefore, float dt)
        {
            int? owner = Possession.OwnerId;
            if (owner != null && owner != ownerBefore)
            {
                var p = _players[owner.Value];
                if (p.IsKeeper && _shotBy >= 0 && _players[_shotBy].Team != p.Team)
                {
                    Stats.Saves[(int)p.Team]++;
                    Saved?.Invoke(p.Id);
                }
                _shotBy = -1;
            }
            for (int i = 0; i < _live.Length; i++)
            {
                var p = _live[i];
                if (!p.IsKeeper) continue;
                if (owner != p.Id) { p.HoldTime = 0f; continue; }
                p.HoldTime += dt;
                if (p.HoldTime < Config.KeeperHoldMax) continue;
                p.HoldTime = 0f;
                Distribute(p, Vector2.Zero);
            }
        }

        /// <summary>
        /// Receiving a pass: while the ball is on its way and the receiver's stick is idle, they run onto it
        /// themselves (any stick input takes over at once).
        /// </summary>
        private PlayerInput ReceiveAssist(PlayerSim p, PlayerInput input)
        {
            if (Possession.PassTargetId != p.Id || Possession.OwnerId != null || p.IsKeeper) return input;
            if (input.Move.LengthSquared() > 0.04f) return input;
            Vector2 to = Actions.ReceivePoint(Ball, p, Config) - p.Pos;
            float d = to.Length();
            if (d < 0.25f) return input;
            input.Move = to / d * Math.Min(1f, d / 1.2f + 0.35f);
            return input;
        }

        /// <summary>A pass to the best teammate (stick picks the direction), or a punt up the pitch if there is none.</summary>
        private void Distribute(PlayerSim p, Vector2 stick)
        {
            var targetId = Actions.PickPassTarget(p, _live, stick);
            if (targetId is int t)
            {
                Kick(p, Actions.PassVelocity(p, _players[t], _live, Config), KickKind.Pass);
                Possession.MarkPass(t, Config);
                return;
            }
            // No teammate (1v1): knock the ball on into space and chase it.
            var dir = p.Facing;
            Kick(p, new Vector3(dir.X * Config.KnockOnSpeed, 0f, dir.Y * Config.KnockOnSpeed), KickKind.Pass);
            p.KickLockout = Config.KickLockout * 0.6f;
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

        private void DoActions(PlayerSim p, PlayerInput input, float dt)
        {
            if (p.IsStunned) { p.ShootCharge = 0f; return; }
            if (p.Action != PlayerAction.None) return; // busy with a slide or a skill move

            if (Possession.OwnerId == p.Id)
            {
                if (input.SkillPressed && !p.IsKeeper && p.SkillCooldown <= 0f && p.KickLockout <= 0f)
                {
                    DoSkill(p, input.Move);
                    return;
                }
                if (input.PassPressed)
                {
                    p.HoldTime = 0f;
                    Distribute(p, input.Move);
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
                int? carrierId = Possession.OwnerId;
                bool closeToCarrier = carrierId is int cid && _players[cid].Team != p.Team &&
                                      Vector2.Distance(_players[cid].Pos, p.Pos) <= Config.TackleReach;
                // On the run and not already on top of the carrier: go to ground in a sliding tackle.
                if (!closeToCarrier && !p.IsKeeper && p.Vel.Length() >= Config.RunSpeed * 0.45f)
                {
                    var dir = input.Move.LengthSquared() > 0.04f ? input.Move : p.Facing;
                    p.StartSlide(dir, Config);
                    TackleAttempted?.Invoke(p.Id);
                    SlideStarted?.Invoke(p.Id);
                    return;
                }
                TackleAttempted?.Invoke(p.Id);
                if (Possession.TryTackle(p, _live, Ball, Config) && carrierId is int v)
                {
                    Stats.Tackles[(int)p.Team]++;
                    Tackled?.Invoke(p.Id, v);
                }
            }
        }

        /// <summary>
        /// A skill move chosen by the stick relative to the way the carrier faces: forward (or no stick) flicks a
        /// rainbow over the defender, sideways is a double touch, back is a drag-back. Both of the last two make
        /// a challenge in that moment miss.
        /// </summary>
        private void DoSkill(PlayerSim p, Vector2 stick)
        {
            var f = p.Facing;
            float fwd = Vector2.Dot(stick, f);
            float side = f.X * stick.Y - f.Y * stick.X; // + = to the facing's left
            PlayerAction skill;
            if (stick.LengthSquared() < 0.09f || fwd >= Math.Abs(side)) skill = PlayerAction.Rainbow;
            else if (fwd < -0.4f && -fwd > Math.Abs(side)) skill = PlayerAction.DragBack;
            else skill = PlayerAction.DoubleTouch;

            switch (skill)
            {
                case PlayerAction.Rainbow:
                {
                    // Flick the ball up and over, then run on to it.
                    var v = new Vector3(f.X * Config.RainbowForward, Config.RainbowUp, f.Y * Config.RainbowForward);
                    _shotBy = -1;
                    Possession.Kick(p, Ball, v, Config);
                    p.KickLockout = 0.35f;
                    p.StartSkill(PlayerAction.Rainbow, f, 0.45f, Config);
                    p.EvadeTimer = Config.EvadeSeconds;
                    Kicked?.Invoke();
                    break;
                }
                case PlayerAction.DoubleTouch:
                {
                    var across = new Vector2(-f.Y, f.X) * (side >= 0f ? 1f : -1f);
                    p.StartSkill(PlayerAction.DoubleTouch, across, Config.DoubleTouchSeconds, Config);
                    p.EvadeTimer = Config.EvadeSeconds;
                    break;
                }
                default:
                    p.StartSkill(PlayerAction.DragBack, -f, Config.DragBackSeconds, Config);
                    p.EvadeTimer = Config.EvadeSeconds * 0.8f;
                    break;
            }
            Stats.Skills[(int)p.Team]++;
            SkillUsed?.Invoke(p.Id, skill);
        }

        /// <summary>Every sliding footballer whose boot meets the ball knocks it on (and trips a carrier).</summary>
        private void StepSlides()
        {
            for (int i = 0; i < _live.Length; i++)
            {
                var p = _live[i];
                if (!p.IsSliding) continue;
                if (!Possession.SlideContact(p, _live, Ball, Config, out int? victim)) continue;
                _shotBy = -1;
                if (victim is int v)
                {
                    Stats.Tackles[(int)p.Team]++;
                    Tackled?.Invoke(p.Id, v);
                }
                Kicked?.Invoke();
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
                if (o.Team != p.Team && !o.IsKeeper) pressure = Math.Max(pressure, 1f - Vector2.Distance(o.Pos, p.Pos) / Config.ShotPressureRadius);
            var toGoal = VecUtil.SafeNormalize(goal - p.Pos, p.Facing);
            float bodyOff = 1f - Math.Max(0f, Vector2.Dot(p.Facing, toGoal)); // 0 facing goal .. 1 side-on or worse
            float spread = (Config.ShotErrorBase + Config.ShotErrorPressure * pressure + Config.ShotErrorBody * bodyOff) * dist / 12f;
            return (float)(_rng.NextDouble() * 2.0 - 1.0) * spread;
        }

        private void Kick(PlayerSim p, Vector3 velocity, KickKind kind)
        {
            _shotBy = kind == KickKind.Shot ? p.Id : -1;
            Possession.Kick(p, Ball, velocity, Config);
            if (kind == KickKind.Pass) Stats.Passes[(int)p.Team]++; else Stats.Shots[(int)p.Team]++;
            Kicked?.Invoke();
            KickedBy?.Invoke(p.Id, kind);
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
            int nth = so.Kicks[(int)kicking];
            so.KickerId = Shootout.KickerFor(kicking, nth, TeamSize);
            so.KeeperId = Shootout.KeeperFor(keeping, nth, TeamSize, HasKeepers);
            so.Stage = ShootoutStage.Setup;
            so.StageTimer = Config.ShootoutSetupSeconds;
            so.DiveSide = 0;
            float attack = kicking.AttackSign();
            float spotX = attack * (Geometry.HalfLength - Config.PenaltyDistance);
            int aside = 0;
            for (int i = 0; i < _players.Length; i++)
            {
                var p = _players[i];
                ResetBody(p);
                p.TackleCooldown = Config.TackleCooldown;
                if (!p.Active) continue;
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
                    // Everyone else waits on the halfway side of the area, along the touchline.
                    float x = -attack * 2f + (aside / 2) * -attack * 1.4f;
                    p.Pos = new Vector2(x, (aside % 2 == 0 ? -1f : 1f) * (Geometry.HalfWidth - 1f));
                    p.Facing = new Vector2(attack, 0f);
                    aside++;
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
                    var input = InputFor(inputs, so.KickerId);
                    bool timeout = so.StageTimer <= 0f;
                    if (input.ShootHeld && !timeout)
                    {
                        kicker.ShootCharge = Math.Min(Config.ShotChargeTime, kicker.ShootCharge + dt);
                        break;
                    }
                    if (kicker.ShootCharge <= 0f && !timeout) break;
                    if (timeout) kicker.ShootCharge = Math.Max(kicker.ShootCharge, Config.ShotChargeTime * 0.4f);
                    // The keeper commits to a side as the ball is struck.
                    float dive = InputFor(inputs, so.KeeperId).Move.Y;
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
                        else if (saved) Saved?.Invoke(keeper.Id);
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
