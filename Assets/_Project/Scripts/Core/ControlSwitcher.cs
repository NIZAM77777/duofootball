using System.Numerics;

namespace MFR.Core
{
    /// <summary>
    /// Which footballer the local human controls (never the goalkeeper — a bot keeps goal). Our ball → the
    /// carrier. Otherwise the outfield teammate closest to the ball, after it has been closest for
    /// SwitchHysteresis seconds (no flicker). SWITCH jumps to the next-closest teammate to the ball and holds
    /// that choice for SwitchHold seconds.
    /// </summary>
    public sealed class ControlSwitcher
    {
        public int ControlledId { get; private set; }

        private float _holdTimer;
        private float _candidateTimer;
        private int _candidateId = -1;

        public ControlSwitcher(int initialId)
        {
            ControlledId = initialId;
        }

        private static bool Controllable(MatchSim m, int id, Team team)
        {
            var p = m.Players[id];
            return p.Active && !p.IsKeeper && p.Team == team;
        }

        public void Update(MatchSim m, Team humanTeam, bool switchPressed)
        {
            var c = m.Config;
            float dt = c.Dt;
            int first = Squad.OutfieldId(humanTeam, 0);
            if (!Controllable(m, ControlledId, humanTeam)) ControlledId = first;
            if (m.TeamSize <= 1) { ControlledId = first; return; } // 1v1: always the same footballer

            if (_holdTimer > 0f) _holdTimer -= dt;

            var owner = m.Possession.OwnerId;
            if (owner is int o && Controllable(m, o, humanTeam))
            {
                ControlledId = o;
                ResetCandidate();
                if (switchPressed) _holdTimer = 0f;
                return;
            }

            var ball = VecUtil.Flat(m.Ball.Position);
            if (switchPressed)
            {
                int next = Closest(m, humanTeam, ball, ControlledId);
                if (next >= 0) ControlledId = next;
                _holdTimer = c.SwitchHold;
                ResetCandidate();
                return;
            }

            if (_holdTimer > 0f) return;

            int closest = Closest(m, humanTeam, ball, -1);
            if (closest < 0 || closest == ControlledId)
            {
                ResetCandidate();
                return;
            }

            if (_candidateId != closest)
            {
                _candidateId = closest;
                _candidateTimer = 0f;
            }
            _candidateTimer += dt;
            if (_candidateTimer >= c.SwitchHysteresis - 1e-5f)
            {
                ControlledId = closest;
                ResetCandidate();
            }
        }

        /// <summary>The controllable teammate closest to <paramref name="ball"/>, skipping <paramref name="except"/>.</summary>
        private static int Closest(MatchSim m, Team team, Vector2 ball, int except)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int k = 0; k < m.TeamSize; k++)
            {
                int id = Squad.OutfieldId(team, k);
                if (id == except || !Controllable(m, id, team)) continue;
                float d = Vector2.DistanceSquared(m.Players[id].Pos, ball);
                if (d < bestD) { bestD = d; best = id; }
            }
            return best;
        }

        private void ResetCandidate()
        {
            _candidateId = -1;
            _candidateTimer = 0f;
        }
    }
}
