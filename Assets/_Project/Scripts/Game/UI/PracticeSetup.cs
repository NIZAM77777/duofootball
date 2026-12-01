using MFR.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>Practice setup: format (1v1 / 2v2), opponent difficulty, match length, PLAY.</summary>
    public sealed class PracticeSetup : MonoBehaviour
    {
        private Button[] _difficulty, _length, _format;
        private Text _sub;
        private static readonly int[] Minutes = { 1, 3, 5 };

        public static PracticeSetup Create(Transform parent, System.Action onBack)
        {
            var panel = Ui.Panel("PracticeSetup", parent, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1100, 900));
            var ps = panel.gameObject.AddComponent<PracticeSetup>();

            Ui.Place(Ui.Text("Title", panel.transform, "PRACTICE", 84, Color.white).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(900, 100));
            ps._sub = Ui.Text("Sub", panel.transform, "", 34, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Normal);
            Ui.Place(ps._sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -130), new Vector2(1000, 50));

            ps._format = Row(panel.transform, "FORMAT", -190, new[] { "1 v 1", "2 v 2" }, i => { GameSettings.TeamSize = i + 1; ps.Refresh(); });
            ps._difficulty = Row(panel.transform, "OPPONENTS", -380, new[] { "EASY", "NORMAL", "HARD" }, i => { GameSettings.Difficulty = (Difficulty)i; ps.Refresh(); });
            ps._length = Row(panel.transform, "MATCH LENGTH", -570, new[] { "1 MIN", "3 MIN", "5 MIN" }, i => { GameSettings.MatchMinutes = Minutes[i]; ps.Refresh(); });

            var row = Ui.Rect("Actions", panel.transform);
            Ui.Place(row, new Vector2(0.5f, 0f), new Vector2(0, 45), new Vector2(900, 125), new Vector2(0.5f, 0f));
            Ui.HStack(row, 30);
            var back = Ui.Button("Back", row, "BACK", new Color(0.35f, 0.38f, 0.5f), onBack, 44);
            Ui.Size(back, 125, 260);
            var play = Ui.Button("Play", row, "PLAY", new Color(0.2f, 0.78f, 0.35f), SceneFlow.ToPractice, 60);
            Ui.Size(play, 125, 560);
            ps.Refresh();
            return ps;
        }

        private static Button[] Row(Transform parent, string label, float y, string[] options, System.Action<int> pick)
        {
            Ui.Place(Ui.Text(label + "Label", parent, label, 36, Palette.Gold).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, y), new Vector2(900, 50));
            var r = Ui.Rect(label, parent);
            Ui.Place(r, new Vector2(0.5f, 1f), new Vector2(0, y - 105), new Vector2(900, 105));
            Ui.HStack(r, 24);
            var buttons = new Button[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int k = i;
                buttons[i] = Ui.Button(options[i].Replace(" ", ""), r, options[i], Color.gray, () => pick(k), 42);
            }
            return buttons;
        }

        private void Refresh()
        {
            var on = new Color(0.2f, 0.55f, 1f);
            var off = new Color(0.25f, 0.28f, 0.4f);
            for (int i = 0; i < _format.Length; i++) _format[i].GetComponent<Image>().color = i + 1 == GameSettings.TeamSize ? on : off;
            for (int i = 0; i < _difficulty.Length; i++) _difficulty[i].GetComponent<Image>().color = i == (int)GameSettings.Difficulty ? on : off;
            for (int i = 0; i < _length.Length; i++) _length[i].GetComponent<Image>().color = Minutes[i] == GameSettings.MatchMinutes ? on : off;
            _sub.text = GameSettings.TeamSize == 1
                ? "You against one AI rival · works offline"
                : "You + an AI teammate against two AI rivals · works offline";
        }
    }
}
