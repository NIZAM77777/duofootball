using MFR.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>
    /// Title screen over a live bot-vs-bot match in the stadium. PRACTICE works offline; the online modes explain
    /// that they arrive in the next update (no dead buttons); SETTINGS covers sound, music, haptics and graphics.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        public static MainMenu Current { get; private set; }

        private GameObject _home, _practice, _online, _settings;
        private TickRunner _runner;
        private BotBrain[] _brains;
        private readonly PlayerInput[] _inputs = new PlayerInput[4];
        private MatchCamera _cam;

        private void Awake()
        {
            Current = this;
            GameSettings.ApplyGraphics();
            AudioDirector.Ensure().StartMenuAmbience();
            BuildBackdrop();
            BuildUi();
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        private void BuildBackdrop()
        {
            var config = MatchConfig.Default;
            config.MatchSeconds = 100000f;
            config.KickoffCountdown = 0.5f;
            var sim = new MatchSim(config, 99);
            MatchEnvironment.Setup();
            var world = new GameObject("World").transform;
            PitchBuilder.Build(config, world);
            StadiumBuilder.Build(config, world);
            _runner = gameObject.AddComponent<TickRunner>();
            _runner.Init(sim);
            for (int i = 0; i < 4; i++) FootballerView.Create(_runner, i, sim.Players[i].Team, 40 + i * 3, world);
            BallView.Create(_runner, world);
            _brains = new BotBrain[4];
            for (int i = 0; i < 4; i++) _brains[i] = new BotBrain(i, DifficultyProfile.For(Difficulty.Normal), 500 + i);
            _runner.InputProvider = () =>
            {
                for (int i = 0; i < 4; i++) _inputs[i] = _brains[i].Think(_runner.Sim, config.Dt);
                return _inputs;
            };
            _cam = MatchCamera.Create();
            _cam.Distance = 36f;
            _cam.Pitch = 40f;
            _cam.FollowSharpness = 0.8f;
            _cam.Target = () => _runner.BallPosition;
            _cam.Snap();
        }

        private void BuildUi()
        {
            var canvas = Ui.Canvas("Menu", 10);
            var safe = Ui.SafeArea(canvas.transform);

            // Home.
            var home = Ui.Rect("Home", safe);
            Ui.Stretch(home);
            _home = home.gameObject;
            var shade = Ui.Image("Shade", home, new Color(0.02f, 0.04f, 0.12f, 0.45f));
            Ui.Stretch(shade.rectTransform);

            var title = Ui.Rect("Title", home);
            Ui.Place(title, new Vector2(0f, 1f), new Vector2(110, -90), new Vector2(1000, 330), new Vector2(0f, 1f));
            var t1 = Ui.Text("Mini", title, "MINI FOOTBALL", 96, Color.white, TextAnchor.UpperLeft);
            Ui.Place(t1.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(1000, 120), new Vector2(0f, 1f));
            t1.GetComponent<Outline>().effectDistance = new Vector2(5, -5);
            var t2 = Ui.Text("Rivals", title, "RIVALS", 170, Palette.Gold, TextAnchor.UpperLeft);
            Ui.Place(t2.rectTransform, new Vector2(0f, 1f), new Vector2(0, -100), new Vector2(1000, 200), new Vector2(0f, 1f));
            t2.GetComponent<Outline>().effectDistance = new Vector2(7, -7);
            var tag = Ui.Text("Tag", title, "2v2 arcade football", 40, new Color(1f, 1f, 1f, 0.85f), TextAnchor.UpperLeft, FontStyle.Italic);
            Ui.Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(8, -290), new Vector2(1000, 50), new Vector2(0f, 1f));

            var stack = Ui.Rect("Buttons", home);
            Ui.Place(stack, new Vector2(1f, 0.5f), new Vector2(-110, -30), new Vector2(620, 760), new Vector2(1f, 0.5f));
            Ui.VStack(stack, 22);
            Ui.Size(Ui.Button("Practice", stack, "PRACTICE", new Color(0.2f, 0.78f, 0.35f), () => Show(_practice), 58), 150);
            Ui.Size(Ui.Button("Quick", stack, "QUICK MATCH", new Color(0.2f, 0.5f, 0.95f), () => Show(_online), 46), 112);
            Ui.Size(Ui.Button("Friends", stack, "PLAY WITH FRIENDS", new Color(0.55f, 0.4f, 0.95f), () => Show(_online), 46), 112);
            Ui.Size(Ui.Button("Ranked", stack, "RANKED", new Color(0.95f, 0.55f, 0.15f), () => Show(_online), 46), 112);
            Ui.Size(Ui.Button("Settings", stack, "SETTINGS", new Color(0.35f, 0.38f, 0.5f), () => Show(_settings), 46), 112);

            var ver = Ui.Text("Version", home, $"v{Application.version} · Practice works offline", 26, new Color(1f, 1f, 1f, 0.5f), TextAnchor.LowerLeft, FontStyle.Normal);
            Ui.Place(ver.rectTransform, new Vector2(0f, 0f), new Vector2(40, 30), new Vector2(900, 40), new Vector2(0f, 0f));

            _practice = PracticeSetup.Create(safe, () => Show(_home)).gameObject;
            _online = BuildOnlinePanel(safe);
            _settings = BuildSettingsPanel(safe);
            Show(_home);
        }

        private GameObject BuildOnlinePanel(Transform parent)
        {
            var panel = Ui.Panel("Online", parent, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 560));
            Ui.Place(Ui.Text("Title", panel.transform, "COMING SOON", 80, Palette.Gold).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -90), new Vector2(900, 100));
            var body = Ui.Text("Body", panel.transform,
                "Online play arrives in the next update:\nQuick Match, Play with Friends (room codes) and Ranked.\n\nFor now, sharpen your skills in Practice!",
                40, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal);
            Ui.Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(900, 240));
            var row = Ui.Rect("Row", panel.transform);
            Ui.Place(row, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(760, 120), new Vector2(0.5f, 0f));
            Ui.HStack(row, 30);
            Ui.Button("Back", row, "BACK", new Color(0.35f, 0.38f, 0.5f), () => Show(_home), 44);
            Ui.Button("Practice", row, "GO PRACTISE", new Color(0.2f, 0.78f, 0.35f), () => Show(_practice), 44);
            return panel.gameObject;
        }

        private GameObject BuildSettingsPanel(Transform parent)
        {
            var panel = Ui.Panel("Settings", parent, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 800));
            Ui.Place(Ui.Text("Title", panel.transform, "SETTINGS", 80, Color.white).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -80), new Vector2(900, 100));
            var stack = Ui.Rect("Stack", panel.transform);
            Ui.Place(stack, new Vector2(0.5f, 1f), new Vector2(0, -160), new Vector2(820, 480), new Vector2(0.5f, 1f));
            Ui.VStack(stack, 18);

            Toggle(stack, "SOUND", () => GameSettings.Sound, v => GameSettings.Sound = v);
            Toggle(stack, "MUSIC", () => GameSettings.Music, v => GameSettings.Music = v);
            Toggle(stack, "HAPTICS", () => GameSettings.Haptics, v => { GameSettings.Haptics = v; if (v) Haptics.Play(Haptics.Strength.Medium); });

            string[] q = { "LOW", "MEDIUM", "HIGH" };
            Button gfx = null;
            gfx = Ui.Button("Graphics", stack, "", new Color(0.25f, 0.28f, 0.4f), () =>
            {
                GameSettings.Graphics = (GameSettings.Graphics + 1) % 3;
                Ui.SetLabel(gfx, $"GRAPHICS: {q[GameSettings.Graphics]}");
            }, 44);
            Ui.SetLabel(gfx, $"GRAPHICS: {q[GameSettings.Graphics]}");
            Ui.Size(gfx, 100);

            var back = Ui.Button("Back", panel.transform, "BACK", new Color(0.35f, 0.38f, 0.5f), () => Show(_home), 44);
            Ui.Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(400, 110), new Vector2(0.5f, 0f));
            return panel.gameObject;
        }

        private static void Toggle(Transform parent, string label, System.Func<bool> get, System.Action<bool> set)
        {
            Button b = null;
            b = Ui.Button(label, parent, "", Color.gray, () =>
            {
                set(!get());
                Paint(b, label, get());
            }, 44);
            Paint(b, label, get());
            Ui.Size(b, 100);
        }

        private static void Paint(Button b, string label, bool on)
        {
            Ui.SetLabel(b, $"{label}: {(on ? "ON" : "OFF")}");
            b.GetComponent<Image>().color = on ? new Color(0.2f, 0.65f, 0.4f) : new Color(0.45f, 0.25f, 0.28f);
        }

        private void Show(GameObject panel)
        {
            foreach (var p in new[] { _home, _practice, _online, _settings })
                if (p != null) p.SetActive(p == panel);
        }

        /// <summary>For tests and deep links: jump straight to the Practice setup.</summary>
        public void OpenPractice() => Show(_practice);
    }
}
