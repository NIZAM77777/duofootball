namespace MFR.Core
{
    /// <summary>How sharp a practice bot is.</summary>
    public sealed class DifficultyProfile
    {
        /// <summary>Seconds between re-reading the situation, and before acting on a newly won ball.</summary>
        public float ReactionDelay;
        /// <summary>Fraction of full running/sprinting speed.</summary>
        public float SpeedFactor;
        /// <summary>Max sideways aim error on the goal line, metres.</summary>
        public float AimError;
        /// <summary>Chance per second of attempting a tackle when in reach of the carrier.</summary>
        public float TackleChancePerSec;
        /// <summary>Chance per second of a skill move when a defender closes in on the ball carrier.</summary>
        public float SkillChancePerSec;
        /// <summary>Chance per second of going to ground in a slide when chasing a carrier just out of reach.</summary>
        public float SlideChancePerSec;

        public static DifficultyProfile For(Difficulty d)
        {
            switch (d)
            {
                case Difficulty.Easy:
                    return new DifficultyProfile { ReactionDelay = 0.45f, SpeedFactor = 0.8f, AimError = 2.0f, TackleChancePerSec = 0.5f, SkillChancePerSec = 0.4f, SlideChancePerSec = 0.3f };
                case Difficulty.Hard:
                    return new DifficultyProfile { ReactionDelay = 0.07f, SpeedFactor = 1.0f, AimError = 0.3f, TackleChancePerSec = 3.0f, SkillChancePerSec = 2.0f, SlideChancePerSec = 1.4f };
                default:
                    return new DifficultyProfile { ReactionDelay = 0.25f, SpeedFactor = 0.92f, AimError = 1.0f, TackleChancePerSec = 1.2f, SkillChancePerSec = 1.0f, SlideChancePerSec = 0.7f };
            }
        }
    }
}
