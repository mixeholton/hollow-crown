using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Temporary extra health on a unit. Damage uses up the oldest shield first. Fixed capacity, no allocation.
    /// Shields with a duration are removed by the status system.
    /// </summary>
    public sealed class ShieldList
    {
        public const int Capacity = 8;

        private readonly ModifierSource[] _sources = new ModifierSource[Capacity];
        private readonly float[] _amounts = new float[Capacity];
        private readonly long[] _expiresAt = new long[Capacity];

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

        /// <summary>Tick on which the shield ends; 0 means it lasts until used up.</summary>
        public long ExpiresAt(int index) => _expiresAt[index];

        /// <summary>
        /// Adds a shield that lasts until <paramref name="expiresAtTick"/> (0 = until used up). Returns false if the
        /// unit already has the maximum number or the amount is not positive.
        /// </summary>
        public bool Add(ModifierSource source, float amount, long expiresAtTick = 0)
        {
            if (Count == Capacity || !(amount > 0f)) return false;
            _sources[Count] = source;
            _amounts[Count] = amount;
            _expiresAt[Count] = expiresAtTick;
            Count++;
            return true;
        }

        /// <summary>Removes every shield from a source. Returns how many went.</summary>
        public int Remove(ModifierSource source) => RemoveWhere(source, tick: -1);

        /// <summary>Removes shields whose time is up on or before <paramref name="tick"/>.</summary>
        public int RemoveExpired(long tick) => RemoveWhere(default, tick);

        private int RemoveWhere(ModifierSource source, long tick)
        {
            int kept = 0;
            for (int i = 0; i < Count; i++)
            {
                bool remove = tick < 0
                    ? _sources[i] == source
                    : _expiresAt[i] != 0 && tick >= _expiresAt[i];
                if (remove) continue;
                _sources[kept] = _sources[i];
                _amounts[kept] = _amounts[i];
                _expiresAt[kept] = _expiresAt[i];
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
                    _expiresAt[i - used] = _expiresAt[i];
                }
                Count -= used;
            }
            return absorbed;
        }

        internal void Clear() => Count = 0;

        internal void CopyFrom(ShieldList other)
        {
            Count = other.Count;
            System.Array.Copy(other._sources, _sources, Count);
            System.Array.Copy(other._amounts, _amounts, Count);
            System.Array.Copy(other._expiresAt, _expiresAt, Count);
        }
    }
}
