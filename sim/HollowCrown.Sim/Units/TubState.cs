using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;

namespace HollowCrown.Sim.Units
{
    /// <summary>One thing washed off a friend.</summary>
    public readonly struct Dirt
    {
        public readonly StatusKind Kind;
        public readonly float Magnitude;
        /// <summary>What was left of it.</summary>
        public readonly long Ticks;
        public readonly Combat.DamageType DamageType;
        public readonly long Interval;

        public Dirt(in StatusInstance s, long tick)
        {
            Kind = s.Kind;
            Magnitude = s.Magnitude;
            Ticks = s.ExpiresAt - tick;
            DamageType = s.DamageType;
            Interval = s.IntervalTicks;
        }
    }

    /// <summary>
    /// Joan's tub: what she has washed off her friends (<see cref="Abilities.WashEffect"/>), until she empties it over the
    /// enemy (<see cref="Abilities.SlopsEffect"/>) or it has gone cold. Hashed.
    /// </summary>
    public sealed class TubState
    {
        public const int Room = 4;
        /// <summary>From the last thing washed.</summary>
        public const long KeepsTicks = 12 * SimInfo.TicksPerSecond;

        private readonly Dirt[] _dirt = new Dirt[Room];

        public int Count { get; private set; }
        /// <summary>First tick on which it is poured away; 0 while empty.</summary>
        public long ColdAt { get; private set; }
        public Dirt this[int index] => _dirt[index];

        /// <summary>More than there is room for is lost.</summary>
        internal void Add(in StatusInstance s, long tick)
        {
            ColdAt = tick + KeepsTicks;
            if (Count < Room) _dirt[Count++] = new Dirt(s, tick);
        }

        internal void Clear()
        {
            for (int i = 0; i < Count; i++) _dirt[i] = default;
            Count = 0;
            ColdAt = 0;
        }
    }
}
