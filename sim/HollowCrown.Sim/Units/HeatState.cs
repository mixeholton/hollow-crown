using HollowCrown.Sim.Combat;

namespace HollowCrown.Sim.Units
{
    /// <summary>How hot Osric's iron is (<see cref="Combat.Heat"/>). Hashed.</summary>
    public sealed class HeatState
    {
        public Heat Rule { get; internal set; }
        public int Count { get; private set; }
        /// <summary>Tick on which it was last heated, or cooled by one.</summary>
        public long LastAt { get; private set; }

        /// <summary>White hot: the next ability that can quenches it (<see cref="Abilities.QuenchEffect"/>).</summary>
        public bool IsWhite => Rule.Most > 0 && Count >= Rule.Most;

        internal void Add(int more, long tick)
        {
            if (Rule.Most == 0) return;
            Count = System.Math.Min(Rule.Most, Count + more);
            LastAt = tick;
        }

        /// <summary>Once a tick.</summary>
        internal void Cool(long tick)
        {
            if (Count == 0 || tick - LastAt < Rule.AfterTicks) return;
            Count--;
            LastAt = tick - Rule.AfterTicks + SimInfo.TicksPerSecond;
        }

        internal void Quench()
        {
            Count = 0;
            LastAt = 0;
        }

        internal void Clear()
        {
            Rule = default;
            Quench();
        }
    }
}
