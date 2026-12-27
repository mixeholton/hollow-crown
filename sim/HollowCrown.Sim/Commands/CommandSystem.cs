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
                    if (!command.Point.IsFinite) return false;
                    unit.Give(UnitOrder.MoveTo(command.Point));
                    return true;

                case CommandType.AttackMove:
                    if (!command.Point.IsFinite) return false;
                    unit.Give(UnitOrder.AttackMoveTo(command.Point)); // a target is picked in the AI phase, this tick
                    return true;

                case CommandType.Attack:
                    if (!world.Units.TryGet(command.Target, out Unit? target)) return false;
                    if (target == unit || (target.Team == unit.Team && !Economy.Denying.May(unit, target)) || target.IsDead || target.Hidden.IsActive) return false;
                    if (!world.CanSee(unit.Team, target)) return false; // no clicking into the fog
                    unit.Give(UnitOrder.AttackUnit(target.Id));
                    return true;

                case CommandType.Cast:
                    // Only the shape is checked here; whether and when the cast can happen is the casting system's call.
                    // Until it does, the order goes on: a key pressed too soon never stops the unit.
                    if (!AbilitySlots.IsValidSlot(command.Slot) || !command.Point.IsFinite) return false;
                    if (unit.Abilities[command.Slot].Definition == null) return false;
                    unit.HeldCast = new HeldCast(UnitOrder.CastAbility(command.Slot, command.Point, command.Target), world.Tick + HeldCast.WaitTicks);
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
                    unit.StopOrders();
                    return true;

                default:
                    // Other command types arrive in later milestones.
                    return false;
            }
        }
    }
}
