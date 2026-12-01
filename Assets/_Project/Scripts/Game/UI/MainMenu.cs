using MFR.Core;
using MFR.Core.Net;
using MFR.Core.Progress;
using MFR.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>
    /// Title screen over a live bot-vs-bot match in the stadium: Practice (offline), Quick Match, Play with Friends,
    /// Ranked, Locker Room and Settings.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        public static MainMenu Current { get; private set; }
        /// <summary>A message to show on arrival (e.g. why an online match ended).</summary>
        public static string PendingMessage;

        private GameObject _home, _practice, _settings, _friends, _ranked, _locker, _lobby, _toast;
        private Text _toastText, _profileText;
        private TickRunner _runner;
        private BotBrain[] _brains;
        private readonly PlayerInput[] _inputs = new PlayerInput[4];
        private MatchCamera _cam;

        private void Awake()
        {
            Current = this;
            GameSettings.ApplyGraphics();
            AudioDirector.Ensure().StartMenuAmbience();
            ProfileStore.SyncFromCloud();
            BuildBackdrop();
            BuildUi();

            var s = OnlineSession.Instance;
            if (s != null)
            {
                s.MatchStarted += OnOnlineMatchStarted;
                s.Ended += OnOnlineEnded;
                if (s.Active) Show(_lobby);
            }
            if (Invites.Pending != null) JoinPendingInvite();
            if (!string.IsNullOrEmpty(PendingMessage))
            {
                Toast(PendingMessage);
                PendingMessage = null;
            }
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
            var s = OnlineSession.Instance;
            if (s != null)
            {
                s.MatchStarted -= OnOnlineMatchStarted;
                s.Ended -= OnOnlineEnded;
            }
        }

        /// <summary>Copies the local profile into the online session before hosting or joining.</summary>
        public static void PrepareOnline()
        {
            var s = OnlineSession.Ensure();
            var p = ProfileStore.Current;
            s.PlayerName = p.Name;
            s.Token = p.Token;
            s.Loadout = p.Loadout;
            s.Rating = p.Rating;
            if (Current != null)
            {
                s.MatchStarted -= Current.OnOnlineMatchStarted;
                s.MatchStarted += Current.OnOnlineMatchStarted;
                s.Ended -= Current.OnOnlineEnded;
                s.Ended += Current.OnOnlineEnded;
            }
        }

        private void OnOnlineMatchStarted(MatchSim sim) => SceneFlow.ToOnlineMatch();

        private void OnOnlineEnded(string reason)
        {
            if (this == null) return;
            if (_lobby != null && _lobby.activeSelf) Show(_home);
            if (!string.IsNullOrEmpty(reason)) Toast(reason);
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
            for (int i = 0; i < 4; i++) FootballerView.Create(_runner, i, sim.Players[i].Team, FootballerView.RandomLoadout(40 + i * 3), world);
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
            var tag = Ui.Text("Tag", title, "2v2 arcade football · link up with your teammate", 40, new Color(1f, 1f, 1f, 0.85f), TextAnchor.UpperLeft, FontStyle.Italic);
            Ui.Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(8, -290), new Vector2(1000, 50), new Vector2(0f, 1f));

            var chip = Ui.Panel("Profile", home, new Color(0.07f, 0.1f, 0.2f, 0.75f));
            Ui.Place(chip.rectTransform, new Vector2(0f, 0f), new Vector2(110, 110), new Vector2(760, 150), new Vector2(0f, 0f));
            _profileText = Ui.Text("Text", chip.transform, "", 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Stretch(_profileText.rectTransform, 24f);

            var stack = Ui.Rect("Buttons", home);
            Ui.Place(stack, new Vector2(1f, 0.5f), new Vector2(-110, -20), new Vector2(620, 900), new Vector2(1f, 0.5f));
            Ui.VStack(stack, 18);
            Ui.Size(Ui.Button("Practice", stack, "PRACTICE", new Color(0.2f, 0.78f, 0.35f), () => Show(_practice), 56), 140);
            Ui.Size(Ui.Button("Quick", stack, "QUICK MATCH", new Color(0.2f, 0.5f, 0.95f), StartQuickMatch, 44), 104);
            Ui.Size(Ui.Button("Friends", stack, "PLAY WITH FRIENDS", new Color(0.55f, 0.4f, 0.95f), () => Show(_friends), 44), 104);
            Ui.Size(Ui.Button("Ranked", stack, "RANKED", new Color(0.95f, 0.55f, 0.15f), () => Show(_ranked), 44), 104);
            Ui.Size(Ui.Button("Locker", stack, "LOCKER ROOM", new Color(0.15f, 0.65f, 0.7f), () => Show(_locker), 44), 104);
            Ui.Size(Ui.Button("Settings", stack, "SETTINGS", new Color(0.35f, 0.38f, 0.5f), () => Show(_settings), 44), 104);

            var ver = Ui.Text("Version", home, $"v{Application.version}", 26, new Color(1f, 1f, 1f, 0.5f), TextAnchor.LowerLeft, FontStyle.Normal);
            Ui.Place(ver.rectTransform, new Vector2(0f, 0f), new Vector2(40, 30), new Vector2(900, 40), new Vector2(0f, 0f));

            _practice = PracticeSetup.Create(safe, () => Show(_home)).gameObject;
            _friends = FriendsPanel.Create(safe, () => Show(_home), () => Show(_lobby)).gameObject;
            _ranked = RankedPanel.Create(safe, () => Show(_home), () => Show(_lobby)).gameObject;
            _locker = LockerRoom.Create(safe, () => Show(_home)).gameObject;
            _lobby = LobbyPanel.Create(safe, () => Show(_home)).gameObject;
            _settings = BuildSettingsPanel(safe);

            var toast = Ui.Panel("Toast", safe, new Color(0.6f, 0.15f, 0.15f, 0.95f));
            Ui.Place(toast.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(1300, 100), new Vector2(0.5f, 1f));
            _toastText = Ui.Text("Text", toast.transform, "", 34, Color.white);
            _toastText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Stretch(_toastText.rectTransform, 16f);
            _toast = toast.gameObject;
            _toast.SetActive(false);
            Show(_home);
        }

        private void StartQuickMatch()
        {
            PrepareOnline();
            OnlineSession.Ensure().QuickMatch(MatchMode.Quick);
            Show(_lobby);
        }

        private float _toastTimer;

        public void Toast(string message)
        {
            if (_toast == null) return;
            _toastText.text = message;
            _toast.SetActive(true);
            _toastTimer = 5f;
        }

        private void Update()
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f) _toast.SetActive(false);
            }
            if (_profileText != null)
            {
                var p = ProfileStore.Current;
                _profileText.text = $"{p.Name}\n<size=28>LEVEL {p.Level}  ·  {p.Tier.ToString().ToUpper()} {p.Rating}  ·  {p.Coins} COINS</size>";
                _profileText.supportRichText = true;
            }
        }

        private GameObject BuildSettingsPanel(Transform parent)
        {
            var panel = Ui.Panel("Settings", parent, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 880));
            Ui.Place(Ui.Text("Title", panel.transform, "SETTINGS", 80, Color.white).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -80), new Vector2(900, 100));
            var stack = Ui.Rect("Stack", panel.transform);
            Ui.Place(stack, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(820, 560), new Vector2(0.5f, 1f));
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

            Button guide = null;
            guide = Ui.Button("Guide", stack, "SHOW DUO LINK GUIDE AGAIN", new Color(0.25f, 0.28f, 0.4f), () =>
            {
                DuoLinkIntro.ResetSeen();
                Ui.SetLabel(guide, "GUIDE SHOWS IN YOUR NEXT PRACTICE");
            }, 36);
            Ui.Size(guide, 90);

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
            foreach (var p in new[] { _home, _practice, _settings, _friends, _ranked, _locker, _lobby })
                if (p != null) p.SetActive(p == panel);
        }

        /// <summary>Joins the room from an invite link that opened the app.</summary>
        public void JoinPendingInvite()
        {
            var code = Invites.TakePending();
            if (code == null) return;
            JoinRoom(code);
        }

        public void JoinRoom(string code)
        {
            var s = OnlineSession.Ensure();
            if (s.Active)
            {
                if (s.RoomCodeShown == code) { Show(_lobby); return; }
                Toast("Leave your current room first, then open the invite again.");
                return;
            }
            PrepareOnline();
            s.Join(code);
            Show(_lobby);
        }

        /// <summary>For tests and deep links: jump straight to the Practice setup.</summary>
        public void OpenPractice() => Show(_practice);
        public void OpenLocker() => Show(_locker);
        public void OpenRanked() => Show(_ranked);
        public void OpenFriends() => Show(_friends);
        public void OpenLobby() => Show(_lobby);
    }
}
