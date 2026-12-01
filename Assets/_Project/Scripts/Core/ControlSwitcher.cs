using System.Numerics;

namespace MFR.Core
{
    /// <summary>
    /// Which footballer the local human controls. Our ball → the carrier. Otherwise the teammate closest to the
    /// ball, after it has been closest for SwitchHysteresis seconds (no flicker). SWITCH forces the other teammate
    /// and holds that choice for SwitchHold seconds.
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

        public void Update(MatchSim m, Team humanTeam, bool switchPressed)
        {
            var c = m.Config;
            float dt = c.Dt;
            int a = humanTeam == Team.Blue ? 0 : 2;
            int b = a + 1;
            if (ControlledId != a && ControlledId != b) ControlledId = a;
            if (!m.Players[b].Active) { ControlledId = a; return; } // 1v1: always the same footballer
            int other = ControlledId == a ? b : a;

            if (_holdTimer > 0f) _holdTimer -= dt;

            var owner = m.Possession.OwnerId;
            if (owner == a || owner == b)
            {
                ControlledId = owner.Value;
                ResetCandidate();
                if (switchPressed) _holdTimer = 0f;
                return;
            }

            if (switchPressed)
            {
                ControlledId = other;
                _holdTimer = c.SwitchHold;
                ResetCandidate();
                return;
            }

            if (_holdTimer > 0f) return;

            var ball = VecUtil.Flat(m.Ball.Position);
            float da = Vector2.DistanceSquared(m.Players[a].Pos, ball);
            float db = Vector2.DistanceSquared(m.Players[b].Pos, ball);
            int closest = da <= db ? a : b;

            if (closest == ControlledId)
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

        private void ResetCandidate()
        {
            _candidateId = -1;
            _candidateTimer = 0f;
        }
    }
}
