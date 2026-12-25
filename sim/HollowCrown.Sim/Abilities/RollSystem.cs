using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>Reckons how far Hugh has run straight on (<see cref="RollState"/>), after everybody has moved.</summary>
    public sealed class RollSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "rolls";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
                if (unit.Roll.Rule.IsAny) unit.Roll.Step(unit.Position, world.Tick, unit.IsDead || unit.Displacement.Kind == DisplacementKind.Knockback);
        }
    }
}
