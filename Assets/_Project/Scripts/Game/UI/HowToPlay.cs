using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>How to play: the controls for this device (keyboard or touch) and how a match works.</summary>
    public sealed class HowToPlay : MonoBehaviour
    {
        private static readonly (string keys, string action)[] KeyboardRows =
        {
            ("WASD  /  ARROWS", "MOVE"),
            ("SHIFT", "SPRINT"),
            ("J  /  Z", "PASS"),
            ("HOLD SPACE  /  K", "SHOOT  (hold longer = harder)"),
            ("I  /  V", "SKILL MOVE  (stick picks which)"),
            ("L  /  C", "TACKLE  (on the run = SLIDE)"),
            ("Q  /  E", "SWITCH PLAYER"),
            ("P  /  ESC", "PAUSE"),
        };

        private static readonly (string keys, string action)[] TouchRows =
        {
            ("LEFT THUMB", "MOVE  (drag anywhere on the left)"),
            ("SPRINT", "HOLD TO RUN FASTER"),
            ("PASS", "PASS  (stick picks the teammate)"),
            ("SHOOT", "HOLD, THEN RELEASE  (longer = harder)"),
            ("SKILL", "SKILL MOVE  (stick picks which)"),
            ("TACKLE", "WIN IT BACK  (on the run = SLIDE)"),
            ("SWITCH", "CONTROL ANOTHER TEAMMATE"),
            ("II", "PAUSE"),
        };

        public static HowToPlay Create(Transform parent, System.Action onBack)
        {
            var panel = Ui.Card("HowToPlay", parent, "HOW TO PLAY", new Vector2(1560, 930), -10);
            var h = panel.gameObject.AddComponent<HowToPlay>();
            var t = panel.transform;
            bool touch = Application.isMobilePlatform;

            // Controls, left.
            var list = Ui.Rect("Controls", t);
            Ui.Place(list, new Vector2(0f, 1f), new Vector2(60, -Ui.TitleBarHeight - 24), new Vector2(900, 560), new Vector2(0f, 1f));
            Ui.VStack(list, 8);
            foreach (var (keys, action) in touch ? TouchRows : KeyboardRows)
            {
                var row = Ui.Rect("Row", list);
                Ui.Size(row, 54);
                var key = Ui.Image("Key", row, new Color(1f, 1f, 1f, 0.92f), Textures.RoundedSprite());
                Ui.Place(key.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300, 50), new Vector2(0f, 0.5f));
                var kt = Ui.Text("Keys", key.transform, keys, 28, Palette.Ink, TextAnchor.MiddleCenter, FontStyle.Bold, false);
                Ui.Stretch(kt.rectTransform, 6f);
                var at = Ui.Text("Action", row, action, 29, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, false);
                Ui.Place(at.rectTransform, new Vector2(0f, 0.5f), new Vector2(325, 0), new Vector2(575, 50), new Vector2(0f, 0.5f));
            }

            // How a match works, right.
            var box = Ui.Image("Rules", t, new Color(0f, 0f, 0f, 0.25f), Textures.RoundedSprite());
            Ui.Place(box.rectTransform, new Vector2(1f, 1f), new Vector2(-60, -Ui.TitleBarHeight - 24), new Vector2(480, 560), new Vector2(1f, 1f));
            var head = Ui.Text("Head", box.transform, "THE MATCH", 40, Palette.Gold);
            Ui.Place(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -30), new Vector2(440, 50), new Vector2(0.5f, 1f));
            var body = Ui.Text("Body", box.transform,
                "Score more goals than the other team before the clock runs out. Every side has a goalkeeper.\n\n" +
                "Beat defenders with passes and skill moves, then aim for the corners.\n\n" +
                "Play 1v1 up to 4v4. Win to level up and unlock new looks.",
                28, new Color(1f, 1f, 1f, 0.9f), TextAnchor.UpperLeft, FontStyle.Normal, false);
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.lineSpacing = 1.1f;
            Ui.Place(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -96), new Vector2(420, 450), new Vector2(0.5f, 1f));

            var row2 = Ui.Rect("Actions", t);
            Ui.Place(row2, new Vector2(0.5f, 0f), new Vector2(0, 38), new Vector2(900, 105), new Vector2(0.5f, 0f));
            var hs = Ui.HStack(row2, 30);
            hs.childForceExpandWidth = false;
            var tut = Ui.Button("Tutorial", row2, "PLAY TUTORIAL", Ui.ButtonBlue, () => { if (MainMenu.Current != null) MainMenu.Current.ShowIntro(); else SceneFlow.ToTutorial(); }, 40);
            Ui.Size(tut, 105, 430).flexibleWidth = 1f;
            var back = Ui.Button("Back", row2, "GOT IT", Ui.ButtonGreen, onBack, 46);
            Ui.Size(back, 105, 420).flexibleWidth = 1f;
            return h;
        }
    }
}
