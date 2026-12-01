using System.Collections;
using MFR.Core;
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
        public FootballerView[] Footballers { get; private set; }
        public BallView BallView { get; private set; }
        public MatchCamera MatchCam { get; private set; }

        /// <summary>Overrides for tests: match length and difficulty (otherwise read from GameSettings).</summary>
        public static float? OverrideSeconds;
        public static Difficulty? OverrideDifficulty;

        private const Team Human = Team.Blue;
        private readonly PlayerInput[] _inputs = new PlayerInput[4];
        private BotBrain[] _brains;
        private FxSpawner _fx;
        private CrowdAnimator _crowd;

        private void Awake()
        {
            Current = this;
            GameSettings.ApplyGraphics();
            AudioDirector.Ensure().StartMatchAmbience();

            var config = MatchConfig.Default;
            config.MatchSeconds = OverrideSeconds ?? GameSettings.MatchMinutes * 60f;
            var difficulty = OverrideDifficulty ?? GameSettings.Difficulty;
            int seed = System.Environment.TickCount;
            var sim = new MatchSim(config, seed);

            MatchEnvironment.Setup();
            var world = new GameObject("World").transform;
            var pitch = PitchBuilder.Build(config, world);
            var stadium = StadiumBuilder.Build(config, world);
            _crowd = stadium.Crowd;

            Runner = gameObject.AddComponent<TickRunner>();
            Runner.Init(sim);

            Footballers = new FootballerView[4];
            for (int i = 0; i < 4; i++)
                Footballers[i] = FootballerView.Create(Runner, i, sim.Players[i].Team, seed + i * 7, world);
            BallView = BallView.Create(Runner, world);

            Switcher = new ControlSwitcher(0);
            var opp = DifficultyProfile.For(difficulty);
            var mate = DifficultyProfile.For(Difficulty.Normal);
            _brains = new BotBrain[4];
            for (int i = 0; i < 4; i++)
                _brains[i] = new BotBrain(i, sim.Players[i].Team == Human ? mate : opp, seed * 31 + i);

            MatchCam = MatchCamera.Create();
            MatchCam.Target = () =>
            {
                var p = Runner.PlayerPosition(Switcher.ControlledId);
                return Vector3.Lerp(p, Runner.BallPosition, 0.5f);
            };
            MatchCam.Snap();

            _fx = FxSpawner.Create(world);

            Hud = gameObject.AddComponent<HudController>();
            Hud.Runner = Runner;
            Hud.ControlledId = () => Switcher.ControlledId;
            Hud.WorldScore = stadium.ScoreboardText;
            Hud.WorldClock = stadium.ScoreboardClock;
            Hud.Build();

            Pause = gameObject.AddComponent<PauseMenu>();
            Pause.Runner = Runner;
            Pause.Hud = Hud;
            Pause.Build();
            Hud.OnPause = Pause.Open;

            Results = gameObject.AddComponent<ResultsScreen>();

            var celebration = gameObject.AddComponent<GoalCelebration>();
            celebration.Runner = Runner;
            celebration.Camera = MatchCam;
            celebration.Fx = _fx;
            celebration.Crowd = _crowd;
            celebration.Hud = Hud;
            celebration.NetBlue = pitch.transform.Find("Goal_Blue")?.GetComponent<GoalNet>();
            celebration.NetRed = pitch.transform.Find("Goal_Red")?.GetComponent<GoalNet>();
            celebration.Bind();

            Runner.InputProvider = ProvideInputs;
            HookEvents(sim);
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

            // Crowd and sound swell when the ball is near a goal.
            var sim = Runner.Sim;
            if (sim.Phase == MatchPhase.Playing)
            {
                var b = sim.Ball.Position;
                float nearGoal = Mathf.InverseLerp(12f, 2f, sim.Geometry.HalfLength - Mathf.Abs(b.X));
                if (nearGoal > 0f)
                {
                    _crowd.Excite(nearGoal * 0.6f);
                    AudioDirector.Instance?.Excite(nearGoal * 0.5f);
                }
            }
        }

        private bool IsHumanPlayer(int id) => id == Switcher.ControlledId;

        private void HookEvents(MatchSim sim)
        {
            sim.KickedBy += (id, kind) =>
            {
                Footballers[id].PlayKick();
                var ballPos = Runner.BallPosition;
                var v = sim.Ball.Velocity;
                float power = Mathf.InverseLerp(sim.Config.PassSpeedMin, sim.Config.ShotSpeedMax, new System.Numerics.Vector2(v.X, v.Z).Length());
                _fx.KickDust(ballPos, power);
                if (kind == KickKind.Shot)
                {
                    AudioDirector.Instance?.PlayKick(power);
                    if (IsHumanPlayer(id)) Haptics.Play(Haptics.Strength.Medium);
                    if (power > 0.6f) MatchCam.Shake(0.12f);
                }
                else
                {
                    AudioDirector.Instance?.PlayPass();
                    if (IsHumanPlayer(id)) Haptics.Play(Haptics.Strength.Light);
                }
            };
            sim.TackleAttempted += id => Footballers[id].PlayTackle();
            sim.Tackled += (tackler, victim) =>
            {
                _fx.TackleFlash(Runner.PlayerPosition(victim));
                AudioDirector.Instance?.PlayTackle();
                if (sim.Players[tackler].Team == Human) Haptics.Play(Haptics.Strength.Heavy);
                _crowd.Excite(0.5f);
            };
            sim.BallHitPost += () =>
            {
                AudioDirector.Instance?.PlayPost();
                MatchCam.Shake(0.45f);
                _crowd.Excite(0.8f);
                AudioDirector.Instance?.Excite(0.7f);
            };
            sim.PhaseChanged += phase =>
            {
                if (phase == MatchPhase.Playing) AudioDirector.Instance?.PlayWhistle();
            };
            sim.FullTime += result =>
            {
                AudioDirector.Instance?.PlayFullTime();
                StartCoroutine(ShowResultsSoon(result));
            };
        }

        private IEnumerator ShowResultsSoon(MatchResult result)
        {
            Hud.SetControlsVisible(false);
            Hud.Input?.ResetState();
            yield return new WaitForSecondsRealtime(1.6f);
            Results.Show(result, Human);
        }
    }
}
