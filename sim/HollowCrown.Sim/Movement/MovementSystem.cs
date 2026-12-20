using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Movement
{
    /// <summary>
    /// Carries out move orders (walk straight to a point and stop exactly on it) and attack orders (walk toward the
    /// target until it is in attack range). Speed is the MoveSpeed stat less the strongest slow; stunned, rooted and
    /// knocked-up units keep their order but do not walk. A dash or knockback in progress replaces
    /// the unit's own movement for that tick; its order is kept and resumes afterwards. Pathing, walls and
    /// avoidance come in M3.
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
                if (unit.IsDead) continue;

                if (unit.Displacement.IsActive)
                {
                    unit.Position += unit.Displacement.Step(StepSeconds);
                    continue;
                }

                if (!unit.CanMove(world.Tick)) continue; // order kept; resumes when free

                switch (unit.Order.Type)
                {
                    case OrderType.Move:
                        MoveToPoint(world, unit);
                        break;
                    case OrderType.Attack:
                        ChaseIntoRange(world, unit);
                        break;
                    case OrderType.Cast:
                        WalkIntoCastRange(world, unit);
                        break;
                }
            }
        }

        private static void MoveToPoint(World world, Unit unit)
        {
            float step = unit.MoveSpeed(world.Tick) * StepSeconds;
            if (step <= 0f) return;

            Vec2 toTarget = unit.Order.Point - unit.Position;
            float distance = toTarget.Length;
            if (distance <= step)
            {
                unit.Position = unit.Order.Point;
                unit.Order = UnitOrder.None;
                if (distance > 0f) unit.Facing = toTarget * (1f / distance);
                return;
            }

            Vec2 direction = toTarget * (1f / distance);
            unit.Position += direction * step;
            unit.Facing = direction;
        }

        /// <summary>Walks toward a cast's aim until it is in the ability's range. Stands still during a wind-up.</summary>
        private static void WalkIntoCastRange(World world, Unit unit)
        {
            if (unit.Casting.IsActive) return;
            UnitOrder order = unit.Order;
            AbilityDefinition? ability = unit.Abilities[order.Slot].Definition;
            if (ability == null) return;
            if (!CastRules.TryResolveAim(world, unit, ability, order.Point, order.Target, out Vec2 point, out Unit? target)) return;

            float gap = CastRules.RangeGap(unit, ability, point, target);
            if (gap <= 0f) return;

            float step = Math.Min(unit.MoveSpeed(world.Tick) * StepSeconds, gap);
            if (step <= 0f) return;
            Vec2 direction = (point - unit.Position).Normalized;
            unit.Position += direction * step;
            unit.Facing = direction;
        }

        /// <summary>Walks toward an attack target until its edge is within attack range, never further.</summary>
        private static void ChaseIntoRange(World world, Unit unit)
        {
            if (!world.Units.TryGet(unit.Order.Target, out Unit? target)) return;

            float gap = unit.EdgeDistanceTo(target) - unit.Stats.Get(StatId.AttackRange);
            if (gap <= 0f) return;

            float step = Math.Min(unit.MoveSpeed(world.Tick) * StepSeconds, gap);
            if (step <= 0f) return;

            Vec2 direction = (target.Position - unit.Position).Normalized;
            unit.Position += direction * step;
            unit.Facing = direction;
        }
    }
}
