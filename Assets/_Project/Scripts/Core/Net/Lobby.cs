using System;
using System.Text;

namespace MFR.Core.Net
{
    /// <summary>Six-character room codes without look-alike characters (0/O, 1/I/L).</summary>
    public static class RoomCode
    {
        public const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        public const int Length = 6;

        public static string New(Random rng)
        {
            var sb = new StringBuilder(Length);
            for (int i = 0; i < Length; i++) sb.Append(Alphabet[rng.Next(Alphabet.Length)]);
            return sb.ToString();
        }

        /// <summary>Uppercases and strips spaces and dashes from what a player typed.</summary>
        public static string Normalize(string typed)
        {
            if (string.IsNullOrEmpty(typed)) return "";
            var sb = new StringBuilder();
            foreach (char ch in typed.ToUpperInvariant())
                if (ch != ' ' && ch != '-') sb.Append(ch);
            return sb.ToString();
        }

        public static bool IsValid(string code)
        {
            if (code == null || code.Length != Length) return false;
            foreach (char ch in code) if (Alphabet.IndexOf(ch) < 0) return false;
            return true;
        }
    }

    /// <summary>
    /// The room: four footballer slots (0,1 Blue; 2,3 Red), filled by humans; empty or dropped slots are played
    /// by bots. A dropped player keeps their slot and reclaims it by reconnecting with the same token.
    /// </summary>
    public sealed class Lobby
    {
        public readonly LobbySlot[] Slots = { new LobbySlot(), new LobbySlot(), new LobbySlot(), new LobbySlot() };
        public MatchMode Mode;
        public int Minutes;
        public string Code = "";
        public bool InMatch;
        /// <summary>Footballers per side: 2 (2v2) or 1 (1v1, only slots 0 and 2 are used).</summary>
        public int TeamSize = 2;

        private bool SlotOpen(int i) => TeamSize >= 2 || i % 2 == 0;

        /// <summary>Switches between 1v1 and 2v2. Refused when it would leave someone without a slot.</summary>
        public bool SetTeamSize(int size)
        {
            size = size <= 1 ? 1 : 2;
            if (InMatch) return false;
            if (size == TeamSize) return true;
            if (size == 1)
            {
                // Everyone must fit in slots 0 and 2: at most one human per side.
                if (HumansOn(Team.Blue) > 1 || HumansOn(Team.Red) > 1) return false;
                if (Slots[1].Occupied) Swap(0, 1);
                if (Slots[3].Occupied) Swap(2, 3);
            }
            TeamSize = size;
            return true;
        }

        public Lobby(MatchMode mode, int minutes)
        {
            Mode = mode;
            Minutes = minutes;
        }

        public static Team TeamOfSlot(int slot) => slot < 2 ? Team.Blue : Team.Red;

        public int HumanCount
        {
            get
            {
                int n = 0;
                foreach (var s in Slots) if (s.Occupied) n++;
                return n;
            }
        }

        public int SlotOf(int connId)
        {
            for (int i = 0; i < Slots.Length; i++) if (Slots[i].Occupied && Slots[i].Connected && Slots[i].ConnId == connId) return i;
            return -1;
        }

        private int HumansOn(Team t)
        {
            int n = 0;
            for (int i = 0; i < 4; i++) if (Slots[i].Occupied && TeamOfSlot(i) == t) n++;
            return n;
        }

        private int FreeSlotOn(Team t)
        {
            int start = t == Team.Blue ? 0 : 2;
            for (int i = start; i < start + 2; i++) if (!Slots[i].Occupied && SlotOpen(i)) return i;
            return -1;
        }

        /// <summary>Adds a player (or reconnects one by token). Returns the slot, or −1 when the room is full.</summary>
        public int Join(int connId, string name, long token, Loadout loadout, int rating)
        {
            for (int i = 0; i < 4; i++)
            {
                var s = Slots[i];
                if (s.Occupied && s.Token == token && token != 0)
                {
                    s.Connected = true;
                    s.ConnId = connId;
                    s.Name = name;
                    s.Loadout = loadout;
                    return i;
                }
            }
            Team team = HumansOn(Team.Red) < HumansOn(Team.Blue) ? Team.Red : Team.Blue;
            int slot = FreeSlotOn(team);
            if (slot < 0) slot = FreeSlotOn(team.Other());
            if (slot < 0) return -1;
            var n = Slots[slot];
            n.Occupied = true;
            n.Connected = true;
            n.Ready = false;
            n.ConnId = connId;
            n.Token = token;
            n.Name = string.IsNullOrWhiteSpace(name) ? $"Player {slot + 1}" : name;
            n.Loadout = loadout;
            n.Rating = rating;
            return slot;
        }

        public bool PickTeam(int connId, Team team)
        {
            int from = SlotOf(connId);
            if (from < 0 || InMatch) return false;
            if (TeamOfSlot(from) == team) return true;
            int to = FreeSlotOn(team);
            if (to < 0) return false;
            Swap(from, to);
            return true;
        }

        private void Swap(int a, int b)
        {
            var sa = Slots[a];
            Slots[a] = Slots[b];
            Slots[b] = sa;
        }

        public void SetReady(int connId, bool ready)
        {
            int s = SlotOf(connId);
            if (s >= 0) Slots[s].Ready = ready;
        }

        /// <summary>Marks a player as dropped; their slot stays reserved (a bot plays it) until they return.</summary>
        public void Disconnect(int connId)
        {
            int s = SlotOf(connId);
            if (s < 0) return;
            Slots[s].Connected = false;
            Slots[s].ConnId = -1;
            Slots[s].Ready = false;
        }

        /// <summary>Frees a slot entirely (left on purpose, or dropped outside a match).</summary>
        public void Remove(int connId)
        {
            int s = SlotOf(connId);
            if (s < 0) return;
            Slots[s] = new LobbySlot();
        }

        public void RemoveDisconnected()
        {
            for (int i = 0; i < 4; i++) if (Slots[i].Occupied && !Slots[i].Connected) Slots[i] = new LobbySlot();
        }

        public bool CanStart
        {
            get
            {
                if (HumanCount == 0) return false;
                foreach (var s in Slots) if (s.Occupied && s.Connected && !s.Ready) return false;
                return true;
            }
        }

        public bool IsHuman(int slot) => Slots[slot].Occupied && Slots[slot].Connected;

        /// <summary>Copies the room into a message for one viewer.</summary>
        public LobbyStateMessage ToMessage(int forConnId)
        {
            var m = new LobbyStateMessage { RoomCode = Code, Mode = Mode, Minutes = (byte)Minutes, InMatch = InMatch, YourSlot = (sbyte)SlotOf(forConnId), TeamSize = (byte)TeamSize };
            for (int i = 0; i < 4; i++)
            {
                var s = Slots[i];
                var d = m.Slots[i];
                d.Occupied = s.Occupied;
                d.Connected = s.Connected;
                d.Ready = s.Ready;
                d.Name = s.Name;
                d.Rating = s.Rating;
                d.Loadout = s.Loadout;
            }
            return m;
        }
    }
}
