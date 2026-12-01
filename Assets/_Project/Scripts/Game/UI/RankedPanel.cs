using System.Text;
using MFR.Core.Net;
using MFR.Core.Progress;
using MFR.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>Ranked: your tier and rating, progress to the next tier, PLAY RANKED, and the leaderboard.</summary>
    public sealed class RankedPanel : MonoBehaviour
    {
        private static readonly Color[] TierColors =
        {
            new Color(0.8f, 0.5f, 0.25f), new Color(0.78f, 0.8f, 0.85f), Palette.Gold,
            new Color(0.45f, 0.9f, 0.85f), new Color(0.5f, 0.7f, 1f), new Color(1f, 0.4f, 0.9f),
        };

        private Text _tier, _rating, _record, _next, _board;
        private Image _bar;

        public static RankedPanel Create(Transform parent, System.Action onBack, System.Action onEnterLobby)
        {
            var panel = Ui.Panel("Ranked", parent, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -30), new Vector2(1500, 860));
            var rp = panel.gameObject.AddComponent<RankedPanel>();
            var t = panel.transform;
            Ui.Place(Ui.Text("Title", t, "RANKED", 72, Color.white).rectTransform, new Vector2(0.27f, 1f), new Vector2(0, -70), new Vector2(700, 90), new Vector2(0.5f, 1f));
            rp._tier = Ui.Text("Tier", t, "", 110, Palette.Gold);
            Ui.Place(rp._tier.rectTransform, new Vector2(0.27f, 1f), new Vector2(0, -170), new Vector2(700, 130), new Vector2(0.5f, 1f));
            rp._rating = Ui.Text("Rating", t, "", 48, Color.white);
            Ui.Place(rp._rating.rectTransform, new Vector2(0.27f, 1f), new Vector2(0, -305), new Vector2(700, 60), new Vector2(0.5f, 1f));
            var barBack = Ui.Image("BarBack", t, new Color(0f, 0f, 0f, 0.4f), Textures.RoundedSprite());
            Ui.Place(barBack.rectTransform, new Vector2(0.27f, 1f), new Vector2(0, -385), new Vector2(560, 30), new Vector2(0.5f, 1f));
            rp._bar = Ui.Image("Bar", barBack.transform, Palette.Gold, Textures.RoundedSprite());
            rp._bar.rectTransform.anchorMin = Vector2.zero;
            rp._bar.rectTransform.anchorMax = Vector2.one;
            rp._bar.rectTransform.pivot = new Vector2(0f, 0.5f);
            rp._bar.rectTransform.offsetMin = rp._bar.rectTransform.offsetMax = Vector2.zero;
            rp._next = Ui.Text("Next", t, "", 30, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Normal);
            Ui.Place(rp._next.rectTransform, new Vector2(0.27f, 1f), new Vector2(0, -425), new Vector2(700, 40), new Vector2(0.5f, 1f));
            rp._record = Ui.Text("Record", t, "", 36, Color.white);
            Ui.Place(rp._record.rectTransform, new Vector2(0.27f, 1f), new Vector2(0, -462), new Vector2(700, 50), new Vector2(0.5f, 1f));
            var rules = Ui.Text("Rules", t, "Win to gain rating, lose and it drops. Draws go to golden-goal extra time, then penalties.", 24, new Color(1f, 1f, 1f, 0.6f), TextAnchor.MiddleCenter, FontStyle.Normal);
            rules.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Place(rules.rectTransform,
                new Vector2(0.27f, 1f), new Vector2(0, -515), new Vector2(640, 60), new Vector2(0.5f, 1f));

            var play = Ui.Button("Play", t, "PLAY RANKED", new Color(0.95f, 0.55f, 0.15f), () =>
            {
                MainMenu.PrepareOnline();
                OnlineSession.Ensure().QuickMatch(MatchMode.Ranked);
                onEnterLobby();
            }, 56);
            Ui.Place((RectTransform)play.transform, new Vector2(0.27f, 0f), new Vector2(0, 150), new Vector2(560, 125), new Vector2(0.5f, 0f));
            var back = Ui.Button("Back", t, "BACK", new Color(0.35f, 0.38f, 0.5f), onBack, 44);
            Ui.Place((RectTransform)back.transform, new Vector2(0.27f, 0f), new Vector2(0, 40), new Vector2(360, 100), new Vector2(0.5f, 0f));

            var boardBg = Ui.Image("Leaderboard", t, new Color(0f, 0f, 0f, 0.3f), Textures.RoundedSprite());
            Ui.Place(boardBg.rectTransform, new Vector2(0.75f, 0.5f), new Vector2(-10, 0), new Vector2(660, 760), new Vector2(0.5f, 0.5f));
            Ui.Place(Ui.Text("BoardTitle", boardBg.transform, "LEADERBOARD", 44, Palette.Gold).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -50), new Vector2(600, 60));
            rp._board = Ui.Text("Rows", boardBg.transform, "Loading…", 32, Color.white, TextAnchor.UpperLeft, FontStyle.Normal, false);
            rp._board.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Place(rp._board.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -110), new Vector2(580, 620), new Vector2(0.5f, 1f));
            return rp;
        }

        private void OnEnable()
        {
            Refresh();
            LoadBoard();
        }

        private void Refresh()
        {
            if (_tier == null) return;
            var p = ProfileStore.Current;
            var tier = p.Tier;
            _tier.text = tier.ToString().ToUpper();
            _tier.color = TierColors[(int)tier];
            _rating.text = $"RATING {p.Rating}";
            int next = Rating.NextTierAt(p.Rating);
            if (next < 0)
            {
                _next.text = "Top tier!";
                _bar.rectTransform.localScale = Vector3.one;
            }
            else
            {
                int floor = tier == RankTier.Bronze ? Rating.Start - 100 : NextFloorBelow(p.Rating);
                float f = Mathf.InverseLerp(floor, next, p.Rating);
                _bar.rectTransform.localScale = new Vector3(Mathf.Max(0.02f, f), 1f, 1f);
                _next.text = $"{next - p.Rating} to {((RankTier)((int)tier + 1)).ToString().ToUpper()}";
            }
            _record.text = $"{p.Wins} W   {p.Draws} D   {p.Losses} L   ·   {p.RankedPlayed} ranked";
        }

        private static int NextFloorBelow(int rating)
        {
            int r = rating;
            while (r > Rating.Floor && Rating.TierOf(r - 1) == Rating.TierOf(rating)) r--;
            return r;
        }

        private async void LoadBoard()
        {
            if (_board == null) return;
            _board.text = "Loading…";
            bool online = await OnlineServices.InitAsync();
            if (this == null || _board == null) return;
            if (!online)
            {
                _board.text = "The worldwide leaderboard appears once the game is connected to Unity online services.\n\nYour rating is saved on this phone and counts already.";
                return;
            }
            var rows = await OnlineServices.TopAsync(15);
            if (this == null || _board == null) return;
            if (rows.Count == 0) { _board.text = "No ranked players yet. Be the first!"; return; }
            var sb = new StringBuilder();
            foreach (var r in rows) sb.AppendLine($"{r.Rank,3}.  {Trim(r.Name)}   {r.Rating}");
            _board.text = sb.ToString();
        }

        private static string Trim(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Player";
            int hash = name.IndexOf('#');
            return hash > 0 ? name.Substring(0, hash) : name;
        }
    }
}
