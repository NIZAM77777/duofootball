using System.Collections;
using MFR.Core;
using MFR.Core.Net;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Builds and runs an offline Practice match: the human (Blue) with AI teammates against AI opponents, 1v1 to
    /// 4v4, with an AI goalkeeper in each goal. Also hosts the guided tutorial. Needs no network at all.
    /// </summary>
    public sealed class PracticeMatchController : MonoBehaviour
    {
        public static PracticeMatchController Current { get; private set; }

        public TickRunner Runner { get; private set; }
        public MatchSim Sim => Runner != null ? Runner.Sim : null;
        public HudController Hud { get; private set; }
        public PauseMenu Pause { get; private set; }
        public ResultsScreen Results { get; private set; }
        public ControlSwitcher Switcher { get; private set; }
        public FootballerView[] Footballers => _world.Footballers;
        public BallView BallView => _world.Ball;
        public MatchCamera MatchCam => _world.Camera;

        /// <summary>Overrides for tests: match length and difficulty (otherwise read from GameSettings).</summary>
        public static float? OverrideSeconds;
        public static Difficulty? OverrideDifficulty;
        public static int? OverrideTeamSize;
        /// <summary>Developer videos: bots play every footballer, the human's too.</summary>
        public static bool DemoMode;
        /// <summary>Set by SceneFlow.ToTutorial: this match is the guided tutorial.</summary>
        public static bool TutorialRequested;
        public TutorialDirector Tutorial { get; private set; }

        private const Team Human = Team.Blue;
        private readonly PlayerInput[] _inputs = new PlayerInput[Squad.MaxPlayers];
        private BotBrain[] _brains;
        private MatchWorld _world;
        private MatchFeedback _feedback;
        private bool _cup;

        private void Awake()
        {
            Current = this;
            GameSettings.ApplyGraphics();
            AudioDirector.Ensure().StartMatchAmbience();

            bool tutorial = TutorialRequested;
            TutorialRequested = false;
            int teamSize = tutorial ? 2 : OverrideTeamSize ?? GameSettings.TeamSize;
            var config = MatchConfig.ForFormat(teamSize, keepers: true);
            config.MatchSeconds = tutorial ? 15f * 60f : OverrideSeconds ?? GameSettings.MatchMinutes * 60f;
            // A cup tie: the round sets how good the rivals are, and there has to be a winner.
            _cup = CupRun.Active && !tutorial && !DemoMode;
            CupRun.Active = false;
            var difficulty = tutorial ? Difficulty.Easy : OverrideDifficulty ?? (_cup ? CupRun.DifficultyOf(CupRun.Round) : GameSettings.Difficulty);
            int seed = System.Environment.TickCount;
            var sim = new MatchSim(config, seed, new MatchOptions { TeamSize = teamSize, Keepers = true, ResolveDraws = _cup });

            Runner = gameObject.AddComponent<TickRunner>();
            // The tutorial always runs at normal pace so its lessons feel the same for everyone.
            Runner.Pace = tutorial ? 1f : GameSettings.PaceOf(GameSettings.GameSpeed);
            Runner.Init(sim);

            var looks = new Loadout[Squad.MaxPlayers];
            looks[0] = ProfileStore.Current.Loadout;
            for (int i = 1; i < looks.Length; i++) looks[i] = FootballerView.RandomLoadout(seed + i * 7);
            _world = MatchWorld.Build(config, Runner, looks);

            Switcher = new ControlSwitcher(0);
            var opp = DifficultyProfile.For(difficulty);
            var mate = DifficultyProfile.For(DemoMode ? Difficulty.Hard : Difficulty.Normal);
            _brains = new BotBrain[Squad.MaxPlayers];
            for (int i = 0; i < _brains.Length; i++)
                _brains[i] = new BotBrain(i, sim.Players[i].Team == Human ? mate : opp, seed * 31 + i);

            // Frame the space between your footballer and the ball, and ease back as they drift apart.
            _world.Camera.Target = () => Vector3.Lerp(Runner.PlayerPosition(Switcher.ControlledId), Runner.BallPosition, 0.55f);
            _world.Camera.Spread = () => FlatDistance(Runner.PlayerPosition(Switcher.ControlledId), Runner.BallPosition);
            _world.Camera.Snap();

            Hud = gameObject.AddComponent<HudController>();
            Hud.Runner = Runner;
            Hud.ControlledId = () => Switcher.ControlledId;
            Hud.WorldScore = _world.Stadium.ScoreboardText;
            Hud.WorldClock = _world.Stadium.ScoreboardClock;
            if (_cup) { Hud.BlueName = "YOU"; Hud.RedName = CupRun.Opponent.Code; }
            Hud.Build();
            if (_cup) Hud.ShowPop($"{CupRun.RoundNames[CupRun.Round]}  -  {CupRun.Opponent.Name}", Palette.Gold, 3.2f);

            Pause = gameObject.AddComponent<PauseMenu>();
            Pause.Runner = Runner;
            Pause.Hud = Hud;
            Pause.Build();
            Hud.OnPause = Pause.Open;

            Results = gameObject.AddComponent<ResultsScreen>();

            _feedback = new MatchFeedback(_world, Runner, id => id == Switcher.ControlledId, t => t == Human);
            Runner.InputProvider = ProvideInputs;
            HookEvents(sim);
            if (tutorial) Tutorial = TutorialDirector.Begin(this);
            CrazyGames.Init();
            CrazyGames.GameplayStart();
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            CrazyGames.GameplayStop();
        }

        private PlayerInput[] ProvideInputs()
        {
            var sim = Runner.Sim;
            var human = Hud.Input != null ? Hud.Input.Read() : default;
            Switcher.Update(sim, Human, human.SwitchPressed);
            human.SwitchPressed = false;
            for (int i = 0; i < _inputs.Length; i++)
            {
                if (!sim.Players[i].Active) { _inputs[i] = default; continue; }
                if (i == Switcher.ControlledId && !DemoMode) { _inputs[i] = human; continue; }
                var bot = _brains[i].Think(sim, sim.Config.Dt);
                _inputs[i] = Tutorial != null && !Tutorial.BotMayAct(i) ? default : bot;
            }
            return _inputs;
        }

        private void LateUpdate()
        {
            for (int i = 0; i < Footballers.Length; i++) Footballers[i].Controlled = i == Switcher.ControlledId;
            _feedback.Ambience();
        }

        private void HookEvents(MatchSim sim)
        {
            sim.KickedBy += _feedback.Kick;
            sim.TackleAttempted += _feedback.TackleAttempt;
            sim.Tackled += _feedback.Tackle;
            sim.BallHitPost += _feedback.Post;
            sim.PhaseChanged += _feedback.Phase;
            sim.SlideStarted += _feedback.Slide;
            sim.SkillUsed += (id, move) => _feedback.Skill(id, move, Hud);
            sim.Saved += id => _feedback.Save(id, Hud);
            sim.GoalScored += team =>
            {
                _feedback.Goal(team, Hud);
                StartCoroutine(SlowMo(0.3f));
            };
            sim.FullTime += result =>
            {
                if (Tutorial != null) return;
                AudioDirector.Instance?.PlayFullTime();
                CrazyGames.GameplayStop();
                if (result.Winner == Human) CrazyGames.HappyTime();
                var reward = ProfileStore.Record(result, Human, false, 0, 0);
                if (_cup)
                {
                    int prize = CupRun.Report(result.Winner == Human);
                    if (prize > 0)
                    {
                        ProfileStore.Current.Coins += prize;
                        ProfileStore.Save();
                        reward.CoinsGained += prize;
                    }
                }
                StartCoroutine(ShowResultsSoon(result, reward));
            };
        }

        internal static float FlatDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private IEnumerator SlowMo(float seconds)
        {
            Runner.TimeScale = 0.3f;
            yield return new WaitForSecondsRealtime(seconds);
            Runner.TimeScale = 1f;
        }

        private IEnumerator ShowResultsSoon(MatchResult result, MatchReward reward)
        {
            Hud.SetControlsVisible(false);
            Hud.Input?.ResetState();
            yield return new WaitForSecondsRealtime(1.6f);
            Results.RedName = Hud.RedName;
            Results.Show(result, Human, reward, _cup ? ResultsScreen.Buttons.Cup : ResultsScreen.Buttons.Practice);
        }
    }
}
