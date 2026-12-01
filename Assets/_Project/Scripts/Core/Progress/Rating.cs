using System;

namespace MFR.Core.Progress
{
    public enum MatchOutcome { Loss, Draw, Win }

    public enum RankTier { Bronze, Silver, Gold, Platinum, Diamond, Legend }

    /// <summary>Elo-style ranked rating: start 1000, K = 32, a team's rating is its players' average.</summary>
    public static class Rating
    {
        public const int Start = 1000;
        public const int K = 32;
        public const int Floor = 100;

        private static readonly int[] TierFloors = { 0, 1050, 1200, 1350, 1500, 1700 };

        public static int TeamRating(params int[] ratings)
        {
            if (ratings == null || ratings.Length == 0) return Start;
            double sum = 0;
            foreach (int r in ratings) sum += r;
            return (int)Math.Round(sum / ratings.Length);
        }

        public static double Expected(int mine, int theirs) => 1.0 / (1.0 + Math.Pow(10.0, (theirs - mine) / 400.0));

        public static int Delta(int myTeam, int theirTeam, MatchOutcome outcome)
        {
            double score = outcome == MatchOutcome.Win ? 1.0 : outcome == MatchOutcome.Draw ? 0.5 : 0.0;
            return (int)Math.Round(K * (score - Expected(myTeam, theirTeam)), MidpointRounding.AwayFromZero);
        }

        public static int Apply(int rating, int delta) => Math.Max(Floor, rating + delta);

        public static RankTier TierOf(int rating)
        {
            for (int i = TierFloors.Length - 1; i >= 0; i--)
                if (rating >= TierFloors[i]) return (RankTier)i;
            return RankTier.Bronze;
        }

        /// <summary>Rating needed for the next tier, or −1 at Legend.</summary>
        public static int NextTierAt(int rating)
        {
            int t = (int)TierOf(rating);
            return t + 1 < TierFloors.Length ? TierFloors[t + 1] : -1;
        }
    }
}
