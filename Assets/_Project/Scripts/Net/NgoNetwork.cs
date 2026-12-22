#if MFR_ONLINE
using System;
using MFR.Core.Net;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace MFR.Net
{
    /// <summary>
    /// Netcode for GameObjects used as a message pipe: our own ServerSession/ClientSession messages ride on one
    /// named message. The sim never uses NetworkObjects, so the backend can be swapped behind IServerLink/IClientLink.
    /// </summary>
    public static class NgoNetwork
    {
        public const string MessageName = "mfr";
        public const ushort DefaultPort = 7979;

        public static NetworkManager Manager => NetworkManager.Singleton;

        /// <summary>Creates the NetworkManager + UnityTransport once, kept across scenes.</summary>
        public static NetworkManager Ensure()
        {
            if (NetworkManager.Singleton != null) return NetworkManager.Singleton;
            var go = new GameObject("NetworkManager");
            UnityEngine.Object.DontDestroyOnLoad(go);
            var transport = go.AddComponent<UnityTransport>();
            var nm = go.AddComponent<NetworkManager>();
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = false,
                ConnectionApproval = false,
                TickRate = 50,
                ClientConnectionBufferTimeout = 10,
            };
            nm.SetSingleton();
            return nm;
        }

        public static bool StartLanServer(ushort port = DefaultPort)
        {
            var nm = Ensure();
            var t = (UnityTransport)nm.NetworkConfig.NetworkTransport;
            t.SetConnectionData("0.0.0.0", port, "0.0.0.0");
            return nm.StartServer();
        }

        public static bool StartLanClient(string address, ushort port = DefaultPort)
        {
            var nm = Ensure();
            var t = (UnityTransport)nm.NetworkConfig.NetworkTransport;
            t.SetConnectionData(address, port);
            return nm.StartClient();
        }

        public static void Shutdown()
        {
            if (NetworkManager.Singleton != null && (NetworkManager.Singleton.IsListening || NetworkManager.Singleton.ShutdownInProgress == false))
                NetworkManager.Singleton.Shutdown();
        }

        internal static void SendBytes(NetworkManager nm, ulong clientId, byte[] data, bool reliable)
        {
            if (nm == null || nm.CustomMessagingManager == null) return;
            using (var w = new FastBufferWriter(data.Length + 8, Allocator.Temp))
            {
                w.WriteValueSafe(data.Length);
                w.WriteBytesSafe(data, data.Length);
                nm.CustomMessagingManager.SendNamedMessage(MessageName, clientId, w,
                    reliable ? NetworkDelivery.ReliableSequenced : NetworkDelivery.UnreliableSequenced);
            }
        }

        internal static byte[] ReadBytes(FastBufferReader reader)
        {
            reader.ReadValueSafe(out int len);
            if (len < 0 || len > 64 * 1024) return null;
            var buf = new byte[len];
            reader.ReadBytesSafe(ref buf, len);
            return buf;
        }
    }

    /// <summary>Server side over NGO. In host mode the host's own NGO client is ignored (the host plays in-process).</summary>
    public sealed class NgoServerLink : IServerLink, IDisposable
    {
        public event Action<int> Connected;
        public event Action<int> Disconnected;
        public event Action<int, byte[]> Received;

        private readonly NetworkManager _nm;

        public NgoServerLink(NetworkManager nm)
        {
            _nm = nm;
            _nm.OnClientConnectedCallback += OnConnected;
            _nm.OnClientDisconnectCallback += OnDisconnected;
            _nm.CustomMessagingManager.RegisterNamedMessageHandler(NgoNetwork.MessageName, OnMessage);
            foreach (var id in _nm.ConnectedClientsIds) OnConnected(id);
        }

        private bool IsSelf(ulong id) => _nm.IsHost && id == NetworkManager.ServerClientId;

        private void OnConnected(ulong id)
        {
            if (!IsSelf(id)) Connected?.Invoke((int)id);
        }

        private void OnDisconnected(ulong id)
        {
            if (!IsSelf(id)) Disconnected?.Invoke((int)id);
        }

        private void OnMessage(ulong sender, FastBufferReader reader)
        {
            if (IsSelf(sender)) return;
            var data = NgoNetwork.ReadBytes(reader);
            if (data != null) Received?.Invoke((int)sender, data);
        }

        public void Send(int connId, byte[] data, bool reliable) => NgoNetwork.SendBytes(_nm, (ulong)connId, data, reliable);

        public void Kick(int connId)
        {
            if (_nm.IsServer) _nm.DisconnectClient((ulong)connId);
        }

        public void Dispose()
        {
            if (_nm == null) return;
            _nm.OnClientConnectedCallback -= OnConnected;
            _nm.OnClientDisconnectCallback -= OnDisconnected;
            _nm.CustomMessagingManager?.UnregisterNamedMessageHandler(NgoNetwork.MessageName);
        }
    }

    /// <summary>Client side over NGO. <paramref name="start"/> starts the NGO client (LAN) or is a no-op (Sessions already did).</summary>
    public sealed class NgoClientLink : IClientLink, IDisposable
    {
        public event Action Connected;
        public event Action Disconnected;
        public event Action<byte[]> Received;
        public bool IsConnected { get; private set; }

        private readonly Func<bool> _start;
        private NetworkManager _nm;
        private bool _hooked;
        private bool _connecting;

        public NgoClientLink(Func<bool> start)
        {
            _start = start;
        }

        public void Connect()
        {
            if (IsConnected) return;
            _nm = NgoNetwork.Ensure();
            Hook();
            _connecting = true;
            if (!_nm.IsClient && !_start()) { _connecting = false; Disconnected?.Invoke(); return; }
            if (_nm.IsConnectedClient) OnConnected(_nm.LocalClientId);
        }

        private void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            _nm.OnClientConnectedCallback += OnConnected;
            _nm.OnClientDisconnectCallback += OnDisconnected;
        }

        private void OnConnected(ulong id)
        {
            if (id != _nm.LocalClientId || IsConnected) return;
            _nm.CustomMessagingManager.RegisterNamedMessageHandler(NgoNetwork.MessageName, OnMessage);
            IsConnected = true;
            _connecting = false;
            Connected?.Invoke();
        }

        private void OnDisconnected(ulong id)
        {
            if (!IsConnected && !_connecting) return;
            if (IsConnected && id != _nm.LocalClientId && id != NetworkManager.ServerClientId) return;
            // Either the connection dropped or a connection attempt failed: both count as disconnected.
            IsConnected = false;
            _connecting = false;
            Disconnected?.Invoke();
        }

        private void OnMessage(ulong sender, FastBufferReader reader)
        {
            var data = NgoNetwork.ReadBytes(reader);
            if (data != null) Received?.Invoke(data);
        }

        public void Send(byte[] data, bool reliable)
        {
            if (IsConnected) NgoNetwork.SendBytes(_nm, NetworkManager.ServerClientId, data, reliable);
        }

        /// <summary>True while a connection attempt is still pending.</summary>
        public bool Connecting => _connecting;

        public void Disconnect()
        {
            _connecting = false;
            if (_nm != null && _nm.IsClient) _nm.Shutdown();
            if (IsConnected)
            {
                IsConnected = false;
                Disconnected?.Invoke();
            }
        }

        public void Dispose()
        {
            if (_nm == null || !_hooked) return;
            _nm.OnClientConnectedCallback -= OnConnected;
            _nm.OnClientDisconnectCallback -= OnDisconnected;
            _hooked = false;
        }
    }
}
#endif
