using System;
using System.Collections;
using System.Threading.Tasks;
using MFR.Core;
using MFR.Core.Net;
#if MFR_ONLINE
using Unity.Services.Multiplayer;
#endif
using UnityEngine;

namespace MFR.Net
{
    /// <summary>
    /// Runs an online room for the lifetime of the app: hosts (server + the host's own player in-process) or joins,
    /// over Unity Sessions/Relay when online services are available, otherwise over the local Wi-Fi. In the web
    /// build, friends' browsers connect straight to the host's browser over WebRTC (<see cref="WebPeer"/>).
    /// </summary>
    public sealed class OnlineSession : MonoBehaviour
    {
        public enum Role { None, Host, Client }

        public static OnlineSession Instance { get; private set; }

        public Role Current { get; private set; }
        public ServerSession Server { get; private set; }
        public ClientSession Client { get; private set; }
        public string Status { get; private set; } = "";
        public string RoomCodeShown { get; private set; } = "";
        public string HostAddress { get; private set; } = "";
        public bool OverInternet { get; private set; }
        public bool Busy { get; private set; }
        public MatchMode Mode { get; private set; }
        /// <summary>Quick and Ranked rooms start on their own: when full, or after this many seconds.</summary>
        public float AutoStartIn { get; private set; } = -1f;

        public event Action Changed;
        public event Action<MatchSim> MatchStarted;
        public event Action ReturnedToLobby;
        public event Action<string> Ended;

        public string PlayerName = "Player";

        /// <summary>Uses a portal username (CrazyGames) for rooms joined from now on.</summary>
        public void SetPlayerName(string name)
        {
            if (!string.IsNullOrWhiteSpace(name)) PlayerName = name.Trim();
        }
        public long Token;
        public Loadout Loadout;
        public int Rating = 1000;

        private LoopbackHub _localHub;
#if MFR_ONLINE
        private NgoServerLink _ngoServer;
        private NgoClientLink _ngoClient;
        private ISession _ugs;
#endif
        private WebPeerServerLink _webServer;
        private bool _everConnected;
        private LanDiscovery _lan;
        private LanDiscovery _search;
        private bool _leaving;
        private int _reconnects;
        private bool _searching;
        /// <summary>Bumped on every shutdown so work that was awaiting can tell it was cancelled.</summary>
        private int _generation;

        public const float QuickAutoStartSeconds = 10f;

        /// <summary>The web build plays browser to browser; the app uses Sessions/Relay or the local Wi-Fi.</summary>
        public static bool IsWebBuild =>
#if UNITY_WEBGL && !UNITY_EDITOR
            true;
#else
            false;
#endif

        public static OnlineSession Ensure()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("OnlineSession");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<OnlineSession>();
            return Instance;
        }

        public bool Active => Current != Role.None;
        public bool IsHost => Current == Role.Host;

        private void SetStatus(string s)
        {
            Status = s;
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- entry points

        /// <summary>Creates a room. Friends rooms are private and joined by code; Quick/Ranked are public.</summary>
        public async void Host(MatchMode mode, int minutes)
        {
            if (Busy || Active) return;
            Busy = true;
            Mode = mode;
            SetStatus("Creating room…");
            int gen = _generation;
            string code = RoomCode.New(new System.Random(Environment.TickCount));
            if (IsWebBuild)
            {
                try { await HostWeb(mode, minutes, code, gen); }
                catch (Exception e) { Fail("Couldn't create a room: " + e.Message); }
                finally { Busy = false; Changed?.Invoke(); }
                return;
            }
#if MFR_ONLINE
            bool online = await OnlineServices.InitAsync();
            if (gen != _generation) { Busy = false; return; }
            try
            {
                if (online)
                {
                    var created = await OnlineServices.CreateAsync(mode, mode == MatchMode.Friends);
                    if (gen != _generation) { _ = created.LeaveAsync(); return; }
                    _ugs = created;
                    code = RoomCode.Normalize(_ugs.Code);
                    OverInternet = true;
                }
                else
                {
                    if (NgoNetwork.Manager != null && (NgoNetwork.Manager.IsListening || NgoNetwork.Manager.ShutdownInProgress))
                    {
                        NgoNetwork.Manager.Shutdown();
                        while (NgoNetwork.Manager.ShutdownInProgress || NgoNetwork.Manager.IsListening) await System.Threading.Tasks.Task.Yield();
                    }
                    if (!NgoNetwork.StartLanServer()) throw new Exception("Couldn't open a local game port.");
                    _lan = new LanDiscovery();
                    _lan.StartBroadcasting();
                    OverInternet = false;
                }
                StartHosting(mode, minutes, code);
                SetStatus(OverInternet ? "Room ready" : "Room ready on this Wi-Fi");
            }
            catch (Exception e)
            {
                Fail("Couldn't create a room: " + e.Message);
            }
            finally { Busy = false; Changed?.Invoke(); }
#else
            Busy = false;
            Fail("Online rooms need the app.");
#endif
        }

        /// <summary>Web build: list this browser as the room (a new code if that one is somehow taken).</summary>
        private async Task HostWeb(MatchMode mode, int minutes, string code, int gen)
        {
            var rng = new System.Random(Environment.TickCount ^ 0x5bd1e995);
            for (int attempt = 0; attempt < 4; attempt++)
            {
                var link = WebPeer.Host(code);
                float until = Time.realtimeSinceStartup + 12f;
                while (WebPeer.Hosting == WebPeer.HostState.Opening && Time.realtimeSinceStartup < until)
                {
                    await Task.Yield();
                    if (gen != _generation) { WebPeer.Close(); return; }
                }
                if (WebPeer.Hosting == WebPeer.HostState.Ready)
                {
                    _webServer = link;
                    OverInternet = true;
                    StartHosting(mode, minutes, code);
                    SetStatus("Room ready");
                    return;
                }
                if (WebPeer.Hosting != WebPeer.HostState.IdTaken) break;
                code = RoomCode.New(rng);
            }
            WebPeer.Close();
            Fail("Couldn't open an online room. Check your internet connection and try again.");
        }

        /// <summary>Joins a friend's room by its code (or, on the same Wi-Fi, by the host's address).</summary>
        public async void Join(string typed)
        {
            if (Busy || Active) return;
            Busy = true;
            Mode = MatchMode.Friends;
            string code = RoomCode.Normalize(typed);
            SetStatus("Looking for room " + code + "…");
            try
            {
                int gen = _generation;
                if (IsWebBuild)
                {
                    OverInternet = true;
                    StartClient(WebPeer.NewClient(code), code);
                    return;
                }
#if MFR_ONLINE
                if (LooksLikeAddress(typed))
                {
                    JoinLan(typed.Trim(), NgoNetwork.DefaultPort, "");
                    return;
                }
                if (await OnlineServices.InitAsync())
                {
                    var joined = await OnlineServices.JoinByCodeAsync(code);
                    if (gen != _generation) { _ = joined.LeaveAsync(); return; }
                    _ugs = joined;
                    OverInternet = true;
                    StartClient(new NgoClientLink(() => true), code);
                    return;
                }
                if (gen != _generation) return;
                _searching = true;
                StartCoroutine(FindOnLan(code, MatchMode.Friends, 6f, room =>
                {
                    _searching = false;
                    Busy = false;
                    if (gen != _generation) return;
                    if (room.HasValue) JoinLan(room.Value.Address, room.Value.GamePort, room.Value.Code);
                    else Fail("No room " + code + " found. Check the code and that you're on the same Wi-Fi.");
                }));
#else
                if (gen == _generation) Fail("Online rooms need the app.");
#endif
            }
            catch (Exception e)
            {
                Fail("Couldn't join: " + e.Message);
            }
            finally { if (!_searching) Busy = false; Changed?.Invoke(); }
        }

        /// <summary>Joins any open public room of this mode, or opens one and waits for players (bots fill in).</summary>
        public async void QuickMatch(MatchMode mode)
        {
            if (Busy || Active) return;
            Busy = true;
            Mode = mode;
            SetStatus(mode == MatchMode.Ranked ? "Finding a ranked match…" : "Finding a match…");
            try
            {
                int gen = _generation;
#if MFR_ONLINE
                if (await OnlineServices.InitAsync())
                {
                    var found = await OnlineServices.QuickJoinAsync(mode);
                    if (gen != _generation) { _ = found.LeaveAsync(); return; }
                    _ugs = found;
                    OverInternet = true;
                    string code = RoomCode.Normalize(_ugs.Code);
                    if (_ugs.IsHost) StartHosting(mode, 3, code);
                    else StartClient(new NgoClientLink(() => true), code);
                    return;
                }
                if (gen != _generation) return;
                _searching = true;
                StartCoroutine(FindOnLan(null, mode, 2.5f, room =>
                {
                    _searching = false;
                    Busy = false;
                    if (gen != _generation) return;
                    if (room.HasValue) JoinLan(room.Value.Address, room.Value.GamePort, room.Value.Code);
                    else Host(mode, 3);
                }));
#else
                await Task.Yield();
                if (gen == _generation) Fail("Quick match needs the app.");
#endif
            }
            catch (Exception e)
            {
                Fail("Matchmaking failed: " + e.Message);
            }
            finally { if (!_searching) Busy = false; Changed?.Invoke(); }
        }

        private IEnumerator FindOnLan(string code, MatchMode mode, float seconds, Action<LanDiscovery.Room?> done)
        {
            var lan = new LanDiscovery();
            _search?.Dispose();
            _search = lan;
            if (!lan.StartListening()) { lan.Dispose(); done(null); yield break; }
            float end = Time.unscaledTime + seconds;
            while (Time.unscaledTime < end && _search == lan)
            {
                foreach (var r in lan.Poll())
                {
                    bool match = code != null ? r.Code == code : (r.Mode == mode && r.Players < 4);
                    if (match)
                    {
                        lan.Dispose();
                        if (_search == lan) _search = null;
                        done(r);
                        yield break;
                    }
                }
                yield return null;
            }
            lan.Dispose();
            if (_search == lan) _search = null;
            done(null);
        }

#if MFR_ONLINE
        private void JoinLan(string address, ushort port, string code)
        {
            OverInternet = false;
            HostAddress = address;
            StartClient(new NgoClientLink(() => NgoNetwork.StartLanClient(address, port)), code);
        }
#endif

        // ---------------------------------------------------------------- wiring

        private void StartHosting(MatchMode mode, int minutes, string code)
        {
            var composite = new CompositeServerLink();
            _localHub = new LoopbackHub(0f, 0f, Environment.TickCount);
            composite.Add(_localHub.Server);
#if MFR_ONLINE
            if (NgoNetwork.Manager != null && NgoNetwork.Manager.IsServer)
            {
                _ngoServer = new NgoServerLink(NgoNetwork.Manager);
                composite.Add(_ngoServer);
            }
#endif
            if (_webServer != null) composite.Add(_webServer);
            Server = new ServerSession(composite, mode, minutes, Environment.TickCount, code);
            Server.LobbyChanged += () => Changed?.Invoke();
            RoomCodeShown = code;
            HostAddress = IsWebBuild ? "" : LanDiscovery.LocalAddress();
            Current = Role.Host;
            AutoStartIn = mode == MatchMode.Friends ? -1f : QuickAutoStartSeconds;
            AttachClient(new ClientSession(_localHub.NewClient(), PlayerName, Token, Loadout, Rating, code));
        }

        private void StartClient(IClientLink link, string code)
        {
#if MFR_ONLINE
            _ngoClient = link as NgoClientLink;
#endif
            _everConnected = false;
            RoomCodeShown = code;
            Current = Role.Client;
            link.Disconnected += OnClientDisconnected;
            AttachClient(new ClientSession(link, PlayerName, Token, Loadout, Rating, code));
            SetStatus("Connecting…");
        }

        private void AttachClient(ClientSession c)
        {
            Client = c;
            c.LobbyUpdated += () =>
            {
                _reconnects = 0;
                _everConnected = true;
                if (Status.StartsWith("Connecting") || Status.StartsWith("Reconnecting")) Status = "In the room";
                Changed?.Invoke();
            };
            c.MatchStarted += sim => MatchStarted?.Invoke(sim);
            c.ReturnedToLobby += () => ReturnedToLobby?.Invoke();
            c.Kicked += reason => Fail(reason);
            c.Link.Connect();
        }

        private void OnClientDisconnected()
        {
            if (_leaving || Current != Role.Client) return;
            if (_reconnects < 3 && !OverInternet)
            {
                _reconnects++;
                SetStatus($"Connection lost — reconnecting ({_reconnects}/3)…");
                StartCoroutine(Reconnect());
                return;
            }
            Fail(_everConnected ? "Lost connection to the host."
                : IsWebBuild ? "Couldn't reach your friend's room. It may have closed - ask for a new invite link."
                : "Couldn't reach the room.");
        }

        private IEnumerator Reconnect()
        {
            yield return new WaitForSecondsRealtime(1.5f);
            if (Current != Role.Client || Client == null || Client.Link.IsConnected) yield break;
            int attempt = _reconnects;
            Client.Link.Connect();
            // A host that's gone never answers: give up on this attempt after a few seconds.
            yield return new WaitForSecondsRealtime(6f);
            if (Current == Role.Client && Client != null && !Client.Link.IsConnected && attempt == _reconnects)
            {
                Client.Link.Disconnect();
                OnClientDisconnected();
            }
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (IsWebBuild) WebPeer.Pump();
            if (Server != null)
            {
                Server.Tick(dt);
                if (AutoStartIn > 0f && !Server.Lobby.InMatch)
                {
                    AutoStartIn -= dt;
                    if (Server.Lobby.HumanCount >= Server.Lobby.Capacity || AutoStartIn <= 0f)
                    {
                        AutoStartIn = -1f;
                        Server.StartMatch();
                    }
                }
                // A room mid-match advertises itself as full so quick-match searchers skip it.
#if MFR_ONLINE
                _lan?.Broadcast(RoomCodeShown, Server.Lobby.Mode, NgoNetwork.DefaultPort, Server.Lobby.InMatch ? Server.Lobby.Capacity : Server.Lobby.HumanCount);
#endif
            }
            _localHub?.Advance(dt);
            Client?.Tick(dt);
            _localHub?.DeliverDue();
        }

        // ---------------------------------------------------------------- host controls

        public void StartMatchNow()
        {
            if (Server != null && !Server.Lobby.InMatch) Server.StartMatch();
        }

        public void BackToLobby()
        {
            if (Server == null) return;
            Server.BackToLobby();
            if (Server.Lobby.Mode != MatchMode.Friends) AutoStartIn = QuickAutoStartSeconds;
        }

        // ---------------------------------------------------------------- leaving

        public void Leave() => Shutdown("");

        private void Fail(string reason)
        {
            Debug.Log("[MFR] Online: " + reason);
            Shutdown(reason);
        }

        private async void Shutdown(string reason)
        {
            _leaving = true;
            _generation++;
            _searching = false;
#if MFR_ONLINE
            bool hadRemotes = _ngoServer != null || _webServer != null;
#else
            bool hadRemotes = _webServer != null;
#endif
            bool web = IsWebBuild;
            try { Server?.CloseRoom(); } catch (Exception) { }
            try { Client?.Leave(); } catch (Exception) { }
            _search?.Dispose();
            _search = null;
#if MFR_ONLINE
            _ngoServer?.Dispose();
            _ngoClient?.Dispose();
            var ugs = _ugs;
            _ugs = null;
            _ngoServer = null;
            _ngoClient = null;
#endif
            _lan?.Dispose();
            _webServer = null;
            _lan = null;
            _localHub = null;
            Server = null;
            Client = null;
            Current = Role.None;
            AutoStartIn = -1f;
            RoomCodeShown = "";
            Busy = false;
            Status = reason;
            _leaving = false;
            Changed?.Invoke();
            Ended?.Invoke(reason);
            if (hadRemotes)
            {
                // Give "room closed" a moment to reach the players, unless a new room needs the network first.
                await DelayRealtime(0.25f);
                if (!Active && !Busy) CloseTransport(web);
            }
            else CloseTransport(web);
#if MFR_ONLINE
            if (ugs != null)
            {
                try { await ugs.LeaveAsync(); } catch (Exception) { }
            }
#endif
        }

        private static void CloseTransport(bool web)
        {
            if (web) WebPeer.Close();
#if MFR_ONLINE
            else NgoNetwork.Shutdown();
#endif
        }

        private void OnApplicationQuit() => Shutdown("");

        /// <summary>Task.Delay needs threads, which browsers don't give Unity: wait on frames instead.</summary>
        private static async Task DelayRealtime(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) await Task.Yield();
        }

        /// <summary>An IPv4 address typed instead of a room code (all-digit codes are not addresses).</summary>
        public static bool LooksLikeAddress(string typed)
        {
            typed = typed?.Trim() ?? "";
            return typed.Contains(".") && System.Net.IPAddress.TryParse(typed, out _);
        }
    }
}
