using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>
    /// The first thing a new player sees: a short illustrated walkthrough over the live stadium (the goal, moving,
    /// passing and shooting, skill moves, defending, the ways to play), drawn with the same buttons or keys the
    /// player will use. It turns its own pages (NEXT/BACK speed it up, SKIP leaves) and finishes by starting the
    /// guided practice match on the pitch: about two to three minutes from launch to playing confidently, and
    /// gameplay is reached without a single click.
    /// </summary>
    public sealed class IntroTutorial : MonoBehaviour
    {
        private const float PageSeconds = 9f;
        private const float LastPageSeconds = 6f;

        private sealed class Page
        {
            public string Title, Body;
            public Action<RectTransform> Draw;
        }

        private readonly List<Page> _pages = new List<Page>();
        private RectTransform _art;
        private Text _title, _body, _next, _countdown;
        private Image _bar;
        private Image[] _dots;
        private Button _back;
        private int _index;
        private float _timer;
        private Action _onSkip;
        private bool _touch;

        // Simple looping animations for the illustrations.
        private readonly List<RectTransform> _pulse = new List<RectTransform>();
        private readonly List<Image> _charge = new List<Image>();
        private RectTransform _knob;

        /// <summary>Shows the walkthrough over <paramref name="parent"/>; SKIP calls <paramref name="onSkip"/>.</summary>
        public static IntroTutorial Show(Transform parent, Action onSkip)
        {
            var shade = Ui.Panel("Intro", parent, new Color(0.02f, 0.04f, 0.1f, 0.55f));
            Ui.Stretch(shade.rectTransform);
            shade.raycastTarget = true;
            var it = shade.gameObject.AddComponent<IntroTutorial>();
            it._onSkip = onSkip;
            it._touch = Platform.WantsTouchControls;
            it.Build(shade.rectTransform);
            it.Open(0);
            return it;
        }

        // ------------------------------------------------------------ layout

        private void Build(RectTransform root)
        {
            var card = Ui.Panel("Card", root, Palette.Panel);
            Ui.Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -10), new Vector2(1560, 940));
            var c = card.rectTransform;

            // Time left on this page.
            var track = Ui.Image("Track", c, new Color(1f, 1f, 1f, 0.1f), Textures.RoundedSprite());
            Ui.Place(track.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -22), new Vector2(1440, 10), new Vector2(0.5f, 1f));
            _bar = Ui.Image("Bar", track.transform, Palette.Gold, Textures.RoundedSprite());
            _bar.rectTransform.anchorMin = Vector2.zero;
            _bar.rectTransform.anchorMax = new Vector2(0f, 1f);
            _bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            _bar.rectTransform.offsetMin = _bar.rectTransform.offsetMax = Vector2.zero;

            var how = Ui.Text("Label", c, "HOW TO PLAY", 30, new Color(1f, 1f, 1f, 0.6f), TextAnchor.UpperLeft);
            Ui.Place(how.rectTransform, new Vector2(0f, 1f), new Vector2(48, -50), new Vector2(400, 40), new Vector2(0f, 1f));
            var skip = Ui.Button("Skip", c, "SKIP", new Color(1f, 1f, 1f, 0.16f), Skip, 32);
            Ui.Place((RectTransform)skip.transform, new Vector2(1f, 1f), new Vector2(-40, -44), new Vector2(200, 72), new Vector2(1f, 1f));

            _title = Ui.Text("Title", c, "", 76, Palette.Gold);
            Ui.Place(_title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -62), new Vector2(1100, 96), new Vector2(0.5f, 1f));

            _art = Ui.Rect("Art", c);
            Ui.Place(_art, new Vector2(0.5f, 1f), new Vector2(0, -175), new Vector2(1400, 390), new Vector2(0.5f, 1f));

            _body = Ui.Text("Body", c, "", 40, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            _body.horizontalOverflow = HorizontalWrapMode.Wrap;
            _body.lineSpacing = 1.1f;
            Ui.Place(_body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -580), new Vector2(1380, 150), new Vector2(0.5f, 1f));

            _countdown = Ui.Text("Countdown", c, "", 32, new Color(1f, 1f, 1f, 0.7f));
            Ui.Place(_countdown.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 160), new Vector2(900, 40), new Vector2(0.5f, 0f));

            _back = Ui.Button("Back", c, "BACK", Ui.ButtonGrey, () => Open(_index - 1), 40);
            Ui.Place((RectTransform)_back.transform, new Vector2(0f, 0f), new Vector2(60, 40), new Vector2(300, 110), new Vector2(0f, 0f));
            var next = Ui.Button("Next", c, "NEXT", Ui.ButtonGreen, () => Open(_index + 1), 48);
            Ui.Place((RectTransform)next.transform, new Vector2(1f, 0f), new Vector2(-60, 40), new Vector2(420, 110), new Vector2(1f, 0f));
            _next = next.GetComponentInChildren<Text>();

            AddPages();
            _dots = new Image[_pages.Count];
            for (int i = 0; i < _dots.Length; i++)
            {
                _dots[i] = Ui.Image("Dot", c, Color.white, Textures.CircleSprite());
                Ui.Place(_dots[i].rectTransform, new Vector2(0.5f, 0f), new Vector2((i - (_dots.Length - 1) * 0.5f) * 40f, 95f), new Vector2(20, 20));
            }
        }

        private void AddPages()
        {
            _pages.Add(new Page
            {
                Title = "SCORE MORE GOALS",
                Body = "Two teams, one ball. Score more goals than the other team before the clock runs out.\nEvery match has a goalkeeper in each goal.",
                Draw = DrawWelcome,
            });
            _pages.Add(new Page
            {
                Title = "MOVE AND SPRINT",
                Body = _touch
                    ? "Put your thumb down anywhere on the LEFT side and drag to run.\nHold SPRINT for a burst of speed - the bar above it is your stamina."
                    : "Run with  W A S D  or the  ARROW KEYS.\nHold  SHIFT  to sprint - the bar shows your stamina.",
                Draw = DrawMove,
            });
            _pages.Add(new Page
            {
                Title = "PASS AND SHOOT",
                Body = _touch
                    ? "Tap PASS to pass to the teammate you're facing.\nHold SHOOT to power up, let go to shoot. Longer hold = harder shot."
                    : "Press  J  to pass to the teammate you're facing.\nHold  SPACE  to power up, let go to shoot. Longer hold = harder shot.",
                Draw = DrawPassShoot,
            });
            _pages.Add(new Page
            {
                Title = "SKILL MOVES",
                Body = _touch
                    ? "A defender in your way? Tap SKILL. Where you point the stick picks the trick."
                    : "A defender in your way? Press  I . The keys you hold pick the trick.",
                Draw = DrawSkills,
            });
            _pages.Add(new Page
            {
                Title = "DEFEND",
                Body = _touch
                    ? "Tap TACKLE next to the player with the ball to win it. Running fast? It becomes a SLIDING TACKLE.\nSWITCH takes control of the teammate nearest the ball."
                    : "Press  L  next to the player with the ball to win it. Running fast? It becomes a SLIDING TACKLE.\nQ  takes control of the teammate nearest the ball.",
                Draw = DrawDefend,
            });
            _pages.Add(new Page
            {
                Title = "PLAY YOUR WAY",
                Body = "In MATCH SETUP pick 1v1 up to 4v4, EASY, NORMAL or HARD bots, and the game speed.\nPlay with friends using an invite link. Win to level up and unlock new looks.",
                Draw = DrawModes,
            });
            _pages.Add(new Page
            {
                Title = "YOUR TURN!",
                Body = "Now try it on the pitch: a short practice match guides you step by step.",
                Draw = DrawReady,
            });
        }

        // ------------------------------------------------------------ flow

        private void Open(int index)
        {
            if (index < 0) return;
            if (index >= _pages.Count) { StartPractice(); return; }
            _index = index;
            _timer = 0f;
            foreach (Transform child in _art) Destroy(child.gameObject);
            _pulse.Clear();
            _charge.Clear();
            _knob = null;
            var p = _pages[index];
            _title.text = p.Title;
            _body.text = p.Body;
            p.Draw(_art);
            bool last = index == _pages.Count - 1;
            _next.text = last ? "LET'S PLAY" : "NEXT";
            _back.gameObject.SetActive(index > 0);
            for (int i = 0; i < _dots.Length; i++)
                _dots[i].color = i < index ? Ui.ButtonGreen : i == index ? Palette.Gold : new Color(1f, 1f, 1f, 0.25f);
            _art.localScale = Vector3.one * 0.94f;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool last = _index == _pages.Count - 1;
            float length = last ? LastPageSeconds : PageSeconds;
            _timer += dt;
            _bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(_timer / length), 1f);
            _countdown.text = last ? $"Starting in {Mathf.Max(1, Mathf.CeilToInt(length - _timer))}..." : "";
            if (_timer >= length) { Open(_index + 1); return; }

            // Keyboard: Enter/Right = next, Left = back, Escape = skip.
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) { Open(_index + 1); return; }
                if (kb.leftArrowKey.wasPressedThisFrame) Open(_index - 1);
            }

            _art.localScale = Vector3.Lerp(_art.localScale, Vector3.one, 1f - Mathf.Exp(-9f * dt));
            float t = Time.unscaledTime;
            float s = 1f + 0.07f * Mathf.Sin(t * 5f);
            foreach (var r in _pulse) if (r != null) r.localScale = Vector3.one * s;
            foreach (var f in _charge) if (f != null) f.fillAmount = Mathf.Repeat(t * 0.6f, 1.2f) / 1.2f;
            if (_knob != null) _knob.anchoredPosition = new Vector2(Mathf.Cos(t * 2.2f), Mathf.Sin(t * 2.2f)) * 52f;
        }

        /// <summary>Developer screenshots: show page <paramref name="index"/>, or close without touching settings.</summary>
        public void Jump(int index) => Open(Mathf.Clamp(index, 0, _pages.Count - 1));
        public void Close() { _onSkip?.Invoke(); Destroy(gameObject); }

        private void Skip()
        {
            GameSettings.TutorialDone = true;
            _onSkip?.Invoke();
            Destroy(gameObject);
        }

        private void StartPractice()
        {
            enabled = false;
            SceneFlow.ToTutorial();
        }

        // ------------------------------------------------------------ illustrations

        private void DrawWelcome(RectTransform a)
        {
            Chip(a, "BLUE", Palette.Blue, new Vector2(-430, 60), new Vector2(300, 110), 56);
            var vs = Ui.Text("Vs", a, "VS", 64, Color.white);
            Ui.Place(vs.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(200, 100));
            Chip(a, "RED", Palette.Red, new Vector2(430, 60), new Vector2(300, 110), 56);
            var goal = Ui.Text("Goal", a, "GOAL!", 120, Palette.Gold);
            Ui.Place(goal.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(700, 150));
            _pulse.Add(goal.rectTransform);
            Ball(a, new Vector2(-300, -110), 70);
            Ball(a, new Vector2(300, -110), 70);
        }

        private void DrawMove(RectTransform a)
        {
            if (_touch)
            {
                var b = Ui.Image("Stick", a, new Color(1f, 1f, 1f, 0.18f), Textures.CircleSprite());
                Ui.Place(b.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-260, 0), new Vector2(240, 240));
                var ring = Ui.Image("Ring", b.transform, new Color(1f, 1f, 1f, 0.5f), Textures.RingSprite());
                Ui.Stretch(ring.rectTransform);
                var k = Ui.Image("Knob", b.transform, new Color(1f, 1f, 1f, 0.85f), Textures.CircleSprite());
                _knob = Ui.Place(k.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110, 110));
                Caption(a, "DRAG TO RUN", new Vector2(-260, -160));
                _pulse.Add(RoundButton(a, "SPRINT", new Color(0.3f, 0.85f, 0.4f), new Vector2(260, 0), 200));
                Caption(a, "HOLD", new Vector2(260, -160));
            }
            else
            {
                Key(a, "W", new Vector2(-420, 70), 100);
                Key(a, "A", new Vector2(-530, -40), 100);
                Key(a, "S", new Vector2(-420, -40), 100);
                Key(a, "D", new Vector2(-310, -40), 100);
                var or = Ui.Text("Or", a, "or", 40, new Color(1f, 1f, 1f, 0.7f));
                Ui.Place(or.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-150, 15), new Vector2(100, 60));
                // Arrow keys: a ">" turned each way (arrow characters are missing from the web font).
                Turn(Key(a, ">", new Vector2(20, 70), 100), 90f);
                Turn(Key(a, ">", new Vector2(-90, -40), 100), 180f);
                Turn(Key(a, ">", new Vector2(20, -40), 100), -90f);
                Key(a, ">", new Vector2(130, -40), 100);
                _pulse.Add(Key(a, "SHIFT", new Vector2(430, 15), 230));
                Caption(a, "RUN", new Vector2(-200, -150));
                Caption(a, "HOLD TO SPRINT", new Vector2(430, -150));
            }
        }

        private void DrawPassShoot(RectTransform a)
        {
            if (_touch)
            {
                _pulse.Add(RoundButton(a, "PASS", new Color(0.2f, 0.65f, 1f), new Vector2(-280, 20), 190));
                var shoot = RoundButton(a, "SHOOT", new Color(1f, 0.35f, 0.25f), new Vector2(280, 20), 240);
                ChargeRing(shoot);
            }
            else
            {
                _pulse.Add(Key(a, "J", new Vector2(-280, 20), 150));
                var k = Key(a, "SPACE", new Vector2(280, 20), 300);
                ChargeRing(k);
            }
            Caption(a, "TAP TO PASS", new Vector2(-280, -150));
            Caption(a, "HOLD, THEN RELEASE", new Vector2(280, -150));
        }

        private void DrawSkills(RectTransform a)
        {
            if (_touch) _pulse.Add(RoundButton(a, "SKILL", new Color(1f, 0.4f, 0.75f), new Vector2(0, 110), 170));
            else _pulse.Add(Key(a, "I", new Vector2(0, 110), 130));
            Trick(a, new Vector2(-460, -110), "RAINBOW FLICK", _touch ? "stick centred or forward" : "no keys, or forward", 0);
            Trick(a, new Vector2(0, -110), "DOUBLE TOUCH", _touch ? "stick to the side" : "to your side", 1);
            Trick(a, new Vector2(460, -110), "DRAG-BACK", _touch ? "stick backwards" : "backwards", 2);
        }

        private void DrawDefend(RectTransform a)
        {
            if (_touch)
            {
                _pulse.Add(RoundButton(a, "TACKLE", new Color(1f, 0.7f, 0.15f), new Vector2(-280, 20), 200));
                RoundButton(a, "SWITCH", new Color(0.65f, 0.5f, 1f), new Vector2(280, 20), 180);
            }
            else
            {
                _pulse.Add(Key(a, "L", new Vector2(-280, 20), 150));
                Key(a, "Q", new Vector2(280, 20), 150);
            }
            Caption(a, "TACKLE  /  SLIDE", new Vector2(-280, -150));
            Caption(a, "SWITCH PLAYER", new Vector2(280, -150));
        }

        private void DrawModes(RectTransform a)
        {
            ChipRow(a, new[] { "1 v 1", "2 v 2", "3 v 3", "4 v 4" }, 1, new Vector2(0, 130));
            ChipRow(a, new[] { "EASY", "NORMAL", "HARD" }, 1, new Vector2(0, 15));
            ChipRow(a, new[] { "SLOW", "NORMAL", "FAST" }, 1, new Vector2(0, -100));
        }

        private void DrawReady(RectTransform a)
        {
            var go = Ui.Text("Go", a, "KICK OFF!", 130, Palette.Gold);
            Ui.Place(go.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(1000, 170));
            _pulse.Add(go.rectTransform);
            Ball(a, new Vector2(0, -130), 90);
        }

        // ------------------------------------------------------------ drawing helpers

        private static void Chip(RectTransform a, string label, Color color, Vector2 pos, Vector2 size, int font)
        {
            var img = Ui.Image(label, a, color, Textures.RoundedSprite());
            Ui.Place(img.rectTransform, new Vector2(0.5f, 0.5f), pos, size);
            Ui.Stretch(Ui.Text("Text", img.transform, label, font, Color.white).rectTransform);
        }

        private static void ChipRow(RectTransform a, string[] labels, int on, Vector2 pos)
        {
            float w = 230f, gap = 24f;
            float x0 = -(labels.Length - 1) * (w + gap) * 0.5f;
            for (int i = 0; i < labels.Length; i++)
                Chip(a, labels[i], i == on ? Ui.ChipOn : Ui.ChipOff, pos + new Vector2(x0 + i * (w + gap), 0), new Vector2(w, 88), 38);
        }

        private static void Ball(RectTransform a, Vector2 pos, float size)
        {
            var ball = Ui.Image("Ball", a, Color.white, Textures.CircleSprite());
            Ui.Place(ball.rectTransform, new Vector2(0.5f, 0.5f), pos, Vector2.one * size);
            var patch = Ui.Image("Patch", ball.transform, Palette.Ink, Textures.CircleSprite());
            Ui.Place(patch.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.one * size * 0.36f);
        }

        private static RectTransform RoundButton(RectTransform a, string label, Color color, Vector2 pos, float size)
        {
            var face = Ui.Image(label, a, new Color(color.r, color.g, color.b, 0.9f), Textures.CircleSprite());
            Ui.Place(face.rectTransform, new Vector2(0.5f, 0.5f), pos, Vector2.one * size);
            var ring = Ui.Image("Ring", face.transform, new Color(1f, 1f, 1f, 0.7f), Textures.RingSprite());
            Ui.Stretch(ring.rectTransform);
            Ui.Stretch(Ui.Text("Label", face.transform, label, Mathf.RoundToInt(size * 0.19f), Color.white).rectTransform);
            return face.rectTransform;
        }

        private static RectTransform Key(RectTransform a, string label, Vector2 pos, float width)
        {
            var cap = Ui.Image("Key" + label, a, new Color(0.95f, 0.96f, 1f), Textures.RoundedSprite());
            Ui.Place(cap.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(width, 100));
            var t = Ui.Text("Label", cap.transform, label, 48, Palette.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            Ui.Stretch(t.rectTransform);
            return cap.rectTransform;
        }

        private void ChargeRing(RectTransform target)
        {
            var fill = Ui.Image("Charge", target, Palette.Gold, Textures.RingSprite());
            Ui.Stretch(fill.rectTransform, -10f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            _charge.Add(fill);
        }

        private static void Caption(RectTransform a, string text, Vector2 pos)
        {
            var t = Ui.Text("Caption", a, text, 34, new Color(1f, 1f, 1f, 0.85f));
            Ui.Place(t.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(520, 50));
        }

        private static void Turn(RectTransform key, float degrees) =>
            key.Find("Label").localEulerAngles = new Vector3(0f, 0f, degrees);

        /// <summary>A trick card. Icon: 0 a ball (rainbow flick), 1 side to side, 2 backwards.</summary>
        private static void Trick(RectTransform a, Vector2 pos, string name, string how, int icon)
        {
            var bg = Ui.Image(name, a, new Color(1f, 1f, 1f, 0.07f), Textures.RoundedSprite());
            Ui.Place(bg.rectTransform, new Vector2(0.5f, 0.5f), pos, new Vector2(420, 170));
            // Stacked and centred: symbol, name, how - nothing can overlap whatever the glyph widths.
            if (icon == 0) Ball(bg.rectTransform, new Vector2(0, 50), 40);
            else
            {
                var sym = Ui.Text("Symbol", bg.transform, icon == 1 ? "<   >" : ">", 44, Palette.Gold);
                Ui.Place(sym.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 50), new Vector2(380, 56));
                if (icon == 2) sym.rectTransform.localEulerAngles = new Vector3(0f, 0f, -90f);
            }
            var n = Ui.Text("Name", bg.transform, name, 34, Color.white);
            Ui.Place(n.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 2), new Vector2(390, 46));
            var h = Ui.Text("How", bg.transform, how, 28, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Normal, false);
            Ui.Place(h.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -44), new Vector2(390, 40));
        }
    }
}
