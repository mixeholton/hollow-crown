namespace HollowCrown.Sim
{
    /// <summary>Owns the simulation's fixed timing constants (docs/BLUEPRINT.md §2.1).</summary>
    public static class SimInfo
    {
        /// <summary>Authoritative simulation and snapshot rate.</summary>
        public const int TicksPerSecond = 30;

        /// <summary>Length of one tick in seconds.</summary>
        public const double SecondsPerTick = 1.0 / TicksPerSecond;

        /// <summary>Whole ticks for a duration, rounded to the nearest tick (2 s → 60 ticks).</summary>
        public static long SecondsToTicks(float seconds) => (long)System.Math.Round(seconds * (double)TicksPerSecond);
    }
}
