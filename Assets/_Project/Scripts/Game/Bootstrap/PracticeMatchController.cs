using System.Collections;
using MFR.Core;
using MFR.Core.Net;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// Builds and runs an offline Practice match: the human (Blue) with an AI teammate against two AI opponents.
    /// Needs no network at all.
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

        private const Team Human = Team.Blue;
        private readonly PlayerInput[] _inputs = new PlayerInput[4];
        private BotBrain[] _brains;
        private MatchWorld _world;
        private MatchFeedback _feedback;

        private void Awake()
        {
            Current = this;
            GameSettings.ApplyGraphics();
            AudioDirector.Ensure().StartMatchAmbience();

            var config = MatchConfig.Default;
            config.MatchSeconds = OverrideSeconds ?? GameSettings.MatchMinutes * 60f;
            var difficulty = OverrideDifficulty ?? GameSettings.Difficulty;
            int seed = System.Environment.TickCount;
            var sim = new MatchSim(config, seed, new MatchOptions { TeamSize = OverrideTeamSize ?? GameSettings.TeamSize });

            Runner = gameObject.AddComponent<TickRunner>();
            Runner.Init(sim);

            var looks = new Loadout[4];
            looks[0] = ProfileStore.Current.Loadout;
            for (int i = 1; i < 4; i++) looks[i] = FootballerView.RandomLoadout(seed + i * 7);
            _world = MatchWorld.Build(config, Runner, looks);

            Switcher = new ControlSwitcher(0);
            var opp = DifficultyProfile.For(difficulty);
            var mate = DifficultyProfile.For(Difficulty.Normal);
            _brains = new BotBrain[4];
            for (int i = 0; i < 4; i++)
                _brains[i] = new BotBrain(i, sim.Players[i].Team == Human ? mate : opp, seed * 31 + i);

            _world.Camera.Target = () =>
            {
                var p = Runner.PlayerPosition(Switcher.ControlledId);
                return Vector3.Lerp(p, Runner.BallPosition, 0.7f); // broadcast cameras follow the ball
            };
            _world.Camera.Snap();

            Hud = gameObject.AddComponent<HudController>();
            Hud.Runner = Runner;
            Hud.ControlledId = () => Switcher.ControlledId;
            Hud.WorldScore = _world.Stadium.ScoreboardText;
            Hud.WorldClock = _world.Stadium.ScoreboardClock;
            Hud.Build();

            Pause = gameObject.AddComponent<PauseMenu>();
            Pause.Runner = Runner;
            Pause.Hud = Hud;
            Pause.Build();
            Hud.OnPause = Pause.Open;

            Results = gameObject.AddComponent<ResultsScreen>();

            _feedback = new MatchFeedback(_world, Runner, id => id == Switcher.ControlledId, t => t == Human);
            Runner.InputProvider = ProvideInputs;
            HookEvents(sim);
            if (!OverrideSeconds.HasValue && config.LinkEnabled) DuoLinkIntro.ShowOnce(this, Runner, Hud);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private PlayerInput[] ProvideInputs()
        {
            var sim = Runner.Sim;
            var human = Hud.Input != null ? Hud.Input.Read() : default;
            Switcher.Update(sim, Human, human.SwitchPressed);
            human.SwitchPressed = false;
            for (int i = 0; i < 4; i++)
                _inputs[i] = i == Switcher.ControlledId ? human : _brains[i].Think(sim, sim.Config.Dt);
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
            sim.LinkCharged += (team, level) => _feedback.LinkCharge(team, level, Hud);
            sim.LinkAbsorbed += _feedback.LinkAbsorb;
            sim.DuoStrike += team =>
            {
                _feedback.DuoStrike(team, Hud);
                StartCoroutine(SlowMo(0.6f));
            };
            sim.GoalScored += team =>
            {
                _feedback.Goal(team, Hud);
                StartCoroutine(SlowMo(0.3f));
            };
            sim.FullTime += result =>
            {
                AudioDirector.Instance?.PlayFullTime();
                var reward = ProfileStore.Record(result, Human, false, 0, 0);
                StartCoroutine(ShowResultsSoon(result, reward));
            };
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
            Results.Show(result, Human, reward, ResultsScreen.Buttons.Practice);
        }
    }
}
