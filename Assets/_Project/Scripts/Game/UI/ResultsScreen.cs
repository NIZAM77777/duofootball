using MFR.Core;
using MFR.Core.Progress;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>Full-time screen: score, result, stats, what the match earned, and what to do next.</summary>
    public sealed class ResultsScreen : MonoBehaviour
    {
        public enum Buttons { Practice, OnlineHost, OnlineClient }

        public bool IsOpen { get; private set; }
        public System.Action OnBackToLobby;
        public System.Action OnLeave;
        private GameObject _root;

        public void Show(MatchResult r, Team human, MatchReward reward, Buttons buttons)
        {
            if (IsOpen) return;
            IsOpen = true;
            var canvas = Ui.Canvas("Results", 40);
            canvas.transform.SetParent(transform, false);
            _root = canvas.gameObject;
            var dim = Ui.Image("Dim", canvas.transform, new Color(0f, 0f, 0f, 0.55f), null, true);
            Ui.Stretch(dim.rectTransform);
            var panel = Ui.Panel("Panel", canvas.transform, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 940));

            string headline;
            Color headColor;
            if (r.Winner == null) { headline = "DRAW"; headColor = Color.white; }
            else if (r.Winner == human) { headline = "YOU WIN!"; headColor = Palette.Gold; }
            else { headline = "YOU LOSE"; headColor = new Color(1f, 0.55f, 0.5f); }

            Ui.Place(Ui.Text("Head", panel.transform, "FULL TIME", 44, new Color(1f, 1f, 1f, 0.75f)).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -55), new Vector2(900, 60));
            Ui.Place(Ui.Text("Result", panel.transform, headline, 110, headColor).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -140), new Vector2(900, 130));

            var score = Ui.Rect("Score", panel.transform);
            Ui.Place(score, new Vector2(0.5f, 1f), new Vector2(0, -270), new Vector2(800, 120));
            Ui.Place(Ui.Text("Blue", score, "BLUE", 52, Palette.Blue).rectTransform, new Vector2(0f, 0.5f), new Vector2(110, 0), new Vector2(220, 100));
            Ui.Place(Ui.Text("Num", score, $"{r.ScoreBlue}  -  {r.ScoreRed}", 100, Color.white).rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(360, 120));
            Ui.Place(Ui.Text("Red", score, "RED", 52, Palette.Red).rectTransform, new Vector2(1f, 0.5f), new Vector2(-110, 0), new Vector2(220, 100));
            if (r.ShootoutBlue.HasValue)
                Ui.Place(Ui.Text("Pens", panel.transform, $"PENALTIES  {r.ShootoutBlue} - {r.ShootoutRed}", 38, Palette.Gold).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -345), new Vector2(800, 50));

            var s = r.Stats;
            string stats =
                $"SHOTS  {s.Shots[0]} - {s.Shots[1]}     PASSES  {s.Passes[0]} - {s.Passes[1]}     TACKLES  {s.Tackles[0]} - {s.Tackles[1]}     DUO STRIKES  {s.DuoStrikes[0]} - {s.DuoStrikes[1]}";
            Ui.Place(Ui.Text("Stats", panel.transform, stats, 34, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, false).rectTransform,
                new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(1000, 60));

            if (reward != null)
            {
                string rewardLine = $"+{reward.XpGained} XP    +{reward.CoinsGained} COINS";
                if (reward.Ranked)
                {
                    string sign = reward.RatingDelta >= 0 ? "+" : "";
                    rewardLine = $"RATING {reward.RatingAfter} ({sign}{reward.RatingDelta})  ·  {Rating.TierOf(reward.RatingAfter).ToString().ToUpper()}      " + rewardLine;
                }
                Ui.Place(Ui.Text("Reward", panel.transform, rewardLine, 38, Palette.Gold).rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(1050, 56));
                if (reward.LevelAfter > reward.LevelBefore)
                {
                    string unlocked = reward.NewItems.Count > 0 ? "  ·  NEW IN THE LOCKER ROOM: " + string.Join(", ", reward.NewItems.ConvertAll(i => i.Name.ToUpper())) : "";
                    var lvl = Ui.Text("Level", panel.transform, $"LEVEL UP! LEVEL {reward.LevelAfter}{unlocked}", 32, new Color(0.5f, 1f, 0.6f));
                    lvl.horizontalOverflow = HorizontalWrapMode.Wrap;
                    Ui.Place(lvl.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -110), new Vector2(1000, 80));
                }
            }

            var row = Ui.Rect("Buttons", panel.transform);
            Ui.Place(row, new Vector2(0.5f, 0f), new Vector2(0, 60), new Vector2(860, 120), new Vector2(0.5f, 0f));
            Ui.HStack(row, 40);
            switch (buttons)
            {
                case Buttons.Practice:
                    Ui.Button("Again", row, "PLAY AGAIN", new Color(0.2f, 0.75f, 0.35f), SceneFlow.ToPractice, 46);
                    Ui.Button("Menu", row, "MENU", new Color(0.2f, 0.5f, 0.95f), SceneFlow.ToMenu, 46);
                    break;
                case Buttons.OnlineHost:
                    Ui.Button("Lobby", row, "BACK TO LOBBY", new Color(0.2f, 0.75f, 0.35f), () => OnBackToLobby?.Invoke(), 46);
                    Ui.Button("Leave", row, "LEAVE", new Color(0.85f, 0.3f, 0.3f), () => OnLeave?.Invoke(), 46);
                    break;
                default:
                    var wait = Ui.Text("Wait", row, "WAITING FOR HOST…", 38, new Color(1f, 1f, 1f, 0.8f));
                    Ui.Button("Leave", row, "LEAVE", new Color(0.85f, 0.3f, 0.3f), () => OnLeave?.Invoke(), 46);
                    break;
            }
        }
    }
}
