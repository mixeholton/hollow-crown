using System;

namespace HollowCrown.Sim.Stats
{
    /// <summary>
    /// A unit's stats. Final value of each stat:
    /// <c>(base + perLevel × (level − 1) + Σflat) × (1 + ΣpercentAdd) × Π(1 + percentMult)</c>,
    /// floored at 0 except for armor and resist, which may go negative.
    /// Modifiers are kept in the order they were added, so the floating-point result is deterministic.
    /// Preallocated; nothing here allocates after construction.
    /// </summary>
    public sealed class UnitStats
    {
        public static readonly int StatCount = Enum.GetValues(typeof(StatId)).Length;

        private readonly float[] _base = new float[StatCount];
        private readonly float[] _perLevel = new float[StatCount];
        private readonly float[] _final = new float[StatCount];
        private readonly float[] _flat = new float[StatCount];
        private readonly float[] _percentAdd = new float[StatCount];
        private readonly float[] _percentMult = new float[StatCount];
        private readonly StatModifier[] _modifiers;
        private int _level = 1;
        private bool _dirty = true;

        public UnitStats(int modifierCapacity)
        {
            if (modifierCapacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(modifierCapacity), modifierCapacity, "Must be positive.");
            _modifiers = new StatModifier[modifierCapacity];
        }

        /// <summary>Champion level, from 1.</summary>
        public int Level
        {
            get => _level;
            set
            {
                if (value < 1) throw new ArgumentOutOfRangeException(nameof(value), value, "Level starts at 1.");
                _level = value;
                _dirty = true;
            }
        }

        public int ModifierCount { get; private set; }

        /// <summary>Final value of a stat after level growth and all modifiers.</summary>
        public float Get(StatId stat)
        {
            if (_dirty) Recalculate();
            return _final[(int)stat];
        }

        public void SetBase(StatId stat, float value, float perLevel = 0f)
        {
            _base[(int)stat] = value;
            _perLevel[(int)stat] = perLevel;
            _dirty = true;
        }

        public float GetBase(StatId stat) => _base[(int)stat];
        public float GetPerLevel(StatId stat) => _perLevel[(int)stat];
        public StatModifier GetModifier(int index) => _modifiers[index];

        /// <summary>Adds a modifier. Returns false if the unit already carries the maximum number.</summary>
        public bool AddModifier(in StatModifier modifier)
        {
            if (ModifierCount == _modifiers.Length) return false;
            _modifiers[ModifierCount++] = modifier;
            _dirty = true;
            return true;
        }

        /// <summary>Removes every modifier from a source, keeping the others in order. Returns how many went.</summary>
        public int RemoveSource(ModifierSource source)
        {
            int kept = 0;
            for (int i = 0; i < ModifierCount; i++)
            {
                if (_modifiers[i].Source != source)
                    _modifiers[kept++] = _modifiers[i];
            }
            int removed = ModifierCount - kept;
            ModifierCount = kept;
            if (removed > 0) _dirty = true;
            return removed;
        }

        /// <summary>Back to a blank level-1 unit with no base values and no modifiers.</summary>
        internal void Reset()
        {
            Array.Clear(_base, 0, StatCount);
            Array.Clear(_perLevel, 0, StatCount);
            ModifierCount = 0;
            _level = 1;
            _dirty = true;
        }

        private void Recalculate()
        {
            for (int s = 0; s < StatCount; s++)
            {
                _flat[s] = 0f;
                _percentAdd[s] = 0f;
                _percentMult[s] = 1f;
            }

            for (int i = 0; i < ModifierCount; i++)
            {
                ref readonly StatModifier m = ref _modifiers[i];
                int s = (int)m.Stat;
                switch (m.Kind)
                {
                    case ModifierKind.Flat: _flat[s] += m.Value; break;
                    case ModifierKind.PercentAdd: _percentAdd[s] += m.Value; break;
                    case ModifierKind.PercentMult: _percentMult[s] *= 1f + m.Value; break;
                }
            }

            for (int s = 0; s < StatCount; s++)
            {
                float value = (_base[s] + _perLevel[s] * (_level - 1) + _flat[s]) * (1f + _percentAdd[s]) * _percentMult[s];
                _final[s] = CanGoNegative((StatId)s) ? value : Math.Max(0f, value);
            }

            _dirty = false;
        }

        private static bool CanGoNegative(StatId stat) => stat == StatId.Armor || stat == StatId.Resist;
    }
}
