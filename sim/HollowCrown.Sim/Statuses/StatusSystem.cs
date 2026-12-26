using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Statuses
{
    /// <summary>
    /// Runs timed things on units at the start of each tick: pulses damage over time (a dead unit stops taking it),
    /// then removes statuses and shields that end on this tick, with the stat modifiers of timed stat changes. Blocking (stun, root, …) needs no work here: other systems ask the unit.
    /// </summary>
    public sealed class StatusSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Statuses;
        public string Name => "statuses";

        public void Tick(World world)
        {
            long tick = world.Tick;
            foreach (Unit unit in world.Units)
            {
                StatusList statuses = unit.Statuses;
                for (int i = 0; i < statuses.Count; i++)
                {
                    StatusInstance s = statuses.At(i);
                    if (s.Kind != StatusKind.DamageOverTime) continue;
                    if (s.NextPulseTick > tick || s.NextPulseTick > s.ExpiresAt || unit.Health <= 0f) continue;

                    statuses.SetNextPulse(i, s.NextPulseTick + s.IntervalTicks);
                    world.Units.TryGet(s.Caster, out Unit? caster);
                    world.Combat.Deal(caster, unit, s.DamageType, s.Magnitude, s.Ability);
                }

                for (int i = 0; i < statuses.Count; i++)
                {
                    StatusInstance s = statuses.At(i);
                    if (s.Kind == StatusKind.StatModifier && s.ExpiresAt <= tick && unit.Stats.RemoveSource(s.Source) > 0)
                        unit.ClampHealth();
                }
                statuses.RemoveExpired(tick);
                if (unit.Corrosion.Splashes > 0 && tick >= unit.Corrosion.HealsAtTick) unit.Corrosion.Clear();
                unit.Shields.RemoveExpired(tick);
            }
        }
    }
}
