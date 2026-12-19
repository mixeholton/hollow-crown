using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Movement
{
    /// <summary>
    /// Carries out move orders: each tick a unit walks its MoveSpeed stat × tick length straight toward its target and
    /// stops exactly on it. Pathing around walls and unit avoidance come in milestone M3.
    /// </summary>
    public sealed class MovementSystem : ISimSystem
    {
        private const float StepSeconds = (float)SimInfo.SecondsPerTick;

        public SimPhase Phase => SimPhase.Movement;
        public string Name => "movement";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                if (unit.Order.Type != OrderType.Move)
                    continue;

                float speed = unit.Stats.Get(StatId.MoveSpeed);
                if (speed <= 0f)
                    continue;

                Vec2 toTarget = unit.Order.Point - unit.Position;
                float distance = toTarget.Length;
                float step = speed * StepSeconds;

                if (distance <= step)
                {
                    unit.Position = unit.Order.Point;
                    unit.Order = UnitOrder.None;
                    if (distance > 0f) unit.Facing = toTarget * (1f / distance);
                    continue;
                }

                Vec2 direction = toTarget * (1f / distance);
                unit.Position += direction * step;
                unit.Facing = direction;
            }
        }
    }
}
