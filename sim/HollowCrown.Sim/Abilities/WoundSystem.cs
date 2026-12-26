using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Rolf's wounds (<see cref="WoundEffect"/>) hurt by the metre walked: once for every whole one. Being thrown is not
    /// walking, nor is a dash or a step out of the world: whoever stands still, or gets away in one bound, bleeds nothing.
    /// </summary>
    public sealed class WoundSystem : ISimSystem
    {
        /// <summary>Nobody walks this far in a tick.</summary>
        private const float Stride = 0.6f;

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "wounds";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                WoundState wound = unit.Wound;
                if (!wound.IsOpen) continue;
                if (unit.IsDead || world.Tick >= wound.ClosesAt)
                {
                    wound.Clear();
                    continue;
                }
                float step = Vec2.Distance(unit.Position, wound.LastPlace);
                wound.LastPlace = unit.Position;
                if (step > Stride || unit.Displacement.IsActive || unit.Hidden.IsActive) continue;
                wound.Walked += step;
                if (wound.Walked < 1f) continue;
                wound.Walked -= 1f;
                world.Units.TryGet(wound.By, out Unit? butcher);
                world.Combat.Deal(butcher, unit, DamageType.Physical, wound.PerMetre, wound.Ability);
            }
        }
    }
}
