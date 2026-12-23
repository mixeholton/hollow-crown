using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Devices
{
    /// <summary>
    /// Sets one of the caster's devices down at the aimed point (movement puts it beside a wall it was aimed at) as a
    /// unit of its side: one fewer carried. Not read from ability content: the catalogue makes one for each device.
    /// </summary>
    public sealed class SetDownEffect : IEffect
    {
        private readonly DeviceCatalogue _rules;

        internal SetDownEffect(DeviceDefinition device, DeviceCatalogue rules)
        {
            Device = device;
            _rules = rules;
        }

        public DeviceDefinition Device { get; }
        public int Standing => _rules.Standing;

        public void Apply(in EffectContext ctx)
        {
            World world = ctx.World;
            Unit owner = ctx.Caster;
            RemoveOldest(world, owner);
            if (world.Units.Count >= world.Units.Capacity || !owner.Abilities.Spend(Device.Slot)) return;

            Unit unit = world.Units.Spawn(owner.Team, ctx.Point, Device.Radius);
            unit.Role = UnitRole.Device;
            unit.Archetype = Device.Id;
            unit.Stats.SetBase(StatId.MaxHealth, Device.Blows);
            unit.SightRange = Device.Sight;
            unit.GoldBounty = _rules.Bounty;
            unit.Facing = owner.Facing;
            unit.Device.Set(Device, owner.Id, world.Tick);
            unit.RestoreFullHealth();
        }

        /// <summary>With as many standing as may, the one that has stood longest goes.</summary>
        private void RemoveOldest(World world, Unit owner)
        {
            Unit? oldest = null;
            int standing = 0;
            foreach (Unit unit in world.Units)
            {
                if (unit.Device.Definition != Device || unit.Device.Owner != owner.Id || unit.IsDead) continue;
                standing++;
                if (oldest == null || unit.TeamSerial < oldest.TeamSerial) oldest = unit;
            }
            if (standing >= _rules.Standing) world.Units.Despawn(oldest!.Id);
        }
    }
}
