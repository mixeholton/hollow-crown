using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim
{
    /// <summary>All state of one match: units, randomness and time. Systems read and change it each tick.</summary>
    public sealed class World
    {
        /// <summary>Random stream used by every system, so a seed reproduces a whole match.</summary>
        private const ulong RngStream = 1;

        /// <summary>Default per-tick command buffer: ten players plus bots, with generous headroom.</summary>
        public const int DefaultCommandCapacity = 1024;

        public World(int unitCapacity, ulong seed, int commandCapacity = DefaultCommandCapacity)
        {
            Units = new UnitPool(unitCapacity);
            Rng = new Pcg32(seed, RngStream);
            Commands = new CommandQueue(commandCapacity);
        }

        public UnitPool Units { get; }

        /// <summary>The single path for damage; see <see cref="CombatService"/>.</summary>
        public CombatService Combat { get; } = new CombatService();

        /// <summary>Commands waiting to be applied at the start of the next tick.</summary>
        public CommandQueue Commands { get; }
        public Pcg32 Rng { get; }

        /// <summary>Number of ticks simulated so far. Tick 1 is the first one.</summary>
        public long Tick { get; private set; }

        /// <summary>Match time in seconds, derived from the tick so it never drifts.</summary>
        public double TimeSeconds => Tick * SimInfo.SecondsPerTick;

        internal void AdvanceTick() => Tick++;
    }
}
