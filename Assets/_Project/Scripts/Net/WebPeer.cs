using System;
using System.Runtime.InteropServices;
using MFR.Core.Net;

namespace MFR.Net
{
    /// <summary>
    /// Browser-to-browser play for the web build: WebRTC data channels between the players' browsers (see
    /// mfrnet.js in the page template). The host's browser runs the room exactly like the app's host does; the
    /// same ServerSession/ClientSession messages ride on it. Only one role is active at a time.
    /// </summary>
    public static class WebPeer
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int MfrNet_Supported();
        [DllImport("__Internal")] private static extern int MfrNet_TabSalt();
        [DllImport("__Internal")] private static extern void MfrNet_Host(string room);
        [DllImport("__Internal")] private static extern void MfrNet_Join(string room);
        [DllImport("__Internal")] private static extern void MfrNet_Send(int conn, byte[] data, int len, int reliable);
        [DllImport("__Internal")] private static extern void MfrNet_Kick(int conn);
        [DllImport("__Internal")] private static extern void MfrNet_Close();
        [DllImport("__Internal")] private static extern int MfrNet_Poll(int[] header, byte[] buf, int cap);
#else
        private static int MfrNet_Supported() => 0;
        private static int MfrNet_TabSalt() => 0;
        private static void MfrNet_Host(string room) { }
        private static void MfrNet_Join(string room) { }
        private static void MfrNet_Send(int conn, byte[] data, int len, int reliable) { }
        private static void MfrNet_Kick(int conn) { }
        private static void MfrNet_Close() { }
        private static int MfrNet_Poll(int[] header, byte[] buf, int cap) => -1;
#endif

        public enum HostState { Idle, Opening, Ready, IdTaken, Failed }

        private const int EvReady = 1, EvConnected = 2, EvDisconnected = 3, EvData = 4, EvError = 5;
        private const int ErrIdTaken = 1, ErrSignal = 2;

        private static readonly int[] Header = new int[3];
        private static readonly byte[] Buffer = new byte[64 * 1024];

        private static WebPeerServerLink _server;
        private static WebPeerClientLink _client;

        /// <summary>The browser can do WebRTC and the page has the transport script.</summary>
        public static bool Supported => MfrNet_Supported() == 1;

/// <summary>
        /// The player's room identity for this browser tab. Two tabs of one browser share the saved profile,
        /// so each tab mixes in its own number; otherwise the second tab would count as the first player
        /// "joining from another device" and push them out. Outside the browser the token is returned as is.
        /// </summary>
        public static long TabToken(long token)
        {
            long salt = MfrNet_TabSalt();
            if (salt == 0) return token;
            long mixed = token ^ (salt * 0x9E3779B1L);
            return mixed == 0 ? salt : mixed;
        }

                public static HostState Hosting { get; private set; }

        /// <summary>Lists this browser as room <paramref name="code"/>; watch <see cref="Hosting"/> for the outcome.</summary>
        public static WebPeerServerLink Host(string code)
        {
            Close();
            Hosting = HostState.Opening;
            _server = new WebPeerServerLink();
            MfrNet_Host(code);
            return _server;
        }

        public static WebPeerClientLink NewClient(string code)
        {
            Close();
            _client = new WebPeerClientLink(code);
            return _client;
        }

        internal static void Join(string code) => MfrNet_Join(code);
        internal static void Send(int conn, byte[] data, bool reliable) => MfrNet_Send(conn, data, data.Length, reliable ? 1 : 0);
        internal static void Kick(int conn) => MfrNet_Kick(conn);

        public static void Close()
        {
            MfrNet_Close();
            _server = null;
            _client = null;
            Hosting = HostState.Idle;
        }

        /// <summary>Delivers everything that arrived since the last frame. Call once per frame.</summary>
        public static void Pump()
        {
            for (int guard = 0; guard < 512; guard++)
            {
                int n = MfrNet_Poll(Header, Buffer, Buffer.Length);
                if (n == -1) return;
                if (n == -2) continue;
                int type = Header[0], conn = Header[1], code = Header[2];
                switch (type)
                {
                    case EvReady:
                        if (Hosting == HostState.Opening) Hosting = HostState.Ready;
                        break;
                    case EvError:
                        if (Hosting == HostState.Opening) Hosting = code == ErrIdTaken ? HostState.IdTaken : HostState.Failed;
                        else if (_client != null && code != ErrIdTaken) _client.OnFailed();
                        break;
                    case EvConnected:
                        if (_server != null) _server.OnConnected(conn);
                        else _client?.OnConnected();
                        break;
                    case EvDisconnected:
                        if (_server != null) _server.OnDisconnected(conn);
                        else _client?.OnFailed();
                        break;
                    case EvData:
                        var data = new byte[n];
                        Array.Copy(Buffer, data, n);
                        if (_server != null) _server.OnData(conn, data);
                        else _client?.OnData(data);
                        break;
                }
            }
        }
    }

    public sealed class WebPeerServerLink : IServerLink
    {
        public event Action<int> Connected;
        public event Action<int> Disconnected;
        public event Action<int, byte[]> Received;

        internal void OnConnected(int conn) => Connected?.Invoke(conn);
        internal void OnDisconnected(int conn) => Disconnected?.Invoke(conn);
        internal void OnData(int conn, byte[] data) => Received?.Invoke(conn, data);

        public void Send(int connId, byte[] data, bool reliable) => WebPeer.Send(connId, data, reliable);
        public void Kick(int connId) => WebPeer.Kick(connId);
    }

    public sealed class WebPeerClientLink : IClientLink
    {
        public event Action Connected;
        public event Action Disconnected;
        public event Action<byte[]> Received;
        public bool IsConnected { get; private set; }

        private readonly string _code;
        private bool _connecting;

        public WebPeerClientLink(string code) { _code = code; }

        public void Connect()
        {
            if (IsConnected || _connecting) return;
            _connecting = true;
            WebPeer.Join(_code);
        }

        internal void OnConnected()
        {
            if (IsConnected) return;
            IsConnected = true;
            _connecting = false;
            Connected?.Invoke();
        }

        internal void OnFailed()
        {
            if (!IsConnected && !_connecting) return;
            IsConnected = false;
            _connecting = false;
            Disconnected?.Invoke();
        }

        internal void OnData(byte[] data) => Received?.Invoke(data);

        public void Send(byte[] data, bool reliable)
        {
            if (IsConnected) WebPeer.Send(0, data, reliable);
        }

        public void Disconnect()
        {
            bool was = IsConnected || _connecting;
            IsConnected = false;
            _connecting = false;
            WebPeer.Close();
            if (was) Disconnected?.Invoke();
        }
    }
}
