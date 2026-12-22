using MFR.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>Practice setup: format (1v1 to 4v4, always with goalkeepers), bot difficulty, game speed, match length, PLAY.</summary>
    public sealed class PracticeSetup : MonoBehaviour
    {
        private Button[] _difficulty, _length, _format, _speed;
        private Text _sub, _hint;
        private static readonly int[] Minutes = { 1, 3, 5 };

        public static PracticeSetup Create(Transform parent, System.Action onBack)
        {
            var panel = Ui.Card("PracticeSetup", parent, "MATCH SETUP", new Vector2(1240, 960), 0);
            var ps = panel.gameObject.AddComponent<PracticeSetup>();
            var t = panel.transform;

            ps._sub = Ui.Text("Sub", t, "", 34, new Color(1f, 1f, 1f, 0.78f), TextAnchor.MiddleCenter, FontStyle.Normal, false);
            Ui.Place(ps._sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -Ui.TitleBarHeight - 20), new Vector2(1100, 50), new Vector2(0.5f, 1f));

            var rows = Ui.Rect("Rows", t);
            Ui.Place(rows, new Vector2(0.5f, 1f), new Vector2(0, -Ui.TitleBarHeight - 90), new Vector2(1080, 444), new Vector2(0.5f, 1f));
            Ui.VStack(rows, 20);
            ps._format = Row(rows, "PLAYERS", new[] { "1 v 1", "2 v 2", "3 v 3", "4 v 4" }, i => { GameSettings.TeamSize = i + 1; ps.Refresh(); });
            ps._difficulty = Row(rows, "OPPONENTS", new[] { "EASY", "NORMAL", "HARD" }, i => { GameSettings.Difficulty = (Difficulty)i; ps.Refresh(); });
            ps._speed = Row(rows, "GAME SPEED", new[] { "SLOW", "NORMAL", "FAST" }, i => { GameSettings.GameSpeed = i; ps.Refresh(); });
            ps._length = Row(rows, "MATCH LENGTH", new[] { "1 MIN", "3 MIN", "5 MIN" }, i => { GameSettings.MatchMinutes = Minutes[i]; ps.Refresh(); });

            // What the chosen difficulty and speed mean, in one line.
            ps._hint = Ui.Text("Hint", t, "", 30, Palette.Gold, TextAnchor.MiddleCenter, FontStyle.Normal, false);
            ps._hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Place(ps._hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 185), new Vector2(1100, 70), new Vector2(0.5f, 0f));

            var row = Ui.Rect("Actions", t);
            Ui.Place(row, new Vector2(0.5f, 0f), new Vector2(0, 45), new Vector2(900, 125), new Vector2(0.5f, 0f));
            var h = Ui.HStack(row, 30);
            h.childForceExpandWidth = false;
            var back = Ui.Button("Back", row, "BACK", Ui.ButtonGrey, onBack, 44);
            Ui.Size(back, 125, 280).flexibleWidth = 0f;
            var play = Ui.Button("Play", row, "KICK OFF", Ui.ButtonGreen, SceneFlow.ToPractice, 60);
            Ui.Size(play, 125, 590).flexibleWidth = 1f;
            ps.Refresh();
            return ps;
        }

        private static Button[] Row(Transform parent, string label, string[] options, System.Action<int> pick)
        {
            var controls = Ui.LabeledRow(parent, label, 96, 330);
            var buttons = new Button[options.Length];
            for (int i = 0; i < options.Length; i++)
            {
                int k = i;
                buttons[i] = Ui.Button(options[i].Replace(" ", ""), controls, options[i], Ui.ChipOff, () => pick(k), 42);
            }
            return buttons;
        }

        private void Refresh()
        {
            var on = Ui.ChipOn;
            var off = Ui.ChipOff;
            for (int i = 0; i < _format.Length; i++) _format[i].GetComponent<Image>().color = i + 1 == GameSettings.TeamSize ? on : off;
            for (int i = 0; i < _difficulty.Length; i++) _difficulty[i].GetComponent<Image>().color = i == (int)GameSettings.Difficulty ? on : off;
            for (int i = 0; i < _speed.Length; i++) _speed[i].GetComponent<Image>().color = i == GameSettings.GameSpeed ? on : off;
            for (int i = 0; i < _length.Length; i++) _length[i].GetComponent<Image>().color = Minutes[i] == GameSettings.MatchMinutes ? on : off;
            string bots = GameSettings.Difficulty == Difficulty.Easy ? "Easy: relaxed bots, ideal to learn"
                : GameSettings.Difficulty == Difficulty.Hard ? "Hard: quick, sharp bots that press, slide and finish"
                : "Normal: a fair, balanced game";
            string pace = GameSettings.GameSpeed == 0 ? "slow pace" : GameSettings.GameSpeed == 2 ? "fast pace" : "normal pace";
            _hint.text = $"{bots}  -  {pace}";
            int n = GameSettings.TeamSize;
            _sub.text = n == 1
                ? "You against one AI rival  -  a keeper in each goal"
                : $"You and {(n == 2 ? "an AI teammate" : $"{n - 1} AI teammates")} against {n} AI rivals  -  plus keepers";
        }
    }
}
