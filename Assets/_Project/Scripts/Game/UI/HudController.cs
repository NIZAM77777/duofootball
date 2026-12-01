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

        private Text _blueScore, _redScore, _clock, _countdown, _banner, _bannerSub, _hint, _phaseLabel, _penalties, _prompt, _status;
        /// <summary>Online status line (connection, ping); empty hides it.</summary>
        public string Status = "";
        private Image _stamina, _staminaBack;
        private readonly Image[] _pips = new Image[6];
        private Text _linkPop;
        private float _linkPopTimer, _duoTimer;
        private RectTransform _bannerRoot;
        private float _bannerTimer, _goTimer;
        private MatchPhase _lastPhase = MatchPhase.Countdown;
        private Canvas _info, _controls;

        public void Build()
        {
            // Info layer (scales with screen).
            _info = Ui.Canvas("HUD", 10);
            _info.transform.SetParent(transform, false);
            var safe = Ui.SafeArea(_info.transform);

            var board = Ui.Panel("Scoreboard", safe, Palette.Panel);
            Ui.Place(board.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -14), new Vector2(560, 150));
            var blueChip = Ui.Image("BlueChip", board.transform, Palette.Blue, Textures.RoundedSprite());
            Ui.Place(blueChip.rectTransform, new Vector2(0f, 0.5f), new Vector2(18, 18), new Vector2(130, 62), new Vector2(0f, 0.5f));
            Ui.Stretch(Ui.Text("Name", blueChip.transform, "BLUE", 34, Color.white).rectTransform);
            var redChip = Ui.Image("RedChip", board.transform, Palette.Red, Textures.RoundedSprite());
            Ui.Place(redChip.rectTransform, new Vector2(1f, 0.5f), new Vector2(-18, 18), new Vector2(130, 62), new Vector2(1f, 0.5f));
            Ui.Stretch(Ui.Text("Name", redChip.transform, "RED", 34, Color.white).rectTransform);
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

            // DUO LINK charge pips under each team's chip.
            for (int team = 0; team < 2; team++)
                for (int k = 0; k < 3; k++)
                {
                    var pip = Ui.Image("LinkPip", board.transform, new Color(1f, 1f, 1f, 0.2f), Textures.CircleSprite());
                    float x = team == 0 ? 40f + k * 34f : -40f - k * 34f;
                    Ui.Place(pip.rectTransform, new Vector2(team == 0 ? 0f : 1f, 0f), new Vector2(x, 22f), new Vector2(24f, 24f), new Vector2(0.5f, 0.5f));
                    _pips[team * 3 + k] = pip;
                }
            _linkPop = Ui.Text("LinkPop", safe, "", 56, Color.white);
            Ui.Place(_linkPop.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 230), new Vector2(1000, 80));

            _phaseLabel = Ui.Text("Phase", board.transform, "", 26, Palette.Gold);
            Ui.Place(_phaseLabel.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, -26), new Vector2(400, 34));
            _penalties = Ui.Text("Penalties", safe, "", 54, Color.white);
            Ui.Place(_penalties.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -210), new Vector2(1100, 70));
            _prompt = Ui.Text("Prompt", safe, "", 40, Palette.Gold);
            Ui.Place(_prompt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -170), new Vector2(1400, 60));
            _status = Ui.Text("Status", safe, "", 28, new Color(1f, 0.85f, 0.5f));
            Ui.Place(_status.rectTransform, new Vector2(0f, 1f), new Vector2(30, -30), new Vector2(700, 40), new Vector2(0f, 1f));
            _status.alignment = TextAnchor.UpperLeft;

            _hint = Ui.Text("Hint", safe, "", 30, new Color(1f, 1f, 1f, 0.8f));
            Ui.Place(_hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(1200, 50));

            // Controls layer (physical millimetres).
            _controls = Ui.Canvas("Controls", 5, physicalSize: true);
            _controls.transform.SetParent(transform, false);
            var csafe = Ui.SafeArea(_controls.transform);
            Input = gameObject.AddComponent<TouchInputSource>();
            Input.Joystick = VirtualJoystick.Create(csafe);
            Input.Shoot = ActionButton.Create(csafe, "SHOOT", new Color(1f, 0.35f, 0.25f), 21f, new Vector2(-19f, 19f));
            Input.Pass = ActionButton.Create(csafe, "PASS", new Color(0.2f, 0.65f, 1f), 15f, new Vector2(-43f, 12f));
            Input.Tackle = ActionButton.Create(csafe, "TACKLE", new Color(1f, 0.7f, 0.15f), 15f, new Vector2(-40f, 35f));
            Input.Sprint = ActionButton.Create(csafe, "SPRINT", new Color(0.3f, 0.85f, 0.4f), 13f, new Vector2(-63f, 10f));
            Input.Switch = ActionButton.Create(csafe, "SWITCH", new Color(0.65f, 0.5f, 1f), 12f, new Vector2(-17f, 43f));
            Input.Wire();

            _staminaBack = Ui.Image("StaminaBack", Input.Sprint.transform, new Color(0f, 0f, 0f, 0.45f), Textures.RoundedSprite());
            Ui.Place(_staminaBack.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, 3f), new Vector2(13f, 2.2f), new Vector2(0.5f, 0f));
            _stamina = Ui.Image("Stamina", _staminaBack.transform, new Color(0.4f, 1f, 0.5f), Textures.RoundedSprite());
            _stamina.rectTransform.anchorMin = Vector2.zero;
            _stamina.rectTransform.anchorMax = new Vector2(1f, 1f);
            _stamina.rectTransform.pivot = new Vector2(0f, 0.5f);
            _stamina.rectTransform.offsetMin = _stamina.rectTransform.offsetMax = Vector2.zero;
        }

        /// <summary>Online each player keeps one footballer: no SWITCH button.</summary>
        public void HideSwitch()
        {
            if (Input != null && Input.Switch != null) Input.Switch.gameObject.SetActive(false);
        }

        public void SetControlsVisible(bool visible)
        {
            if (_controls != null) _controls.gameObject.SetActive(visible);
        }

        /// <summary>DUO LINK charged: a quick pop of the new level.</summary>
        public void ShowLinkCharge(Team team, int level, bool ours)
        {
            bool full = level >= 3;
            _linkPop.text = full ? (ours ? "LINK FULL - NEXT GOAL COUNTS DOUBLE!" : $"{Palette.TeamName(team)} LINK FULL!") : $"LINK {level}/3";
            _linkPop.color = Color.Lerp(Palette.TeamColor(team), Color.white, 0.35f);
            _linkPop.rectTransform.localScale = Vector3.one * 1.5f;
            _linkPopTimer = full ? 2.2f : 1.1f;
        }

        /// <summary>DUO STRIKE: replaces the goal banner for this goal.</summary>
        public void ShowDuoStrike(Team scorer, bool ours)
        {
            _bannerRoot.gameObject.SetActive(true);
            _bannerTimer = 3f;
            _duoTimer = 3f;
            _banner.text = "DUO STRIKE!";
            _banner.color = Palette.Gold;
            _bannerSub.text = ours ? "LINKED UP - THAT GOAL COUNTS DOUBLE!" : $"{Palette.TeamName(scorer)} SCORE A DOUBLE";
            _bannerRoot.localScale = Vector3.one * 2.6f;
        }

        public void ShowGoal(Team scorer, bool ours, int? scorerId)
        {
            if (_duoTimer > 0f) return;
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
            if (WorldScore != null) WorldScore.text = $"BLUE {sim.ScoreBlue} - {sim.ScoreRed} RED";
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

            UpdateSpecialPhases(sim, id);
            if (sim.Config.LinkEnabled) UpdateLink(sim, dt);
            else foreach (var pip in _pips) pip.enabled = false;
            if (sim.TeamSize == 1) HideSwitch();
            _status.text = Status ?? "";

            bool desktop = !Application.isMobilePlatform;
            _hint.text = desktop && sim.Tick < 50 * 12
                ? "WASD move · Shift sprint · J pass · hold K shoot · L tackle · Space switch"
                : "";
        }

        private void UpdateLink(MatchSim sim, float dt)
        {
            for (int team = 0; team < 2; team++)
            {
                int charge = sim.Links.Charge((Team)team);
                bool active = sim.Links.IsActive((Team)team, sim);
                for (int k = 0; k < 3; k++)
                {
                    var c = Palette.TeamColor((Team)team);
                    bool on = k < charge;
                    float pulse = charge >= 3 ? 0.75f + 0.25f * Mathf.Sin(Time.time * 10f) : 1f;
                    _pips[team * 3 + k].color = on ? Color.Lerp(c, Color.white, 0.3f) * pulse : new Color(1f, 1f, 1f, active ? 0.28f : 0.1f);
                }
            }
            if (_duoTimer > 0f) _duoTimer -= dt;
            if (_linkPopTimer > 0f)
            {
                _linkPopTimer -= dt;
                _linkPop.rectTransform.localScale = Vector3.Lerp(_linkPop.rectTransform.localScale, Vector3.one, 1f - Mathf.Exp(-10f * dt));
                if (_linkPopTimer <= 0f) _linkPop.text = "";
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
            _penalties.text = $"BLUE {Dots(so.Goals[0], so.Kicks[0])}   {so.Goals[0]} - {so.Goals[1]}   {Dots(so.Goals[1], so.Kicks[1])} RED";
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
