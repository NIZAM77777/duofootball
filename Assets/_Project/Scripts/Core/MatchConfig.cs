namespace MFR.Core
{
    /// <summary>
    /// Every gameplay tunable. Values come from the design spec table; sim code reads only from here.
    /// Units: metres, seconds, m/s, m/s².
    /// </summary>
    public sealed class MatchConfig
    {
        // Pitch
        public float PitchLength = 40f;
        public float PitchWidth = 26f;
        public float GoalWidth = 6f;
        public float GoalHeight = 2.2f;
        public float GoalDepth = 1.5f;
        public float PostRadius = 0.1f;

        // Flow
        public float MatchSeconds = 180f;
        public float KickoffCountdown = 3f;
        public float CelebrationSeconds = 3f;
        public float KickoffDistance = 6f;
        public float KickoffSideOffset = 4f;
        public float KickoffTakerDistance = 1f;

        // Footballers
        public float RunSpeed = 6.5f;
        public float SprintSpeed = 9.5f;
        public float SprintStamina = 2.5f;
        public float StaminaRefill = 4f;
        public float StaminaDrain = 1f;
        public float SprintRecoverFraction = 0.3f;
        public float PlayerAccel = 40f;
        public float PlayerAccelWithBall = 32f;  // the ball at your feet: a little heavier to get going
        public float DribbleSpeedFactor = 0.95f;  // running with the ball is slower than running without it
        public float PlayerRadius = 0.4f;
        public float PlayerHeight = 1.8f;
        public float TurnRate = 720f;          // degrees per second
        public float TurnRateWithBall = 420f;
        public float TouchStride = 2.4f;       // metres run per dribble touch
        public float TouchBaseOffset = 0.45f;
        public float TouchReach = 0.6f;         // how far a touch pushes the ball ahead at running speed

        // Ball
        public float BallRadius = 0.22f;
        public float BallRollDecel = 3.2f;     // grass: a loose ball glides, then settles
        public float WallRestitution = 0.7f;
        public float GroundRestitution = 0.5f;
        public float BounceStopSpeed = 0.5f;
        public float NetRestitution = 0.1f;
        public float NetDrag = 6f;
        public float PlayerRestitution = 0.4f;
        public float Gravity = 9.81f;

        // Actions
        public float PassSpeedMin = 7f;
        public float PassSpeedMax = 20f;
        public float PassArriveSpeedMin = 6f;   // weighted passes: a short pass arrives softly...
        public float PassArriveSpeedMax = 10f;  // ...a long one still firm when it gets there
        public float PassNearDistance = 5f;
        public float PassFarDistance = 25f;
        public float PassLobSpeedY = 6.5f; // apex clears a footballer's head (PlayerHeight)
        public float PassLaneBlockDistance = 1f;
        public float PassReceiveReach = 1.3f;   // the intended receiver's first touch reaches a little further
        public float PassAssistSeconds = 2.5f;  // how long a pass stays "meant for" its receiver
        public float ShotSpeedMin = 15f;
        public float ShotSpeedMax = 28f;
        public float ShotChargeTime = 0.8f;
        public float ShotMaxLift = 4f;
        public float ShotPostMargin = 0.4f;
        public float KnockOnSpeed = 9f;
        public float CurlAccel = 7f;
        public float ShotErrorBase = 0.9f;       // metres on the goal line at 12 m
        public float ShotErrorPressure = 1.8f;
        public float ShotErrorBody = 2.0f;
        public float ShotPressureRadius = 2.5f;            // sideways bend of a curled shot, m/s²
        public float SpinDecayAir = 1.2f;
        public float SpinDecayGround = 3f;

        // Possession
        public float ControlRadius = 0.9f;
        public float DribbleOffset = 0.6f;
        public float KickLockout = 0.25f;
        public float PickupMaxHeight = 1.0f;
        public float PickupAwaySpeed = 2f;
        public float InterceptMaxSpeed = 22f;
        public float TackleReach = 1.6f;
        public float TackleCooldown = 1f;
        public float TackleStun = 0.4f;
        public float MissedTackleStun = 0.3f;
        public float GoalAreaDepth = 3f;
        public float GoalAreaWidth = 10f;
        public float KeeperReach = 1.3f;

        // Ranked draw resolution
        public float ExtraTimeSeconds = 60f;
        public int ShootoutKicks = 3;
        public float PenaltyDistance = 6f;
        public float KeeperDive = 1.5f;
        public float ShootoutSetupSeconds = 1.2f;
        public float ShootoutAimSeconds = 4f;
        public float ShootoutFlightSeconds = 2.5f;
        public float ShootoutResultSeconds = 1.5f;

        // Goalkeepers
        public float KeeperSpeed = 6.2f;
        public float KeeperCatchReach = 1.45f;    // a keeper's hands and dive, around their body
        public float KeeperBoxDepth = 5.5f;       // how far off the line a keeper may come
        public float KeeperBoxHalfWidth = 6.5f;
        public float KeeperHoldMax = 3f;
        public float KeeperEasyCatchSpeed = 9f;    // shots faster than this shrink the catch reach (parries)          // seconds a keeper may hold the ball before releasing it

        // Sliding tackle
        public float SlideSpeed = 10.5f;
        public float SlideSeconds = 0.5f;
        public float SlideDecel = 14f;
        public float SlideFootReach = 0.95f;      // from the slider's foot (just ahead of the body) to the ball
        public float SlideRecovery = 0.4f;        // on the ground after a slide, getting up
        public float SlidePokeSpeed = 7.5f;       // the ball squirts away along the slide
        public float SlideTripStun = 0.55f;
        public float SlideCooldown = 1.1f;

        // Skill moves (with the ball)
        public float SkillCooldown = 1.2f;
        public float RainbowForward = 5.6f;       // m/s along the run: lands about 3.5 m ahead
        public float RainbowUp = 6.2f;            // m/s: clears a defender's head
        public float DoubleTouchShift = 1.6f;     // metres sideways in one quick touch
        public float DoubleTouchSeconds = 0.22f;
        public float EvadeSeconds = 0.4f;         // tackles miss during a double touch or drag-back
        public float DragBackSeconds = 0.25f;

        // Control switching
        public float SwitchHysteresis = 0.4f;
        public float SwitchHold = 1.5f;

        // Simulation
        public float Dt = 0.02f;

        public static MatchConfig Default => new MatchConfig();

        /// <summary>
        /// The pitch for a game format: bigger squads get more room (2v2 keeps the original 40x26 m), and games with
        /// goalkeepers get a slightly bigger goal so there is something to aim at past the keeper.
        /// </summary>
        public static MatchConfig ForFormat(int teamSize, bool keepers)
        {
            var c = new MatchConfig();
            switch (Squad.ClampTeamSize(teamSize))
            {
                case 3: c.PitchLength = 48f; c.PitchWidth = 31f; break;
                case 4: c.PitchLength = 56f; c.PitchWidth = 36f; break;
            }
            if (keepers)
            {
                c.GoalWidth = 7f;
                c.GoalHeight = 2.4f;
            }
            return c;
        }

        public MatchConfig Clone() => (MatchConfig)MemberwiseClone();
    }
}
