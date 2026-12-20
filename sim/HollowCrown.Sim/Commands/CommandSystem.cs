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
            }
            queue.Clear();
        }

        private static bool TryApply(World world, in Command command)
        {
            if (!world.Units.TryGet(command.Unit, out Unit? unit) || unit.IsDead)
                return false; // the dead give no orders (shopping while dead arrives with Regalia)

            switch (command.Type)
            {
                case CommandType.Move:
                    if (!command.Point.IsFinite) return false;
                    unit.Order = UnitOrder.MoveTo(command.Point);
                    return true;

                case CommandType.Attack:
                    if (!world.Units.TryGet(command.Target, out Unit? target)) return false;
                    if (target == unit || target.Team == unit.Team || target.IsDead) return false;
                    unit.Order = UnitOrder.AttackUnit(target.Id);
                    return true;

                case CommandType.Cast:
                    // Only the shape is checked here; whether the cast can happen is the casting system's call.
                    if (!AbilitySlots.IsValidSlot(command.Slot) || !command.Point.IsFinite) return false;
                    if (unit.Abilities[command.Slot].Definition == null) return false;
                    unit.Order = UnitOrder.CastAbility(command.Slot, command.Point, command.Target);
                    return true;
                case CommandType.Stop:
                    unit.Order = UnitOrder.None;
                    return true;

                default:
                    // Other command types arrive in later milestones.
                    return false;
            }
        }
    }
}
