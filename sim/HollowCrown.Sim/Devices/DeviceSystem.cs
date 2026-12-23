using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Devices
{
    /// <summary>
    /// What stands set down: each goes when its time is up, and a trap is sprung by the first enemy Claimant who comes
    /// near enough once it is armed (Levies and monsters walk over it). What it does is its owner's doing, so the owner
    /// is paid for a kill, alive or fallen.
    /// </summary>
    public sealed class DeviceSystem : ISimSystem
    {
        private readonly List<Unit> _near = new List<Unit>(64); // the effects themselves use World.TargetBuffer

        public SimPhase Phase => SimPhase.Areas;
        public string Name => "devices";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                DeviceDefinition? device = unit.Device.Definition;
                if (device == null || unit.IsDead) continue;
                long stood = world.Tick - unit.Device.SetAtTick;
                if (stood >= device.LastsTicks || !world.Units.TryGet(unit.Device.Owner, out Unit? owner))
                {
                    world.Units.Despawn(unit.Id); // safe: the enumerator only reads slot flags
                    continue;
                }
                if (!device.IsTrap || stood < device.ArmTicks) continue;
                Unit? victim = NearestEnemy(world, unit, device.TrapReach);
                if (victim == null) continue;
                var ctx = new EffectContext(world, owner, 1, unit.Position, victim);
                for (int i = 0; i < device.OnSprung.Length; i++) device.OnSprung[i].Apply(ctx);
                world.Units.Despawn(unit.Id);
            }
        }

        private Unit? NearestEnemy(World world, Unit trap, float reach)
        {
            world.Spatial.QueryCircle(trap.Position, reach, _near);
            Unit? best = null;
            float bestDistance = 0f;
            for (int i = 0; i < _near.Count; i++)
            {
                Unit u = _near[i];
                if (u.Role != UnitRole.Claimant || !EffectTargets.Matches(trap.Team, u, Affects.Enemies)) continue;
                float distance = trap.EdgeDistanceTo(u);
                if (!Ai.Targeting.Beats(0, distance, u, 0, bestDistance, best)) continue;
                best = u;
                bestDistance = distance;
            }
            return best;
        }
    }
}
