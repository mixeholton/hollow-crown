using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>Fitch loads (<see cref="LoadState"/>).</summary>
    public sealed class LoadSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "loading";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
                if (!unit.IsDead) unit.Load.Step(world.Tick);
        }
    }
}
