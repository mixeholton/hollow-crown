namespace HollowCrown.Sim.Economy
{
    /// <summary>
    /// Level-based match rules in one place so balance changes touch one file. Values are first-pass tuning
    /// (docs/BLUEPRINT.md §2.2), to be revisited after bot soak tests.
    /// </summary>
    public static class Progression
    {
        public const int MaxLevel = 18;

        /// <summary>Seconds a Claimant stays dead: 6 s at level 1, +2.5 s per level (48.5 s at 18).</summary>
        public static float RespawnSeconds(int level)
        {
            if (level < 1) level = 1;
            if (level > MaxLevel) level = MaxLevel;
            return 6f + 2.5f * (level - 1);
        }
    }
}
