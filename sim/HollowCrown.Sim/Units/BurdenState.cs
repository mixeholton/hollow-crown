using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;

namespace HollowCrown.Sim.Units
{
    /// <summary>Capel's passive: what he takes off others lies on him for a share of the time, and he bears it for so long. The default is none.</summary>
    public readonly struct Bearing
    {
        public readonly float Share;
        /// <summary>How long he keeps it to pass on, and how long at least whoever gets it has it.</summary>
        public readonly long KeepsTicks, LeastTicks;

        public Bearing(float share, long keepsTicks, long leastTicks) => (Share, KeepsTicks, LeastTicks) = (share, keepsTicks, leastTicks);

        public bool IsAny => KeepsTicks > 0;
    }

    /// <summary>What Capel has taken upon himself and not yet passed on. Hashed.</summary>
    public sealed class BurdenState
    {
        public const int Room = 6;

        public struct Load
        {
            public StatusKind Kind;
            public float Magnitude;
            public long Ticks, Interval;
            public DamageType DamageType;
            /// <summary>What it is on him: gone with it when he passes it on.</summary>
            public ModifierSource OnHim;
        }

        private readonly Load[] _loads = new Load[Room];

        public Bearing Rule { get; internal set; }
        public int Count { get; private set; }
        public long DroppedAt { get; private set; }

        public Load At(int index) => _loads[index];

        internal bool Take(in Load load, long tick)
        {
            if (Count == Room) return false;
            _loads[Count++] = load;
            DroppedAt = tick + Rule.KeepsTicks;
            return true;
        }

        internal void Drop()
        {
            for (int i = 0; i < Room; i++) _loads[i] = default;
            (Count, DroppedAt) = (0, 0);
        }

        internal void Clear()
        {
            Rule = default;
            Drop();
        }
    }
}
