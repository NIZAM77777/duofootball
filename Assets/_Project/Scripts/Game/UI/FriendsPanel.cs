using MFR.Core.Net;
using MFR.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>Play with Friends: create a private room (and share its code) or join one by code.</summary>
    public sealed class FriendsPanel : MonoBehaviour
    {
        private InputField _code;
        private Text _note;
        private Button _paste;

        private void OnEnable() => RefreshPaste();

        /// <summary>Offers a one-tap join when an invite link is on the clipboard.</summary>
        private void RefreshPaste()
        {
            if (_paste == null) return;
            var code = Invites.FromClipboard();
            _paste.gameObject.SetActive(code != null);
            if (code != null) Ui.SetLabel(_paste, $"JOIN ROOM {code} FROM YOUR COPIED INVITE");
        }

        public static FriendsPanel Create(Transform parent, System.Action onBack, System.Action onEnterLobby)
        {
            var panel = Ui.Panel("Friends", parent, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1100, 900));
            var fp = panel.gameObject.AddComponent<FriendsPanel>();
            var t = panel.transform;
            Ui.Place(Ui.Text("Title", t, "PLAY WITH FRIENDS", 72, Color.white).rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -70), new Vector2(1000, 90));

            var create = Ui.Button("Create", t, "CREATE A ROOM", new Color(0.2f, 0.78f, 0.35f), () =>
            {
                MainMenu.PrepareOnline();
                OnlineSession.Ensure().Host(MatchMode.Friends, GameSettings.MatchMinutes);
                onEnterLobby();
            }, 50);
            Ui.Place((RectTransform)create.transform, new Vector2(0.5f, 1f), new Vector2(0, -190), new Vector2(760, 130));
            Ui.Place(Ui.Text("Or", t, "— or join a friend's room —", 34, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter, FontStyle.Normal).rectTransform,
                new Vector2(0.5f, 1f), new Vector2(0, -350), new Vector2(900, 50));

            fp._code = Ui.Input("Code", t, "CODE OR LINK", 54, 80);
            Ui.Place((RectTransform)fp._code.transform, new Vector2(0.5f, 1f), new Vector2(-150, -440), new Vector2(560, 120));
            var join = Ui.Button("Join", t, "JOIN", new Color(0.2f, 0.5f, 0.95f), () =>
            {
                string typed = fp._code.text;
                string code = InviteLink.Parse(typed);
                if (code == null && !OnlineSession.LooksLikeAddress(typed))
                {
                    fp._note.text = "Paste the invite link, or type the 6-character room code (like K7PQ2M)";
                    return;
                }
                MainMenu.PrepareOnline();
                OnlineSession.Ensure().Join(code ?? typed.Trim());
                onEnterLobby();
            }, 50);
            Ui.Place((RectTransform)join.transform, new Vector2(0.5f, 1f), new Vector2(330, -440), new Vector2(340, 120));
            fp._note = Ui.Text("Note", t, "Same Wi-Fi works without the internet. Over the internet needs online services.", 30, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter, FontStyle.Normal);
            fp._note.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Place(fp._note.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -560), new Vector2(980, 80));

            fp._paste = Ui.Button("PasteInvite", t, "", new Color(0.95f, 0.6f, 0.15f), () =>
            {
                var code = Invites.FromClipboard();
                if (code == null) return;
                MainMenu.PrepareOnline();
                OnlineSession.Ensure().Join(code);
                onEnterLobby();
            }, 40);
            Ui.Place((RectTransform)fp._paste.transform, new Vector2(0.5f, 1f), new Vector2(0, -650), new Vector2(900, 90), new Vector2(0.5f, 1f));

            var back = Ui.Button("Back", t, "BACK", new Color(0.35f, 0.38f, 0.5f), onBack, 44);
            Ui.Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0, 50), new Vector2(400, 110), new Vector2(0.5f, 0f));
            fp.RefreshPaste();
            return fp;
        }
    }
}
