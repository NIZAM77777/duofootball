using System.Collections;
using MFR.Core;
using MFR.Core.Net;
using MFR.Net;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace MFR.Game.Tests
{
    /// <summary>
    /// Online flow on one machine: the host side runs a real Netcode server on the LAN port plus its own player
    /// in-process, the room fills with bots, and the online match scene plays.
    /// </summary>
    public class OnlinePlayTests
    {
        private readonly System.Collections.Generic.List<string> _ourErrors = new System.Collections.Generic.List<string>();

        [SetUp]
        public void SetUp()
        {
            LogAssert.ignoreFailingMessages = true;
            _ourErrors.Clear();
            Application.logMessageReceived += Capture;
        }

        private void Capture(string msg, string stack, LogType type)
        {
            if ((type == LogType.Exception || type == LogType.Error || type == LogType.Assert) && (stack.Contains("MFR.") || msg.Contains("MFR")))
                _ourErrors.Add(msg + "\n" + stack);
        }

        [TearDown]
        public void TearDown()
        {
            Application.logMessageReceived -= Capture;
            OnlineSession.Instance?.Leave();
            Assert.That(_ourErrors, Is.Empty, "game code logged errors");
        }

        private static IEnumerator Until(System.Func<bool> cond, float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!cond() && Time.realtimeSinceStartup < end) yield return null;
        }

        [UnityTest]
        public IEnumerator HostFriendsRoom_StartMatch_PlaysOnlineScene_ThenLeave()
        {
            SceneManager.LoadScene(SceneFlow.MenuScene);
            yield return Until(() => MainMenu.Current != null, 5f);
            MainMenu.PrepareOnline();
            var s = OnlineSession.Ensure();
            s.Host(MatchMode.Friends, 1);
            yield return Until(() => s.Client?.LobbyState != null, 10f);
            Assert.That(s.IsHost, Is.True);
            Assert.That(s.OverInternet, Is.False, "no cloud link in tests: same-Wi-Fi hosting");
            Assert.That(RoomCode.IsValid(s.RoomCodeShown), Is.True);
            Assert.That(s.Client.LobbyState.Slots[0].Occupied, Is.True);
#if MFR_ONLINE
            Assert.That(Unity.Netcode.NetworkManager.Singleton.IsServer, Is.True, "Netcode server listening for friends");
#endif

            s.Client.SetReady(true);
            yield return Until(() => s.Server.Lobby.CanStart, 3f);
            s.StartMatchNow();
            yield return Until(() => OnlineMatchController.Current != null && OnlineMatchController.Current.Sim != null, 10f);
            var m = OnlineMatchController.Current;
            Assert.That(m, Is.Not.Null, "online match scene loaded");
            yield return new WaitForSecondsRealtime(5f);
            Assert.That(m.Sim.Phase, Is.Not.EqualTo(MatchPhase.Countdown));
            Assert.That(m.Sim.TimeRemaining, Is.LessThan(60f));
            Assert.That(Vector3.Distance(m.PlayerPosition(2), new Vector3(6f, 0f, -4f)), Is.GreaterThan(0.5f), "bots are playing the empty slots");

            s.Leave();
            yield return Until(() => MainMenu.Current != null, 10f);
            Assert.That(MainMenu.Current, Is.Not.Null, "back at the menu");
            Assert.That(s.Active, Is.False);
        }

        [UnityTest]
        public IEnumerator QuickMatch_WithNobodyAround_HostsAndAutoStartsWithBots()
        {
            SceneManager.LoadScene(SceneFlow.MenuScene);
            yield return Until(() => MainMenu.Current != null, 5f);
            MainMenu.PrepareOnline();
            var s = OnlineSession.Ensure();
            s.QuickMatch(MatchMode.Quick);
            yield return Until(() => s.IsHost && s.Client?.LobbyState != null, 15f);
            Assert.That(s.IsHost, Is.True, "no open room on the network, so we host one");
            Assert.That(s.AutoStartIn, Is.GreaterThan(0f));
            yield return Until(() => OnlineMatchController.Current != null, OnlineSession.QuickAutoStartSeconds + 8f);
            Assert.That(OnlineMatchController.Current, Is.Not.Null, "match started on its own with bots");
        }

        [UnityTest]
        public IEnumerator LockerRoom_EquipsAndSaves()
        {
            SceneManager.LoadScene(SceneFlow.MenuScene);
            yield return Until(() => MainMenu.Current != null, 5f);
            var p = ProfileStore.Current;
            p.Loadout = default;
            LogAssert.ignoreFailingMessages = true;
            MainMenu.Current.OpenLocker();
            yield return null;
            LogAssert.ignoreFailingMessages = true;
            var mohawk = System.Array.Find(Object.FindObjectsByType<Button>(FindObjectsSortMode.None), b => b.name == "Mohawk");
            Assert.That(mohawk, Is.Not.Null, "hair items listed");
            mohawk.onClick.Invoke();
            yield return null;
            Assert.That(ProfileStore.Current.Loadout.HairStyle, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator RankedPanel_Opens_WithoutOnlineServices()
        {
            SceneManager.LoadScene(SceneFlow.MenuScene);
            yield return Until(() => MainMenu.Current != null, 5f);
            MainMenu.Current.OpenRanked();
            yield return new WaitForSecondsRealtime(1f);
            var rows = GameObject.Find("Rows");
            Assert.That(rows, Is.Not.Null);
            Assert.That(rows.GetComponent<Text>().text, Does.Contain("online services").Or.Contain("ranked"));
        }
    
        [UnityTest]
        public IEnumerator CopiedInviteLink_OffersOneTapJoin()
        {
            SceneManager.LoadScene(SceneFlow.MenuScene);
            yield return Until(() => MainMenu.Current != null, 5f);
            GUIUtility.systemCopyBuffer = InviteLink.ShareText("K7PQ2M", "Kai");
            MainMenu.Current.OpenFriends();
            yield return null;
            var paste = System.Array.Find(Object.FindObjectsByType<Button>(FindObjectsSortMode.None), b => b.name == "PasteInvite");
            Assert.That(paste, Is.Not.Null);
            Assert.That(paste.gameObject.activeInHierarchy, Is.True);
            Assert.That(paste.GetComponentInChildren<Text>().text, Does.Contain("K7PQ2M"));
        }

        [UnityTest]
        public IEnumerator HostedFriendsRoom_ShowsShareInvite()
        {
            SceneManager.LoadScene(SceneFlow.MenuScene);
            yield return Until(() => MainMenu.Current != null, 5f);
            MainMenu.PrepareOnline();
            var s = OnlineSession.Ensure();
            s.Host(MatchMode.Friends, 1);
            MainMenu.Current.OpenLobby();
            yield return Until(() => s.Client?.LobbyState != null, 10f);
            yield return null;
            var share = System.Array.Find(Object.FindObjectsByType<Button>(FindObjectsSortMode.None), b => b.name == "CopyInvite");
            Assert.That(share, Is.Not.Null);
            share.onClick.Invoke();
            Assert.That(InviteLink.Parse(GUIUtility.systemCopyBuffer), Is.EqualTo(s.RoomCodeShown));
        }
    }
}