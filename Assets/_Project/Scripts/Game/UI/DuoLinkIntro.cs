using UnityEngine;

namespace MFR.Game
{
    /// <summary>First-match card that teaches DUO LINK, the game's signature rule. Shown once (can be reset in Settings).</summary>
    public sealed class DuoLinkIntro : MonoBehaviour
    {
        public const string SeenKey = "mfr.duolink.intro";

        private TickRunner _runner;
        private HudController _hud;
        private GameObject _root;

        public static void ShowOnce(MonoBehaviour host, TickRunner runner, HudController hud)
        {
            if (PlayerPrefs.GetInt(SeenKey, 0) == 1) return;
            var intro = host.gameObject.AddComponent<DuoLinkIntro>();
            intro._runner = runner;
            intro._hud = hud;
            intro.Build();
        }

        public static void ResetSeen()
        {
            PlayerPrefs.SetInt(SeenKey, 0);
            PlayerPrefs.Save();
        }

        private void Build()
        {
            _runner.Paused = true;
            _hud.SetControlsVisible(false);
            var canvas = Ui.Canvas("DuoLinkIntro", 50);
            canvas.transform.SetParent(transform, false);
            _root = canvas.gameObject;
            Ui.Stretch(Ui.Image("Dim", canvas.transform, new Color(0f, 0f, 0f, 0.6f), null, true).rectTransform);
            var panel = Ui.Panel("Card", canvas.transform, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 820));
            var t = panel.transform;
            Ui.Place(Ui.Text("Title", t, "DUO LINK", 110, Palette.Gold).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(1200, 130), new Vector2(0.5f, 1f));
            Ui.Place(Ui.Text("Sub", t, "You and your teammate are joined by an energy link. Use it.", 38, Color.white, TextAnchor.MiddleCenter, FontStyle.Italic).rectTransform,
                new Vector2(0.5f, 1f), new Vector2(0, -200), new Vector2(1200, 50), new Vector2(0.5f, 1f));

            string[] rows =
            {
                "<color=#5EA8FF>CHARGE IT</color>   Every pass to your teammate adds a charge. Shoot the ball THROUGH your link for a speed boost and a charge.",
                "<color=#FF8A7A>DEFEND WITH IT</color>   Stand as a pair across their shot: an enemy ball that crosses your link is slowed down. Lobs fly over it.",
                "<color=#FFD24D>DUO STRIKE</color>   Score with a full link (3 charges) and the goal counts DOUBLE. Lose the ball and the link drops a level.",
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var r = Ui.Text("Row" + i, t, rows[i], 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Normal);
                r.supportRichText = true;
                r.horizontalOverflow = HorizontalWrapMode.Wrap;
                Ui.Place(r.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -290 - i * 130), new Vector2(1150, 120), new Vector2(0.5f, 1f));
            }

            var ok = Ui.Button("GotIt", t, "LET'S LINK UP!", new Color(0.2f, 0.78f, 0.35f), Close, 50);
            Ui.Place((RectTransform)ok.transform, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(560, 120), new Vector2(0.5f, 0f));
        }

        private void Close()
        {
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
            _runner.Paused = false;
            _hud.SetControlsVisible(true);
            Destroy(_root);
            Destroy(this);
        }
    }
}
