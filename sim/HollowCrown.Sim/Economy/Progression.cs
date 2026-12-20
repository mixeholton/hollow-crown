namespace HollowCrown.Sim.Economy
{
    /// <summary>
    /// Level-based match rules in one place so balance changes touch one file. Values are first-pass tuning
    /// (docs/BLUEPRINT.md §2.2), to be revisited after bot soak tests.
    /// </summary>
    public static class Progression
    {
        public const int MaxLevel = 18;

        /// <summary>Radius around a dying unit inside which the killer's Claimants share its experience.</summary>
        public const float ExperienceShareRange = 14f;

        /// <summary>Levels at which the ultimate (slot 3) may gain its first, second and third rank.</summary>
        public static readonly int[] UltimateLevels = { 6, 11, 16 };

        /// <summary>Seconds a Claimant stays dead: 6 s at level 1, +2.5 s per level (48.5 s at 18).</summary>
        public static float RespawnSeconds(int level)
        {
            level = Clamp(level);
            return 6f + 2.5f * (level - 1);
        }

        /// <summary>Experience to go from <paramref name="level"/> to the next: 280 at level 1, +100 per level.</summary>
        public static float ExperienceForNextLevel(int level) => 180f + 100f * Clamp(level);

        /// <summary>Total experience needed to reach <paramref name="level"/> (0 for level 1; 18,360 for 18).</summary>
        public static float TotalExperienceFor(int level)
        {
            level = Clamp(level);
            float total = 0f;
            for (int l = 1; l < level; l++) total += ExperienceForNextLevel(l);
            return total;
        }

        /// <summary>The level a total amount of experience gives, capped at <see cref="MaxLevel"/>.</summary>
        public static int LevelFor(float experience)
        {
            int level = 1;
            while (level < MaxLevel && experience >= TotalExperienceFor(level + 1)) level++;
            return level;
        }

        /// <summary>Highest rank an ability slot may have at a level. Basic abilities: half the level, rounded up.</summary>
        public static int MaxRankAt(int slot, int level)
        {
            if (slot == Units.AbilitySlots.Ultimate)
            {
                int rank = 0;
                for (int i = 0; i < UltimateLevels.Length; i++)
                    if (level >= UltimateLevels[i]) rank++;
                return rank;
            }
            return slot < Units.AbilitySlots.Ultimate ? (level + 1) / 2 : 0;
        }

        private static int Clamp(int level) => level < 1 ? 1 : (level > MaxLevel ? MaxLevel : level);
    }
}
