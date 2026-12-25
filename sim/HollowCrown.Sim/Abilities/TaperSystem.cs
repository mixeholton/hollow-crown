using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>Mabel's candles burn down, and a blow of an enemy Claimant puts them out (<see cref="TaperEffect"/>).</summary>
    public sealed class TaperSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "tapers";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                TaperState taper = unit.Taper;
                if (!taper.IsLit) continue;
                if (unit.IsDead || (!taper.Effect!.Windproof && IsBlownOut(world, unit)))
                {
                    taper.Clear();
                    continue;
                }
                if (world.Tick >= taper.NextAt)
                {
                    world.Units.TryGet(taper.Chandler, out Unit? chandler);
                    world.Combat.Heal(chandler, unit, taper.Burn());
                }
                if (world.Tick >= taper.Until) taper.Clear();
            }
        }

        /// <summary>What was on its way when it was lit does not count.</summary>
        private static bool IsBlownOut(World world, Unit unit) =>
            unit.LastAttackedAtTick > unit.Taper.LitAt && world.Units.TryGet(unit.LastAttacker, out Unit? by) && by.Role == UnitRole.Claimant;
    }
}
