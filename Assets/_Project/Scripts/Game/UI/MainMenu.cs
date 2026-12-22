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

        private GameObject _home, _practice, _settings, _friends, _ranked, _locker, _lobby, _howTo, _toast, _quit, _cup;
        private Text _toastText, _profileText;
        private RectTransform _safe;
        /// <summary>The walkthrough opens by itself once per launch at most.</summary>
        private static bool _introShown;
        private TickRunner _runner;
        private BotBrain[] _brains;
        private readonly PlayerInput[] _inputs = new PlayerInput[Squad.MaxPlayers];
        private MatchCamera _cam;
        /// <summary>This menu was never built: the scene is on its way to the guided match.</summary>
        private bool _skipped;

        private void Awake()
        {
            Current = this;
            CrazyGames.Init();
            // A brand-new player on the web lands straight in the guided match: skip building the menu and its
            // stadium first (the portal counts everything before play starts as loading time).
            if (Platform.IsWeb && !_introShown && !GameSettings.TutorialDone && Invites.Pending == null
                && !CrazyGames.PeekInstantMultiplayer() && (OnlineSession.Instance == null || !OnlineSession.Instance.Active))
            {
                _introShown = true;
                _skipped = true;
                SceneFlow.ToTutorial();
                return;
            }
            CrazyGames.GameplayStop();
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
            // Started from CrazyGames' multiplayer button: straight into a fresh room friends can join.
            else if (CrazyGames.TakeInstantMultiplayer() && Platform.FriendsAvailable && (s == null || !s.Active)) HostFriendsRoom();
            // A brand-new player: the how-to-play walkthrough first, then the guided practice match.
            // On the web the cards are skipped: the player lands straight in the guided match, because the portal
            // counts the time until play starts as loading time. The cards stay under HOW TO PLAY.
            else if (!GameSettings.TutorialDone && !_introShown && (s == null || !s.Active) && !ScreenshotMode)
                ShowIntro();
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
            s.PlayerName = string.IsNullOrEmpty(CrazyGames.Username) ? p.Name : CrazyGames.Username;
            s.Token = WebPeer.TabToken(p.Token);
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
            var config = MatchConfig.ForFormat(2, keepers: true);
            config.MatchSeconds = 100000f;
            config.KickoffCountdown = 0.5f;
            var sim = new MatchSim(config, 99, new MatchOptions { TeamSize = 2, Keepers = true });
            MatchEnvironment.Setup();
            var world = new GameObject("World").transform;
            PitchBuilder.Build(config, world);
            StadiumBuilder.Build(config, world);
            _runner = gameObject.AddComponent<TickRunner>();
            _runner.Init(sim);
            for (int i = 0; i < Squad.MaxPlayers; i++)
                if (sim.Players[i].Active) FootballerView.Create(_runner, i, sim.Players[i].Team, FootballerView.RandomLoadout(40 + i * 3), world);
            BallView.Create(_runner, world);
            _brains = new BotBrain[Squad.MaxPlayers];
            for (int i = 0; i < _brains.Length; i++) _brains[i] = new BotBrain(i, DifficultyProfile.For(Difficulty.Normal), 500 + i);
            _runner.InputProvider = () =>
            {
                for (int i = 0; i < _inputs.Length; i++) _inputs[i] = sim.Players[i].Active ? _brains[i].Think(_runner.Sim, config.Dt) : default;
                return _inputs;
            };
            _cam = MatchCamera.Create();
            _cam.Distance = 40f;
            _cam.Pitch = 26f;
            _cam.FollowSharpness = 0.8f;
            _cam.Target = () => _runner.BallPosition;
            _cam.Snap();
        }

        /// <summary>The very first PLAY goes straight into the guided tutorial; after that, to match setup.</summary>
        /// <summary>The cup needs the basics too: a new player learns them first.</summary>
        private void OnCup()
        {
            if (!GameSettings.TutorialDone) SceneFlow.ToTutorial();
            else Show(_cup);
        }

        public void OpenCup() => Show(_cup);

        private void OnPlay()
        {
            if (!GameSettings.TutorialDone) SceneFlow.ToTutorial();
            else Show(_practice);
        }

        private void BuildUi()
        {
            var canvas = Ui.Canvas("Menu", 10);
            var safe = Ui.SafeArea(canvas.transform);
            _safe = safe;

            var home = Ui.Rect("Home", safe);
            Ui.Stretch(home);
            _home = home.gameObject;
            var shade = Ui.Image("Shade", home, new Color(0.02f, 0.04f, 0.12f, 0.38f));
            Ui.Stretch(shade.rectTransform);

            // Title, top left.
            var title = Ui.Rect("Title", home);
            Ui.Place(title, new Vector2(0f, 1f), new Vector2(100, -80), new Vector2(980, 330), new Vector2(0f, 1f));
            var t1 = Ui.Text("Mini", title, "GOAL RUSH", 96, Color.white, TextAnchor.UpperLeft);
            Ui.Place(t1.rectTransform, new Vector2(0f, 1f), Vector2.zero, new Vector2(980, 120), new Vector2(0f, 1f));
            t1.GetComponent<Outline>().effectDistance = new Vector2(5, -5);
            var t2 = Ui.Text("Rivals", title, "ARENA", 170, Palette.Gold, TextAnchor.UpperLeft);
            Ui.Place(t2.rectTransform, new Vector2(0f, 1f), new Vector2(0, -76), new Vector2(980, 200), new Vector2(0f, 1f));
            t2.GetComponent<Outline>().effectDistance = new Vector2(7, -7);
            var tag = Ui.Text("Tag", title, "Arcade football  -  1v1 up to 4v4", 40, new Color(1f, 1f, 1f, 0.88f), TextAnchor.UpperLeft, FontStyle.Italic);
            Ui.Place(tag.rectTransform, new Vector2(0f, 1f), new Vector2(8, -290), new Vector2(980, 50), new Vector2(0f, 1f));

            // Player card, bottom left.
            var chip = Ui.Panel("Profile", home, new Color(0.07f, 0.1f, 0.2f, 0.8f));
            Ui.Place(chip.rectTransform, new Vector2(0f, 0f), new Vector2(100, 100), new Vector2(720, 140), new Vector2(0f, 0f));
            _profileText = Ui.Text("Text", chip.transform, "", 40, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, false);
            _profileText.supportRichText = true;
            Ui.Stretch(_profileText.rectTransform, 30f);

            var ver = Ui.Text("Version", home, $"v{Application.version}", 24, new Color(1f, 1f, 1f, 0.45f), TextAnchor.LowerLeft, FontStyle.Normal, false);
            Ui.Place(ver.rectTransform, new Vector2(0f, 0f), new Vector2(104, 40), new Vector2(400, 40), new Vector2(0f, 0f));

            // Sound on/off, top right: one click from anywhere on the home screen.
            Button mute = null;
            mute = Ui.Button("Mute", home, "", Ui.ButtonGrey, () =>
            {
                bool on = !(GameSettings.Sound || GameSettings.Music);
                GameSettings.Sound = on;
                GameSettings.Music = on;
                PaintMute(mute);
            }, 34);
            Ui.Place((RectTransform)mute.transform, new Vector2(1f, 1f), new Vector2(-100, -70), new Vector2(240, 90), new Vector2(1f, 1f));
            PaintMute(mute);
            if (!Platform.IsWeb)
            {
                // Browsers can't close their own tab, so the web build leaves leaving to the page.
                var quit = Ui.Button("Quit", home, "QUIT", new Color(0.78f, 0.27f, 0.27f), () => Show(_quit), 34);
                Ui.Place((RectTransform)quit.transform, new Vector2(1f, 1f), new Vector2(-364, -70), new Vector2(200, 90), new Vector2(1f, 1f));
            }

            // Buttons, right: one big PLAY, then the rest.
            var stack = Ui.Rect("Buttons", home);
            Ui.Place(stack, new Vector2(1f, 0.5f), new Vector2(-100, -40), new Vector2(640, 800), new Vector2(1f, 0.5f));
            var v = Ui.VStack(stack, 22);
            v.childAlignment = TextAnchor.MiddleCenter;
            Ui.Size(Ui.Button("Practice", stack, "PLAY", Ui.ButtonGreen, OnPlay, 72), 170);
            if (Platform.OnlineAvailable)
            {
                Ui.Size(Ui.Button("Quick", stack, "QUICK MATCH", Ui.ButtonBlue, StartQuickMatch, 44), 104);
                Ui.Size(Ui.Button("Friends", stack, "PLAY WITH FRIENDS", new Color(0.55f, 0.4f, 0.95f), () => Show(_friends), 44), 104);
                Ui.Size(Ui.Button("Ranked", stack, "RANKED", new Color(0.95f, 0.55f, 0.15f), () => Show(_ranked), 44), 104);
            }
            else if (Platform.FriendsAvailable)
            {
                // Browser: one tap opens a room, then the invite link brings friends in (no codes to type).
                Ui.Size(Ui.Button("Friends", stack, "PLAY WITH FRIENDS", new Color(0.55f, 0.4f, 0.95f), HostFriendsRoom, 44), 112);
            }
            var pair = Ui.Rect("Pair", stack);
            Ui.HStack(pair, 22);
            Ui.Size(pair, 104);
            Ui.Button("Cup", pair, "ARENA CUP", new Color(0.86f, 0.62f, 0.1f), OnCup, 40);
            Ui.Button("Locker", pair, "LOCKER ROOM", new Color(0.15f, 0.62f, 0.68f), () => Show(_locker), 40);
            var pair2 = Ui.Rect("Pair2", stack);
            Ui.HStack(pair2, 22);
            Ui.Size(pair2, 104);
            Ui.Button("HowTo", pair2, "HOW TO PLAY", Ui.ButtonBlue, () => Show(_howTo), 40);
            Ui.Button("Settings", pair2, "SETTINGS", Ui.ButtonGrey, () => Show(_settings), 40);

            _practice = PracticeSetup.Create(safe, () => Show(_home)).gameObject;
            _cup = CupPanel.Create(safe, () => Show(_home)).gameObject;
            if (Platform.FriendsAvailable)
                _lobby = LobbyPanel.Create(safe, () => Show(_home)).gameObject;
            if (Platform.OnlineAvailable)
            {
                _friends = FriendsPanel.Create(safe, () => Show(_home), () => Show(_lobby)).gameObject;
                _ranked = RankedPanel.Create(safe, () => Show(_home), () => Show(_lobby)).gameObject;
            }
            _locker = LockerRoom.Create(safe, () => Show(_home)).gameObject;
            _settings = BuildSettingsPanel(safe);
            _howTo = HowToPlay.Create(safe, () => Show(_home)).gameObject;
            if (!Platform.IsWeb) _quit = BuildQuitPanel(safe);

            var toast = Ui.Panel("Toast", safe, new Color(0.6f, 0.15f, 0.15f, 0.95f));
            Ui.Place(toast.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(1300, 100), new Vector2(0.5f, 1f));
            _toastText = Ui.Text("Text", toast.transform, "", 34, Color.white);
            _toastText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Stretch(_toastText.rectTransform, 16f);
            _toast = toast.gameObject;
            _toast.SetActive(false);
            Show(_home);
        }

        private static void PaintMute(Button b)
        {
            bool on = GameSettings.Sound || GameSettings.Music;
            Ui.SetLabel(b, on ? "SOUND ON" : "SOUND OFF");
            b.GetComponent<Image>().color = on ? Ui.ButtonGrey : new Color(0.55f, 0.25f, 0.28f);
        }

        /// <summary>The illustrated how-to-play walkthrough (leads into the guided practice match).</summary>
        public void ShowIntro()
        {
            if (_safe == null || _safe.GetComponentInChildren<IntroTutorial>() != null) return;
            _introShown = true;
            Show(null);
            _home.SetActive(false);
            IntroTutorial.Show(_safe, () => Show(_home));
        }

        /// <summary>Developer screenshot/cover runs drive the menus themselves.</summary>
        private static bool ScreenshotMode
        {
            get
            {
                var args = System.Environment.GetCommandLineArgs();
                return System.Array.IndexOf(args, "-mfrshots") >= 0 || System.Array.IndexOf(args, "-mfrcover") >= 0 || System.Array.IndexOf(args, "-mfrvideo") >= 0;
            }
        }

        /// <summary>Opens a private friends room (the web build's PLAY WITH FRIENDS).</summary>
        private void HostFriendsRoom()
        {
            var s = OnlineSession.Ensure();
            if (!s.Active)
            {
                PrepareOnline();
                s.Host(MatchMode.Friends, 3);
            }
            Show(_lobby);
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
            if (_skipped) return;
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f) _toast.SetActive(false);
            }
            if (_profileText != null)
            {
                var p = ProfileStore.Current;
                string rank = Platform.OnlineAvailable ? $"  ·  {p.Tier.ToString().ToUpper()} {p.Rating}" : "";
                _profileText.text = $"{p.Name}\n<size=28><color=#FFD133>LEVEL {p.Level}</color>{rank}  ·  {p.Coins} COINS</size>";
            }
        }

        private GameObject BuildSettingsPanel(Transform parent)
        {
            var panel = Ui.Card("Settings", parent, "SETTINGS", new Vector2(1060, 900), 0);
            var stack = Ui.Rect("Stack", panel.transform);
            Ui.Place(stack, new Vector2(0.5f, 1f), new Vector2(0, -Ui.TitleBarHeight - 36), new Vector2(900, 560), new Vector2(0.5f, 1f));
            Ui.VStack(stack, 22);

            Toggle(stack, "SOUND", () => GameSettings.Sound, v => GameSettings.Sound = v);
            Toggle(stack, "MUSIC", () => GameSettings.Music, v => GameSettings.Music = v);
            if (Platform.HasHaptics)
                Toggle(stack, "VIBRATION", () => GameSettings.Haptics, v => { GameSettings.Haptics = v; if (v) Haptics.Play(Haptics.Strength.Medium); });

            string[] q = { "LOW", "MEDIUM", "HIGH" };
            var gfx = Ui.LabeledRow(stack, "GRAPHICS", 96, 300);
            var gfxButtons = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                gfxButtons[i] = Ui.Button(q[i], gfx, q[i], Ui.ChipOff, () =>
                {
                    GameSettings.Graphics = k;
                    for (int j = 0; j < 3; j++) gfxButtons[j].GetComponent<Image>().color = j == GameSettings.Graphics ? Ui.ChipOn : Ui.ChipOff;
                }, 36);
            }
            for (int j = 0; j < 3; j++) gfxButtons[j].GetComponent<Image>().color = j == GameSettings.Graphics ? Ui.ChipOn : Ui.ChipOff;

            // Size of the on-screen joystick and buttons (only where they are shown: phones and tablets).
            if (Platform.WantsTouchControls)
            {
                string[] sizes = { "SMALL", "MEDIUM", "LARGE" };
                var touch = Ui.LabeledRow(stack, "BUTTON SIZE", 96, 300);
                var sizeButtons = new Button[3];
                for (int i = 0; i < 3; i++)
                {
                    int k = i;
                    sizeButtons[i] = Ui.Button(sizes[i], touch, sizes[i], Ui.ChipOff, () =>
                    {
                        GameSettings.ControlSize = k;
                        for (int j = 0; j < 3; j++) sizeButtons[j].GetComponent<Image>().color = j == GameSettings.ControlSize ? Ui.ChipOn : Ui.ChipOff;
                    }, 32);
                }
                for (int j = 0; j < 3; j++) sizeButtons[j].GetComponent<Image>().color = j == GameSettings.ControlSize ? Ui.ChipOn : Ui.ChipOff;
            }

            var back = Ui.Button("Back", panel.transform, "DONE", Ui.ButtonGreen, () => Show(_home), 46);
            Ui.Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(420, 110), new Vector2(0.5f, 0f));
            return panel.gameObject;
        }

        /// <summary>"Quit the game?" with YES / NO.</summary>
        private GameObject BuildQuitPanel(Transform parent)
        {
            var card = Ui.Card("Quit", parent, "QUIT GAME?", new Vector2(900, 520), 0);
            var text = Ui.Text("Body", card.transform, "Your progress is saved. See you on the pitch!", 36, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal, false);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -Ui.TitleBarHeight - 40), new Vector2(780, 110), new Vector2(0.5f, 1f));
            var row = Ui.Rect("Actions", card.transform);
            Ui.Place(row, new Vector2(0.5f, 0f), new Vector2(0, 45), new Vector2(760, 120), new Vector2(0.5f, 0f));
            Ui.HStack(row, 30);
            Ui.Button("No", row, "STAY", Ui.ButtonGreen, () => Show(_home), 44);
            Ui.Button("Yes", row, "QUIT", new Color(0.78f, 0.27f, 0.27f), QuitGame, 44);
            return card.gameObject;
        }

        private static void QuitGame()
        {
            OnlineSession.Instance?.Leave();
            PlayerPrefs.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>A settings row: name on the left, an ON / OFF switch on the right.</summary>
        private static void Toggle(Transform parent, string label, System.Func<bool> get, System.Action<bool> set)
        {
            var controls = Ui.LabeledRow(parent, label, 96, 300);
            Button b = null;
            b = Ui.Button(label, controls, "", Color.gray, () =>
            {
                set(!get());
                Paint(b, get());
            }, 40);
            Paint(b, get());
        }

        private static void Paint(Button b, bool on)
        {
            Ui.SetLabel(b, on ? "ON" : "OFF");
            b.GetComponent<Image>().color = on ? Ui.ButtonGreen : new Color(0.5f, 0.26f, 0.3f);
        }

        private void Show(GameObject panel)
        {
            if (panel == null) panel = _home; // e.g. an online screen in the offline web build
            foreach (var p in new[] { _home, _practice, _cup, _settings, _friends, _ranked, _locker, _lobby, _howTo, _quit })
                if (p != null) p.SetActive(p == panel);
        }

        /// <summary>Joins the room from an invite link that opened the app.</summary>
        public void JoinPendingInvite()
        {
            var code = Invites.TakePending();
            if (code == null || !Platform.FriendsAvailable) return;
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
        public void OpenSettings() => Show(_settings);
        public void OpenHowTo() => Show(_howTo);
        public void OpenRanked() => Show(_ranked);
        public void OpenFriends() => Show(_friends);
        public void OpenLobby() => Show(_lobby);
    }
}
