using System.Linq;
using MFR.Core.Net;
using MFR.Core.Progress;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class CosmeticTests
    {
        [Test]
        public void Catalog_IdsAreUnique_AndEverySlotHasAFreeDefault()
        {
            Assert.That(CosmeticCatalog.All.Select(i => i.Id).Distinct().Count(), Is.EqualTo(CosmeticCatalog.All.Count));
            foreach (CosmeticSlot s in System.Enum.GetValues(typeof(CosmeticSlot)))
            {
                var first = CosmeticCatalog.Get(s, 0);
                Assert.That(first, Is.Not.Null, s.ToString());
                Assert.That(first.Level, Is.EqualTo(1));
            }
        }

        [Test]
        public void NewPlayer_HasStarterItems_ButNotHighLevelOnes()
        {
            var p = new PlayerProfile();
            Assert.That(CosmeticCatalog.IsUnlocked(p, CosmeticCatalog.Get(CosmeticSlot.HairStyle, 1)), Is.True);
            var crown = CosmeticCatalog.All.First(i => i.Name == "Crown");
            Assert.That(CosmeticCatalog.IsUnlocked(p, crown), Is.False);
            Assert.That(CosmeticCatalog.Equip(p, crown), Is.False);
        }

        [Test]
        public void LevellingUp_UnlocksItems()
        {
            var p = new PlayerProfile();
            var stripes = CosmeticCatalog.All.First(i => i.Name == "Stripes");
            Assert.That(CosmeticCatalog.IsUnlocked(p, stripes), Is.False);
            p.Xp = PlayerProfile.XpPerLevel * (stripes.Level - 1);
            Assert.That(CosmeticCatalog.IsUnlocked(p, stripes), Is.True);
            Assert.That(CosmeticCatalog.UnlockedBetween(1, stripes.Level), Has.Member(stripes));
        }

        [Test]
        public void Buying_SpendsCoins_AndUnlocks()
        {
            var p = new PlayerProfile { Coins = 100 };
            var glasses = CosmeticCatalog.All.First(i => i.Name == "Sports Glasses");
            Assert.That(CosmeticCatalog.CanBuy(p, glasses), Is.False, "110 coins needed");
            p.Coins = 150;
            Assert.That(CosmeticCatalog.Buy(p, glasses), Is.True);
            Assert.That(p.Coins, Is.EqualTo(40));
            Assert.That(CosmeticCatalog.IsUnlocked(p, glasses), Is.True);
            Assert.That(CosmeticCatalog.Buy(p, glasses), Is.False, "can't buy twice");
            Assert.That(CosmeticCatalog.Equip(p, glasses), Is.True);
            Assert.That(p.Loadout.Accessory, Is.EqualTo(glasses.Index));
        }

        [Test]
        public void Sanitize_ClampsUnknownIndices()
        {
            var l = CosmeticCatalog.Sanitize(new Loadout { HairStyle = 200, Boots = 3, Skin = 9 });
            Assert.That(l.HairStyle, Is.EqualTo(0));
            Assert.That(l.Boots, Is.EqualTo(3));
            Assert.That(l.Skin, Is.EqualTo(0));
        }
    }
}
