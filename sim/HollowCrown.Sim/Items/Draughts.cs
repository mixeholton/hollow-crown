using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// What is drunk where it is bought and works for a time, a fall in between or not: something for gold to do when
    /// all six slots are full. One at a time; the next takes the place of the last. Called by the shop and, once a
    /// tick, by the economy system.
    /// </summary>
    internal static class Draughts
    {
        public static void Drink(World world, Unit unit, RegaliaDefinition draught)
        {
            End(unit);
            ModifierSource source = world.NewModifierSource();
            unit.Regalia.Drink(draught, source, world.Tick + draught.LastsTicks);
            RegaliaGrowth.Wear(unit, draught, source, 0);
        }

        public static void Tick(Unit unit, long tick)
        {
            if (unit.Regalia.Draught != null && tick >= unit.Regalia.DraughtUntil) End(unit);
        }

        private static void End(Unit unit)
        {
            if (unit.Regalia.Draught == null) return;
            unit.Stats.RemoveSource(unit.Regalia.DraughtSource);
            unit.Regalia.Drink(null, default, 0);
            unit.ClampHealth();
        }
    }
}
