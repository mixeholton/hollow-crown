using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Carries out cast orders. A cast starts once the unit is in range, is alive and may cast (not stunned, silenced or knocked up,
    /// not being displaced), has the ability learned and off cooldown, and has the resource. It then winds up for the
    /// ability's cast time (0 = this tick) and goes off: the cost is paid, the cooldown starts and the effects run in
    /// order. A wind-up is cancelled, costing nothing, by crowd control, displacement, a new order, or the target
    /// dying. Out of range the order waits while the movement system walks; any other failure drops the order.
    /// </summary>
    public sealed class CastingSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Casting;
        public string Name => "casting";

        public void Tick(World world)
        {
            long tick = world.Tick;
            foreach (Unit unit in world.Units)
            {
                CastState cast = unit.Casting;
                if (unit.Order.Type != OrderType.Cast)
                {
                    if (cast.IsActive) cast.Clear(); // a new order cancels the wind-up
                    continue;
                }

                if (cast.IsActive) ContinueWindup(world, unit, tick);
                else TryStart(world, unit, tick);
            }
        }

        private static void TryStart(World world, Unit unit, long tick)
        {
            UnitOrder order = unit.Order;
            AbilitySlot slot = unit.Abilities[order.Slot];
            AbilityDefinition? ability = slot.Definition;
            if (ability == null || !slot.IsLearned || !slot.IsReady(tick) || !CanAct(unit, tick) ||
                unit.Resource < ability.Cost.At(slot.Rank) ||
                !CastRules.TryResolveAim(world, unit, ability, order.Point, order.Target, out Vec2 point, out Unit? target))
            {
                unit.Order = UnitOrder.None;
                return;
            }

            if (CastRules.RangeGap(unit, ability, point, target) > 0f) return; // walking into range

            Vec2 toAim = point - unit.Position;
            if (toAim.LengthSquared > 0f) unit.Facing = toAim.Normalized;

            long windup = SimInfo.SecondsToTicks(ability.CastTime);
            if (windup <= 0)
            {
                Release(world, unit, slot, ability, point, target, tick);
                return;
            }
            unit.Casting.Start(order.Slot, point, target?.Id ?? UnitId.None, windup);
        }

        private static void ContinueWindup(World world, Unit unit, long tick)
        {
            CastState cast = unit.Casting;
            AbilitySlot slot = unit.Abilities[cast.Slot];
            AbilityDefinition? ability = slot.Definition;

            Unit? target = null;
            bool targetLost = ability != null && ability.Targeting.Type == TargetingType.Unit &&
                              (!world.Units.TryGet(cast.Target, out target) || target.Health <= 0f);
            if (ability == null || !CanAct(unit, tick) || targetLost)
            {
                Cancel(unit);
                return;
            }

            cast.TicksLeft--;
            if (cast.TicksLeft > 0) return;

            // A unit target is hit where it stands now; a ground point stays where it was aimed.
            Vec2 point = target != null ? target.Position : cast.Point;
            Release(world, unit, slot, ability, point, target, tick);
        }

        private static void Release(World world, Unit unit, AbilitySlot slot, AbilityDefinition ability, Vec2 point, Unit? target, long tick)
        {
            int rank = slot.Rank;
            float cost = ability.Cost.At(rank);
            unit.Casting.Clear();
            unit.Order = UnitOrder.None;
            if (unit.Resource < cost) return; // drained during the wind-up: fizzles, costs nothing

            unit.Resource -= cost;
            slot.ReadyAtTick = tick + CastRules.CooldownTicks(ability, rank, unit.Stats);

            var ctx = new EffectContext(world, unit, rank, point, target);
            var effects = ability.Effects;
            for (int i = 0; i < effects.Count; i++) effects[i].Apply(ctx);
        }

        private static bool CanAct(Unit unit, long tick) => unit.Health > 0f && unit.CanCast(tick) && !unit.Displacement.IsActive;

        private static void Cancel(Unit unit)
        {
            unit.Casting.Clear();
            unit.Order = UnitOrder.None;
        }
    }
}
