using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Temporary extra health on a unit. Damage uses up the oldest shield first. Fixed capacity, no allocation.
    /// Expiry over time is handled by the status system.
    /// </summary>
    public sealed class ShieldList
    {
        public const int Capacity = 8;

        private readonly ModifierSource[] _sources = new ModifierSource[Capacity];
        private readonly float[] _amounts = new float[Capacity];

        public int Count { get; private set; }

        /// <summary>Sum of all shields.</summary>
        public float Total
        {
            get
            {
                float total = 0f;
                for (int i = 0; i < Count; i++) total += _amounts[i];
                return total;
            }
        }

        public ModifierSource SourceAt(int index) => _sources[index];
        public float AmountAt(int index) => _amounts[index];

        /// <summary>Adds a shield. Returns false if the unit already has the maximum number or the amount is not positive.</summary>
        public bool Add(ModifierSource source, float amount)
        {
            if (Count == Capacity || !(amount > 0f)) return false;
            _sources[Count] = source;
            _amounts[Count] = amount;
            Count++;
            return true;
        }

        /// <summary>Removes every shield from a source. Returns how many went.</summary>
        public int Remove(ModifierSource source)
        {
            int kept = 0;
            for (int i = 0; i < Count; i++)
            {
                if (_sources[i] == source) continue;
                _sources[kept] = _sources[i];
                _amounts[kept] = _amounts[i];
                kept++;
            }
            int removed = Count - kept;
            Count = kept;
            return removed;
        }

        /// <summary>Uses shields to soak up damage, oldest first. Returns how much was absorbed.</summary>
        internal float Absorb(float damage)
        {
            float absorbed = 0f;
            int used = 0;
            while (used < Count && absorbed < damage)
            {
                float take = System.Math.Min(_amounts[used], damage - absorbed);
                absorbed += take;
                _amounts[used] -= take;
                if (_amounts[used] > 0f) break;
                used++;
            }

            // Drop the shields that were used up, keeping the rest in order.
            if (used > 0)
            {
                for (int i = used; i < Count; i++)
                {
                    _sources[i - used] = _sources[i];
                    _amounts[i - used] = _amounts[i];
                }
                Count -= used;
            }
            return absorbed;
        }

        internal void Clear() => Count = 0;
    }
}
