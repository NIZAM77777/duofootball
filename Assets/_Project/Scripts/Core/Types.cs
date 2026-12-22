using System.Numerics;

namespace MFR.Core
{
    public enum Team { Blue, Red }

    public enum MatchPhase { Countdown, Playing, GoalScored, FullTime, Shootout }

    public enum Difficulty { Easy, Normal, Hard }

    public static class TeamExt
    {
        public static Team Other(this Team t) => t == Team.Blue ? Team.Red : Team.Blue;

        /// <summary>+1 when the team attacks toward +X (Blue), −1 otherwise.</summary>
        public static float AttackSign(this Team t) => t == Team.Blue ? 1f : -1f;
    }

    /// <summary>One tick of intent for one footballer. Humans, bots and the network all produce this.</summary>
    public struct PlayerInput
    {
        private Vector2 _move;

        /// <summary>Stick direction on the pitch plane (X = length, Y = pitch Z). Clamped to unit length.</summary>
        public Vector2 Move
        {
            get => _move;
            set
            {
                float len = value.Length();
                _move = len > 1f ? value / len : value;
            }
        }

        public bool Sprint;
        public bool PassPressed;
        public bool ShootHeld;
        public bool TacklePressed;
        public bool SwitchPressed;
        /// <summary>Skill move: rainbow flick (stick forward or none), double touch (sideways), drag-back (back).</summary>
        public bool SkillPressed;

        /// <summary>Extra sideways aim error in metres on the goal line (bots only; humans leave 0).</summary>
        public float AimOffset;
    }

    /// <summary>A circle on the pitch plane that the ball collides with.</summary>
    public struct CircleBody
    {
        public Vector2 Pos;
        public float Radius;
        public int Id;

        public CircleBody(Vector2 pos, float radius, int id)
        {
            Pos = pos;
            Radius = radius;
            Id = id;
        }
    }

    public static class VecUtil
    {
        public static Vector2 Flat(Vector3 v) => new Vector2(v.X, v.Z);

        public static Vector2 SafeNormalize(Vector2 v, Vector2 fallback)
        {
            float len = v.Length();
            return len > 1e-6f ? v / len : fallback;
        }

        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);

        public static float Clamp01(float v) => Clamp(v, 0f, 1f);

        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);

        public static Vector2 MoveTowards(Vector2 current, Vector2 target, float maxDelta)
        {
            Vector2 d = target - current;
            float len = d.Length();
            if (len <= maxDelta || len < 1e-6f) return target;
            return current + d / len * maxDelta;
        }

        /// <summary>Distance from point p to segment ab.</summary>
        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq < 1e-8f) return Vector2.Distance(p, a);
            float t = Clamp01(Vector2.Dot(p - a, ab) / lenSq);
            return Vector2.Distance(p, a + ab * t);
        }
    }
}
