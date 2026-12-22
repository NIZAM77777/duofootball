namespace MFR.Core
{
    /// <summary>
    /// The ten footballer slots of a match and how they map to teams. Outfield slots 0-7 alternate in pairs
    /// (0,1 Blue; 2,3 Red; 4,5 Blue; 6,7 Red) so the first two of each side keep the ids they had in the
    /// original 2v2 layout. Slots 8 and 9 are the Blue and Red goalkeepers.
    /// </summary>
    public static class Squad
    {
        public const int MaxPlayers = 10;
        public const int OutfieldSlots = 8;
        public const int MaxOutfieldPerTeam = 4;
        public const int BlueKeeper = 8, RedKeeper = 9;

        public static bool IsKeeperSlot(int id) => id >= OutfieldSlots;

        public static Team TeamOf(int id) =>
            id == BlueKeeper ? Team.Blue : id == RedKeeper ? Team.Red : (id % 4 < 2 ? Team.Blue : Team.Red);

        /// <summary>0-based position of an outfield slot within its team (0..3); keepers return -1.</summary>
        public static int OutfieldIndex(int id) => IsKeeperSlot(id) ? -1 : (id / 4) * 2 + id % 2;

        /// <summary>The slot id of a team's k-th outfield footballer (k = 0..3).</summary>
        public static int OutfieldId(Team team, int k) => (k / 2) * 4 + (team == Team.Red ? 2 : 0) + k % 2;

        public static int KeeperId(Team team) => team == Team.Blue ? BlueKeeper : RedKeeper;

        public static int ClampTeamSize(int size) => size < 1 ? 1 : size > MaxOutfieldPerTeam ? MaxOutfieldPerTeam : size;
    }
}
