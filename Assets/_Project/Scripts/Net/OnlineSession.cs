using System;
using System.Collections;
using System.Threading.Tasks;
using MFR.Core;
using MFR.Core.Net;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace MFR.Net
{
    /// <summary>
    /// Runs an online room for the lifetime of the app: hosts (server + the host's own player in-process) or joins,
    /// over Unity Sessions/Relay when online services are available, otherwise over the local Wi-Fi.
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
        public long Token;
        public Loadout Loadout;
        public int Rating = 1000;

        private LoopbackHub _localHub;
        private NgoServerLink _ngoServer;
        private NgoClientLink _ngoClient;
        private LanDiscovery _lan;
        private LanDiscovery _search;
        private ISession _ugs;
        private bool _leaving;
        private int _reconnects;
        private bool _searching;
        /// <summary>Bumped on every shutdown so work that was awaiting can tell it was cancelled.</summary>
        private int _generation;

        public const float QuickAutoStartSeconds = 15f;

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

        private void JoinLan(string address, ushort port, string code)
        {
            OverInternet = false;
            HostAddress = address;
            StartClient(new NgoClientLink(() => NgoNetwork.StartLanClient(address, port)), code);
        }

        // ---------------------------------------------------------------- wiring

        private void StartHosting(MatchMode mode, int minutes, string code)
        {
            var composite = new CompositeServerLink();
            _localHub = new LoopbackHub(0f, 0f, Environment.TickCount);
            composite.Add(_localHub.Server);
            if (NgoNetwork.Manager != null && NgoNetwork.Manager.IsServer)
            {
                _ngoServer = new NgoServerLink(NgoNetwork.Manager);
                composite.Add(_ngoServer);
            }
            Server = new ServerSession(composite, mode, minutes, Environment.TickCount, code);
            Server.LobbyChanged += () => Changed?.Invoke();
            RoomCodeShown = code;
            HostAddress = LanDiscovery.LocalAddress();
            Current = Role.Host;
            AutoStartIn = mode == MatchMode.Friends ? -1f : QuickAutoStartSeconds;
            AttachClient(new ClientSession(_localHub.NewClient(), PlayerName, Token, Loadout, Rating, code));
        }

        private void StartClient(NgoClientLink link, string code)
        {
            _ngoClient = link;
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
            Fail("Lost connection to the host.");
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
            if (Server != null)
            {
                Server.Tick(dt);
                if (AutoStartIn > 0f && !Server.Lobby.InMatch)
                {
                    AutoStartIn -= dt;
                    if (Server.Lobby.HumanCount >= 4 || AutoStartIn <= 0f)
                    {
                        AutoStartIn = -1f;
                        Server.StartMatch();
                    }
                }
                // A room mid-match advertises itself as full so quick-match searchers skip it.
                _lan?.Broadcast(RoomCodeShown, Server.Lobby.Mode, NgoNetwork.DefaultPort, Server.Lobby.InMatch ? 4 : Server.Lobby.HumanCount);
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
            bool hadRemotes = _ngoServer != null;
            try { Server?.CloseRoom(); } catch (Exception) { }
            try { Client?.Leave(); } catch (Exception) { }
            _search?.Dispose();
            _search = null;
            _ngoServer?.Dispose();
            _ngoClient?.Dispose();
            _lan?.Dispose();
            var ugs = _ugs;
            _ugs = null;
            _ngoServer = null;
            _ngoClient = null;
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
                await System.Threading.Tasks.Task.Delay(250);
                if (!Active && !Busy) NgoNetwork.Shutdown();
            }
            else NgoNetwork.Shutdown();
            if (ugs != null)
            {
                try { await ugs.LeaveAsync(); } catch (Exception) { }
            }
        }

        private void OnApplicationQuit() => Shutdown("");

        /// <summary>An IPv4 address typed instead of a room code (all-digit codes are not addresses).</summary>
        public static bool LooksLikeAddress(string typed)
        {
            typed = typed?.Trim() ?? "";
            return typed.Contains(".") && System.Net.IPAddress.TryParse(typed, out _);
        }
    }
}
