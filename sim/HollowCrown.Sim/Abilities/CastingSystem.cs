using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Carries out casts. A cast asked for waits as the unit's <see cref="HeldCast"/>, its order going on, until the unit
    /// is alive and may cast (not stunned, silenced or knocked up, not being displaced, and not rooted if the ability
    /// moves it: <see cref="AbilityDefinition.NeedsFeet"/>), has the ability learned and off
    /// cooldown, and has the resource; after <see cref="HeldCast.WaitTicks"/>, or the end of a wind-up and as long
    /// again, it is dropped. Then it is the unit's order, and starts once in range. It winds up for the ability's cast
    /// time (0 = this tick), walking on slowly if it may (<see cref="CastRules.WalksOn"/>), and goes off: the cost is paid, the cooldown starts and the effects run in order. A wind-up
    /// is cancelled, costing nothing, by Stop, crowd control, displacement, or the target dying. Cast or not, the unit
    /// goes on with what it did before, or was told to do since (<see cref="Unit.AfterCast"/>): an instant cast costs
    /// a walk no step and an attack no wind-up.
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
                if (unit.HeldCast.IsActive)
                {
                    if (cast.IsActive) unit.HeldCast = unit.HeldCast.WaitingUntil(tick + HeldCast.WaitTicks);
                    else TakeUp(world, unit, tick);
                }
                if (unit.Order.Type != OrderType.Cast)
                {
                    if (cast.IsActive) // something else gave it an order
                    {
                        cast.Clear();
                        unit.Act = default;
                    }
                    continue;
                }

                if (cast.IsActive) ContinueWindup(world, unit, tick);
                else TryStart(world, unit, tick);
            }
        }

        /// <summary>Makes the held cast the unit's order if it can start now, and drops it once it has waited long enough.</summary>
        private static void TakeUp(World world, Unit unit, long tick)
        {
            HeldCast held = unit.HeldCast;
            UnitOrder order = held.Order;
            AbilitySlot slot = unit.Abilities[order.Slot];
            AbilityDefinition? ability = slot.Definition;
            if (ability == null || !slot.IsLearned || !slot.IsReady(tick) || !CanAct(unit, ability, tick) || !ability.CanPay(slot.Rank, unit.Resource, unit.Health))
            {
                if (tick >= held.UntilTick) unit.HeldCast = default;
                return;
            }

            unit.HeldCast = default;
            if (!CastRules.TryResolveAim(world, unit, ability, order.Point, order.Target, out Vec2 point, out Unit? target)) return;
            bool inRange = CastRules.InRange(unit, ability, point, target);
            if (held.IsOvertaken && !inRange) return; // told to go elsewhere since: it does not walk after the cast

            UnitOrder before = unit.Order.Type == OrderType.Cast ? unit.AfterCast : unit.Order;
            // A walk is taken up again where it was left, not from wherever a cast has led.
            bool resumes = before.Type == OrderType.Attack || before.Type == OrderType.AttackMove || (before.Type == OrderType.Move && inRange);
            unit.Order = order;
            unit.AfterCast = resumes ? before : UnitOrder.None;
        }

        private static void TryStart(World world, Unit unit, long tick)
        {
            UnitOrder order = unit.Order;
            AbilitySlot slot = unit.Abilities[order.Slot];
            AbilityDefinition? ability = slot.Definition;
            if (ability == null || !slot.IsLearned || !slot.IsReady(tick) || !CanAct(unit, ability, tick) ||
                !ability.CanPay(slot.Rank, unit.Resource, unit.Health) ||
                !CastRules.TryResolveAim(world, unit, ability, order.Point, order.Target, out Vec2 point, out Unit? target))
            {
                GoOn(unit);
                return;
            }

            if (!CastRules.InRange(unit, ability, point, target)) return; // walking into range
            if (!IsMet(world, unit, slot.Rank, ability, point, target))
            {
                GoOn(unit);
                return;
            }

            point = Drink.Aim(unit, ability, point, tick);
            Vec2 toAim = point - unit.Position;
            long windup = SimInfo.SecondsToTicks(ability.CastTime);
            if (!ability.Secret)
            {
                if (toAim.LengthSquared > 0f) unit.Facing = toAim.Normalized;
                unit.Act = UnitAct.Cast(order.Slot, tick, windup);
            }
            if (ability.Together) ShowAll(unit, tick);
            unit.Beat.Begin(order.Slot <= AbilitySlots.Ultimate, tick);
            world.Casts.Begin(unit, ability, slot.Rank, point, target, tick, windup);
            if (order.Slot <= AbilitySlots.Ultimate && !ability.Secret) Likenesses.CastToo(world, unit, order.Slot, ability, slot.Rank, point, target, windup);
            if (windup <= 0)
            {
                Release(world, unit, order.Slot, ability, point, target, tick);
                return;
            }
            unit.Casting.Start(order.Slot, unit.Position, point, target?.Id ?? UnitId.None, windup);
        }

        /// <summary>The other bodies are seen to do it with the one that casts, unless they are at something of their own.</summary>
        private static void ShowAll(Unit unit, long tick)
        {
            for (int b = 0; b < unit.BodyCount; b++)
            {
                Unit other = unit.BodyAt(b)!;
                if (other == unit || other.Casting.IsActive || !other.CanCast(tick)) continue;
                other.Act = unit.Act;
                Vec2 toward = unit.Position - other.Position;
                if (toward.LengthSquared > 0f) other.Facing = toward.Normalized;
            }
        }

        private static void ContinueWindup(World world, Unit unit, long tick)
        {
            CastState cast = unit.Casting;
            AbilitySlot slot = unit.Abilities[cast.Slot];
            AbilityDefinition? ability = slot.Definition;

            Unit? target = null;
            bool targetLost = ability != null && ability.Targeting.Type == TargetingType.Unit &&
                              (!world.Units.TryGet(cast.Target, out target) || target.Health <= 0f);
            if (ability == null || !CanAct(unit, ability, tick) || targetLost)
            {
                unit.Act = default;
                GoOn(unit);
                return;
            }

            cast.TicksLeft--;
            if (cast.TicksLeft > 0) return;

            // A unit target is hit where it stands now, a ground point stays where it was aimed, and the rest goes with the caster.
            Vec2 point = target != null ? target.Position : cast.Point;
            if (ability.Targeting.Type == TargetingType.Self) point = unit.Position;
            else if (ability.Targeting.Type == TargetingType.Direction) point += unit.Position - cast.From;
            Release(world, unit, cast.Slot, ability, point, target, tick);
        }

        private static void Release(World world, Unit unit, int key, AbilityDefinition ability, Vec2 point, Unit? target, long tick)
        {
            AbilitySlot slot = unit.Abilities[key];
            int rank = slot.Rank;
            GoOn(unit);
            if (unit.IsLikeness)
            {
                Do(world, unit, rank, ability, point, target); // she pays
                return;
            }
            // Drained during the wind-up, or what it needs is gone: fizzles, costs nothing.
            if (!ability.CanPay(rank, unit.Resource, unit.Health) || !IsMet(world, unit, rank, ability, point, target))
            {
                unit.Act = default;
                return;
            }

            if (ability.CostsHealth) unit.Health -= ability.Cost.At(rank); // no blow: nobody dealt it, and no shield takes it
            else unit.Resource -= ability.Cost.At(rank);
            unit.Regalia.Trades?.Forget(); // it was cast with what was bought
            slot.ReadyAtTick = tick + CastRules.CooldownTicks(ability, rank, unit.Stats);
            Do(world, unit, rank, ability, point, target);
            unit.Echo.Hear(key, ability, rank, point, tick);
            if (unit.Beat.Rule != null && key <= AbilitySlots.Ultimate) Dance(world, unit, slot, key, tick);
        }

        /// <summary>What Florian began on the beat is ready sooner and does more, and enough of it in a row is a flourish.</summary>
        private static void Dance(World world, Unit unit, AbilitySlot slot, int key, long tick)
        {
            Measure measure = unit.Beat.Rule!;
            bool inStep = unit.Beat.InStep, flourish = unit.Beat.Land(tick);
            if (!inStep) return;
            if (key < AbilitySlots.Ultimate) slot.ReadyAtTick -= (long)((slot.ReadyAtTick - tick) * measure.Sooner);
            AbilityDefinition more = flourish ? measure.Flourish : measure.Step;
            var ctx = new EffectContext(world, unit, Combat.BlowRota.RankAt(more, unit.Stats.Level), unit.Position, null);
            for (int i = 0; i < more.Effects.Count; i++) more.Effects[i].Apply(ctx);
        }

        private static void Do(World world, Unit unit, int rank, AbilityDefinition ability, Vec2 point, Unit? target)
        {
            world.Casts.GoOff(unit, ability, point);
            var ctx = new EffectContext(world, unit, rank, point, target);
            var effects = ability.Effects;
            for (int i = 0; i < effects.Count; i++) effects[i].Apply(ctx);
        }

        private static bool CanAct(Unit unit, AbilityDefinition ability, long tick) =>
            !unit.IsDead && unit.CanCast(tick) && !unit.Displacement.IsActive && (!ability.NeedsFeet || unit.CanMove(tick));

        private static bool IsMet(World world, Unit unit, int rank, AbilityDefinition ability, Vec2 point, Unit? target) =>
            ability.Need == null || ability.Need.IsMet(new EffectContext(world, unit, rank, point, target));

        /// <summary>The cast is over, gone off or not: on with what comes after it.</summary>
        private static void GoOn(Unit unit)
        {
            unit.Casting.Clear();
            unit.Order = unit.AfterCast;
            unit.AfterCast = UnitOrder.None;
        }
    }
}
