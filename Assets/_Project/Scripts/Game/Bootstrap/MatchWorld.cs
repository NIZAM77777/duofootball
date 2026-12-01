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
        public LinkBeamView[] Links;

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
            w.Footballers = new FootballerView[4];
            for (int i = 0; i < 4; i++)
                w.Footballers[i] = FootballerView.Create(view, i, view.Sim.Players[i].Team, looks[i], w.Root);
            w.Ball = BallView.Create(view, w.Root);
            // The DUO LINK beam only exists when that optional arcade rule is switched on.
            w.Links = config.LinkEnabled ? new[] { LinkBeamView.Create(view, Team.Blue, w.Root), LinkBeamView.Create(view, Team.Red, w.Root) } : null;
            for (int i = 0; i < 4; i++) if (!view.Sim.Players[i].Active) w.Footballers[i].gameObject.SetActive(false);
            w.Fx = FxSpawner.Create(w.Root);
            w.Camera = MatchCamera.Create();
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

        /// <summary>DUO LINK charged up a level.</summary>
        public void LinkCharge(Team team, int level, HudController hud)
        {
            AudioDirector.Instance?.PlayLinkCharge(level);
            if (_isLocalTeam(team)) Haptics.Play(level >= _view.Sim.Config.LinkMaxCharge ? Haptics.Strength.Medium : Haptics.Strength.Light);
            hud?.ShowLinkCharge(team, level, _isLocalTeam(team));
            if (level >= _view.Sim.Config.LinkMaxCharge) _w.Crowd.Excite(0.7f);
        }

        /// <summary>A pair's DUO LINK soaked up an opponent's ball.</summary>
        public void LinkAbsorb(Team team)
        {
            if (_w.Links != null) _w.Links[(int)team].Flash();
            AudioDirector.Instance?.PlayLinkAbsorb();
            _w.Fx.TackleFlash(_view.BallPosition - Vector3.up * 0.5f);
            _w.Crowd.Excite(0.5f);
        }

        /// <summary>DUO STRIKE: a goal at full charge — double points, double party.</summary>
        public void DuoStrike(Team team, HudController hud)
        {
            AudioDirector.Instance?.PlayDuoStrike();
            var c = _view.Sim.Geometry.GoalCenter(team.Other());
            var mouth = new Vector3(c.X, 0.4f, c.Y);
            _w.Fx.Confetti(mouth, Color.white);
            _w.Fx.Confetti(mouth + Vector3.up, Palette.Gold);
            _w.Camera.Shake(0.6f);
            hud?.ShowDuoStrike(team, _isLocalTeam(team));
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
            if (ours) Haptics.Play(Haptics.Strength.Heavy);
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
