using System;
using System.Collections.Generic;
using System.Numerics;

namespace MFR.Core
{
    /// <summary>
    /// The playing area: boards around a 40×26 m pitch on the X/Z plane, open only at the goal mouths.
    /// Blue defends the −X goal, Red defends the +X goal.
    /// </summary>
    public sealed class PitchGeometry
    {
        private readonly MatchConfig _c;
        private readonly Vector2[] _posts;

        public float HalfLength { get; }
        public float HalfWidth { get; }
        public float HalfGoalWidth { get; }
        public float GoalHeight => _c.GoalHeight;
        public float GoalBackX => HalfLength + _c.GoalDepth;

        public IReadOnlyList<Vector2> PostCenters => _posts;

        public PitchGeometry(MatchConfig c)
        {
            _c = c ?? throw new ArgumentNullException(nameof(c));
            HalfLength = c.PitchLength * 0.5f;
            HalfWidth = c.PitchWidth * 0.5f;
            HalfGoalWidth = c.GoalWidth * 0.5f;
            _posts = new[]
            {
                new Vector2(-HalfLength, -HalfGoalWidth),
                new Vector2(-HalfLength, HalfGoalWidth),
                new Vector2(HalfLength, -HalfGoalWidth),
                new Vector2(HalfLength, HalfGoalWidth),
            };
        }

        /// <summary>Centre of the goal line of the goal that <paramref name="defending"/> defends.</summary>
        public Vector2 GoalCenter(Team defending) =>
            new Vector2(defending == Team.Blue ? -HalfLength : HalfLength, 0f);

        /// <summary>True when the whole ball is past a goal line, between the posts and under the bar.</summary>
        public bool IsInsideGoalMouth(Vector3 ballPos, out Team scoredAgainst)
        {
            scoredAgainst = ballPos.X < 0 ? Team.Blue : Team.Red;
            bool pastLine = Math.Abs(ballPos.X) - _c.BallRadius > HalfLength;
            return pastLine && Math.Abs(ballPos.Z) < HalfGoalWidth && ballPos.Y < _c.GoalHeight;
        }

        /// <summary>True when a point (ball centre) is inside the goal frame volume behind a goal line.</summary>
        public bool IsInsideGoalVolume(Vector3 p) =>
            Math.Abs(p.X) > HalfLength && Math.Abs(p.Z) < HalfGoalWidth && p.Y < _c.GoalHeight;
    }
}
