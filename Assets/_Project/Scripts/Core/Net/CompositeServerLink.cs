using System;
using System.Collections.Generic;

namespace MFR.Core.Net
{
    /// <summary>
    /// Merges several server links into one (e.g. the host's own in-process player plus remote players over the
    /// network). Each inner link gets its own connection-id range.
    /// </summary>
    public sealed class CompositeServerLink : IServerLink
    {
        private const int Stride = 1_000_000;
        private readonly List<IServerLink> _links = new List<IServerLink>();

        public event Action<int> Connected;
        public event Action<int> Disconnected;
        public event Action<int, byte[]> Received;

        public void Add(IServerLink link)
        {
            int index = _links.Count;
            _links.Add(link);
            int offset = index * Stride;
            link.Connected += c => Connected?.Invoke(offset + c);
            link.Disconnected += c => Disconnected?.Invoke(offset + c);
            link.Received += (c, d) => Received?.Invoke(offset + c, d);
        }

        private IServerLink Resolve(int connId, out int inner)
        {
            int index = connId / Stride;
            inner = connId % Stride;
            return index >= 0 && index < _links.Count ? _links[index] : null;
        }

        public void Send(int connId, byte[] data, bool reliable) => Resolve(connId, out int c)?.Send(c, data, reliable);

        public void Kick(int connId) => Resolve(connId, out int c)?.Kick(c);
    }
}
