using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Units
{
    /// <summary>Agnes's bees about this unit (<see cref="SwarmEffect"/>, <see cref="SwarmSystem"/>). Hashed.</summary>
    public sealed class SwarmState
    {
        public SwarmEffect? Effect { get; private set; }
        public int Rank { get; private set; }
        public UnitId Beekeeper { get; private set; }
        /// <summary>First tick on which they are gone.</summary>
        public long Until { get; private set; }
        /// <summary>Ticks they were sent for.</summary>
        public long Lasts { get; private set; }
        /// <summary>First tick on which they sting again.</summary>
        public long NextAt { get; private set; }
        /// <summary>The last attack they have answered, or the tick they came.</summary>
        public long Answered { get; private set; }

        public bool IsActive => Effect != null;

        internal void Send(SwarmEffect effect, int rank, UnitId beekeeper, long tick, long until)
        {
            if (!IsActive) (NextAt, Answered) = (tick, tick);
            (Effect, Rank, Beekeeper, Until, Lasts) = (effect, rank, beekeeper, until, until - tick);
        }

        internal void Stung(long attackedAt, long nextAt) => (Answered, NextAt) = (attackedAt, nextAt);

        internal void Clear()
        {
            Effect = null;
            Rank = 0;
            Beekeeper = UnitId.None;
            Until = Lasts = NextAt = Answered = 0;
        }
    }
}
