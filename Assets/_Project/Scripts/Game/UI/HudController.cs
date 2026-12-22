using MFR.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>
    /// In-match HUD: scoreboard and clock, 3-2-1-GO, GOAL! banner, shot-charge ring on SHOOT, sprint stamina,
    /// pause button, and the touch controls (sized in millimetres inside the safe area).
    /// </summary>
    public sealed class HudController : MonoBehaviour
    {
        public IMatchView Runner;
        public TouchInputSource Input { get; private set; }
        public System.Func<int> ControlledId;
        public System.Action OnPause;
        public Text WorldScore, WorldClock;
        /// <summary>Short team names on the scoreboards (the cup shows the rival club here).</summary>
        public string BlueName = "BLUE", RedName = "RED";

        private Text _blueScore, _redScore, _clock, _countdown, _banner, _bannerSub, _hint, _phaseLabel, _penalties, _prompt, _status;
        /// <summary>Online status line (connection, ping); empty hides it.</summary>
        public string Status = "";
        private Image _stamina, _staminaBack;
        // Floating over your footballer: a pointer, shot power while you hold SHOOT, sprint energy while it is low.
        private RectTransform _tag;
        private Image _tagArrow, _powerFill, _energyFill;
        private CanvasGroup _powerGroup, _energyGroup;
        private float _power, _powerHold;
        private Image[] _pointers;
        private Camera _cam;
        private Text _pop;
        private float _popTimer;
        private RectTransform _bannerRoot;
        private float _bannerTimer, _goTimer;
        private MatchPhase _lastPhase = MatchPhase.Countdown;
        private Canvas _info, _controls;
        private GameObject _hintRoot;
        private bool _controlsAllowed = true;
        private bool _tutorial;
        private GameObject _board;

        private const string KeyHelp =
            "<color=#FFD133>WASD</color> MOVE   <color=#FFD133>SHIFT</color> SPRINT   <color=#FFD133>J</color> PASS   " +
            "<color=#FFD133>HOLD SPACE</color> SHOOT   <color=#FFD133>I</color> SKILL   <color=#FFD133>L</color> TACKLE/SLIDE   <color=#FFD133>Q</color> SWITCH   <color=#FFD133>P</color> PAUSE";

        public void Build()
        {
            // Info layer (scales with screen).
            _info = Ui.Canvas("HUD", 10);
            _info.transform.SetParent(transform, false);
            var safe = Ui.SafeArea(_info.transform);

            var board = Ui.Panel("Scoreboard", safe, Palette.Panel);
            Ui.Place(board.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -14), new Vector2(560, 150));
            _board = board.gameObject;
            var blueChip = Ui.Image("BlueChip", board.transform, Palette.Blue, Textures.RoundedSprite());
            Ui.Place(blueChip.rectTransform, new Vector2(0f, 0.5f), new Vector2(18, 18), new Vector2(130, 62), new Vector2(0f, 0.5f));
            Ui.Stretch(Ui.Text("Name", blueChip.transform, BlueName, 34, Color.white).rectTransform);
            var redChip = Ui.Image("RedChip", board.transform, Palette.Red, Textures.RoundedSprite());
            Ui.Place(redChip.rectTransform, new Vector2(1f, 0.5f), new Vector2(-18, 18), new Vector2(130, 62), new Vector2(1f, 0.5f));
            Ui.Stretch(Ui.Text("Name", redChip.transform, RedName, 34, Color.white).rectTransform);
            _blueScore = Ui.Text("BlueScore", board.transform, "0", 64, Color.white);
            Ui.Place(_blueScore.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-70, 20), new Vector2(90, 80));
            Ui.Place(Ui.Text("Dash", board.transform, "-", 54, Color.white).rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 22), new Vector2(40, 80));
            _redScore = Ui.Text("RedScore", board.transform, "0", 64, Color.white);
            Ui.Place(_redScore.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(70, 20), new Vector2(90, 80));
            _clock = Ui.Text("Clock", board.transform, "3:00", 34, Palette.Gold);
            Ui.Place(_clock.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 8), new Vector2(200, 40));

            var pauseBtn = Ui.Button("Pause", safe, "II", new Color(1f, 1f, 1f, 0.22f), () => OnPause?.Invoke(), 48);
            Ui.Place((RectTransform)pauseBtn.transform, new Vector2(1f, 1f), new Vector2(-24, -24), new Vector2(110, 110));

            _countdown = Ui.Text("Countdown", safe, "", 220, Color.white);
            Ui.Place(_countdown.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(600, 300));

            _bannerRoot = Ui.Rect("GoalBanner", safe);
            Ui.Place(_bannerRoot, new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(1100, 360));
            _banner = Ui.Text("Goal", _bannerRoot, "GOAL!", 210, Palette.Gold);
            Ui.Place(_banner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1100, 240));
            _banner.GetComponent<Outline>().effectDistance = new Vector2(6, -6);
            _bannerSub = Ui.Text("Sub", _bannerRoot, "", 60, Color.white);
            Ui.Place(_bannerSub.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(1100, 90));
            _bannerRoot.gameObject.SetActive(false);

            // Skill moves, slide tackles and saves get a quick call-out.
            _pop = Ui.Text("Pop", safe, "", 60, Color.white);
            Ui.Place(_pop.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 240), new Vector2(1100, 90));

            _phaseLabel = Ui.Text("Phase", board.transform, "", 26, Palette.Gold);
            Ui.Place(_phaseLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, -26), new Vector2(400, 34));
            _penalties = Ui.Text("Penalties", safe, "", 54, Color.white);
            Ui.Place(_penalties.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -210), new Vector2(1100, 70));
            _prompt = Ui.Text("Prompt", safe, "", 40, Palette.Gold);
            Ui.Place(_prompt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -170), new Vector2(1400, 60));
            _status = Ui.Text("Status", safe, "", 28, new Color(1f, 0.85f, 0.5f));
            Ui.Place(_status.rectTransform, new Vector2(0f, 1f), new Vector2(30, -30), new Vector2(700, 40), new Vector2(0f, 1f));
            _status.alignment = TextAnchor.UpperLeft;

            // Keyboard help for the first seconds of a match (desktop only).
            var hintBg = Ui.Panel("Hint", safe, new Color(0.05f, 0.08f, 0.16f, 0.78f));
            Ui.Place(hintBg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(1760, 76), new Vector2(0.5f, 0f));
            _hint = Ui.Text("Text", hintBg.transform, KeyHelp, 28, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            _hint.supportRichText = true;
            Ui.Stretch(_hint.rectTransform, 10f);
            _hintRoot = hintBg.gameObject;

            // Controls layer: 70 units = screen height. PES-style layout: small joystick bottom-left, a tight
            // cluster bottom-right with SHOOT largest in the corner, PASS beside it, the rest arced around.
            _controls = Ui.Canvas("Controls", 5, physicalSize: true);
            _controls.transform.SetParent(transform, false);
            // Everything inside is drawn at the player's chosen BUTTON SIZE setting.
            var csafe = Ui.Rect("Scaled", Ui.SafeArea(_controls.transform));
            csafe.gameObject.AddComponent<ScaledFill>();
            Input = gameObject.AddComponent<TouchInputSource>();
            Input.Joystick = VirtualJoystick.Create(csafe);
            Input.Shoot = ActionButton.Create(csafe, "SHOOT", new Color(1f, 0.35f, 0.25f), 12f, new Vector2(-10.5f, 10.5f));
            Input.Pass = ActionButton.Create(csafe, "PASS", new Color(0.2f, 0.65f, 1f), 10f, new Vector2(-25f, 7.5f));
            Input.Tackle = ActionButton.Create(csafe, "TACKLE", new Color(1f, 0.7f, 0.15f), 9f, new Vector2(-23f, 21f));
            Input.Switch = ActionButton.Create(csafe, "SWITCH", new Color(0.65f, 0.5f, 1f), 8.5f, new Vector2(-9.5f, 25f));
            Input.Sprint = ActionButton.Create(csafe, "SPRINT", new Color(0.3f, 0.85f, 0.4f), 9f, new Vector2(-38.5f, 7f));
            Input.Skill = ActionButton.Create(csafe, "SKILL", new Color(1f, 0.4f, 0.75f), 9f, new Vector2(-36f, 19.5f));
            Input.Wire();
            _controls.gameObject.SetActive(Platform.WantsTouchControls);

            _staminaBack = Ui.Image("StaminaBack", Input.Sprint.transform, new Color(0f, 0f, 0f, 0.45f), Textures.RoundedSprite());
            Ui.Place(_staminaBack.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, 1.2f), new Vector2(8f, 1.3f), new Vector2(0.5f, 0f));
            _stamina = Ui.Image("Stamina", _staminaBack.transform, new Color(0.4f, 1f, 0.5f), Textures.RoundedSprite());
            _stamina.rectTransform.anchorMin = Vector2.zero;
            _stamina.rectTransform.anchorMax = new Vector2(1f, 1f);
            _stamina.rectTransform.pivot = new Vector2(0f, 0.5f);
            _stamina.rectTransform.offsetMin = _stamina.rectTransform.offsetMax = Vector2.zero;

            BuildPlayerTag();
        }

        private void BuildPlayerTag()
        {
            // Everything here sits under the rest of the HUD and is placed in screen pixels from the bottom-left.
            var root = _info.transform;
            _tag = Ui.Rect("PlayerTag", root);
            _tag.SetAsFirstSibling();
            Ui.Place(_tag, Vector2.zero, Vector2.zero, new Vector2(200f, 120f), new Vector2(0.5f, 0f));
            _tagArrow = Ui.Image("Arrow", _tag, Palette.Gold, Textures.ArrowSprite());
            Ui.Place(_tagArrow.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(36f, 30f), new Vector2(0.5f, 0f));
            _energyGroup = Bar("Energy", _tag, 44f, new Vector2(116f, 13f), out _energyFill);
            _powerGroup = Bar("Power", _tag, 64f, new Vector2(176f, 24f), out _powerFill);

            // Edge pointers to team-mates and the ball when they are out of the picture.
            _pointers = new Image[Squad.MaxPlayers + 1];
            for (int i = 0; i < _pointers.Length; i++)
            {
                var img = Ui.Image("Pointer", root, Color.white, Textures.ArrowSprite());
                img.rectTransform.SetAsFirstSibling();
                Ui.Place(img.rectTransform, Vector2.zero, Vector2.zero, new Vector2(44f, 38f), new Vector2(0.5f, 0.5f));
                img.gameObject.SetActive(false);
                _pointers[i] = img;
            }

            // A soft dark frame around the picture, under the controls so the buttons stay bright.
            var frame = Ui.Canvas("Frame", 1);
            frame.transform.SetParent(transform, false);
            Destroy(frame.GetComponent<GraphicRaycaster>());
            Ui.Stretch(Ui.Image("Vignette", frame.transform, new Color(0f, 0.02f, 0.06f, 0.5f), Textures.VignetteSprite()).rectTransform);
        }

        private static CanvasGroup Bar(string name, Transform parent, float y, Vector2 size, out Image fill)
        {
            var back = Ui.Image(name, parent, new Color(0.03f, 0.05f, 0.1f, 0.82f), Textures.RoundedSprite());
            Ui.Place(back.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, y), size, new Vector2(0.5f, 0f));
            fill = Ui.Image("Fill", back.transform, Color.white, Textures.RoundedSprite());
            var rt = fill.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = new Vector2(3f, 3f);
            rt.offsetMax = new Vector2(-3f, -3f);
            var group = back.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = group.interactable = false;
            return group;
        }

        private static readonly Color BarGreen = new Color(0.4f, 1f, 0.5f), BarAmber = new Color(1f, 0.82f, 0.2f), BarRed = new Color(1f, 0.36f, 0.28f);

        private void UpdatePlayerTag(MatchSim sim, int me, float dt)
        {
            if (_tag == null) return;
            if (_cam == null) _cam = Camera.main;
            var p = sim.Players[me];
            bool show = _cam != null && p.Active && _controlsAllowed;
            if (_tag.gameObject.activeSelf != show) _tag.gameObject.SetActive(show);
            float k = 1f / Mathf.Max(0.01f, _info.scaleFactor);
            int used = 0;
            if (show)
            {
                var head = _cam.WorldToScreenPoint(Runner.PlayerPosition(me) + Vector3.up * 2.2f);
                _tag.anchoredPosition = new Vector2(head.x, head.y) * k;
                _tagArrow.rectTransform.anchoredPosition = new Vector2(0f, Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4.5f)) * 7f);

                float charge = Mathf.Clamp01(p.ShootCharge / sim.Config.ShotChargeTime);
                if (charge > 0.001f)
                {
                    _power = charge;
                    _powerHold = 0.35f; // the bar lingers a moment after the strike so you can read what you hit
                }
                else _powerHold -= dt;
                _powerGroup.alpha = Mathf.MoveTowards(_powerGroup.alpha, _powerHold > 0f ? 1f : 0f, dt * 9f);
                _powerFill.rectTransform.localScale = new Vector3(Mathf.Max(0.03f, _power), 1f, 1f);
                _powerFill.color = _power < 0.6f ? Color.Lerp(BarGreen, BarAmber, _power / 0.6f) : Color.Lerp(BarAmber, BarRed, (_power - 0.6f) / 0.4f);

                float energy = Mathf.Clamp01(p.Stamina / sim.Config.SprintStamina);
                bool spent = energy < 0.985f || p.Exhausted;
                _energyGroup.alpha = Mathf.MoveTowards(_energyGroup.alpha, spent ? 1f : 0f, dt * (spent ? 9f : 1.5f));
                _energyFill.rectTransform.localScale = new Vector3(Mathf.Max(0.03f, energy), 1f, 1f);
                _energyFill.color = p.Exhausted ? BarRed : energy < 0.3f ? BarAmber : BarGreen;

                var mates = Color.Lerp(Palette.TeamColor(p.Team), Color.white, 0.25f);
                for (int i = 0; i < Squad.MaxPlayers; i++)
                {
                    var q = sim.Players[i];
                    if (i != me && q.Active && q.Team == p.Team && !q.IsKeeper) Point(ref used, Runner.PlayerPosition(i) + Vector3.up, mates, k);
                }
                Point(ref used, Runner.BallPosition, Color.white, k);
            }
            for (; used < _pointers.Length; used++)
                if (_pointers[used].gameObject.activeSelf) _pointers[used].gameObject.SetActive(false);
        }

        /// <summary>Shows an arrow at the edge of the screen toward a world point that is out of the picture.</summary>
        private void Point(ref int used, Vector3 world, Color color, float k)
        {
            var sp = _cam.WorldToScreenPoint(world);
            float w = Screen.width, h = Screen.height;
            if (sp.z > 0f && sp.x >= 0f && sp.x <= w && sp.y >= 0f && sp.y <= h) return;
            var centre = new Vector2(w * 0.5f, h * 0.5f);
            var d = new Vector2(sp.x, sp.y) - centre;
            if (sp.z < 0f) d = -d;
            float margin = Mathf.Min(w, h) * 0.06f;
            float t = Mathf.Min((centre.x - margin) / Mathf.Max(1f, Mathf.Abs(d.x)), (centre.y - margin) / Mathf.Max(1f, Mathf.Abs(d.y)));
            var img = _pointers[used++];
            if (!img.gameObject.activeSelf) img.gameObject.SetActive(true);
            img.color = color;
            img.rectTransform.anchoredPosition = (centre + d * t) * k;
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 90f);
        }

        /// <summary>The tutorial shows its own lesson bar: no scoreboard, no key strip.</summary>
        public void SetTutorialMode()
        {
            _tutorial = true;
            if (_board != null) _board.SetActive(false);
            if (_hintRoot != null) _hintRoot.SetActive(false);
        }

        /// <summary>Online each player keeps one footballer: no SWITCH button.</summary>
        public void HideSwitch()
        {
            if (Input != null && Input.Switch != null) Input.Switch.gameObject.SetActive(false);
        }

        public void SetControlsVisible(bool visible)
        {
            _controlsAllowed = visible;
            if (_controls != null) _controls.gameObject.SetActive(visible && Platform.WantsTouchControls);
            if (_hintRoot != null && !visible) _hintRoot.SetActive(false);
        }

        /// <summary>A short call-out over the pitch ("RAINBOW FLICK!", "WHAT A SAVE!").</summary>
        public void ShowPop(string text, Color color, float seconds = 1.2f)
        {
            _pop.text = text;
            _pop.color = color;
            _pop.rectTransform.localScale = Vector3.one * 1.5f;
            _popTimer = seconds;
        }

        public void ShowGoal(Team scorer, bool ours, int? scorerId)
        {
            _banner.text = "GOAL!";
            _bannerRoot.gameObject.SetActive(true);
            _bannerTimer = 2.6f;
            _banner.color = Palette.TeamColor(scorer) * 1.15f + new Color(0.2f, 0.2f, 0.2f);
            _bannerSub.text = ours ? "WHAT A STRIKE!" : $"{Palette.TeamName(scorer)} SCORES";
            _bannerRoot.localScale = Vector3.one * 2.2f;
        }

        public static string FormatClock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds - 0.0001f));
            return $"{s / 60}:{s % 60:00}";
        }

        private void Update()
        {
            if (Runner == null || Runner.Sim == null) return;
            var sim = Runner.Sim;
            float dt = Time.unscaledDeltaTime;

            _blueScore.text = sim.ScoreBlue.ToString();
            _redScore.text = sim.ScoreRed.ToString();
            _clock.text = FormatClock(sim.TimeRemaining);
            if (WorldScore != null) WorldScore.text = $"{BlueName} {sim.ScoreBlue} - {sim.ScoreRed} {RedName}";
            if (WorldClock != null) WorldClock.text = FormatClock(sim.TimeRemaining);

            if (sim.Phase != _lastPhase)
            {
                if (sim.Phase == MatchPhase.Playing && _lastPhase == MatchPhase.Countdown) _goTimer = 0.7f;
                _lastPhase = sim.Phase;
            }
            if (sim.Phase == MatchPhase.Countdown)
            {
                _countdown.text = Mathf.CeilToInt(sim.PhaseTimer).ToString();
                float frac = sim.PhaseTimer - Mathf.Floor(sim.PhaseTimer);
                _countdown.rectTransform.localScale = Vector3.one * (1f + frac * 0.5f);
                _countdown.color = new Color(1f, 1f, 1f, 0.5f + frac * 0.5f);
            }
            else if (_goTimer > 0f)
            {
                _goTimer -= dt;
                _countdown.text = "GO!";
                _countdown.color = Palette.Gold;
                _countdown.rectTransform.localScale = Vector3.one * (1f + (0.7f - _goTimer));
            }
            else _countdown.text = "";

            if (_bannerTimer > 0f)
            {
                _bannerTimer -= dt;
                _bannerRoot.localScale = Vector3.Lerp(_bannerRoot.localScale, Vector3.one, 1f - Mathf.Exp(-12f * dt));
                if (_bannerTimer <= 0f) _bannerRoot.gameObject.SetActive(false);
            }

            int id = ControlledId != null ? ControlledId() : 0;
            var p = sim.Players[id];
            if (Input != null && Input.Shoot != null)
                Input.Shoot.Fill.fillAmount = p.ShootCharge / sim.Config.ShotChargeTime;
            if (_stamina != null)
            {
                float s = p.Stamina / sim.Config.SprintStamina;
                _stamina.rectTransform.localScale = new Vector3(Mathf.Max(0.001f, s), 1f, 1f);
                _stamina.color = p.Exhausted ? new Color(1f, 0.4f, 0.3f) : new Color(0.4f, 1f, 0.5f);
            }

            UpdatePlayerTag(sim, id, dt);
            UpdateSpecialPhases(sim, id);
            if (_popTimer > 0f)
            {
                _popTimer -= dt;
                _pop.rectTransform.localScale = Vector3.Lerp(_pop.rectTransform.localScale, Vector3.one, 1f - Mathf.Exp(-10f * dt));
                if (_popTimer <= 0f) _pop.text = "";
            }
            if (sim.TeamSize == 1) HideSwitch();
            _status.text = Status ?? "";

            bool touch = Platform.WantsTouchControls;
            if (_controls != null && _controls.gameObject.activeSelf != (touch && _controlsAllowed))
                _controls.gameObject.SetActive(touch && _controlsAllowed);
            if (_hintRoot != null)
            {
                bool show = !_tutorial && !touch && _controlsAllowed && sim.Tick < 50 * 14 && sim.Phase != MatchPhase.Shootout;
                if (_hintRoot.activeSelf != show) _hintRoot.SetActive(show);
                if (sim.TeamSize == 1 && _hint.text.Contains("SWITCH"))
                    _hint.text = KeyHelp.Replace("   <color=#FFD133>Q</color> SWITCH", "");
            }
        }

        private void UpdateSpecialPhases(MatchSim sim, int me)
        {
            _phaseLabel.text = sim.ExtraState == MatchSim.ExtraTime ? "GOLDEN GOAL" : sim.ExtraState == MatchSim.Penalties ? "PENALTIES" : "";
            var so = sim.Shootout;
            if (sim.Phase != MatchPhase.Shootout || so == null)
            {
                _penalties.text = "";
                _prompt.text = "";
                return;
            }
            _countdown.text = "";
            _penalties.text = $"{BlueName} {Dots(so.Goals[0], so.Kicks[0])}   {so.Goals[0]} - {so.Goals[1]}   {Dots(so.Goals[1], so.Kicks[1])} {RedName}";
            string prompt = "";
            if (so.Stage == ShootoutStage.Aim || so.Stage == ShootoutStage.Setup)
            {
                if (so.KickerId == me) prompt = "YOUR PENALTY: aim with the stick, hold SHOOT for power, release to shoot";
                else if (so.KeeperId == me) prompt = "IN GOAL: push the stick up or down to pick your dive";
                else prompt = $"{Palette.TeamName(so.KickingTeam)} TO SHOOT";
            }
            else if (so.Stage == ShootoutStage.Result) prompt = so.LastScored ? "SCORED!" : "SAVED!";
            _prompt.text = prompt;
        }

        /// <summary>Penalty tally: O scored, X missed, - still to take.</summary>
        private static string Dots(int goals, int kicks)
        {
            var sb = new System.Text.StringBuilder();
            // Scored/missed in kick order isn't tracked; show goals first, then misses, then kicks left.
            for (int i = 0; i < Mathf.Max(3, kicks); i++) sb.Append(i < goals ? 'O' : i < kicks ? 'X' : '-');
            return sb.ToString();
        }
    }
}
