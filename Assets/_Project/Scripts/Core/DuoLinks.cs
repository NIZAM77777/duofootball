using System;
using System.Numerics;

namespace MFR.Core
{
    /// <summary>
    /// DUO LINK — the game's signature rule. The two teammates are joined by an energy link (shown as a beam)
    /// whenever they are between LinkMinDistance and LinkMaxDistance apart.
    ///
    ///  • Charge it: every completed pass between teammates adds a charge; firing the ball THROUGH your own link
    ///    ("threading") adds a charge and launches the ball on faster.
    ///  • Defend with it: an opponent's ball that crosses your link is absorbed and slowed — position as a pair to
    ///    build a wall. Lobs fly over it.
    ///  • Spend it: charge makes your shots faster; a goal scored at full charge is a DUO STRIKE and counts double.
    ///  • Lose it: each time the opponents win the ball it drops a level; it resets after a goal, and fades if you
    ///    stop building it for a while.
    /// </summary>
    public sealed class DuoLinks
    {
        private readonly int[] _charge = new int[2];
        private readonly float[] _life = new float[2];
        private readonly float[] _cooldown = new float[2];

        public int Charge(Team t) => _charge[(int)t];
        public float Life(Team t) => _life[(int)t];

        public void SetCharge(Team t, int charge, float life = -1f)
        {
            _charge[(int)t] = Math.Max(0, charge);
            _life[(int)t] = life >= 0f ? life : (charge > 0 ? float.MaxValue / 4f : 0f);
        }

        internal void Restore(int blue, int red)
        {
            _charge[0] = blue;
            _charge[1] = red;
        }

        public void Clear()
        {
            for (int i = 0; i < 2; i++) { _charge[i] = 0; _life[i] = 0f; _cooldown[i] = 0f; }
        }

        public static void Endpoints(Team t, MatchSim m, out Vector2 a, out Vector2 b)
        {
            int first = t == Team.Blue ? 0 : 2;
            a = m.Players[first].Pos;
            b = m.Players[first + 1].Pos;
        }

        public bool IsActive(Team t, MatchSim m)
        {
            if (!m.Config.LinkEnabled || m.TeamSize < 2) return false;
            Endpoints(t, m, out var a, out var b);
            float d = Vector2.Distance(a, b);
            return d >= m.Config.LinkMinDistance && d <= m.Config.LinkMaxDistance;
        }

        /// <summary>Adds one charge (capped). Returns true if it went up.</summary>
        internal bool Add(Team t, MatchConfig c)
        {
            int i = (int)t;
            if (_cooldown[i] > 0f) return false;
            _cooldown[i] = c.LinkChargeCooldown;
            _life[i] = c.LinkChargeLife;
            if (_charge[i] >= c.LinkMaxCharge) return false;
            _charge[i]++;
            return true;
        }

        internal void Tick(float dt)
        {
            for (int i = 0; i < 2; i++)
            {
                _cooldown[i] = Math.Max(0f, _cooldown[i] - dt);
                if (_charge[i] == 0) continue;
                _life[i] -= dt;
                if (_life[i] <= 0f) { _charge[i] = 0; _life[i] = 0f; }
            }
        }

        internal void Weaken(Team t)
        {
            int i = (int)t;
            _charge[i] = Math.Max(0, _charge[i] - 1);
            if (_charge[i] == 0) _life[i] = 0f;
        }

        internal void Break(Team t)
        {
            _charge[(int)t] = 0;
            _life[(int)t] = 0f;
        }

        /// <summary>True when the moves p→q and the segment a–b cross.</summary>
        public static bool Crosses(Vector2 p, Vector2 q, Vector2 a, Vector2 b)
        {
            float d1 = Cross(b - a, p - a), d2 = Cross(b - a, q - a);
            float d3 = Cross(q - p, a - p), d4 = Cross(q - p, b - p);
            return ((d1 > 0f && d2 < 0f) || (d1 < 0f && d2 > 0f)) && ((d3 > 0f && d4 < 0f) || (d3 < 0f && d4 > 0f));
        }

        private static float Cross(Vector2 u, Vector2 v) => u.X * v.Y - u.Y * v.X;
    }
}
