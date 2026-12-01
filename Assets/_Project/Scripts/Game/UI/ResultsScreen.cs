using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>Full-time screen: score, result line, match stats, PLAY AGAIN and MENU.</summary>
    public sealed class ResultsScreen : MonoBehaviour
    {
        public bool IsOpen { get; private set; }
        private GameObject _root;

        public void Show(MatchResult r, Team human)
        {
            if (IsOpen) return;
            IsOpen = true;
            var canvas = Ui.Canvas("Results", 40);
            canvas.transform.SetParent(transform, false);
            _root = canvas.gameObject;
            var dim = Ui.Image("Dim", canvas.transform, new Color(0f, 0f, 0f, 0.55f), null, true);
            Ui.Stretch(dim.rectTransform);
            var panel = Ui.Panel("Panel", canvas.transform, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 820));

            string headline;
            Color headColor;
            if (r.Winner == null) { headline = "DRAW"; headColor = Color.white; }
            else if (r.Winner == human) { headline = "YOU WIN!"; headColor = Palette.Gold; }
            else { headline = "YOU LOSE"; headColor = new Color(1f, 0.55f, 0.5f); }

            Ui.Place(Ui.Text("Head", panel.transform, "FULL TIME", 44, new Color(1f, 1f, 1f, 0.75f)).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(900, 60));
            Ui.Place(Ui.Text("Result", panel.transform, headline, 110, headColor).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(900, 130));

            var score = Ui.Rect("Score", panel.transform);
            Ui.Place(score, new Vector2(0.5f, 1f), new Vector2(0, -290), new Vector2(800, 120));
            Ui.Place(Ui.Text("Blue", score, "BLUE", 52, Palette.Blue).rectTransform, new Vector2(0f, 0.5f), new Vector2(110, 0), new Vector2(220, 100));
            Ui.Place(Ui.Text("Num", score, $"{r.ScoreBlue}  -  {r.ScoreRed}", 100, Color.white).rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 120));
            Ui.Place(Ui.Text("Red", score, "RED", 52, Palette.Red).rectTransform, new Vector2(1f, 0.5f), new Vector2(-110, 0), new Vector2(220, 100));

            var s = r.Stats;
            string stats =
                $"SHOTS      {s.Shots[0],2}   -   {s.Shots[1],-2}\n" +
                $"PASSES     {s.Passes[0],2}   -   {s.Passes[1],-2}\n" +
                $"TACKLES    {s.Tackles[0],2}   -   {s.Tackles[1],-2}";
            var st = Ui.Text("Stats", panel.transform, stats, 40, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, false);
            Ui.Place(st.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(800, 170));

            var row = Ui.Rect("Buttons", panel.transform);
            Ui.Place(row, new Vector2(0.5f, 0f), new Vector2(0, 70), new Vector2(820, 120), new Vector2(0.5f, 0f));
            Ui.HStack(row, 40);
            Ui.Button("Again", row, "PLAY AGAIN", new Color(0.2f, 0.75f, 0.35f), SceneFlow.ToPractice, 46);
            Ui.Button("Menu", row, "MENU", new Color(0.2f, 0.5f, 0.95f), SceneFlow.ToMenu, 46);
        }
    }
}
