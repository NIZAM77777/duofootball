using MFR.Core;
using MFR.Core.Net;
using MFR.Net;
using UnityEngine;
using UnityEngine.UI;

namespace MFR.Game
{
    /// <summary>The online room: code, up to eight slots (empty ones are played by bots, keepers always are), team switch, ready and start.</summary>
    public sealed class LobbyPanel : MonoBehaviour
    {
        public System.Action OnClosed;

        private Text _title, _code, _info, _status, _countdown;
        private readonly Text[] _slotName = new Text[Squad.OutfieldSlots];
        private readonly Text[] _slotSub = new Text[Squad.OutfieldSlots];
        private readonly Image[] _slotBg = new Image[Squad.OutfieldSlots];
        private Button _switch, _ready, _start, _leave, _share, _copy, _format, _webInvite;

        public static LobbyPanel Create(Transform parent, System.Action onClosed)
        {
            var panel = Ui.Panel("Lobby", parent, Palette.Panel);
            Ui.Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1500, 940));
            var lp = panel.gameObject.AddComponent<LobbyPanel>();
            lp.OnClosed = onClosed;
            var t = panel.transform;
            lp._title = Ui.Text("Title", t, "ROOM", 64, Color.white);
            Ui.Place(lp._title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -60), new Vector2(1200, 80));
            // Friends join with the invite link; the code is only a fallback for typing on the same Wi-Fi.
            lp._code = Ui.Text("Code", t, "", 44, Palette.Gold);
            Ui.Place(lp._code.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(700, 60));
            // Browser: one big button that copies the invite link (CrazyGames link that opens the game in this room).
            lp._webInvite = Ui.Button("CopyInviteLink", t, "COPY INVITE LINK", Ui.ButtonGreen, lp.CopyWebInvite, 46);
            Ui.Place((RectTransform)lp._webInvite.transform, new Vector2(0.5f, 1f), new Vector2(0, -150), new Vector2(640, 100));
            lp._webInvite.gameObject.SetActive(false);
            // Invite: share the link through the phone's share sheet, or copy it.
            lp._share = Ui.Button("ShareInvite", t, "SHARE INVITE LINK", new Color(0.2f, 0.65f, 0.95f), lp.ShareInvite, 32);
            Ui.Place((RectTransform)lp._share.transform, new Vector2(1f, 1f), new Vector2(-40, -40), new Vector2(380, 80), new Vector2(1f, 1f));
            lp._copy = Ui.Button("CopyInvite", t, "COPY LINK", new Color(0.3f, 0.35f, 0.5f), lp.CopyInvite, 30);
            Ui.Place((RectTransform)lp._copy.transform, new Vector2(1f, 1f), new Vector2(-40, -130), new Vector2(380, 66), new Vector2(1f, 1f));

            // Friends rooms: the host picks 1v1 up to 4v4.
            lp._format = Ui.Button("Format", t, "FORMAT: 2 v 2", new Color(0.15f, 0.6f, 0.55f), lp.ToggleFormat, 32);
            Ui.Place((RectTransform)lp._format.transform, new Vector2(0f, 1f), new Vector2(40, -40), new Vector2(380, 80), new Vector2(0f, 1f));

            lp._info = Ui.Text("Info", t, "", 30, new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Normal);
            Ui.Place(lp._info.rectTransform, new Vector2(0.5f, 1f), new Vector2(0, -255), new Vector2(1400, 40));

            // Each side: up to four players top to bottom (the keeper is always a bot).
            for (int i = 0; i < Squad.OutfieldSlots; i++)
            {
                Team team = Lobby.TeamOfSlot(i);
                int col = team == Team.Blue ? 0 : 1;
                int row = Squad.OutfieldIndex(i);
                var bg = Ui.Image("Slot" + i, t, Palette.TeamDark(team), Textures.RoundedSprite());
                Ui.Place(bg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(col == 0 ? -360 : 360, 70 - row * 82), new Vector2(660, 74));
                lp._slotBg[i] = bg;
                lp._slotName[i] = Ui.Text("Name", bg.transform, "", 36, Color.white);
                Ui.Place(lp._slotName[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 14), new Vector2(620, 44));
                lp._slotSub[i] = Ui.Text("Sub", bg.transform, "", 22, new Color(1f, 1f, 1f, 0.8f), TextAnchor.MiddleCenter, FontStyle.Normal);
                Ui.Place(lp._slotSub[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, -22), new Vector2(620, 30));
            }
            Ui.Place(Ui.Text("BlueHead", t, "BLUE  +  AI KEEPER", 34, Palette.Blue).rectTransform, new Vector2(0.5f, 0.5f), new Vector2(-360, 128), new Vector2(560, 46));
            Ui.Place(Ui.Text("RedHead", t, "RED  +  AI KEEPER", 34, Palette.Red).rectTransform, new Vector2(0.5f, 0.5f), new Vector2(360, 128), new Vector2(560, 46));

            lp._countdown = Ui.Text("Countdown", t, "", 36, Palette.Gold);
            Ui.Place(lp._countdown.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 225), new Vector2(1200, 50));
            lp._status = Ui.Text("Status", t, "", 32, new Color(1f, 0.85f, 0.5f), TextAnchor.MiddleCenter, FontStyle.Normal);
            Ui.Place(lp._status.rectTransform, new Vector2(0.5f, 0f), new Vector2(0, 185), new Vector2(1400, 50));

            var row2 = Ui.Rect("Buttons", t);
            Ui.Place(row2, new Vector2(0.5f, 0f), new Vector2(0, 40), new Vector2(1400, 120), new Vector2(0.5f, 0f));
            Ui.HStack(row2, 30);
            lp._switch = Ui.Button("Switch", row2, "SWITCH TEAM", new Color(0.55f, 0.4f, 0.95f), lp.SwitchTeam, 40);
            lp._ready = Ui.Button("Ready", row2, "READY", new Color(0.2f, 0.75f, 0.35f), lp.ToggleReady, 40);
            lp._start = Ui.Button("Start", row2, "START MATCH", new Color(0.95f, 0.6f, 0.15f), () => OnlineSession.Instance?.StartMatchNow(), 40);
            lp._leave = Ui.Button("Leave", row2, "LEAVE", new Color(0.85f, 0.3f, 0.3f), lp.Leave, 40);
            return lp;
        }

        private string InviteText()
        {
            var s = OnlineSession.Instance;
            return InviteLink.ShareText(s.RoomCodeShown, ProfileStore.Current.Name);
        }

        private void ShareInvite()
        {
            var s = OnlineSession.Instance;
            if (s == null || string.IsNullOrEmpty(s.RoomCodeShown)) return;
            if (!Invites.Share(InviteText())) _status.text = "Invite link copied — paste it to your friend";
        }

        private void CopyInvite()
        {
            var s = OnlineSession.Instance;
            if (s == null || string.IsNullOrEmpty(s.RoomCodeShown)) return;
            Invites.Copy(InviteText());
            Ui.SetLabel(_copy, "COPIED!");
            _copiedTimer = 2f;
        }

        private float _copiedTimer;

        private void CopyWebInvite()
        {
            var s = OnlineSession.Instance;
            if (s == null || string.IsNullOrEmpty(s.RoomCodeShown)) return;
            CrazyGames.Copy(CrazyGames.InviteLinkFor(s.RoomCodeShown));
            Ui.SetLabel(_webInvite, "LINK COPIED!");
            _copiedTimer = 2f;
        }

        private void ToggleFormat()
        {
            var s = OnlineSession.Instance;
            var st = s?.Client?.LobbyState;
            if (st == null || !s.IsHost) return;
            int next = st.TeamSize >= Squad.MaxOutfieldPerTeam ? 1 : st.TeamSize + 1;
            // Skip formats that can't seat everyone already here.
            if (s.Server != null)
                while (next != st.TeamSize && !s.Server.Lobby.SetTeamSize(next)) next = next >= Squad.MaxOutfieldPerTeam ? 1 : next + 1;
            s.Client.RequestTeamSize(next);
        }

        private void SwitchTeam()
        {
            var s = OnlineSession.Instance;
            if (s?.Client == null || s.Client.MySlot < 0) return;
            s.Client.PickTeam(Lobby.TeamOfSlot(s.Client.MySlot).Other());
        }

        private void ToggleReady()
        {
            var s = OnlineSession.Instance;
            var st = s?.Client?.LobbyState;
            if (st == null || s.Client.MySlot < 0) return;
            s.Client.SetReady(!st.Slots[s.Client.MySlot].Ready);
        }

        private void Leave()
        {
            OnlineSession.Instance?.Leave();
            OnClosed?.Invoke();
        }

        private void Update()
        {
            var s = OnlineSession.Instance;
            if (s == null) return;
            var st = s.Client?.LobbyState;
            var mode = st != null ? st.Mode : s.Mode;
            _title.text = mode == MatchMode.Ranked ? "RANKED MATCH" : mode == MatchMode.Quick ? "QUICK MATCH" : "FRIENDS ROOM";
            bool web = Platform.IsWeb;
            _code.text = web || string.IsNullOrEmpty(s.RoomCodeShown) ? "" : "ROOM CODE  " + s.RoomCodeShown;
            if (!s.Active) _info.text = "";
            else if (web) _info.text = "Send the link to your friends - one click and they're in. Empty spots are played by bots.";
            else if (s.OverInternet) _info.text = "Send the invite link - one tap and your friends are in the room";
            else if (s.IsHost) _info.text = $"Same Wi-Fi · send the invite link (or the code, address {s.HostAddress})";
            else _info.text = "Same Wi-Fi";
            _status.text = s.Busy || !s.Active ? s.Status : (st == null ? s.Status : "");

            int me = s.Client != null ? s.Client.MySlot : -1;
            int size = st != null ? st.TeamSize : 2;
            for (int i = 0; i < _slotBg.Length; i++)
            {
                _slotBg[i].gameObject.SetActive(Squad.OutfieldIndex(i) < size);
                var slot = st?.Slots[i];
                bool human = slot != null && slot.Occupied;
                _slotName[i].text = human ? slot.Name + (i == me ? "  (YOU)" : "") : "BOT";
                _slotSub[i].text = !human ? "joins if nobody takes this spot" :
                    !slot.Connected ? "reconnecting…" :
                    $"{Core.Progress.Rating.TierOf(slot.Rating).ToString().ToUpper()} · {slot.Rating}" + (mode == MatchMode.Friends ? (slot.Ready ? "  ·  READY" : "  ·  not ready") : "");
                var c = Palette.TeamDark(Lobby.TeamOfSlot(i));
                _slotBg[i].color = i == me ? Color.Lerp(c, Palette.TeamColor(Lobby.TeamOfSlot(i)), 0.7f) : human ? c : new Color(c.r, c.g, c.b, 0.45f);
            }

            bool friends = mode == MatchMode.Friends;
            _format.gameObject.SetActive(friends && s.IsHost && st != null && !st.InMatch);
            if (st != null) Ui.SetLabel(_format, $"FORMAT: {st.TeamSize} v {st.TeamSize}");
            bool canInvite = s.Active && !string.IsNullOrEmpty(s.RoomCodeShown) && mode == MatchMode.Friends;
            _share.gameObject.SetActive(canInvite && !web);
            _copy.gameObject.SetActive(canInvite && !web);
            _webInvite.gameObject.SetActive(canInvite && web);
            if (_copiedTimer > 0f && (_copiedTimer -= Time.unscaledDeltaTime) <= 0f)
            {
                Ui.SetLabel(_copy, "COPY LINK");
                Ui.SetLabel(_webInvite, "COPY INVITE LINK");
            }
            _switch.gameObject.SetActive(s.Active && st != null && !st.InMatch);
            _ready.gameObject.SetActive(friends && st != null && me >= 0);
            if (friends && st != null && me >= 0) Ui.SetLabel(_ready, st.Slots[me].Ready ? "NOT READY" : "READY");
            _start.gameObject.SetActive(friends && s.IsHost);
            _start.interactable = s.IsHost && s.Server != null && s.Server.Lobby.CanStart;
            _countdown.text = !friends && s.IsHost && s.AutoStartIn > 0f
                ? $"Kick-off in {Mathf.CeilToInt(s.AutoStartIn)} s · bots fill empty spots"
                : !friends && s.Active && !s.IsHost ? "Waiting for kick-off…" : "";
        }
    }
}
