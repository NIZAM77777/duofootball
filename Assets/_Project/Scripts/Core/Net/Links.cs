using System;
using System.Collections.Generic;

namespace MFR.Core.Net
{
    /// <summary>The server end of a transport. Connection ids are opaque ints.</summary>
    public interface IServerLink
    {
        event Action<int> Connected;
        event Action<int> Disconnected;
        event Action<int, byte[]> Received;
        void Send(int connId, byte[] data, bool reliable);
        void Kick(int connId);
    }

    /// <summary>The client end of a transport.</summary>
    public interface IClientLink
    {
        event Action Connected;
        event Action Disconnected;
        event Action<byte[]> Received;
        bool IsConnected { get; }
        void Connect();
        void Disconnect();
        void Send(byte[] data, bool reliable);
    }

    /// <summary>
    /// In-memory transport with simulated latency and unreliable-packet loss. Used by tests, and (with zero
    /// latency) to connect the host's own player to the server it runs.
    /// </summary>
    public sealed class LoopbackHub
    {
        private struct Packet
        {
            public float DeliverAt;
            public int ConnId;      // client connection
            public bool ToServer;
            public byte[] Data;
            public int Order;
        }

        private readonly float _latency;
        private readonly float _loss;
        private readonly Random _rng;
        private readonly List<Packet> _queue = new List<Packet>();
        private readonly Dictionary<int, LoopClient> _clients = new Dictionary<int, LoopClient>();
        private float _time;
        private int _nextConn = 1;
        private int _order;

        public readonly LoopServer Server;

        public LoopbackHub(float latencySeconds, float lossChance, int seed)
        {
            _latency = latencySeconds;
            _loss = lossChance;
            _rng = new Random(seed);
            Server = new LoopServer(this);
        }

        public LoopClient NewClient()
        {
            var c = new LoopClient(this, _nextConn++);
            _clients[c.ConnId] = c;
            return c;
        }

        private void Enqueue(int connId, bool toServer, byte[] data, bool reliable)
        {
            if (!reliable && _loss > 0f && _rng.NextDouble() < _loss) return;
            _queue.Add(new Packet { DeliverAt = _time + _latency, ConnId = connId, ToServer = toServer, Data = data, Order = _order++ });
        }

        /// <summary>Advances simulated time and delivers due packets in send order.</summary>
        public void Advance(float dt)
        {
            _time += dt;
            DeliverDue();
        }

        /// <summary>Delivers everything already due (zero-latency hubs call this after each send burst).</summary>
        public void DeliverDue()
        {
            while (true)
            {
                int best = -1;
                for (int i = 0; i < _queue.Count; i++)
                    if (_queue[i].DeliverAt <= _time + 1e-6f && (best < 0 || _queue[i].Order < _queue[best].Order)) best = i;
                if (best < 0) return;
                var p = _queue[best];
                _queue.RemoveAt(best);
                if (!_clients.TryGetValue(p.ConnId, out var client) || !client.IsConnected) continue;
                if (p.ToServer) Server.Deliver(p.ConnId, p.Data);
                else client.Deliver(p.Data);
            }
        }

        public sealed class LoopServer : IServerLink
        {
            private readonly LoopbackHub _hub;
            public event Action<int> Connected;
            public event Action<int> Disconnected;
            public event Action<int, byte[]> Received;

            internal LoopServer(LoopbackHub hub) { _hub = hub; }

            public void Send(int connId, byte[] data, bool reliable) => _hub.Enqueue(connId, false, data, reliable);

            public void Kick(int connId)
            {
                if (_hub._clients.TryGetValue(connId, out var c)) c.Disconnect();
            }

            internal void Deliver(int connId, byte[] data) => Received?.Invoke(connId, data);
            internal void RaiseConnected(int connId) => Connected?.Invoke(connId);
            internal void RaiseDisconnected(int connId) => Disconnected?.Invoke(connId);
        }

        public sealed class LoopClient : IClientLink
        {
            private readonly LoopbackHub _hub;
            public int ConnId { get; private set; }
            public bool IsConnected { get; private set; }
            public event Action Connected;
            public event Action Disconnected;
            public event Action<byte[]> Received;

            internal LoopClient(LoopbackHub hub, int connId)
            {
                _hub = hub;
                ConnId = connId;
            }

            public void Connect()
            {
                if (IsConnected) return;
                // A reconnect is a new connection, as on a real transport.
                _hub._clients.Remove(ConnId);
                ConnId = _hub._nextConn++;
                _hub._clients[ConnId] = this;
                IsConnected = true;
                _hub.Server.RaiseConnected(ConnId);
                Connected?.Invoke();
            }

            public void Disconnect()
            {
                if (!IsConnected) return;
                IsConnected = false;
                _hub.Server.RaiseDisconnected(ConnId);
                Disconnected?.Invoke();
            }

            public void Send(byte[] data, bool reliable)
            {
                if (IsConnected) _hub.Enqueue(ConnId, true, data, reliable);
            }

            internal void Deliver(byte[] data) => Received?.Invoke(data);
        }
    }
}
