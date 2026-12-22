using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>The Arena Cup screen: the three ties of the current draw, trophies won, and PLAY.</summary>
    public sealed class CupPanel : MonoBehaviour
    {
        private Text _sub;
        private Text[] _club, _state;
        private Image[] _rows;
        private Button _play;

        public static CupPanel Create(Transform parent, System.Action onBack)
        {
            var panel = Ui.Card("Cup", parent, "ARENA CUP", new Vector2(1240, 960), 0);
            var cp = panel.gameObject.AddComponent<CupPanel>();
            var t = panel.transform;

            cp._sub = Ui.Text("Sub", t, "", 34, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter, FontStyle.Normal, false);
            Ui.Place(cp._sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -Ui.TitleBarHeight - 22), new Vector2(1100, 50), new Vector2(0.5f, 1f));

            cp._club = new Text[CupRun.Rounds];
            cp._state = new Text[CupRun.Rounds];
            cp._rows = new Image[CupRun.Rounds];
            for (int i = 0; i < CupRun.Rounds; i++)
            {
                var row = Ui.Image("Round" + i, t, new Color(0f, 0f, 0f, 0.28f), Textures.RoundedSprite());
                Ui.Place(row.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -Ui.TitleBarHeight - 100 - i * 150), new Vector2(1080, 130), new Vector2(0.5f, 1f));
                cp._rows[i] = row;
                var name = Ui.Text("Stage", row.transform, CupRun.RoundNames[i], 36, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleLeft);
                Ui.Place(name.rectTransform, new Vector2(0f, 0.5f), new Vector2(36, 0), new Vector2(330, 80), new Vector2(0f, 0.5f));
                cp._club[i] = Ui.Text("Club", row.transform, "", 44, Color.white, TextAnchor.MiddleLeft);
                Ui.Place(cp._club[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(370, 0), new Vector2(480, 80), new Vector2(0f, 0.5f));
                cp._state[i] = Ui.Text("State", row.transform, "", 34, Palette.Gold, TextAnchor.MiddleRight);
                Ui.Place(cp._state[i].rectTransform, new Vector2(1f, 0.5f), new Vector2(-36, 0), new Vector2(230, 80), new Vector2(1f, 0.5f));
            }

            var note = Ui.Text("Note", t, "Win three ties in a row to lift the cup. A draw goes to golden goal, then penalties.", 30, Palette.Gold,
                TextAnchor.MiddleCenter, FontStyle.Normal, false);
            note.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Place(note.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 185), new Vector2(1100, 70), new Vector2(0.5f, 0f));

            var actions = Ui.Rect("Actions", t);
            Ui.Place(actions, new Vector2(0.5f, 0f), new Vector2(0, 45), new Vector2(900, 125), new Vector2(0.5f, 0f));
            var h = Ui.HStack(actions, 30);
            h.childForceExpandWidth = false;
            var back = Ui.Button("Back", actions, "BACK", Ui.ButtonGrey, onBack, 44);
            Ui.Size(back, 125, 280).flexibleWidth = 0f;
            cp._play = Ui.Button("Play", actions, "KICK OFF", Ui.ButtonGreen, SceneFlow.ToCup, 54);
            Ui.Size(cp._play, 125, 590).flexibleWidth = 1f;
            cp.Refresh();
            return cp;
        }

        private void OnEnable()
        {
            if (_club != null) Refresh();
        }

        private void Refresh()
        {
            int round = CupRun.Round;
            int trophies = CupRun.Trophies;
            int n = GameSettings.TeamSize;
            _sub.text = (trophies == 0 ? "No trophies yet" : trophies == 1 ? "1 trophy won" : $"{trophies} trophies won")
                + $"  -  {n} v {n}, {GameSettings.MatchMinutes} minute ties";
            for (int i = 0; i < CupRun.Rounds; i++)
            {
                var club = CupRun.OpponentOf(i);
                bool known = i <= round;
                _club[i].text = known ? club.Name : "? ? ?";
                _club[i].color = known ? Color.Lerp(club.Color, Color.white, 0.25f) : new Color(1f, 1f, 1f, 0.45f);
                _state[i].text = i < round ? "WON" : i == round ? CupRun.DifficultyOf(i).ToString().ToUpper() : "";
                _state[i].color = i < round ? new Color(0.5f, 1f, 0.6f) : Palette.Gold;
                _rows[i].color = i == round ? new Color(0.16f, 0.34f, 0.78f, 0.55f) : new Color(0f, 0f, 0f, 0.28f);
            }
            Ui.SetLabel(_play, "PLAY " + CupRun.RoundNames[round]);
        }
    }
}
