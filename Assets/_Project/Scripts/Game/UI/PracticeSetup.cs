using MFR.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>Practice setup: opponent difficulty, match length, PLAY.</summary>
    public sealed class PracticeSetup : MonoBehaviour
    {
        private Button[] _difficulty, _length;
        private static readonly int[] Minutes = { 1, 3, 5 };

        public static PracticeSetup Create(Transform parent, System.Action onBack)
        {
            var panel = Ui.Panel("PracticeSetup", parent, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(1100, 760));
            var ps = panel.gameObject.AddComponent<PracticeSetup>();

            Ui.Place(Ui.Text("Title", panel.transform, "PRACTICE", 84, Color.white).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(900, 100));
            Ui.Place(Ui.Text("Sub", panel.transform, "You + an AI teammate vs two AI rivals · works offline", 34, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Normal).rectTransform,
                new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(1000, 50));

            Ui.Place(Ui.Text("DiffLabel", panel.transform, "OPPONENTS", 36, Palette.Gold).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -215), new Vector2(900, 50));
            var diffRow = Ui.Rect("Difficulty", panel.transform);
            Ui.Place(diffRow, new Vector2(0.5f, 1f), new Vector2(0, -320), new Vector2(900, 110));
            Ui.HStack(diffRow, 24);
            ps._difficulty = new Button[3];
            string[] names = { "EASY", "NORMAL", "HARD" };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                ps._difficulty[i] = Ui.Button(names[i], diffRow, names[i], Color.gray, () => { GameSettings.Difficulty = (Difficulty)k; ps.Refresh(); }, 42);
            }

            Ui.Place(Ui.Text("LenLabel", panel.transform, "MATCH LENGTH", 36, Palette.Gold).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -410), new Vector2(900, 50));
            var lenRow = Ui.Rect("Length", panel.transform);
            Ui.Place(lenRow, new Vector2(0.5f, 1f), new Vector2(0, -515), new Vector2(900, 110));
            Ui.HStack(lenRow, 24);
            ps._length = new Button[3];
            for (int i = 0; i < 3; i++)
            {
                int m = Minutes[i];
                ps._length[i] = Ui.Button($"{m}MIN", lenRow, $"{m} MIN", Color.gray, () => { GameSettings.MatchMinutes = m; ps.Refresh(); }, 42);
            }

            var row = Ui.Rect("Actions", panel.transform);
            Ui.Place(row, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(900, 130), new Vector2(0.5f, 0f));
            Ui.HStack(row, 30);
            var back = Ui.Button("Back", row, "BACK", new Color(0.35f, 0.38f, 0.5f), onBack, 44);
            Ui.Size(back, 130, 260);
            var play = Ui.Button("Play", row, "PLAY", new Color(0.2f, 0.78f, 0.35f), SceneFlow.ToPractice, 60);
            Ui.Size(play, 130, 560);
            ps.Refresh();
            return ps;
        }

        private void Refresh()
        {
            int d = (int)GameSettings.Difficulty;
            for (int i = 0; i < _difficulty.Length; i++)
                _difficulty[i].GetComponent<Image>().color = i == d ? new Color(0.2f, 0.55f, 1f) : new Color(0.25f, 0.28f, 0.4f);
            for (int i = 0; i < _length.Length; i++)
                _length[i].GetComponent<Image>().color = Minutes[i] == GameSettings.MatchMinutes ? new Color(0.2f, 0.55f, 1f) : new Color(0.25f, 0.28f, 0.4f);
        }
    }
}
