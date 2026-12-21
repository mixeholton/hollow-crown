using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Commands
{
    /// <summary>
    /// Attack-move (docs/BLUEPRINT.md §6, feel item 4), in the AI phase, so a command's first target is picked on the
    /// tick it arrives. A unit on an attack-move with no target takes the nearest body it may fight
    /// (<see cref="Targeting.IsFairForPlayer"/>: enemies and monsters it can see, alive and not hidden or invulnerable)
    /// whose edge is within its attack range; ties go to the lower team serial (<see cref="Targeting.Beats"/>). It keeps
    /// that target, chasing it, until it falls or its edge gets past attack range + <see cref="LeashMargin"/>; then it
    /// looks again or walks on toward the point. At the point the order ends, as a move does. The movement and
    /// attack systems treat the order as an attack while it has a target and as a move while it has none.
    /// </summary>
    public sealed class AttackMoveSystem : ISimSystem
    {
        /// <summary>How far past attack range a target may get before it is let go (metres, edge to edge).</summary>
        public const float LeashMargin = 3f;

        public SimPhase Phase => SimPhase.Ai;
        public string Name => "attack-move";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                if (unit.Order.Type != OrderType.AttackMove || unit.IsDead) continue;
                float range = unit.Stats.Get(StatId.AttackRange);

                if (unit.Order.Target != UnitId.None)
                {
                    if (world.Units.TryGet(unit.Order.Target, out Unit? held) && Targeting.IsFairForPlayer(world, unit, held) &&
                        unit.EdgeDistanceTo(held) <= range + LeashMargin)
                        continue;
                    unit.Order = UnitOrder.AttackMoveTo(unit.Order.Point);
                }

                Unit? best = null;
                float bestDistance = 0f;
                foreach (Unit other in world.Units)
                {
                    if (other == unit || !Targeting.IsFairForPlayer(world, unit, other)) continue;
                    float distance = unit.EdgeDistanceTo(other);
                    if (distance > range) continue;
                    if (Targeting.Beats(0, distance, other, 0, bestDistance, best))
                    {
                        best = other;
                        bestDistance = distance;
                    }
                }
                if (best != null) unit.Order = UnitOrder.AttackMoveTo(unit.Order.Point, best.Id);
            }
        }
    }
}
