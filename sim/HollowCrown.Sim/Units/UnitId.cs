using System;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Handle to a unit: a pool slot plus the slot's generation at spawn time. When a unit dies its slot's
    /// generation goes up, so an old handle can never reach the next unit that reuses the slot.
    /// The default value is <see cref="None"/>; real generations start at 1.
    /// </summary>
    public readonly struct UnitId : IEquatable<UnitId>
    {
        public static readonly UnitId None = default;

        public readonly int Index;
        public readonly int Generation;

        public UnitId(int index, int generation)
        {
            Index = index;
            Generation = generation;
        }

        public bool IsNone => Generation == 0;

        public bool Equals(UnitId other) => Index == other.Index && Generation == other.Generation;
        public override bool Equals(object? obj) => obj is UnitId other && Equals(other);
        public override int GetHashCode() => unchecked(Index * 397 ^ Generation);
        public static bool operator ==(UnitId a, UnitId b) => a.Equals(b);
        public static bool operator !=(UnitId a, UnitId b) => !a.Equals(b);
        public override string ToString() => IsNone ? "Unit#none" : $"Unit#{Index}.{Generation}";
    }
}
