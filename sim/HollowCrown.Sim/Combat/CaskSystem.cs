using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>Lets Cuthbert's cask (<see cref="CaskState"/>) drip: health that he loses for sure, for armor has had its say.</summary>
    public sealed class CaskSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "casks";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                if (unit.Cask.Pool <= 0f || unit.IsDead) continue;
                float drip = unit.Cask.Drip(world.Tick);
                if (drip <= 0f) continue;
                world.Units.TryGet(unit.Cask.By, out Unit? by);
                world.Combat.Drip(by, unit, drip);
            }
        }
    }
}
