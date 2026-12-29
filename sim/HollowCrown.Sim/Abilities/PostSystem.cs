using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>Counts how long Ingram has held his ground (<see cref="PostState"/>), after everybody has moved.</summary>
    public sealed class PostSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "posts";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
                if (unit.Post.Rule.IsAny)
                {
                    if (unit.IsDead) unit.Post.Take(unit.Position, world.Tick, 0);
                    else unit.Post.Step(unit.Position, world.Tick);
                }
        }
    }
}
