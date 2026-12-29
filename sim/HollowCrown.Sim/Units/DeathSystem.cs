using HollowCrown.Sim.Economy;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Runs at the end of each tick, after the economy system has paid for this tick's kills. Units killed this tick lose their order, wind-up, displacement, statuses and
    /// shields; Claimants then wait <see cref="Progression.RespawnSeconds"/> and everyone else is removed from the
    /// match. A Claimant whose timer is up returns at its respawn point with full health and resource, at the end
    /// of the tick its timer names, ready to act on the next.
    /// </summary>
    public sealed class DeathSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Cleanup;
        public string Name => "deaths";

        public void Tick(World world)
        {
            long tick = world.Tick;
            foreach (Unit unit in world.Units)
            {
                if (!unit.IsDead) continue;
                if (unit.IsOther)
                {
                    if (!unit.DeathProcessed && unit.IsLikeness) world.Fallen.Add(world, unit);
                    if (!unit.DeathProcessed) unit.ClearCombatState();
                    unit.DeathProcessed = true; // the first body dies and rises for all of them
                    continue;
                }

                if (!unit.DeathProcessed)
                {
                    unit.DeathProcessed = true;
                    world.Score.Died(unit, tick);
                    unit.ClearCombatState();
                    if (unit.Role == UnitRole.Claimant)
                        unit.RespawnAtTick = tick + SimInfo.SecondsToTicks(Progression.RespawnSeconds(unit.Stats.Level));
                    else if (unit.Role == UnitRole.Expendable || unit.Role == UnitRole.Device)
                    {
                        if (unit.Role == UnitRole.Expendable) world.Fallen.Add(world, unit);
                        world.Units.Despawn(unit.Id); // safe: the enumerator only reads slot flags
                    }
                    continue;
                }

                if (unit.Role == UnitRole.Claimant && tick >= unit.RespawnAtTick) Respawn(unit);
            }
        }

        private static void Respawn(Unit unit)
        {
            unit.IsDead = false;
            unit.DeathProcessed = false;
            unit.Killer = UnitId.None;
            unit.RespawnAtTick = 0;
            unit.Position = unit.RespawnPoint;
            unit.RestoreFullHealth();
            unit.RestoreFullResource();
            for (int b = 1; b < unit.BodyCount; b++)
            {
                Unit other = unit.BodyAt(b)!;
                if (other.IsLikeness) continue;
                other.DeathProcessed = false;
                BodySystem.Bring(other);
            }
        }
    }
}
