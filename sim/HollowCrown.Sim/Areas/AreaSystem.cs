using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Areas
{
    /// <summary>
    /// Pulses ground areas: on each due tick, every matching unit whose body touches the circle gets the area's
    /// effects, with that unit as the target and the centre as the point. Areas end at their end tick, or when their
    /// caster has been removed from the match. A tramplable area (a seed) is destroyed first if an enemy stands on it; a
    /// contested one (a standard) pulses only while its side holds the ground.
    /// </summary>
    public sealed class AreaSystem : ISimSystem
    {
        // Own buffer: the pulse effects themselves use World.TargetBuffer.
        private List<Unit>? _inside;

        public SimPhase Phase => SimPhase.Areas;
        public string Name => "areas";

        public void Tick(World world)
        {
            if (_inside == null) _inside = new List<Unit>(world.Units.Capacity);

            foreach (GroundArea area in world.Areas)
            {
                if (world.Tick >= area.EndTick || !world.Units.TryGet(area.Source, out Unit? caster))
                {
                    world.Areas.Despawn(area);
                    continue;
                }
                if (area.TrampleRadius > 0f && Trampled(world, area))
                {
                    world.Areas.Despawn(area);
                    continue;
                }
                if (world.Tick < area.NextPulseTick) continue;

                area.NextPulseTick += area.IntervalTicks;
                if (area.IsContested)
                {
                    int balance = Held(world, area, out bool alone);
                    if (alone) world.Areas.Despawn(area);
                    if (alone || balance < 0) continue;
                }
                Pulse(world, area, caster);
            }
        }

        /// <summary>
        /// The side's Claimants whose bodies touch the area, less the enemy's; <paramref name="enemiesAlone"/> if it has
        /// none there and the enemy has.
        /// </summary>
        private int Held(World world, GroundArea area, out bool enemiesAlone)
        {
            List<Unit> near = _inside!;
            world.Spatial.QueryCircle(area.Center, area.Radius, near);
            int own = 0, enemies = 0;
            for (int i = 0; i < near.Count; i++)
            {
                Unit u = near[i];
                if (u.Role != UnitRole.Claimant || !EffectTargets.Matches(area.Team, u, Affects.All)) continue;
                if (u.Team == area.Team) own++;
                else enemies++;
            }
            enemiesAlone = own == 0 && enemies > 0;
            return own - enemies;
        }

        /// <summary>True if an enemy of the area's team stands on it (body within the trample radius).</summary>
        private bool Trampled(World world, GroundArea area)
        {
            List<Unit> near = _inside!;
            world.Spatial.QueryCircle(area.Center, area.TrampleRadius, near);
            for (int i = 0; i < near.Count; i++)
                if (EffectTargets.Matches(area.Team, near[i], Affects.Enemies)) return true;
            return false;
        }

        private void Pulse(World world, GroundArea area, Unit caster)
        {
            List<Unit> inside = _inside!;
            world.Spatial.QueryCircle(area.Center, area.Radius, inside);
            int kept = 0;
            for (int i = 0; i < inside.Count; i++)
                if (EffectTargets.Matches(area.Team, inside[i], area.Affects)) inside[kept++] = inside[i];
            inside.RemoveRange(kept, inside.Count - kept);

            IEffect[] effects = area.OnPulse;
            for (int u = 0; u < inside.Count; u++)
            {
                var ctx = new EffectContext(world, caster, area.Rank, area.Center, inside[u]);
                for (int i = 0; i < effects.Length; i++) effects[i].Apply(ctx);
            }
        }
    }
}
