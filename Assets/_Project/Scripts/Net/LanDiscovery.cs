using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using MFR.Core.Net;
using UnityEngine;

namespace MFR.Net
{
    /// <summary>
    /// Same-Wi-Fi room finding without any online service: the host broadcasts "MFR1|code|mode|port|players" once a
    /// second; joiners listen and match the room code (or any open Quick/Ranked room).
    /// </summary>
    public sealed class LanDiscovery : IDisposable
    {
        public const int Port = 47778;
        private const string Prefix = "MFR1";

        public struct Room
        {
            public string Code;
            public MatchMode Mode;
            public string Address;
            public ushort GamePort;
            public int Players;
            public float SeenAt;
        }

        private UdpClient _sender, _listener;
#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _multicastLock;
#endif
        private readonly Dictionary<string, Room> _rooms = new Dictionary<string, Room>();
        private float _nextBroadcast;

        public static string Encode(string code, MatchMode mode, ushort gamePort, int players) =>
            $"{Prefix}|{code}|{(int)mode}|{gamePort}|{players}";

        public static bool TryDecode(string text, out string code, out MatchMode mode, out ushort port, out int players)
        {
            code = null; mode = MatchMode.Friends; port = 0; players = 0;
            var parts = text?.Split('|');
            if (parts == null || parts.Length != 5 || parts[0] != Prefix) return false;
            if (!RoomCode.IsValid(parts[1])) return false;
            if (!int.TryParse(parts[2], out int m) || !ushort.TryParse(parts[3], out port) || !int.TryParse(parts[4], out players)) return false;
            code = parts[1];
            mode = (MatchMode)m;
            return true;
        }

        public void StartBroadcasting()
        {
            if (_sender != null) return;
            _sender = new UdpClient { EnableBroadcast = true };
        }

        /// <summary>Call every frame while hosting.</summary>
        public void Broadcast(string code, MatchMode mode, ushort gamePort, int players)
        {
            if (_sender == null || Time.unscaledTime < _nextBroadcast) return;
            _nextBroadcast = Time.unscaledTime + 1f;
            var bytes = Encoding.ASCII.GetBytes(Encode(code, mode, gamePort, players));
            try
            {
                _sender.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Broadcast, Port));
                var subnet = SubnetBroadcast();
                if (subnet != null) _sender.Send(bytes, bytes.Length, new IPEndPoint(subnet, Port));
                _sender.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Loopback, Port));
            }
            catch (Exception e) { Debug.LogWarning("[MFR] LAN broadcast failed: " + e.Message); }
        }

        public bool StartListening()
        {
            if (_listener != null) return true;
            AcquireMulticastLock();
            try
            {
                _listener = new UdpClient();
                _listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                _listener.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MFR] LAN listen failed: " + e.Message);
                _listener = null;
                return false;
            }
        }

        /// <summary>Call every frame while searching; returns rooms seen in the last few seconds.</summary>
        public IReadOnlyCollection<Room> Poll()
        {
            if (_listener != null)
            {
                try
                {
                    while (_listener.Available > 0)
                    {
                        var from = new IPEndPoint(IPAddress.Any, 0);
                        var data = _listener.Receive(ref from);
                        if (TryDecode(Encoding.ASCII.GetString(data), out var code, out var mode, out var port, out var players))
                            _rooms[code] = new Room { Code = code, Mode = mode, Address = from.Address.ToString(), GamePort = port, Players = players, SeenAt = Time.unscaledTime };
                    }
                }
                catch (Exception e) { Debug.LogWarning("[MFR] LAN poll failed: " + e.Message); }
            }
            var stale = new List<string>();
            foreach (var kv in _rooms) if (Time.unscaledTime - kv.Value.SeenAt > 4f) stale.Add(kv.Key);
            foreach (var k in stale) _rooms.Remove(k);
            return _rooms.Values;
        }

        public bool TryFind(string code, out Room room) => _rooms.TryGetValue(code, out room);

        /// <summary>This device's address on the local network (shown to friends who join by address).</summary>
        public static string LocalAddress()
        {
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    s.Connect("10.255.255.255", 1);
                    return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
                }
            }
            catch { return "127.0.0.1"; }
        }

        /// <summary>Android drops broadcast packets unless the app holds a Wi-Fi multicast lock while listening.</summary>
        private void AcquireMulticastLock()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var wifi = activity.Call<AndroidJavaObject>("getSystemService", "wifi"))
                {
                    _multicastLock = wifi.Call<AndroidJavaObject>("createMulticastLock", "mfr-lan");
                    _multicastLock.Call("setReferenceCounted", false);
                    _multicastLock.Call("acquire");
                }
            }
            catch (Exception e) { Debug.LogWarning("[MFR] multicast lock failed: " + e.Message); }
#endif
        }

        /// <summary>x.y.z.255 for this device's /24 network (some routers drop 255.255.255.255).</summary>
        private static IPAddress SubnetBroadcast()
        {
            var local = LocalAddress();
            if (!IPAddress.TryParse(local, out var ip) || local == "127.0.0.1") return null;
            var b = ip.GetAddressBytes();
            b[3] = 255;
            return new IPAddress(b);
        }

        public void Dispose()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { _multicastLock?.Call("release"); } catch (Exception) { }
            _multicastLock?.Dispose();
            _multicastLock = null;
#endif
            _sender?.Close();
            _listener?.Close();
            _sender = _listener = null;
        }
    }
}
