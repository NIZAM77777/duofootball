using MFR.Core.Net;
using MFR.Core.Progress;
using NUnit.Framework;

namespace MFR.Core.Tests
{
    public class RatingTests
    {
        [Test]
        public void EqualTeams_WinGains16_LossLoses16_DrawZero()
        {
            Assert.That(Rating.Delta(1000, 1000, MatchOutcome.Win), Is.EqualTo(16));
            Assert.That(Rating.Delta(1000, 1000, MatchOutcome.Loss), Is.EqualTo(-16));
            Assert.That(Rating.Delta(1000, 1000, MatchOutcome.Draw), Is.EqualTo(0));
        }

        [Test]
        public void Underdog_GainsMore()
        {
            int under = Rating.Delta(900, 1100, MatchOutcome.Win);
            int fav = Rating.Delta(1100, 900, MatchOutcome.Win);
            Assert.That(under, Is.GreaterThan(16));
            Assert.That(fav, Is.LessThan(16));
            Assert.That(under + fav, Is.EqualTo(32));
        }

        [Test]
        public void TeamRating_IsAverage()
        {
            Assert.That(Rating.TeamRating(1000, 1200), Is.EqualTo(1100));
            Assert.That(Rating.TeamRating(1300), Is.EqualTo(1300));
        }

        [Test]
        public void Rating_NeverBelowFloor()
        {
            Assert.That(Rating.Apply(105, -40), Is.EqualTo(Rating.Floor));
        }

        [TestCase(1000, RankTier.Bronze)]
        [TestCase(1049, RankTier.Bronze)]
        [TestCase(1050, RankTier.Silver)]
        [TestCase(1200, RankTier.Gold)]
        [TestCase(1350, RankTier.Platinum)]
        [TestCase(1500, RankTier.Diamond)]
        [TestCase(1700, RankTier.Legend)]
        [TestCase(2500, RankTier.Legend)]
        public void Tiers(int rating, RankTier tier) => Assert.That(Rating.TierOf(rating), Is.EqualTo(tier));

        [Test]
        public void Profile_RoundTrips_AndSurvivesGarbage()
        {
            var p = new PlayerProfile { Name = "Kai;=x", Token = 42, Rating = 1234, Wins = 3, Draws = 1, Losses = 2, Xp = 777, Coins = 55, RankedPlayed = 4 };
            p.Loadout = new Loadout { HairStyle = 2, Skin = 3, KitPattern = 1, Boots = 2, Accessory = 4, HairColor = 1 };
            p.Unlocked.Add(17);
            p.Unlocked.Add(3);
            var back = PlayerProfile.Parse(p.Serialize());
            Assert.That((back.Name, back.Token, back.Rating, back.Wins, back.Draws, back.Losses, back.Xp, back.Coins, back.RankedPlayed),
                Is.EqualTo(("Kai  x", 42L, 1234, 3, 1, 2, 777, 55, 4)));
            Assert.That(back.Loadout, Is.EqualTo(p.Loadout));
            Assert.That(back.Unlocked, Is.EquivalentTo(new[] { 3, 17 }));

            var junk = PlayerProfile.Parse("rating=abc;wins=;;zz");
            Assert.That(junk.Rating, Is.EqualTo(Rating.Start));
            Assert.That(PlayerProfile.Parse(null).Rating, Is.EqualTo(Rating.Start));
        }

        [Test]
        public void RecordRankedResult_UpdatesRatingAndRecord()
        {
            var p = new PlayerProfile();
            int delta = p.RecordMatch(MatchOutcome.Win, ranked: true, myTeamRating: 1000, oppTeamRating: 1000, goals: 2);
            Assert.That(delta, Is.EqualTo(16));
            Assert.That(p.Rating, Is.EqualTo(1016));
            Assert.That(p.Wins, Is.EqualTo(1));
            Assert.That(p.RankedPlayed, Is.EqualTo(1));
            Assert.That(p.Xp, Is.GreaterThan(0));
            Assert.That(p.Coins, Is.GreaterThan(0));
            int casual = p.RecordMatch(MatchOutcome.Loss, ranked: false, myTeamRating: 1000, oppTeamRating: 1000, goals: 0);
            Assert.That(casual, Is.EqualTo(0));
            Assert.That(p.Rating, Is.EqualTo(1016), "casual matches don't move rating");
        }
    }
}
