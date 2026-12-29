using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>Turns Alard's tide when its time is up (<see cref="TideState"/>).</summary>
    public sealed class TideSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "tides";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
                if (unit.Tide.Rule.IsAny && world.Tick >= unit.Tide.TurnsAt) unit.Tide.Turn(unit, world);
        }
    }
}
