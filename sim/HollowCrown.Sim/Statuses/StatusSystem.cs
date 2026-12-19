using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Statuses
{
    /// <summary>
    /// Ends timed things on units. Today: shields with a duration. Crowd control and buffs arrive with the
    /// status-effects task.
    /// </summary>
    public sealed class StatusSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Statuses;
        public string Name => "statuses";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
                unit.Shields.RemoveExpired(world.Tick);
        }
    }
}
