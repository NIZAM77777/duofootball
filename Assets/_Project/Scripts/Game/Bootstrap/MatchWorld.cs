using MFR.Core;
using MFR.Core.Net;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>Everything visible in a match, built once for Practice or Online.</summary>
    public sealed class MatchWorld
    {
        public Transform Root;
        public FootballerView[] Footballers;
        public BallView Ball;
        public CrowdAnimator Crowd;
        public StadiumBuilder.Result Stadium;
        public GoalNet NetBlue, NetRed;
        public FxSpawner Fx;
        public MatchCamera Camera;

        public static MatchWorld Build(MatchConfig config, IMatchView view, Loadout[] looks)
        {
            var w = new MatchWorld();
            MatchEnvironment.Setup();
            w.Root = new GameObject("World").transform;
            var pitch = PitchBuilder.Build(config, w.Root);
            w.Stadium = StadiumBuilder.Build(config, w.Root);
            w.Crowd = w.Stadium.Crowd;
            w.NetBlue = pitch.transform.Find("Goal_Blue")?.GetComponent<GoalNet>();
            w.NetRed = pitch.transform.Find("Goal_Red")?.GetComponent<GoalNet>();
            w.Footballers = new FootballerView[Squad.MaxPlayers];
            for (int i = 0; i < w.Footballers.Length; i++)
            {
                var look = looks != null && i < looks.Length ? looks[i] : FootballerView.RandomLoadout(i * 11 + 3);
                w.Footballers[i] = FootballerView.Create(view, i, view.Sim.Players[i].Team, look, w.Root);
                if (!view.Sim.Players[i].Active) w.Footballers[i].gameObject.SetActive(false);
            }
            w.Ball = BallView.Create(view, w.Root);
            w.Fx = FxSpawner.Create(w.Root);
            w.Camera = MatchCamera.Create();
            // A close match camera that travels with the play in both directions, looks a little ahead of it and
            // eases back when the ball is far from your footballer. Bigger pitches get a slightly longer lens.
            float hl = config.PitchLength * 0.5f, hw = config.PitchWidth * 0.5f;
            w.Camera.Distance += Mathf.Max(0f, config.PitchWidth - 26f) * 0.25f;
            w.Camera.MaxFollowX = Mathf.Max(4f, hl - 7f); // far enough to bring the fans behind the goal into view
            w.Camera.MaxFollowZ = Mathf.Max(0f, hw - 7f);
            w.Camera.MaxFollowZNear = Mathf.Max(0f, hw - 4f);
            w.Camera.FollowFactor = 0.92f;
            w.Camera.LeadSeconds = 0.35f;
            w.Camera.WideBoost = 0.5f;
            return w;
        }

        public GoalNet NetOf(Team defending) => defending == Team.Blue ? NetBlue : NetRed;
    }

    /// <summary>Turns match events into sound, particles, camera moves and haptics (same for Practice and Online).</summary>
    public sealed class MatchFeedback
    {
        private readonly MatchWorld _w;
        private readonly IMatchView _view;
        private readonly System.Func<int, bool> _isLocalPlayer;
        private readonly System.Func<Team, bool> _isLocalTeam;

        public MatchFeedback(MatchWorld w, IMatchView view, System.Func<int, bool> isLocalPlayer, System.Func<Team, bool> isLocalTeam)
        {
            _w = w;
            _view = view;
            _isLocalPlayer = isLocalPlayer;
            _isLocalTeam = isLocalTeam;
        }

        public void Kick(int id, KickKind kind)
        {
            var sim = _view.Sim;
            _w.Footballers[id].PlayKick();
            var v = sim.Ball.Velocity;
            float power = Mathf.InverseLerp(sim.Config.PassSpeedMin, sim.Config.ShotSpeedMax, new System.Numerics.Vector2(v.X, v.Z).Length());
            _w.Fx.KickDust(_view.BallPosition, power);
            if (kind == KickKind.Shot)
            {
                AudioDirector.Instance?.PlayKick(power);
                if (_isLocalPlayer(id)) Haptics.Play(Haptics.Strength.Medium);
                if (power > 0.6f) _w.Camera.Shake(0.12f);
            }
            else
            {
                AudioDirector.Instance?.PlayPass();
                if (_isLocalPlayer(id)) Haptics.Play(Haptics.Strength.Light);
            }
        }

        public void TackleAttempt(int id) => _w.Footballers[id].PlayTackle();

        /// <summary>A sliding tackle: grass spray and the swish of studs.</summary>
        public void Slide(int id)
        {
            AudioDirector.Instance?.PlaySlide();
            _w.Fx.KickDust(_view.PlayerPosition(id), 0.6f);
            if (_isLocalPlayer(id)) Haptics.Play(Haptics.Strength.Light);
        }

        /// <summary>A skill move: a call-out, a flick sound and the crowd's "ooh".</summary>
        public void Skill(int id, PlayerAction move, HudController hud)
        {
            AudioDirector.Instance?.PlaySkill();
            _w.Crowd.Excite(0.45f);
            AudioDirector.Instance?.Excite(0.4f);
            if (_isLocalPlayer(id)) Haptics.Play(Haptics.Strength.Light);
            var team = _view.Sim.Players[id].Team;
            string name = move == PlayerAction.Rainbow ? "RAINBOW FLICK!" : move == PlayerAction.DoubleTouch ? "DOUBLE TOUCH!" : "DRAG-BACK!";
            hud?.ShowPop(name, Color.Lerp(Palette.TeamColor(team), Color.white, 0.45f), 1.1f);
        }

        /// <summary>A goalkeeper keeps one out.</summary>
        public void Save(int keeperId, HudController hud)
        {
            AudioDirector.Instance?.PlaySave();
            _w.Crowd.Excite(0.8f);
            _w.Camera.Shake(0.15f);
            var team = _view.Sim.Players[keeperId].Team;
            if (_isLocalTeam(team)) Haptics.Play(Haptics.Strength.Medium);
            hud?.ShowPop(_isLocalTeam(team) ? "WHAT A SAVE!" : "SAVED!", Palette.Gold, 1.3f);
        }

        public void Tackle(int tackler, int victim)
        {
            _w.Fx.TackleFlash(_view.PlayerPosition(victim));
            AudioDirector.Instance?.PlayTackle();
            if (_isLocalPlayer(tackler)) Haptics.Play(Haptics.Strength.Heavy);
            _w.Crowd.Excite(0.5f);
        }

        public void Post()
        {
            AudioDirector.Instance?.PlayPost();
            _w.Camera.Shake(0.45f);
            _w.Crowd.Excite(0.8f);
            AudioDirector.Instance?.Excite(0.7f);
        }

        public void Phase(MatchPhase phase)
        {
            if (phase == MatchPhase.Playing) AudioDirector.Instance?.PlayWhistle();
            if (phase == MatchPhase.Shootout) AudioDirector.Instance?.PlayWhistle();
        }

        /// <summary>The goal moment (no slow motion here: online the server's clock can't slow down).</summary>
        public void Goal(Team scorer, HudController hud)
        {
            var sim = _view.Sim;
            Team conceding = scorer.Other();
            var c = sim.Geometry.GoalCenter(conceding);
            var mouth = new Vector3(c.X, 0.2f, c.Y);
            _w.Fx.Confetti(mouth, Palette.TeamColor(scorer));
            _w.NetOf(conceding)?.Billow(1f);
            _w.Crowd.GoalWave(c.X > 0f);
            _w.Camera.Punch(1f);
            _w.Camera.Focus(mouth, 0.9f);
            AudioDirector.Instance?.PlayNet();
            AudioDirector.Instance?.PlayRoar();
            bool ours = _isLocalTeam(scorer);
            if (ours)
            {
                Haptics.Play(Haptics.Strength.Heavy);
                AudioDirector.Instance?.PlayGoalJingle();
            }
            hud?.ShowGoal(scorer, ours, sim.LastScorerId);
        }

        /// <summary>Crowd and sound swell as the ball nears a goal.</summary>
        public void Ambience()
        {
            var sim = _view.Sim;
            if (sim.Phase != MatchPhase.Playing) return;
            var b = sim.Ball.Position;
            float nearGoal = Mathf.InverseLerp(12f, 2f, sim.Geometry.HalfLength - Mathf.Abs(b.X));
            if (nearGoal > 0f)
            {
                _w.Crowd.Excite(nearGoal * 0.6f);
                AudioDirector.Instance?.Excite(nearGoal * 0.5f);
            }
        }
    }
}
