using HollowCrown.Sim.Stats;

namespace HollowCrown.Sim.Units
{
    /// <summary>Alard's passive: so long the flood, when his line reaches further, and as long the ebb, when he is quicker with it.</summary>
    public readonly struct Tides
    {
        public readonly long Ticks;
        /// <summary>Metres more at the flood; attack speed more at the ebb, as a share, and that for each level after the first.</summary>
        public readonly float Range, Speed, PerLevel;

        public Tides(long ticks, float range, float speed, float perLevel) => (Ticks, Range, Speed, PerLevel) = (ticks, range, speed, perLevel);

        public bool IsAny => Ticks > 0;
        public float SpeedAt(int level) => Speed + PerLevel * (level - 1);
    }

    /// <summary>How the tide stands with Alard (<see cref="Abilities.TideSystem"/>); it waits for nobody, not for his death either. Hashed.</summary>
    public sealed class TideState
    {
        /// <summary>None for everyone but Alard.</summary>
        public Tides Rule { get; internal set; }
        public bool IsFlood { get; private set; }
        /// <summary>First tick of the next one; 0 before the first.</summary>
        public long TurnsAt { get; private set; }
        /// <summary>What it has changed in his stats, to take it back.</summary>
        public ModifierSource Source { get; private set; }

        /// <summary>The other tide begins now, and lasts as long as any.</summary>
        internal void Turn(Unit whose, World world)
        {
            if (TurnsAt > 0) whose.Stats.RemoveSource(Source);
            IsFlood = !IsFlood; // the first is a flood
            TurnsAt = world.Tick + Rule.Ticks;
            Source = world.NewModifierSource();
            whose.Stats.AddModifier(IsFlood
                ? new StatModifier(StatId.AttackRange, ModifierKind.Flat, Rule.Range, Source)
                : new StatModifier(StatId.AttackSpeed, ModifierKind.PercentAdd, Rule.SpeedAt(whose.Stats.Level), Source));
        }

        internal void Clear() => (Rule, IsFlood, TurnsAt, Source) = (default, false, 0, default);
    }
}
