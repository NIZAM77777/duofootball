using System;

namespace MFR.Core
{
    public enum ShootoutStage : byte { Setup, Aim, Flight, Result }

    /// <summary>Rules that change how a match ends.</summary>
    public sealed class MatchOptions
    {
        /// <summary>Ranked: a draw goes to golden-goal extra time, then a penalty shootout.</summary>
        public bool ResolveDraws;
        /// <summary>Outfield footballers per side: 1-4 (2 = 2v2, the default).</summary>
        public int TeamSize = 2;
        /// <summary>Each side also fields a goalkeeper (slots 8 and 9). On in every real game.</summary>
        public bool Keepers;
    }

    /// <summary>
    /// Penalty shootout state: three kicks each, then sudden death. The kicker charges and aims a shot from the
    /// spot; the keeper picks a dive side (stick up/down) that is locked in when the ball is struck.
    /// </summary>
    public sealed class Shootout
    {
        public readonly int[] Goals = new int[2];
        public readonly int[] Kicks = new int[2];
        public Team KickingTeam = Team.Blue;
        public ShootoutStage Stage = ShootoutStage.Setup;
        public float StageTimer;
        public int KickerId, KeeperId;
        public bool LastScored;
        public int DiveSide;

        /// <summary>The winner once decided, else null.</summary>
        public Team? Decided(int regulationKicks)
        {
            int b = Goals[0], r = Goals[1];
            int kb = Kicks[0], kr = Kicks[1];
            if (kb <= regulationKicks && kr <= regulationKicks)
            {
                int remB = Math.Max(0, regulationKicks - kb), remR = Math.Max(0, regulationKicks - kr);
                if (b > r + remR) return Team.Blue;
                if (r > b + remB) return Team.Red;
                if (kb < regulationKicks || kr < regulationKicks) return null;
            }
            if (kb == kr && b != r) return b > r ? Team.Blue : Team.Red;
            return null;
        }

        /// <summary>Which footballer of a 2v2 team takes (or saves) the n-th kick: they alternate.</summary>
        public static int PlayerFor(Team team, int nth) => KickerFor(team, nth, 2);

        /// <summary>The n-th kick is taken by each outfielder in turn.</summary>
        public static int KickerFor(Team team, int nth, int teamSize) =>
            Squad.OutfieldId(team, nth % Squad.ClampTeamSize(teamSize));

        /// <summary>The goalkeeper faces every kick; without keepers the outfielders take turns in goal.</summary>
        public static int KeeperFor(Team team, int nth, int teamSize, bool keepers) =>
            keepers ? Squad.KeeperId(team) : KickerFor(team, nth, teamSize);
    }
}
