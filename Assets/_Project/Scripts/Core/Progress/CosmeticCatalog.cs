using System.Collections.Generic;
using MFR.Core.Net;

namespace MFR.Core.Progress
{
    public enum CosmeticSlot : byte { HairStyle, HairColor, Skin, KitPattern, Boots, Accessory }

    public sealed class CosmeticItem
    {
        public int Id;
        public CosmeticSlot Slot;
        public byte Index;
        public string Name;
        /// <summary>Unlocks automatically at this player level (1 = from the start).</summary>
        public int Level = 1;
        /// <summary>Can be bought earlier with coins earned in matches (0 = not for sale).</summary>
        public int Price;
    }

    /// <summary>
    /// Every cosmetic in the game. Items unlock by levelling up (XP from any match) or by spending coins earned in
    /// matches. There are no real-money purchases.
    /// </summary>
    public static class CosmeticCatalog
    {
        public static readonly IReadOnlyList<CosmeticItem> All;
        private static readonly Dictionary<int, CosmeticItem> ById = new Dictionary<int, CosmeticItem>();

        static CosmeticCatalog()
        {
            var list = new List<CosmeticItem>();
            void Add(CosmeticSlot slot, string name, int level = 1, int price = 0)
            {
                byte index = 0;
                foreach (var i in list) if (i.Slot == slot) index++;
                list.Add(new CosmeticItem { Id = (int)slot * 100 + index, Slot = slot, Index = index, Name = name, Level = level, Price = price });
            }

            Add(CosmeticSlot.HairStyle, "Short Crop");
            Add(CosmeticSlot.HairStyle, "Mohawk");
            Add(CosmeticSlot.HairStyle, "Curls");
            Add(CosmeticSlot.HairStyle, "Headband Mop");
            Add(CosmeticSlot.HairStyle, "Buzz Cut", 2, 60);
            Add(CosmeticSlot.HairStyle, "Spikes", 4, 120);
            Add(CosmeticSlot.HairStyle, "Top Knot", 6, 180);
            Add(CosmeticSlot.HairStyle, "Afro", 8, 240);

            Add(CosmeticSlot.HairColor, "Dark Brown");
            Add(CosmeticSlot.HairColor, "Chestnut");
            Add(CosmeticSlot.HairColor, "Blond");
            Add(CosmeticSlot.HairColor, "Ginger");
            Add(CosmeticSlot.HairColor, "Black");
            Add(CosmeticSlot.HairColor, "Electric Blue", 3, 80);
            Add(CosmeticSlot.HairColor, "Bubblegum", 5, 120);
            Add(CosmeticSlot.HairColor, "Platinum", 7, 160);

            Add(CosmeticSlot.Skin, "Tone 1");
            Add(CosmeticSlot.Skin, "Tone 2");
            Add(CosmeticSlot.Skin, "Tone 3");
            Add(CosmeticSlot.Skin, "Tone 4");

            Add(CosmeticSlot.KitPattern, "Plain");
            Add(CosmeticSlot.KitPattern, "Stripes", 2, 80);
            Add(CosmeticSlot.KitPattern, "Hoops", 3, 100);
            Add(CosmeticSlot.KitPattern, "Sash", 5, 150);
            Add(CosmeticSlot.KitPattern, "Halves", 7, 200);
            Add(CosmeticSlot.KitPattern, "Lightning", 10, 320);

            Add(CosmeticSlot.Boots, "Classic Black");
            Add(CosmeticSlot.Boots, "Clean White");
            Add(CosmeticSlot.Boots, "Neon Lime", 2, 60);
            Add(CosmeticSlot.Boots, "Hot Pink", 4, 100);
            Add(CosmeticSlot.Boots, "Ice Blue", 6, 140);
            Add(CosmeticSlot.Boots, "Golden", 12, 400);

            Add(CosmeticSlot.Accessory, "None");
            Add(CosmeticSlot.Accessory, "Wristbands", 2, 50);
            Add(CosmeticSlot.Accessory, "Sports Glasses", 4, 110);
            Add(CosmeticSlot.Accessory, "Captain Armband", 6, 160);
            Add(CosmeticSlot.Accessory, "Bandana", 8, 200);
            Add(CosmeticSlot.Accessory, "Crown", 15, 600);

            All = list;
            foreach (var i in list) ById[i.Id] = i;
        }

        public static CosmeticItem Get(int id) => ById.TryGetValue(id, out var i) ? i : null;

        public static CosmeticItem Get(CosmeticSlot slot, byte index) => Get((int)slot * 100 + index);

        public static IEnumerable<CosmeticItem> InSlot(CosmeticSlot slot)
        {
            foreach (var i in All) if (i.Slot == slot) yield return i;
        }

        public static int CountIn(CosmeticSlot slot)
        {
            int n = 0;
            foreach (var i in All) if (i.Slot == slot) n++;
            return n;
        }

        public static bool IsUnlocked(PlayerProfile p, CosmeticItem item) =>
            item != null && (p.Level >= item.Level || p.Unlocked.Contains(item.Id));

        public static bool CanBuy(PlayerProfile p, CosmeticItem item) =>
            item != null && !IsUnlocked(p, item) && item.Price > 0 && p.Coins >= item.Price;

        public static bool Buy(PlayerProfile p, CosmeticItem item)
        {
            if (!CanBuy(p, item)) return false;
            p.Coins -= item.Price;
            p.Unlocked.Add(item.Id);
            return true;
        }

        public static bool Equip(PlayerProfile p, CosmeticItem item)
        {
            if (!IsUnlocked(p, item)) return false;
            var l = p.Loadout;
            switch (item.Slot)
            {
                case CosmeticSlot.HairStyle: l.HairStyle = item.Index; break;
                case CosmeticSlot.HairColor: l.HairColor = item.Index; break;
                case CosmeticSlot.Skin: l.Skin = item.Index; break;
                case CosmeticSlot.KitPattern: l.KitPattern = item.Index; break;
                case CosmeticSlot.Boots: l.Boots = item.Index; break;
                case CosmeticSlot.Accessory: l.Accessory = item.Index; break;
            }
            p.Loadout = l;
            return true;
        }

        public static byte Equipped(Loadout l, CosmeticSlot slot)
        {
            switch (slot)
            {
                case CosmeticSlot.HairStyle: return l.HairStyle;
                case CosmeticSlot.HairColor: return l.HairColor;
                case CosmeticSlot.Skin: return l.Skin;
                case CosmeticSlot.KitPattern: return l.KitPattern;
                case CosmeticSlot.Boots: return l.Boots;
                default: return l.Accessory;
            }
        }

        /// <summary>Clamps a loadout received from the network to items that exist.</summary>
        public static Loadout Sanitize(Loadout l)
        {
            byte Clamp(byte v, CosmeticSlot s) => v < CountIn(s) ? v : (byte)0;
            return new Loadout
            {
                HairStyle = Clamp(l.HairStyle, CosmeticSlot.HairStyle), HairColor = Clamp(l.HairColor, CosmeticSlot.HairColor),
                Skin = Clamp(l.Skin, CosmeticSlot.Skin), KitPattern = Clamp(l.KitPattern, CosmeticSlot.KitPattern),
                Boots = Clamp(l.Boots, CosmeticSlot.Boots), Accessory = Clamp(l.Accessory, CosmeticSlot.Accessory),
            };
        }

        /// <summary>Items that became available when going from one level to another (for the level-up banner).</summary>
        public static List<CosmeticItem> UnlockedBetween(int fromLevel, int toLevel)
        {
            var r = new List<CosmeticItem>();
            foreach (var i in All) if (i.Level > fromLevel && i.Level <= toLevel) r.Add(i);
            return r;
        }
    }
}
