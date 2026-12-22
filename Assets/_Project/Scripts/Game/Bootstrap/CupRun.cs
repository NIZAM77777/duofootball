using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>One of the made-up clubs you meet in the cup.</summary>
    public sealed class Club
    {
        public string Name, Code;
        public Color Color;
        public Club(string name, string code, Color color) { Name = name; Code = code; Color = color; }
    }

    /// <summary>
    /// The Arena Cup: three knockout ties (quarter-final, semi-final, final) against clubs that get harder each
    /// round. Win all three for a trophy; lose one and the cup starts again with a new draw. Kept in PlayerPrefs.
    /// </summary>
    public static class CupRun
    {
        public static readonly Club[] Clubs =
        {
            new Club("HARBOUR SHARKS", "SHA", new Color(0.2f, 0.75f, 0.85f)),
            new Club("CRIMSON FALCONS", "FAL", new Color(0.9f, 0.25f, 0.3f)),
            new Club("NORTHWOOD ROVERS", "NOR", new Color(0.35f, 0.8f, 0.4f)),
            new Club("GOLDEN LIONS", "LIO", new Color(1f, 0.8f, 0.2f)),
            new Club("IRONBRIDGE ATHLETIC", "IRO", new Color(0.7f, 0.74f, 0.82f)),
            new Club("SUNSET WANDERERS", "SUN", new Color(1f, 0.55f, 0.2f)),
            new Club("EMERALD VALLEY", "EME", new Color(0.15f, 0.7f, 0.55f)),
            new Club("STORM CITY", "STO", new Color(0.62f, 0.45f, 0.95f)),
        };

        public static readonly string[] RoundNames = { "QUARTER-FINAL", "SEMI-FINAL", "FINAL" };
        public static readonly int[] Prizes = { 40, 80, 250 };
        public const int Rounds = 3;

        private const string RoundKey = "mfr.cup.round", DrawKey = "mfr.cup.draw", TrophyKey = "mfr.cup.trophies";

        /// <summary>The match being played (or about to load) is a cup tie.</summary>
        public static bool Active;

        /// <summary>What the last cup tie led to: shown on the results screen.</summary>
        public static string LastHeadline = "", LastDetail = "";
        public static bool LastWon, LastWasFinal;

        public static int Round => Mathf.Clamp(PlayerPrefs.GetInt(RoundKey, 0), 0, Rounds - 1);
        public static int Trophies => PlayerPrefs.GetInt(TrophyKey, 0);

        public static Difficulty DifficultyOf(int round) => round <= 0 ? Difficulty.Easy : round == 1 ? Difficulty.Normal : Difficulty.Hard;

        /// <summary>The club waiting in the given round of the current draw.</summary>
        public static Club OpponentOf(int round)
        {
            var draw = Draw();
            return Clubs[draw[Mathf.Clamp(round, 0, Rounds - 1)]];
        }

        public static Club Opponent => OpponentOf(Round);

        private static int[] Draw()
        {
            var parts = PlayerPrefs.GetString(DrawKey, "").Split(',');
            var draw = new int[Rounds];
            bool ok = parts.Length == Rounds;
            for (int i = 0; ok && i < Rounds; i++)
                ok = int.TryParse(parts[i], out draw[i]) && draw[i] >= 0 && draw[i] < Clubs.Length;
            if (ok) return draw;
            return NewDraw();
        }

        private static int[] NewDraw()
        {
            var rng = new System.Random();
            var pool = new System.Collections.Generic.List<int>();
            for (int i = 0; i < Clubs.Length; i++) pool.Add(i);
            var draw = new int[Rounds];
            for (int i = 0; i < Rounds; i++)
            {
                int k = rng.Next(pool.Count);
                draw[i] = pool[k];
                pool.RemoveAt(k);
            }
            PlayerPrefs.SetString(DrawKey, string.Join(",", draw));
            PlayerPrefs.SetInt(RoundKey, 0);
            PlayerPrefs.Save();
            return draw;
        }

        /// <summary>Records the tie just played and returns the coin prize it earned (0 for a defeat).</summary>
        public static int Report(bool won)
        {
            int round = Round;
            var club = OpponentOf(round);
            LastWon = won;
            LastWasFinal = round == Rounds - 1;
            if (!won)
            {
                LastHeadline = "KNOCKED OUT";
                LastDetail = $"{club.Name} win the {RoundNames[round].ToLower()}. A new cup draw is ready.";
                NewDraw();
                return 0;
            }
            int prize = Prizes[round];
            if (LastWasFinal)
            {
                PlayerPrefs.SetInt(TrophyKey, Trophies + 1);
                LastHeadline = "CUP WINNERS!";
                LastDetail = $"You beat {club.Name} in the final  -  trophy number {Trophies}  -  +{prize} coins";
                NewDraw();
            }
            else
            {
                PlayerPrefs.SetInt(RoundKey, round + 1);
                PlayerPrefs.Save();
                LastHeadline = "THROUGH TO THE " + RoundNames[round + 1];
                LastDetail = $"Next: {OpponentOf(round + 1).Name}  -  +{prize} coins";
            }
            return prize;
        }
    }
}
