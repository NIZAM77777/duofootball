using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using MFR.Core.Net;

namespace MFR.Core.Progress
{
    /// <summary>The local player's record: name, ranked rating, results, XP, coins, unlocked cosmetics and loadout.</summary>
    public sealed class PlayerProfile
    {
        public string Name = "Player";
        public long Token;
        public int Rating = Progress.Rating.Start;
        public int Wins, Draws, Losses, RankedPlayed;
        public int Xp, Coins;
        public Loadout Loadout;
        public readonly HashSet<int> Unlocked = new HashSet<int>();

        public const int XpPerLevel = 300;
        public int Level => 1 + Xp / XpPerLevel;
        public RankTier Tier => Progress.Rating.TierOf(Rating);

        /// <summary>Records a finished match. Returns the rating change (0 outside ranked).</summary>
        public int RecordMatch(MatchOutcome outcome, bool ranked, int myTeamRating, int oppTeamRating, int goals)
        {
            if (outcome == MatchOutcome.Win) Wins++;
            else if (outcome == MatchOutcome.Draw) Draws++;
            else Losses++;
            Xp += 60 + (outcome == MatchOutcome.Win ? 60 : outcome == MatchOutcome.Draw ? 25 : 0) + goals * 15;
            Coins += 20 + (outcome == MatchOutcome.Win ? 30 : outcome == MatchOutcome.Draw ? 10 : 0) + goals * 5;
            if (!ranked) return 0;
            RankedPlayed++;
            int delta = Progress.Rating.Delta(myTeamRating, oppTeamRating, outcome);
            int before = Rating;
            Rating = Progress.Rating.Apply(Rating, delta);
            return Rating - before;
        }

        private static string Clean(string s)
        {
            var sb = new StringBuilder();
            foreach (char ch in s ?? "") sb.Append(ch == ';' || ch == '=' || ch == '\n' ? ' ' : ch);
            return sb.ToString().Trim();
        }

        public string Serialize()
        {
            var inv = CultureInfo.InvariantCulture;
            var sb = new StringBuilder();
            void Kv(string k, string v) => sb.Append(k).Append('=').Append(v).Append(';');
            Kv("name", Clean(Name));
            Kv("token", Token.ToString(inv));
            Kv("rating", Rating.ToString(inv));
            Kv("wins", Wins.ToString(inv));
            Kv("draws", Draws.ToString(inv));
            Kv("losses", Losses.ToString(inv));
            Kv("ranked", RankedPlayed.ToString(inv));
            Kv("xp", Xp.ToString(inv));
            Kv("coins", Coins.ToString(inv));
            var l = Loadout;
            Kv("look", $"{l.HairStyle},{l.HairColor},{l.Skin},{l.KitPattern},{l.Boots},{l.Accessory}");
            var ids = new List<int>(Unlocked);
            ids.Sort();
            Kv("unlocked", string.Join(",", ids));
            return sb.ToString();
        }

        public static PlayerProfile Parse(string text)
        {
            var p = new PlayerProfile();
            if (string.IsNullOrEmpty(text)) return p;
            var inv = CultureInfo.InvariantCulture;
            foreach (var part in text.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string k = part.Substring(0, eq), v = part.Substring(eq + 1);
                int Int(int fallback) => int.TryParse(v, NumberStyles.Integer, inv, out int x) ? x : fallback;
                switch (k)
                {
                    case "name": p.Name = string.IsNullOrWhiteSpace(v) ? p.Name : v; break;
                    case "token": if (long.TryParse(v, NumberStyles.Integer, inv, out long t)) p.Token = t; break;
                    case "rating": p.Rating = Math.Max(Progress.Rating.Floor, Int(p.Rating)); break;
                    case "wins": p.Wins = Math.Max(0, Int(0)); break;
                    case "draws": p.Draws = Math.Max(0, Int(0)); break;
                    case "losses": p.Losses = Math.Max(0, Int(0)); break;
                    case "ranked": p.RankedPlayed = Math.Max(0, Int(0)); break;
                    case "xp": p.Xp = Math.Max(0, Int(0)); break;
                    case "coins": p.Coins = Math.Max(0, Int(0)); break;
                    case "look":
                    {
                        var b = v.Split(',');
                        if (b.Length == 6)
                        {
                            byte B(int i) => byte.TryParse(b[i], NumberStyles.Integer, inv, out byte x) ? x : (byte)0;
                            p.Loadout = new Loadout { HairStyle = B(0), HairColor = B(1), Skin = B(2), KitPattern = B(3), Boots = B(4), Accessory = B(5) };
                        }
                        break;
                    }
                    case "unlocked":
                        foreach (var s in v.Split(','))
                            if (int.TryParse(s, NumberStyles.Integer, inv, out int id)) p.Unlocked.Add(id);
                        break;
                }
            }
            return p;
        }
    }
}
