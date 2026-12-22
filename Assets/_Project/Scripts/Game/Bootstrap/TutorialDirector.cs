using MFR.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>
    /// The guided first match: one control at a time — move, sprint, pass, skill move, shoot, slide tackle — each
    /// ticked off when the player actually does it. The other footballers wait (keepers still keep goal) until the
    /// last step, when a red player runs at you to be tackled. Finishing (or skipping) marks the tutorial done.
    /// </summary>
    public sealed class TutorialDirector : MonoBehaviour
    {
        private enum Step { Move, Sprint, Pass, Skill, Shoot, Slide, Done }

        private struct Lesson
        {
            public string Title, Keys, Touch;
            public Lesson(string title, string keys, string touch) { Title = title; Keys = keys; Touch = touch; }
        }

        private static readonly Lesson[] Lessons =
        {
            new Lesson("MOVE", "Move with  W A S D  or the  ARROW KEYS", "Drag your thumb anywhere on the LEFT of the screen"),
            new Lesson("SPRINT", "Hold  SHIFT  while moving to sprint  -  it uses stamina", "Hold  SPRINT  while moving  -  it uses stamina"),
            new Lesson("PASS", "Press  J  to pass.  Point the stick at a teammate to pick who gets it", "Tap  PASS.  Point the stick at a teammate to pick who gets it"),
            new Lesson("SKILL MOVE", "Press  I  -  alone: RAINBOW,  sideways: DOUBLE TOUCH,  back: DRAG-BACK",
                "Tap  SKILL  -  alone: RAINBOW,  sideways: DOUBLE TOUCH,  back: DRAG-BACK"),
            new Lesson("SHOOT", "Run at the red goal.  HOLD  SPACE  to power up, release to shoot.  Aim with the stick",
                "Run at the red goal.  HOLD  SHOOT  to power up, release to shoot.  Aim with the stick"),
            new Lesson("SLIDE TACKLE", "Red have the ball!  Run at them and press  L  to slide in.  Close up,  L  is a quick tackle",
                "Red have the ball!  Run at them and tap  TACKLE  to slide in.  Close up it's a quick tackle"),
        };

        private PracticeMatchController _ctrl;
        private Step _step = Step.Move;
        private bool _setUp;
        private System.Numerics.Vector2 _startPos;
        private float _sprintTime, _doneTimer = -1f;
        private Text _counter, _title, _body, _tick;
        private RectTransform _panel;
        private Image[] _dots;
        private Canvas _canvas;

        private MatchSim Sim => _ctrl.Sim;
        private int Me => _ctrl.Switcher.ControlledId;

        public static TutorialDirector Begin(PracticeMatchController ctrl)
        {
            var t = ctrl.gameObject.AddComponent<TutorialDirector>();
            t._ctrl = ctrl;
            t.BuildUi();
            ctrl.Hud?.SetTutorialMode();
            var sim = ctrl.Sim;
            sim.KickedBy += t.OnKick;
            sim.SkillUsed += (id, move) => { if (t._step == Step.Skill && t.IsOurs(id)) t.Complete(); };
            sim.SlideStarted += id => { if (t._step == Step.Slide && t.IsOurs(id)) t.Complete(1.2f); };
            sim.Tackled += (tackler, victim) => { if (t._step == Step.Slide && t.IsOurs(tackler)) t.Complete(); };
            t.ShowLesson();
            return t;
        }

        /// <summary>Which bots move: the keepers always; a red attacker only for the tackling lesson.</summary>
        public bool BotMayAct(int id)
        {
            if (_step == Step.Done) return true;
            if (Squad.IsKeeperSlot(id)) return true;
            return _step == Step.Slide && id == Squad.OutfieldId(Team.Red, 0);
        }

        private bool IsOurs(int id) => Squad.TeamOf(id) == Team.Blue && !Squad.IsKeeperSlot(id);

        private void OnKick(int id, KickKind kind)
        {
            if (!IsOurs(id)) return;
            if (_step == Step.Pass && kind == KickKind.Pass) Complete();
            else if (_step == Step.Shoot && kind == KickKind.Shot) Complete(1.6f); // watch it go in (or get saved)
        }

        private void Complete(float delay = 0.9f)
        {
            if (_doneTimer >= 0f) return;
            _doneTimer = delay;
            _tick.text = "NICE!";
            _tick.gameObject.SetActive(true);
            AudioDirector.Instance?.PlayClick();
            Haptics.Play(Haptics.Strength.Light);
        }

        private void Update()
        {
            if (_ctrl == null || Sim == null || _step == Step.Done) return;
            float dt = Time.unscaledDeltaTime;
            if (_tick.gameObject.activeSelf)
                _tick.rectTransform.localScale = Vector3.Lerp(_tick.rectTransform.localScale, Vector3.one, 1f - Mathf.Exp(-12f * dt));

            if (_doneTimer >= 0f)
            {
                _doneTimer -= dt;
                if (_doneTimer < 0f) Next();
                return;
            }
            if (Sim.Phase != MatchPhase.Playing) return;

            var me = Sim.Players[Me];
            if (!_setUp)
            {
                _setUp = true;
                _startPos = me.Pos;
                _sprintTime = 0f;
                // Lessons that need the ball put it at your feet; the tackling lesson gives it to red.
                if (_step == Step.Pass || _step == Step.Skill || _step == Step.Shoot) GiveTo(Me);
                if (_step == Step.Slide) SetUpAttacker();
            }

            switch (_step)
            {
                case Step.Move:
                    if (System.Numerics.Vector2.Distance(me.Pos, _startPos) > 5f) Complete();
                    break;
                case Step.Sprint:
                    if (me.IsSprinting) _sprintTime += Time.deltaTime;
                    if (_sprintTime > 0.9f) Complete();
                    break;
                case Step.Pass:
                case Step.Skill:
                case Step.Shoot:
                    // Lost it somehow (bounced off a keeper)? Hand it back.
                    if (Sim.Possession.OwnerId == null && Sim.Ball.Velocity.LengthSquared() < 0.5f) GiveTo(Me);
                    break;
                case Step.Slide:
                {
                    int attacker = Squad.OutfieldId(Team.Red, 0);
                    // The attacker scored or lost it without a slide: start the run again.
                    if (Sim.Possession.OwnerId != attacker && Sim.Possession.OwnerId == null && Sim.Ball.Velocity.LengthSquared() < 0.5f)
                        GiveTo(attacker);
                    break;
                }
            }
        }

        private void GiveTo(int id)
        {
            var p = Sim.Players[id];
            if (p.IsStunned || p.Action != PlayerAction.None) return;
            Sim.Possession.GiveTo(id);
        }

        /// <summary>The red forward gets the ball a little way in front of you and runs at goal.</summary>
        private void SetUpAttacker()
        {
            int attacker = Squad.OutfieldId(Team.Red, 0);
            var a = Sim.Players[attacker];
            var me = Sim.Players[Me];
            float x = Mathf.Clamp(me.Pos.X + 9f, -Sim.Geometry.HalfLength + 10f, Sim.Geometry.HalfLength - 8f);
            a.Pos = new System.Numerics.Vector2(x, Mathf.Clamp(me.Pos.Y, -6f, 6f));
            a.Facing = new System.Numerics.Vector2(-1f, 0f);
            a.Vel = System.Numerics.Vector2.Zero;
            GiveTo(attacker);
        }

        /// <summary>Developer tool (screenshots): jump straight to a lesson, or past the last one.</summary>
        public void Jump(int lesson)
        {
            _doneTimer = -1f;
            _step = (Step)Mathf.Clamp(lesson - 1, -1, (int)Step.Done - 1);
            Next();
        }

        private void Next()
        {
            _tick.gameObject.SetActive(false);
            _step++;
            _setUp = false;
            if (_step == Step.Done) Finish();
            else ShowLesson();
        }

        private void ShowLesson()
        {
            int i = (int)_step;
            var l = Lessons[i];
            _counter.text = $"TUTORIAL  {i + 1} / {Lessons.Length}";
            _title.text = l.Title;
            _body.text = Platform.WantsTouchControls ? l.Touch : l.Keys;
            for (int d = 0; d < _dots.Length; d++)
                _dots[d].color = d < i ? Ui.ButtonGreen : d == i ? Palette.Gold : new Color(1f, 1f, 1f, 0.25f);
            _panel.localScale = Vector3.one * 1.08f;
        }

        private void LateUpdate()
        {
            if (_panel != null) _panel.localScale = Vector3.Lerp(_panel.localScale, Vector3.one, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
        }

        private void BuildUi()
        {
            _canvas = Ui.Canvas("Tutorial", 20);
            _canvas.transform.SetParent(transform, false);
            var safe = Ui.SafeArea(_canvas.transform);

            var panel = Ui.Panel("Lesson", safe, new Color(0.05f, 0.08f, 0.18f, 0.9f));
            _panel = panel.rectTransform;
            // A compact bar at the very top (the scoreboard is hidden in the tutorial) so the pitch stays clear.
            Ui.Place(_panel, new Vector2(0.5f, 1f), new Vector2(0, -14), new Vector2(1200, 176), new Vector2(0.5f, 1f));
            _counter = Ui.Text("Counter", _panel, "", 24, new Color(1f, 1f, 1f, 0.65f));
            Ui.Place(_counter.rectTransform, new Vector2(0f, 1f), new Vector2(28, -14), new Vector2(300, 34), new Vector2(0f, 1f));
            _counter.alignment = TextAnchor.UpperLeft;
            _title = Ui.Text("Title", _panel, "", 52, Palette.Gold);
            Ui.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -10), new Vector2(640, 64), new Vector2(0.5f, 1f));
            _body = Ui.Text("Body", _panel, "", 30, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Place(_body.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 34), new Vector2(1140, 76), new Vector2(0.5f, 0f));

            _dots = new Image[Lessons.Length];
            for (int d = 0; d < _dots.Length; d++)
            {
                _dots[d] = Ui.Image("Dot", _panel, Color.white, Textures.CircleSprite());
                Ui.Place(_dots[d].rectTransform, new Vector2(0.5f, 0f), new Vector2((d - (_dots.Length - 1) * 0.5f) * 30f, 16f), new Vector2(14, 14));
            }

            _tick = Ui.Text("Tick", safe, "NICE!", 120, Ui.ButtonGreen);
            Ui.Place(_tick.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(900, 160));
            _tick.gameObject.SetActive(false);

            var skip = Ui.Button("Skip", safe, "SKIP TUTORIAL", new Color(1f, 1f, 1f, 0.22f), Skip, 30);
            Ui.Place((RectTransform)skip.transform, new Vector2(0f, 1f), new Vector2(24, -24), new Vector2(290, 84), new Vector2(0f, 1f));
        }

        private void Skip()
        {
            GameSettings.TutorialDone = true;
            CrazyGames.GameplayStop();
            SceneFlow.ToMenu();
        }

        /// <summary>All six lessons done: congratulate, then straight into a real match or back to the menu.</summary>
        private void Finish()
        {
            GameSettings.TutorialDone = true;
            _panel.gameObject.SetActive(false);
            _ctrl.Runner.Paused = true;
            _ctrl.Sim.CancelCharges();
            _ctrl.Hud.SetControlsVisible(false);
            _ctrl.Hud.Input?.ResetState();
            CrazyGames.GameplayStop();
            CrazyGames.HappyTime();
            AudioDirector.Instance?.PlayRoar();

            var card = Ui.Card("TutorialDone", _canvas.transform, "YOU'RE READY!", new Vector2(1150, 640), 0);
            var text = Ui.Text("Body", card.transform,
                "Move, sprint, pass, skill moves, shooting and sliding tackles  -  you've got them all.\n\nEvery match has a goalkeeper in each goal. Pick 1v1 up to 4v4 in MATCH SETUP.",
                34, Color.white, TextAnchor.MiddleCenter, FontStyle.Normal, false);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Place(text.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -Ui.TitleBarHeight - 30), new Vector2(1000, 250), new Vector2(0.5f, 1f));
            var row = Ui.Rect("Actions", card.transform);
            Ui.Place(row, new Vector2(0.5f, 0f), new Vector2(0, 45), new Vector2(940, 125), new Vector2(0.5f, 0f));
            var h = Ui.HStack(row, 30);
            h.childForceExpandWidth = false;
            var menu = Ui.Button("Menu", row, "MENU", Ui.ButtonGrey, SceneFlow.ToMenu, 44);
            Ui.Size(menu, 125, 300).flexibleWidth = 0f;
            var play = Ui.Button("Play", row, "PLAY A MATCH", Ui.ButtonGreen, SceneFlow.ToPractice, 56);
            Ui.Size(play, 125, 610).flexibleWidth = 1f;
        }
    }
}
