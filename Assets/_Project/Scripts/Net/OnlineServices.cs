#if MFR_ONLINE
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MFR.Core.Net;
using Unity.Services.Authentication;
using Unity.Services.CloudSave;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace MFR.Net
{
    /// <summary>
    /// Unity Gaming Services: anonymous sign-in, Sessions with Relay (quick join and room codes over the internet),
    /// Cloud Save and a ranked Leaderboard. Everything fails soft: if the project isn't linked to a cloud project or
    /// there's no internet, Ready stays false and the game uses same-Wi-Fi play and the local profile.
    /// </summary>
    public static class OnlineServices
    {
        public const string LeaderboardId = "ranked_rating";
        public const string ModeProperty = "mode";

        public static bool Ready { get; private set; }
        public static string Error { get; private set; }
        public static string PlayerId => Ready ? AuthenticationService.Instance.PlayerId : null;
        private static Task<bool> _init;

        public static Task<bool> InitAsync()
        {
            if (_init == null || (_init.IsCompleted && !_init.Result)) _init = DoInit();
            return _init;
        }

        private static async Task<bool> DoInit()
        {
            try
            {
                if (string.IsNullOrEmpty(Application.cloudProjectId))
                {
                    Error = "This build isn't linked to Unity online services yet.";
                    return Ready = false;
                }
                if (UnityServices.State == ServicesInitializationState.Uninitialized)
                    await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                Error = null;
                return Ready = true;
            }
            catch (Exception e)
            {
                Error = e.Message;
                Debug.LogWarning("[MFR] Online services unavailable: " + e.Message);
                return Ready = false;
            }
        }

        private static SessionOptions Options(MatchMode mode, bool isPrivate) => new SessionOptions
        {
            MaxPlayers = Core.Squad.OutfieldSlots, // room for a full 4v4
            IsPrivate = isPrivate,
            SessionProperties = new Dictionary<string, SessionProperty>
            {
                { ModeProperty, new SessionProperty(mode.ToString(), VisibilityPropertyOptions.Public, PropertyIndex.String1) },
            },
        }.WithRelayNetwork();

        public static async Task<ISession> CreateAsync(MatchMode mode, bool isPrivate)
        {
            NgoNetwork.Ensure();
            return await MultiplayerService.Instance.CreateSessionAsync(Options(mode, isPrivate));
        }

        public static async Task<ISession> JoinByCodeAsync(string code)
        {
            NgoNetwork.Ensure();
            return await MultiplayerService.Instance.JoinSessionByCodeAsync(code);
        }

        /// <summary>Joins an open public room of this mode, or creates one if none is found.</summary>
        public static async Task<ISession> QuickJoinAsync(MatchMode mode)
        {
            NgoNetwork.Ensure();
            var quick = new QuickJoinOptions
            {
                Timeout = TimeSpan.FromSeconds(4),
                CreateSession = true,
                Filters = new List<FilterOption> { new FilterOption(FilterField.StringIndex1, mode.ToString(), FilterOperation.Equal) },
            };
            return await MultiplayerService.Instance.MatchmakeSessionAsync(quick, Options(mode, false));
        }

        public static async Task SaveAsync(string key, string value)
        {
            if (!Ready) return;
            try { await CloudSaveService.Instance.Data.Player.SaveAsync(new Dictionary<string, object> { { key, value } }); }
            catch (Exception e) { Debug.LogWarning("[MFR] Cloud save failed: " + e.Message); }
        }

        public static async Task<string> LoadAsync(string key)
        {
            if (!Ready) return null;
            try
            {
                var items = await CloudSaveService.Instance.Data.Player.LoadAsync(new HashSet<string> { key });
                return items.TryGetValue(key, out var item) ? item.Value.GetAs<string>() : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[MFR] Cloud load failed: " + e.Message);
                return null;
            }
        }

        public static async Task SubmitRatingAsync(int rating)
        {
            if (!Ready) return;
            try { await LeaderboardsService.Instance.AddPlayerScoreAsync(LeaderboardId, rating); }
            catch (Exception e) { Debug.LogWarning("[MFR] Leaderboard submit failed: " + e.Message); }
        }

        public struct LeaderRow
        {
            public int Rank;
            public string Name;
            public int Rating;
        }

        public static async Task<List<LeaderRow>> TopAsync(int count = 20)
        {
            var rows = new List<LeaderRow>();
            if (!Ready) return rows;
            try
            {
                var page = await LeaderboardsService.Instance.GetScoresAsync(LeaderboardId, new GetScoresOptions { Limit = count });
                foreach (var e in page.Results)
                    rows.Add(new LeaderRow { Rank = e.Rank + 1, Name = e.PlayerName, Rating = (int)e.Score });
            }
            catch (Exception e) { Debug.LogWarning("[MFR] Leaderboard read failed: " + e.Message); }
            return rows;
        }
    }
}
#else
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MFR.Net
{
    /// <summary>
    /// The web build ships without Unity's online-services packages (browsers play peer to peer, and the packages
    /// would add megabytes to the download): this stand-in always answers "not available".
    /// </summary>
    public static class OnlineServices
    {
        public static bool Ready => false;
        public static string Error => "Online services are not part of this build.";
        public static string PlayerId => null;

        public static Task<bool> InitAsync() => Task.FromResult(false);
        public static Task SaveAsync(string key, string value) => Task.CompletedTask;
        public static Task<string> LoadAsync(string key) => Task.FromResult<string>(null);
        public static Task SubmitRatingAsync(int rating) => Task.CompletedTask;

        public struct LeaderRow
        {
            public int Rank;
            public string Name;
            public int Rating;
        }

        public static Task<List<LeaderRow>> TopAsync(int count = 20) => Task.FromResult(new List<LeaderRow>());
    }
}
#endif
