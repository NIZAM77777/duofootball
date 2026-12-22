using System;
using System.Runtime.InteropServices;
using MFR.Core;
using MFR.Core.Net;
using MFR.Net;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// CrazyGames portal integration for the web build:
    /// - gameplay start/stop, "happy time" after a win, midgame ads between matches (game muted while they play);
    /// - friends rooms: the room is published as CrazyGames room data (friends see it and join from the site), the
    ///   invite link opens the game straight into the room, and an invite clicked while playing joins at once;
    /// - instant multiplayer: launched from the site's multiplayer button, the game opens a room right away;
    /// - the player's CrazyGames username, the portal's mute setting, its device type and its account-linked saves.
    /// Outside a CrazyGames page (Editor, Android, Windows, other web sites) everything falls back quietly: invite
    /// links become "?room=CODE" links to the same page and saves stay in PlayerPrefs.
    /// </summary>
    public sealed class CrazyGames : MonoBehaviour
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int CG_Available();
        [DllImport("__Internal")] private static extern void CG_GameCall(string name);
        [DllImport("__Internal")] private static extern void CG_MidgameAd(string objectName);
        [DllImport("__Internal")] private static extern string CG_InviteRoom();
        [DllImport("__Internal")] private static extern int CG_InstantMultiplayer();
        [DllImport("__Internal")] private static extern string CG_InviteLink(string code);
        [DllImport("__Internal")] private static extern void CG_UpdateRoom(string code, int joinable);
        [DllImport("__Internal")] private static extern void CG_LeftRoom();
        [DllImport("__Internal")] private static extern void CG_ListenJoinRoom(string objectName);
        [DllImport("__Internal")] private static extern void CG_Username(string objectName);
        [DllImport("__Internal")] private static extern string CG_DeviceType();
        [DllImport("__Internal")] private static extern int CG_Muted();
        [DllImport("__Internal")] private static extern string CG_DataGet(string key);
        [DllImport("__Internal")] private static extern void CG_DataSet(string key, string value);
        [DllImport("__Internal")] private static extern void CG_Copy(string text);
#else
        private static int CG_Available() => 0;
        private static void CG_GameCall(string name) { }
        private static void CG_MidgameAd(string objectName) { }
        private static string CG_InviteRoom() => null;
        private static int CG_InstantMultiplayer() => 0;
        private static string CG_InviteLink(string code) => null;
        private static void CG_UpdateRoom(string code, int joinable) { }
        private static void CG_LeftRoom() { }
        private static void CG_ListenJoinRoom(string objectName) { }
        private static void CG_Username(string objectName) { }
        private static string CG_DeviceType() => "";
        private static int CG_Muted() => 0;
        private static string CG_DataGet(string key) => null;
        private static void CG_DataSet(string key, string value) { }
        private static void CG_Copy(string text) { }
#endif

        private static CrazyGames _instance;
        private static bool _available, _inGameplay;
        private Action _afterAd;
        private float _adTimeout;
        private bool _adMuted;

        // Room data last sent, so the portal only hears about changes.
        private string _roomSent = "";
        private bool _joinableSent;
        private float _muteCheck;
        private bool _portalMuted;

        /// <summary>True when the game runs on a CrazyGames page with the SDK ready.</summary>
        public static bool Available { get { Init(); return _available; } }

        /// <summary>The player's CrazyGames username (empty for guests and outside CrazyGames).</summary>
        public static string Username { get; private set; } = "";

        /// <summary>The site asked to start straight in a multiplayer room (taken once).</summary>
        public static bool TakeInstantMultiplayer()
        {
            Init();
            if (!_instantPending) return false;
            _instantPending = false;
            return true;
        }
        private static bool _instantPending;

        /// <summary>Whether the site asked for an instant multiplayer room, without using the request up.</summary>
        public static bool PeekInstantMultiplayer()
        {
            Init();
            return _instantPending;
        }

        /// <summary>"mobile", "tablet", "desktop" or "" when unknown.</summary>
        public static string DeviceType { get; private set; } = "";

        public static void Init()
        {
            if (_instance != null) return;
            var go = new GameObject("CrazyGames");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<CrazyGames>();
            _available = Platform.IsWeb && CG_Available() == 1;
            if (!Platform.IsWeb) return;
            // An invite link that opened the page (CrazyGames or a plain ?room= link elsewhere).
            string room = RoomCode.Normalize(CG_InviteRoom() ?? "");
            if (RoomCode.IsValid(room)) Invites.SetPending(room);
            if (!_available) return;
            Debug.Log("[MFR] CrazyGames SDK ready");
            _instantPending = CG_InstantMultiplayer() == 1;
            DeviceType = CG_DeviceType() ?? "";
            CG_ListenJoinRoom(go.name);
            CG_Username(go.name);
        }

        /// <summary>The player is in a match and playing (not in menus, pause or results).</summary>
        public static void GameplayStart()
        {
            if (!Available || _inGameplay) return;
            _inGameplay = true;
            CG_GameCall("gameplayStart");
        }

        public static void GameplayStop()
        {
            if (!Available || !_inGameplay) return;
            _inGameplay = false;
            CG_GameCall("gameplayStop");
        }

        /// <summary>A moment of joy (a win): the portal may celebrate it.</summary>
        public static void HappyTime()
        {
            if (Available) CG_GameCall("happytime");
        }

        /// <summary>Shows a midgame ad if the portal has one ready, then runs <paramref name="then"/>.</summary>
        public static void MidgameAd(Action then)
        {
            if (!Available || _instance._afterAd != null)
            {
                if (_instance == null || _instance._afterAd == null) then?.Invoke();
                return;
            }
            GameplayStop();
            _instance._afterAd = then;
            _instance._adTimeout = 60f; // never leave the player stuck if the portal doesn't answer
            CG_MidgameAd(_instance.gameObject.name);
        }

        // ------------------------------------------------------------ invites and saves

        /// <summary>The link that brings a friend straight into room <paramref name="code"/>.</summary>
        public static string InviteLinkFor(string code)
        {
            Init();
            return Platform.IsWeb ? CG_InviteLink(code) ?? "" : MFR.Core.Net.InviteLink.Make(code);
        }

        /// <summary>Copies text to the clipboard (browser clipboard on the web).</summary>
        public static void Copy(string text)
        {
            if (Platform.IsWeb) CG_Copy(text);
            else GUIUtility.systemCopyBuffer = text;
        }

        /// <summary>A save stored with the player's CrazyGames account; null when there is none or no SDK.</summary>
        public static string LoadData(string key) => Available ? CG_DataGet(key) : null;

        public static void SaveData(string key, string value)
        {
            if (Available) CG_DataSet(key, value ?? "");
        }

        // ------------------------------------------------------------ called from JavaScript

        private void OnAdStarted(string _)
        {
            _adMuted = true;
            ApplyMute();
        }

        private void OnAdDone(string ok) => FinishAd();

        private void OnJoinRoom(string code)
        {
            code = RoomCode.Normalize(code);
            if (!RoomCode.IsValid(code)) return;
            Invites.SetPending(code);
            if (MainMenu.Current != null) MainMenu.Current.JoinPendingInvite();
        }

        private void OnUser(string name)
        {
            Username = name ?? "";
            OnlineSession.Instance?.SetPlayerName(Username);
        }

        private void FinishAd()
        {
            _adMuted = false;
            ApplyMute();
            var then = _afterAd;
            _afterAd = null;
            then?.Invoke();
        }

        private void ApplyMute() => AudioListener.pause = _adMuted || _portalMuted;

        private void Update()
        {
            if (_afterAd != null)
            {
                _adTimeout -= Time.unscaledDeltaTime;
                if (_adTimeout <= 0f) FinishAd();
            }
            if (!_available) return;

            // The portal's own mute switch wins over the game's sound settings.
            _muteCheck -= Time.unscaledDeltaTime;
            if (_muteCheck <= 0f)
            {
                _muteCheck = 0.5f;
                bool muted = CG_Muted() == 1;
                if (muted != _portalMuted) { _portalMuted = muted; ApplyMute(); }
            }

            PublishRoom();
        }

        /// <summary>
        /// Keeps CrazyGames' room data in step with our friends room, so friends on the site can see and join it.
        /// Joinable while the room waits in the lobby with a free spot.
        /// </summary>
        private void PublishRoom()
        {
            var s = OnlineSession.Instance;
            string room = s != null && s.Active && s.Mode == MatchMode.Friends ? s.RoomCodeShown ?? "" : "";
            bool joinable = false;
            var lobby = room.Length > 0 && s.Client != null ? s.Client.LobbyState : null;
            if (lobby != null)
            {
                int humans = 0;
                for (int i = 0; i < lobby.Slots.Length; i++)
                    if (Squad.OutfieldIndex(i) < lobby.TeamSize && lobby.Slots[i].Occupied) humans++;
                joinable = !lobby.InMatch && humans < lobby.TeamSize * 2;
            }
            if (room == _roomSent && joinable == _joinableSent) return;
            if (room.Length == 0) CG_LeftRoom();
            else CG_UpdateRoom(room, joinable ? 1 : 0);
            _roomSent = room;
            _joinableSent = joinable;
        }
    }
}
