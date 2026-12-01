using System;
using System.Linq;
using MFR.Core.Net;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class LobbyTests
    {
        [Test]
        public void RoomCode_IsSixUnambiguousChars()
        {
            var rng = new Random(5);
            for (int i = 0; i < 500; i++)
            {
                string code = RoomCode.New(rng);
                Assert.That(code.Length, Is.EqualTo(6));
                Assert.That(code.Any(ch => "01OIL".Contains(ch)), Is.False, code);
                Assert.That(RoomCode.IsValid(code), Is.True);
            }
        }

        [Test]
        public void RoomCode_Normalises_UserTyping()
        {
            Assert.That(RoomCode.Normalize(" k7pq-2m "), Is.EqualTo("K7PQ2M"));
            Assert.That(RoomCode.IsValid("K7PQ2"), Is.False);
            Assert.That(RoomCode.IsValid("K7PQ2O"), Is.False);
        }

        [Test]
        public void Join_FillsSlots_BalancingTeams()
        {
            var l = new Lobby(MatchMode.Quick, 3);
            Assert.That(l.Join(1, "A", 11, default, 1000), Is.EqualTo(0));
            Assert.That(l.Join(2, "B", 12, default, 1000), Is.EqualTo(2), "second player goes to Red");
            Assert.That(l.Join(3, "C", 13, default, 1000), Is.EqualTo(1));
            Assert.That(l.Join(4, "D", 14, default, 1000), Is.EqualTo(3));
            Assert.That(l.Join(5, "E", 15, default, 1000), Is.EqualTo(-1), "full");
            Assert.That(l.HumanCount, Is.EqualTo(4));
        }

        [Test]
        public void TeamPick_MovesToFreeSlotOnThatTeam()
        {
            var l = new Lobby(MatchMode.Friends, 3);
            l.Join(1, "A", 11, default, 1000);
            l.Join(2, "B", 12, default, 1000);
            Assert.That(l.SlotOf(2), Is.EqualTo(2));
            Assert.That(l.PickTeam(2, Team.Blue), Is.True);
            Assert.That(Lobby.TeamOfSlot(l.SlotOf(2)), Is.EqualTo(Team.Blue));
            l.Join(3, "C", 13, default, 1000);
            Assert.That(l.PickTeam(3, Team.Blue), Is.False, "Blue is full");
        }

        [Test]
        public void CanStart_WhenAllHumansReady()
        {
            var l = new Lobby(MatchMode.Friends, 3);
            l.Join(1, "A", 11, default, 1000);
            l.Join(2, "B", 12, default, 1000);
            Assert.That(l.CanStart, Is.False);
            l.SetReady(1, true);
            l.SetReady(2, true);
            Assert.That(l.CanStart, Is.True);
        }

        [Test]
        public void Leave_ThenRejoinWithToken_ReclaimsSlot()
        {
            var l = new Lobby(MatchMode.Quick, 3);
            l.Join(1, "A", 11, default, 1000);
            l.Join(2, "B", 22, default, 1000);
            l.Disconnect(2);
            Assert.That(l.Slots[2].Occupied, Is.True, "slot reserved for a reconnect");
            Assert.That(l.Slots[2].Connected, Is.False);
            Assert.That(l.Join(7, "B", 22, default, 1000), Is.EqualTo(2));
            Assert.That(l.Slots[2].Connected, Is.True);
            Assert.That(l.SlotOf(7), Is.EqualTo(2));
        }

        [Test]
        public void Remove_FreesSlot()
        {
            var l = new Lobby(MatchMode.Quick, 3);
            l.Join(1, "A", 11, default, 1000);
            l.Remove(1);
            Assert.That(l.Slots[0].Occupied, Is.False);
            Assert.That(l.HumanCount, Is.EqualTo(0));
        }
    }
}
