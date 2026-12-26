using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Statuses
{
    /// <summary>One status on one unit. Active on ticks before <see cref="ExpiresAt"/>.</summary>
    public readonly struct StatusInstance
    {
        public readonly StatusKind Kind;
        /// <summary>Unique per application, so one can be removed (cleansed) without touching others.</summary>
        public readonly ModifierSource Source;
        /// <summary>Who applied it; credited with damage over time.</summary>
        public readonly UnitId Caster;
        public readonly long ExpiresAt;
        /// <summary>Slow: fraction of move speed removed (0–1). Damage over time: damage per pulse.</summary>
        public readonly float Magnitude;
        public readonly DamageType DamageType;
        /// <summary>Damage over time: ticks between pulses.</summary>
        public readonly long IntervalTicks;
        /// <summary>Damage over time: tick of the next pulse.</summary>
        public readonly long NextPulseTick;
        /// <summary>The ability it came by, "" for none. For telling whoever it hurts: not hashed.</summary>
        public readonly string Ability;

        public StatusInstance(StatusKind kind, ModifierSource source, UnitId caster, long expiresAt, float magnitude,
            DamageType damageType, long intervalTicks, long nextPulseTick, string ability = "")
        {
            Kind = kind;
            Source = source;
            Caster = caster;
            ExpiresAt = expiresAt;
            Magnitude = magnitude;
            DamageType = damageType;
            IntervalTicks = intervalTicks;
            NextPulseTick = nextPulseTick;
            Ability = ability;
        }

        internal StatusInstance WithNextPulse(long tick) =>
            new StatusInstance(Kind, Source, Caster, ExpiresAt, Magnitude, DamageType, IntervalTicks, tick, Ability);
    }

    /// <summary>
    /// Every status on one unit. Applications never merge: two stuns are two entries and the unit is stunned until
    /// the later one ends. All questions take the current tick, so a status lasts exactly its duration whichever
    /// phase applied it. Fixed capacity, no allocation; an application into a full list is dropped and counted.
    /// </summary>
    public sealed class StatusList
    {
        public const int Capacity = 32;

        private readonly StatusInstance[] _items = new StatusInstance[Capacity];

        public int Count { get; private set; }

        /// <summary>Applications lost to a full list.</summary>
        public long Dropped { get; private set; }

        public StatusInstance At(int index) => _items[index];

        /// <summary>
        /// Adds a status lasting <paramref name="durationTicks"/> from <paramref name="nowTick"/>. Slow magnitude is
        /// clamped to 0–1. Damage over time pulses every <paramref name="intervalTicks"/> (at least 1), first one
        /// interval after now, last on the expiry tick. Returns false if refused.
        /// </summary>
        public bool Add(StatusKind kind, ModifierSource source, UnitId caster, long nowTick, long durationTicks,
            float magnitude = 0f, DamageType damageType = DamageType.True, long intervalTicks = 0, string ability = "")
        {
            if (durationTicks <= 0 || float.IsNaN(magnitude) || float.IsInfinity(magnitude)) return false;
            if (kind == StatusKind.Slow || kind == StatusKind.Nearsight) magnitude = magnitude < 0f ? 0f : (magnitude > 1f ? 1f : magnitude);
            if (kind == StatusKind.DamageOverTime && !(magnitude > 0f)) return false;
            if (Count == Capacity)
            {
                Dropped++;
                return false;
            }

            long interval = intervalTicks < 1 ? 1 : intervalTicks;
            _items[Count++] = new StatusInstance(kind, source, caster, nowTick + durationTicks, magnitude, damageType,
                interval, nowTick + interval, ability);
            return true;
        }

        /// <summary>True if any status of this kind is active on <paramref name="tick"/>.</summary>
        public bool Has(StatusKind kind, long tick)
        {
            for (int i = 0; i < Count; i++)
                if (_items[i].Kind == kind && _items[i].ExpiresAt > tick) return true;
            return false;
        }

        /// <summary>The largest active slow, 0–1. Slows never add up.</summary>
        public float StrongestSlow(long tick) => Strongest(StatusKind.Slow, tick);

        /// <summary>The largest magnitude among active statuses of <paramref name="kind"/>, or 0.</summary>
        public float Strongest(StatusKind kind, long tick)
        {
            float strongest = 0f;
            for (int i = 0; i < Count; i++)
            {
                StatusInstance s = _items[i];
                if (s.Kind == kind && s.ExpiresAt > tick && s.Magnitude > strongest) strongest = s.Magnitude;
            }
            return strongest;
        }

        /// <summary>
        /// Removes every status from one application. Returns how many went. Use <see cref="Unit.RemoveStatuses"/>
        /// instead, which also removes the stat modifiers of a timed stat change.
        /// </summary>
        internal int RemoveSource(ModifierSource source)
        {
            int removed = 0;
            for (int i = 0; i < Count;)
            {
                if (_items[i].Source == source) { RemoveAt(i); removed++; }
                else i++;
            }
            return removed;
        }

        internal void SetNextPulse(int index, long tick) => _items[index] = _items[index].WithNextPulse(tick);

        /// <summary>Removes statuses that have ended by <paramref name="tick"/>, keeping the others in order.</summary>
        internal void RemoveExpired(long tick)
        {
            for (int i = 0; i < Count;)
            {
                if (_items[i].ExpiresAt <= tick) RemoveAt(i);
                else i++;
            }
        }

        private void RemoveAt(int index)
        {
            for (int j = index + 1; j < Count; j++) _items[j - 1] = _items[j];
            Count--;
            _items[Count] = default;
        }

        public void Clear()
        {
            for (int i = 0; i < Count; i++) _items[i] = default;
            Count = 0;
            Dropped = 0;
        }
    }
}
