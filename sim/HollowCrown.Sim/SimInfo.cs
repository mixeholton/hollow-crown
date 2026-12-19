namespace HollowCrown.Sim
{
    /// <summary>Owns the simulation's fixed timing constants (docs/BLUEPRINT.md §2.1).</summary>
    public static class SimInfo
    {
        /// <summary>Authoritative simulation and snapshot rate.</summary>
        public const int TicksPerSecond = 30;

        /// <summary>Length of one tick in seconds.</summary>
        public const double SecondsPerTick = 1.0 / TicksPerSecond;
    }
}
