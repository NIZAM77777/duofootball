using System.Collections;
using MFR.Core;
using MFR.Core.Net;
using MFR.Core.Progress;
using MFR.Net;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// An online match as one player sees it: everyone else drawn from interpolated server snapshots, your own
    /// footballer predicted locally so the controls feel instant, and the server's word always winning.
    /// </summary>
    public sealed class OnlineMatchController : MonoBehaviour, IMatchView
    {
        public static OnlineMatchController Current { get; private set; }

        public MatchSim Sim => _client?.Sim;
        public HudController Hud { get; private set; }
        public ResultsScreen Results { get; private set; }
        public int MySlot => _client != null ? _client.MySlot : 0;

        private OnlineSession _session;
        private ClientSession _client;
        private MatchWorld _world;
        private MatchFeedback _feedback;
        private PauseMenu _menu;
        private Vector3 _myDisplay;
        /// <summary>The match (by seed) already written to the profile, so a reconnect can't count it twice.</summary>
        private static int? _recordedMatch;

        private void Awake()
        {
            Current = this;
            _session = OnlineSession.Instance;
            _client = _session != null ? _session.Client : null;
            if (_client == null || _client.Sim == null)
            {
                SceneFlow.ToMenu();
                enabled = false;
                return;
            }
            GameSettings.ApplyGraphics();
            AudioDirector.Ensure().StartMatchAmbience();

            var looks = new Loadout[Squad.MaxPlayers];
            var lobby = _client.LobbyState;
            for (int i = 0; i < looks.Length; i++)
                looks[i] = lobby != null && i < lobby.Slots.Length && lobby.Slots[i].Occupied ? lobby.Slots[i].Loadout : FootballerView.RandomLoadout(Sim.Seed + i * 7);
            _world = MatchWorld.Build(Sim.Config, this, looks);
            _world.Camera.Target = () => Vector3.Lerp(PlayerPosition(MySlot), BallPosition, 0.5f);
            _world.Camera.Spread = () => PracticeMatchController.FlatDistance(PlayerPosition(MySlot), BallPosition);
            _world.Camera.Snap();
            _myDisplay = PlayerPosition(MySlot);

            Hud = gameObject.AddComponent<HudController>();
            Hud.Runner = this;
            Hud.ControlledId = () => MySlot;
            Hud.WorldScore = _world.Stadium.ScoreboardText;
            Hud.WorldClock = _world.Stadium.ScoreboardClock;
            Hud.Build();
            Hud.HideSwitch();

            _menu = gameObject.AddComponent<PauseMenu>();
            _menu.Online = true;
            _menu.Hud = Hud;
            _menu.OnLeave = Leave;
            _menu.Build();
            Hud.OnPause = _menu.Open;

            Results = gameObject.AddComponent<ResultsScreen>();
            Results.OnLeave = Leave;
            Results.OnBackToLobby = () => _session.BackToLobby();

            Team myTeam = Lobby.TeamOfSlot(MySlot);
            _feedback = new MatchFeedback(_world, this, id => id == MySlot, t => t == myTeam);

            _client.SimEventReceived += OnSimEvent;
            _client.GoalSeen += OnGoal;
            Sim.PhaseChanged += _feedback.Phase;
            Sim.FullTime += OnFullTime;
            _session.ReturnedToLobby += OnReturnedToLobby;
            _session.Ended += OnEnded;
            _session.MatchStarted += OnRestarted;

            CrazyGames.Init();
            CrazyGames.GameplayStart();
            // Rejoined after the final whistle: show the result now.
            if (Sim.Result != null) OnFullTime(Sim.Result);
        }

        private void OnDestroy()
        {
            CrazyGames.GameplayStop();
            if (Current == this) Current = null;
            if (_client != null)
            {
                _client.SimEventReceived -= OnSimEvent;
                _client.GoalSeen -= OnGoal;
            }
            if (_session != null)
            {
                _session.ReturnedToLobby -= OnReturnedToLobby;
                _session.Ended -= OnEnded;
                _session.MatchStarted -= OnRestarted;
            }
        }

        // ---------------------------------------------------------------- IMatchView

        public Vector3 PlayerPosition(int index)
        {
            if (_client == null) return Vector3.zero;
            if (index == MySlot && _client.PredictedPlayer != null && Sim.Phase == MatchPhase.Playing)
                return _myDisplay;
            var p = _client.InterpolatedPlayer(index);
            return new Vector3(p.X, 0f, p.Y);
        }

        public Vector3 BallPosition
        {
            get
            {
                if (_client == null) return Vector3.zero;
                // Carrying the ball: keep it glued to your predicted feet.
                if (Sim.Possession.OwnerId == MySlot && _client.PredictedPlayer != null && Sim.Phase == MatchPhase.Playing)
                {
                    var pp = _client.PredictedPlayer;
                    var at = pp.Pos + pp.Facing * Sim.Config.DribbleOffset;
                    return new Vector3(at.X, Sim.Config.BallRadius, at.Y);
                }
                var b = _client.InterpolatedBall();
                return new Vector3(b.X, b.Y, b.Z);
            }
        }

        // ---------------------------------------------------------------- frame

        private void Update()
        {
            if (_client == null || Sim == null) return;
            var input = Hud.Input != null && !_menu.IsOpen ? Hud.Input.Read() : default;
            input.SwitchPressed = false;
            _client.SetInput(input);

            // Smooth corrections to the predicted footballer instead of snapping.
            if (_client.PredictedPlayer != null)
            {
                var pp = _client.PredictedPlayer.Pos;
                var target = new Vector3(pp.X, 0f, pp.Y);
                if ((target - _myDisplay).sqrMagnitude > 4f) _myDisplay = target;
                else _myDisplay = Vector3.Lerp(_myDisplay, target, 1f - Mathf.Exp(-25f * Time.unscaledDeltaTime));
            }

            bool connected = _client.Link.IsConnected;
            Hud.Status = !connected ? _session.Status : (_session.IsHost ? "HOST" : "");
        }

        private void LateUpdate()
        {
            if (_world == null) return;
            for (int i = 0; i < _world.Footballers.Length; i++) _world.Footballers[i].Controlled = i == MySlot;
            _feedback.Ambience();
        }

        // ---------------------------------------------------------------- events

        private void OnSimEvent(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Kick: _feedback.Kick(e.A, (KickKind)e.B); break;
                case SimEventType.TackleAttempt: _feedback.TackleAttempt(e.A); break;
                case SimEventType.Tackle: _feedback.Tackle(e.A, e.B); break;
                case SimEventType.Post: _feedback.Post(); break;
                case SimEventType.Slide: _feedback.Slide(e.A); break;
                case SimEventType.Skill: _feedback.Skill(e.A, (PlayerAction)e.B, Hud); break;
                case SimEventType.Save: _feedback.Save(e.A, Hud); break;
            }
        }

        private void OnGoal(Team scorer) => _feedback.Goal(scorer, Hud);

        private void OnFullTime(MatchResult result)
        {
            AudioDirector.Instance?.PlayFullTime();
            CrazyGames.GameplayStop();
            Team myTeam = Lobby.TeamOfSlot(MySlot);
            if (result.Winner == myTeam) CrazyGames.HappyTime();
            MatchReward reward = null;
            if (_recordedMatch != Sim.Seed)
            {
                _recordedMatch = Sim.Seed;
                // Ranked only counts against at least one human opponent (no rating farming against bots).
                bool ranked = _client.Mode == MatchMode.Ranked && HumansOn(myTeam.Other()) > 0;
                TeamRatings(myTeam, out int mine, out int theirs);
                reward = ProfileStore.Record(result, myTeam, ranked, mine, theirs);
                _session.Rating = ProfileStore.Current.Rating;
            }
            StartCoroutine(ShowResultsSoon(result, myTeam, reward));
        }

        private int HumansOn(Team team)
        {
            var lobby = _client.LobbyState;
            int n = 0;
            if (lobby == null) return 0;
            for (int i = 0; i < lobby.Slots.Length; i++) if (lobby.Slots[i].Occupied && Lobby.TeamOfSlot(i) == team) n++;
            return n;
        }

        /// <summary>Average ratings of each side's humans (bots count as the starting rating).</summary>
        private void TeamRatings(Team mine, out int myTeam, out int theirTeam)
        {
            int[] sum = new int[2], n = new int[2];
            var lobby = _client.LobbyState;
            for (int i = 0; i < Squad.OutfieldSlots; i++)
            {
                if (Squad.OutfieldIndex(i) >= Sim.TeamSize) continue; // not in this format
                int t = (int)Lobby.TeamOfSlot(i);
                sum[t] += lobby != null && lobby.Slots[i].Occupied ? lobby.Slots[i].Rating : Rating.Start;
                n[t]++;
            }
            myTeam = sum[(int)mine] / n[(int)mine];
            theirTeam = sum[1 - (int)mine] / n[1 - (int)mine];
        }

        private IEnumerator ShowResultsSoon(MatchResult result, Team myTeam, MatchReward reward)
        {
            Hud.SetControlsVisible(false);
            Hud.Input?.ResetState();
            yield return new WaitForSecondsRealtime(1.6f);
            Results.Show(result, myTeam, reward, _session.IsHost ? ResultsScreen.Buttons.OnlineHost : ResultsScreen.Buttons.OnlineClient);
        }

        private void OnReturnedToLobby() => SceneFlow.ToMenu();

        private void OnRestarted(MatchSim sim) => SceneFlow.ToOnlineMatch();

        private void OnEnded(string reason)
        {
            MainMenu.PendingMessage = string.IsNullOrEmpty(reason) ? null : reason;
            SceneFlow.ToMenu();
        }

        private void Leave()
        {
            _session.Leave();
        }
    }
}
