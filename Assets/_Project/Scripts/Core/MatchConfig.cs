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
        public float PlayerRadius = 0.4f;
        public float PlayerHeight = 1.8f;
        public float TurnRate = 720f;          // degrees per second
        public float TurnRateWithBall = 420f;
        public float TouchStride = 2.4f;       // metres run per dribble touch
        public float TouchBaseOffset = 0.45f;
        public float TouchReach = 0.6f;         // how far a touch pushes the ball ahead at running speed

        // Ball
        public float BallRadius = 0.22f;
        public float BallRollDecel = 4f;
        public float WallRestitution = 0.7f;
        public float GroundRestitution = 0.5f;
        public float BounceStopSpeed = 0.5f;
        public float NetRestitution = 0.1f;
        public float NetDrag = 6f;
        public float PlayerRestitution = 0.4f;
        public float Gravity = 9.81f;

        // Actions
        public float PassSpeedMin = 14f;
        public float PassSpeedMax = 20f;
        public float PassNearDistance = 5f;
        public float PassFarDistance = 25f;
        public float PassLobSpeedY = 6.5f; // apex clears a footballer's head (PlayerHeight)
        public float PassLaneBlockDistance = 1f;
        public float ShotSpeedMin = 16f;
        public float ShotSpeedMax = 30f;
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

        // DUO LINK (optional arcade rule; off for the realistic default game)
        public bool LinkEnabled = false;
        public float LinkMinDistance = 3f;
        public float LinkMaxDistance = 14f;
        public int LinkMaxCharge = 3;
        public float LinkChargeLife = 14f;
        public float LinkChargeCooldown = 0.3f;
        public float LinkAbsorb = 0.35f;
        public float LinkThreadBoost = 1.3f;
        public float LinkShotBonus = 0.1f;
        public float LinkMaxBallHeight = 1.6f;

        // Control switching
        public float SwitchHysteresis = 0.4f;
        public float SwitchHold = 1.5f;

        // Simulation
        public float Dt = 0.02f;

        public static MatchConfig Default => new MatchConfig();

        public MatchConfig Clone() => (MatchConfig)MemberwiseClone();
    }
}
