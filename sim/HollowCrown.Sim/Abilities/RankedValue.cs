using System;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// A number that can change with ability rank: one value for every rank, or one value per rank.
    /// In JSON either <c>50</c> or <c>[80, 120, 160, 200, 240]</c>.
    /// </summary>
    public readonly struct RankedValue
    {
        private readonly float[]? _values;

        public RankedValue(params float[] values)
        {
            if (values == null || values.Length == 0) throw new ArgumentException("Need at least one value.", nameof(values));
            _values = (float[])values.Clone();
        }

        public static RankedValue Constant(float value) => new RankedValue(value);

        /// <summary>1 for a constant, otherwise the number of ranks listed.</summary>
        public int Length => _values?.Length ?? 1;

        /// <summary>Value at a rank, counting from 1.</summary>
        public float At(int rank)
        {
            if (rank < 1 || (_values != null && _values.Length > 1 && rank > _values.Length))
                throw new ArgumentOutOfRangeException(nameof(rank), rank, $"Rank must be 1–{Length}.");
            if (_values == null) return 0f;
            return _values.Length == 1 ? _values[0] : _values[rank - 1];
        }

        /// <summary>Smallest value across all ranks (for validation).</summary>
        public float Min
        {
            get
            {
                if (_values == null) return 0f;
                float min = _values[0];
                for (int i = 1; i < _values.Length; i++) min = Math.Min(min, _values[i]);
                return min;
            }
        }

        /// <summary>Largest value across all ranks (for validation).</summary>
        public float Max
        {
            get
            {
                if (_values == null) return 0f;
                float max = _values[0];
                for (int i = 1; i < _values.Length; i++) max = Math.Max(max, _values[i]);
                return max;
            }
        }

        public override string ToString() => _values == null ? "0" : string.Join("/", _values);
    }
}
