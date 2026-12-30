using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// A piece that makes strength of health (docs/BLUEPRINT.md, Regalia; asked for by the owner on 2026-12-30): a share of its
    /// owner's max health is attack damage, and twice that share ability power, whatever the health comes from. Weighed
    /// anew each tick, so there is nothing to keep in step.
    /// </summary>
    public static class Brawn
    {
        /// <summary>So much ability power for each attack damage: it costs about half as much in parts.</summary>
        public const float PowerForDamage = 2f;

        internal static void Give(Unit unit, float share, ModifierSource source)
        {
            float gives = share * unit.Stats.Get(StatId.MaxHealth);
            unit.Stats.AddModifier(new StatModifier(StatId.AttackDamage, ModifierKind.Flat, gives, source));
            unit.Stats.AddModifier(new StatModifier(StatId.AbilityPower, ModifierKind.Flat, gives * PowerForDamage, source));
        }

        /// <summary>Once a tick.</summary>
        internal static void Tick(Unit unit)
        {
            Inventory bag = unit.Regalia;
            for (int s = 0; s < Inventory.Slots; s++)
            {
                if (!(bag[s] is { Brawn: > 0f } piece)) continue;
                unit.Stats.RemoveSource(bag.SourceAt(s));
                RegaliaGrowth.Wear(unit, piece, bag.SourceAt(s), bag.Grown(s));
            }
        }
    }
}
