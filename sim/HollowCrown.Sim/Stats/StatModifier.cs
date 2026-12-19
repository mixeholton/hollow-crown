using System;

namespace HollowCrown.Sim.Stats
{
    /// <summary>How a modifier changes its stat; see <see cref="UnitStats"/> for the formula.</summary>
    public enum ModifierKind : byte
    {
        /// <summary>Added to the base value.</summary>
        Flat,
        /// <summary>Percentages that add together before multiplying (0.1 + 0.2 = ×1.3).</summary>
        PercentAdd,
        /// <summary>Percentages that each multiply on their own (0.5 then -0.2 = ×1.5 × 0.8).</summary>
        PercentMult,
    }

    /// <summary>Who added a modifier (an item instance, a buff instance, an aura), so it can be removed exactly.</summary>
    public readonly struct ModifierSource : IEquatable<ModifierSource>
    {
        public readonly int Value;

        public ModifierSource(int value) => Value = value;

        public bool Equals(ModifierSource other) => Value == other.Value;
        public override bool Equals(object? obj) => obj is ModifierSource other && Equals(other);
        public override int GetHashCode() => Value;
        public static bool operator ==(ModifierSource a, ModifierSource b) => a.Value == b.Value;
        public static bool operator !=(ModifierSource a, ModifierSource b) => a.Value != b.Value;
        public override string ToString() => $"Source#{Value}";
    }

    /// <summary>One change to one stat, owned by one source.</summary>
    public readonly struct StatModifier
    {
        public readonly StatId Stat;
        public readonly ModifierKind Kind;
        public readonly float Value;
        public readonly ModifierSource Source;

        public StatModifier(StatId stat, ModifierKind kind, float value, ModifierSource source)
        {
            Stat = stat;
            Kind = kind;
            Value = value;
            Source = source;
        }

        public override string ToString() => $"{Stat} {Kind} {Value} from {Source}";
    }
}
