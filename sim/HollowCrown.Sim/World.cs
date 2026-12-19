using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim
{
    /// <summary>All state of one match: units, randomness and time. Systems read and change it each tick.</summary>
    public sealed class World
    {
        /// <summary>Random stream used by every system, so a seed reproduces a whole match.</summary>
        private const ulong RngStream = 1;

        public World(int unitCapacity, ulong seed)
        {
            Units = new UnitPool(unitCapacity);
            Rng = new Pcg32(seed, RngStream);
        }

        public UnitPool Units { get; }
        public Pcg32 Rng { get; }

        /// <summary>Number of ticks simulated so far. Tick 1 is the first one.</summary>
        public long Tick { get; private set; }

        /// <summary>Match time in seconds, derived from the tick so it never drifts.</summary>
        public double TimeSeconds => Tick * SimInfo.SecondsPerTick;

        internal void AdvanceTick() => Tick++;
    }
}
