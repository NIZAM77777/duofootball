using MFR.Core;
using UnityEngine;

namespace MFR.Game
{
    /// <summary>
    /// DUO LINK beam: a glowing band of energy between two teammates. Faint when the link is idle, thicker and
    /// brighter with each charge, crackling at full charge, and it flashes when it absorbs an opponent's ball.
    /// Hidden when the teammates are too close or too far apart for a link.
    /// </summary>
    public sealed class LinkBeamView : MonoBehaviour
    {
        public Team Team { get; private set; }
        private IMatchView _view;
        private LineRenderer _line, _core;
        private float _flash, _pulse;
        private int _lastCharge;
        private const int Segments = 16;
        private const float Height = 0.95f;

        public static LinkBeamView Create(IMatchView view, Team team, Transform parent)
        {
            var go = new GameObject("DuoLink_" + team);
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<LinkBeamView>();
            v._view = view;
            v.Team = team;
            v._line = v.MakeLine("Glow");
            v._core = v.MakeLine("Core");
            return v;
        }

        private LineRenderer MakeLine(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = Segments;
            lr.useWorldSpace = true;
            lr.textureMode = LineTextureMode.Stretch;
            lr.alignment = LineAlignment.View;
            lr.numCapVertices = 4;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var mat = new Material(Mat.Particles(true)) { name = "LinkBeam" };
            mat.mainTexture = Textures.BeamTexture();
            lr.sharedMaterial = mat;
            return lr;
        }

        /// <summary>The link soaked up an opponent's ball.</summary>
        public void Flash() => _flash = 1f;

        private void LateUpdate()
        {
            var sim = _view?.Sim;
            if (sim == null) return;
            bool show = sim.Phase == MatchPhase.Playing || sim.Phase == MatchPhase.Countdown;
            bool active = show && sim.Links.IsActive(Team, sim);
            _line.enabled = _core.enabled = active;
            if (!active) return;

            int charge = sim.Links.Charge(Team);
            if (charge > _lastCharge) _pulse = 1f;
            _lastCharge = charge;
            float dt = Time.deltaTime;
            _flash = Mathf.MoveTowards(_flash, 0f, dt * 3f);
            _pulse = Mathf.MoveTowards(_pulse, 0f, dt * 2f);

            int first = Team == Team.Blue ? 0 : 2;
            var a = _view.PlayerPosition(first) + Vector3.up * Height;
            var b = _view.PlayerPosition(first + 1) + Vector3.up * Height;
            float max = sim.Config.LinkMaxCharge;
            float level = charge / max;
            float t = Time.time;
            for (int i = 0; i < Segments; i++)
            {
                float u = i / (float)(Segments - 1);
                var p = Vector3.Lerp(a, b, u);
                // A gentle sag and a living wobble; it crackles at full charge.
                float sag = Mathf.Sin(u * Mathf.PI) * (0.25f - 0.15f * level);
                float wobble = Mathf.Sin(u * 9f + t * (4f + 6f * level)) * 0.05f * (0.4f + level);
                float crackle = charge >= max ? (Mathf.PerlinNoise(u * 12f, t * 14f) - 0.5f) * 0.25f : 0f;
                p.y -= sag;
                p.y += wobble + crackle;
                _line.SetPosition(i, p);
                _core.SetPosition(i, p);
            }

            Color team = Palette.TeamColor(Team);
            float breathe = 0.85f + 0.15f * Mathf.Sin(t * 5f);
            Color glow = Color.Lerp(team, Color.white, 0.15f + 0.4f * _flash);
            glow.a = (0.22f + 0.45f * level + 0.5f * _pulse + 0.6f * _flash) * breathe;
            Color core = Color.Lerp(team, Color.white, 0.6f + 0.4f * _flash);
            core.a = Mathf.Clamp01(0.25f + 0.6f * level + _flash + _pulse);
            _line.startColor = _line.endColor = glow;
            _core.startColor = _core.endColor = core;
            float w = 0.28f + 0.35f * level + 0.4f * _pulse + 0.5f * _flash;
            _line.widthMultiplier = w;
            _core.widthMultiplier = w * 0.3f;
        }
    }
}
