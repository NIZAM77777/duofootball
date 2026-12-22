using System.Collections.Generic;
using MFR.Core;
using MFR.Core.Progress;
using MFR.Net;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>What a finished match earned, for the results screen.</summary>
    public sealed class MatchReward
    {
        public MatchOutcome Outcome;
        public int RatingDelta;
        public int RatingAfter;
        public int XpGained, CoinsGained;
        public int LevelBefore, LevelAfter;
        public List<CosmeticItem> NewItems = new List<CosmeticItem>();
        public bool Ranked;
    }

    /// <summary>
    /// The local profile: kept in PlayerPrefs, mirrored to Cloud Save when online services are available, and on
    /// CrazyGames stored with the player's CrazyGames account (their Data module) so progress follows them.
    /// </summary>
    public static class ProfileStore
    {
        private const string Key = "mfr.profile";
        private static PlayerProfile _profile;

        public static PlayerProfile Current
        {
            get
            {
                if (_profile == null) Load();
                return _profile;
            }
        }

        private static void Load()
        {
            string text = CrazyGames.LoadData(Key);
            if (string.IsNullOrEmpty(text)) text = PlayerPrefs.GetString(Key, "");
            _profile = PlayerProfile.Parse(text);
            if (_profile.Token == 0)
            {
                var rng = new System.Random();
                _profile.Token = ((long)rng.Next(1, int.MaxValue) << 31) | (uint)rng.Next();
                _profile.Name = "Player" + rng.Next(1000, 9999);
                _profile.Loadout = FootballerView.RandomLoadout(rng.Next());
                Save();
            }
        }

        public static void Save()
        {
            var text = Current.Serialize();
            PlayerPrefs.SetString(Key, text);
            PlayerPrefs.Save();
            CrazyGames.SaveData(Key, text);
            _ = OnlineServices.SaveAsync("profile", text);
        }

        /// <summary>Adopts the cloud copy if it has more progress (e.g. after reinstalling).</summary>
        public static async void SyncFromCloud()
        {
            if (!await OnlineServices.InitAsync()) return;
            var text = await OnlineServices.LoadAsync("profile");
            if (string.IsNullOrEmpty(text)) { Save(); return; }
            var cloud = PlayerProfile.Parse(text);
            if (cloud.Xp > Current.Xp || cloud.RankedPlayed > Current.RankedPlayed)
            {
                cloud.Token = Current.Token;
                _profile = cloud;
                PlayerPrefs.SetString(Key, cloud.Serialize());
            }
        }

        public static void Rename(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length < 2) return;
            if (name.Length > 16) name = name.Substring(0, 16);
            Current.Name = name;
            Save();
        }

        /// <summary>Records a match for the local player and returns what it earned.</summary>
        public static MatchReward Record(MatchResult result, Team myTeam, bool ranked, int myTeamRating, int oppTeamRating)
        {
            var p = Current;
            var outcome = result.Winner == null ? MatchOutcome.Draw : result.Winner == myTeam ? MatchOutcome.Win : MatchOutcome.Loss;
            int xp0 = p.Xp, coins0 = p.Coins, level0 = p.Level;
            int goals = myTeam == Team.Blue ? result.ScoreBlue : result.ScoreRed;
            int delta = p.RecordMatch(outcome, ranked, myTeamRating, oppTeamRating, goals);
            Save();
            if (ranked) _ = OnlineServices.SubmitRatingAsync(p.Rating);
            return new MatchReward
            {
                Outcome = outcome,
                RatingDelta = delta,
                RatingAfter = p.Rating,
                XpGained = p.Xp - xp0,
                CoinsGained = p.Coins - coins0,
                LevelBefore = level0,
                LevelAfter = p.Level,
                NewItems = CosmeticCatalog.UnlockedBetween(level0, p.Level),
                Ranked = ranked,
            };
        }
    }
}
