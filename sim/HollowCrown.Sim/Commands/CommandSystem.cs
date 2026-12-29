using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Commands
{
    /// <summary>
    /// Turns queued commands into unit orders at the start of each tick. Commands are validated here, because
    /// they come from clients and are never trusted (docs/BLUEPRINT.md §3).
    /// </summary>
    public sealed class CommandSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Commands;
        public string Name => "commands";

        public void Tick(World world)
        {
            CommandQueue queue = world.Commands;
            for (int i = 0; i < queue.Count; i++)
            {
                if (!TryApply(world, in queue[i]))
                    queue.CountRejected();
                else if (world.Practice != null && world.Units.TryGet(queue[i].Unit, out Unit? unit))
                    world.Practice.Plays(unit);
            }
            queue.Clear();
        }

        /// <summary>Spends a skill point if the slot's next rank is allowed at the unit's level.</summary>
        private static bool TryLevelUp(Unit unit, int slot)
        {
            if (unit.SkillPoints <= 0 || !AbilitySlots.IsValidSlot(slot)) return false;
            AbilitySlot ability = unit.Abilities[slot];
            if (ability.Definition == null || ability.Rank >= Economy.Progression.MaxRankAt(slot, unit.Stats.Level)) return false;
            if (!unit.Abilities.Learn(slot)) return false;
            unit.SkillPoints--;
            return true;
        }

        private static bool TryApply(World world, in Command command)
        {
            if (!world.Units.TryGet(command.Unit, out Unit? unit))
                return false;
            if (command.Type == CommandType.LevelUp)
                return TryLevelUp(unit, command.Slot);
            if (command.Type == CommandType.Buy)
                return world.Shop != null && world.Shop.TryBuy(world, unit, command.Slot);
            if (command.Type == CommandType.Sell)
                return world.Shop != null && world.Shop.TrySell(unit, command.Slot);
            if (command.Type == CommandType.Undo)
                return world.Shop != null && world.Shop.TryUndo(unit);
            if (command.Type == CommandType.Choose)
                return world.Shop != null && world.Shop.TryChoose(unit, command.Slot);
            if (command.Type == CommandType.Serve)
                return world.Shop != null && world.Shop.TryServe(unit, command.Slot);
            if (command.Type == CommandType.Practise)
                return world.Practice != null && world.Practice.Grant(world, unit, command.Slot);
            if (command.Type == CommandType.Ping)
                return world.Pings.TryPing(unit, command.Slot, command.Point, world.Tick);
            if (unit.IsDead)
                return false; // the dead give no orders, but may shop

            switch (command.Type)
            {
                case CommandType.Move:
                    return command.Point.IsFinite && GiveBodies(unit, command.Body, UnitOrder.MoveTo(command.Point));

                case CommandType.AttackMove:
                    return command.Point.IsFinite && GiveBodies(unit, command.Body, UnitOrder.AttackMoveTo(command.Point)); // a target is picked in the AI phase, this tick

                case CommandType.Attack:
                    if (!world.Units.TryGet(command.Target, out Unit? target)) return false;
                    target = target.AsMeantBy(unit.Team);
                    if (target == unit || (target.Team == unit.Team && !Economy.Denying.May(unit, target)) || target.IsDead || target.Hidden.IsActive) return false;
                    if (!world.CanSee(unit.Team, target)) return false; // no clicking into the fog
                    return GiveBodies(unit, command.Body, UnitOrder.AttackUnit(target.Id));

                case CommandType.Cast:
                    // Only the shape is checked here; whether and when the cast can happen is the casting system's call.
                    // Until it does, the order goes on: a key pressed too soon never stops the unit.
                    if (!AbilitySlots.IsValidSlot(command.Slot) || !command.Point.IsFinite) return false;
                    Abilities.AbilityDefinition? ability = unit.Abilities[command.Slot].Definition;
                    if (ability == null || unit.BodyAt(ability.Body) is not Unit caster) return false;
                    UnitId at = world.Units.TryGet(command.Target, out Unit? aimed) ? aimed.AsMeantBy(unit.Team).Id : command.Target;
                    caster.HeldCast = new HeldCast(UnitOrder.CastAbility(command.Slot, command.Point, at), world.Tick + HeldCast.WaitTicks);
                    return true;
                case CommandType.Claim:
                    if (unit.Role != UnitRole.Claimant || world.Crown == null || world.Crown.Status != Objectives.CrownStatus.OnGround) return false;
                    unit.Give(UnitOrder.ClaimCrown());
                    return true;

                case CommandType.Recall:
                    if (unit.Role != UnitRole.Claimant) return false;
                    unit.Give(UnitOrder.RecallHome()); // pressing again keeps the channel: its start tick stays
                    return true;

                case CommandType.Stop:
                    return GiveBodies(unit, command.Body, UnitOrder.None);

                default:
                    // Other command types arrive in later milestones.
                    return false;
            }
        }

        /// <summary>
        /// The order for the body named, or for all (<see cref="Command.Body"/>); none is a stop. False if there is no such body.
        /// All of them on their way to one place keep the side they are on, so that they do not jostle for it.
        /// </summary>
        private static bool GiveBodies(Unit unit, int body, UnitOrder order)
        {
            if (body < 0 || body > unit.BodyCount) return false;
            for (int b = 0; b < unit.BodyCount; b++)
            {
                if (body != 0 && body != b + 1) continue;
                Unit one = unit.BodyAt(b)!;
                if (one.IsAway) continue;
                if (order.Type == OrderType.None) one.StopOrders();
                else if (b == 0 || body != 0 || order.Type == OrderType.Attack) one.Give(order);
                else one.Give(order.Type == OrderType.Move ? UnitOrder.MoveTo(order.Point + Side(unit, one)) : UnitOrder.AttackMoveTo(order.Point + Side(unit, one)));
            }
            return true;
        }

        private static Core.Vec2 Side(Unit first, Unit other)
        {
            Core.Vec2 side = other.Position - first.Position;
            return side.LengthSquared <= BodySystem.Beside * BodySystem.Beside ? side : side.Normalized * BodySystem.Beside;
        }
    }
}
