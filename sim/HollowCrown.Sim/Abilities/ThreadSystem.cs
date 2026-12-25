using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>Isolde's threads (<see cref="TieEffect"/>) end with their time, with either life, or when the two are too far apart. Osric's iron cools.</summary>
    public sealed class ThreadSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "threads";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                if (!unit.IsDead && unit.Heat.Count > 0) unit.Heat.Cool(world.Tick);
                ThreadState thread = unit.Thread;
                if (!thread.IsTied) continue;
                Unit? other = thread.LivingOther;
                if (unit.IsDead || other == null || world.Tick >= thread.Until || Vec2.Distance(unit.Position, other.Position) > thread.Snap) thread.Clear();
            }
        }
    }
}
