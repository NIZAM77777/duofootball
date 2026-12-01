using System.Threading;
using MFR.Core.Net;
using MFR.Net;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class LanDiscoveryTests
    {
        [Test]
        public void Beacon_RoundTrips()
        {
            string text = LanDiscovery.Encode("K7PQ2M", MatchMode.Ranked, 7979, 3);
            Assert.That(LanDiscovery.TryDecode(text, out var code, out var mode, out var port, out var players), Is.True);
            Assert.That((code, mode, port, players), Is.EqualTo(("K7PQ2M", MatchMode.Ranked, (ushort)7979, 3)));
        }

        [Test]
        public void Beacon_RejectsJunk()
        {
            Assert.That(LanDiscovery.TryDecode("hello", out _, out _, out _, out _), Is.False);
            Assert.That(LanDiscovery.TryDecode("MFR1|BADCODE0|1|7979|1", out _, out _, out _, out _), Is.False);
            Assert.That(LanDiscovery.TryDecode(null, out _, out _, out _, out _), Is.False);
        }

        [Test]
        public void Broadcast_IsHeard_OnThisMachine()
        {
            using (var listener = new LanDiscovery())
            using (var host = new LanDiscovery())
            {
                if (!listener.StartListening()) Assert.Ignore("UDP port busy on this machine");
                host.StartBroadcasting();
                host.Broadcast("ABCDEF", MatchMode.Friends, 7979, 1);
                bool found = false;
                for (int i = 0; i < 50 && !found; i++)
                {
                    Thread.Sleep(20);
                    listener.Poll();
                    found = listener.TryFind("ABCDEF", out _);
                }
                Assert.That(found, Is.True);
            }
        }

        [Test]
        public void LocalAddress_LooksLikeIPv4()
        {
            Assert.That(System.Net.IPAddress.TryParse(LanDiscovery.LocalAddress(), out _), Is.True);
        }
    }
}
