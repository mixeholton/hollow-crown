using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Moves projectiles and resolves their hits. New projectiles start moving the tick after launch.
    /// Homing: chases its target; fizzles if the target is gone; still lands if the shooter died.
    /// Line: sweeps its path each tick and hits units in the order it reaches them, never the same unit twice; it
    /// vanishes after its last allowed hit or at the end of its range. Its effects need the caster, so a line
    /// projectile whose caster was removed from the match fizzles (a dead Claimant waiting to respawn still counts).
    /// </summary>
    public sealed class ProjectileSystem : ISimSystem
    {
        private const float StepSeconds = (float)SimInfo.SecondsPerTick;

        private List<Unit>? _nearby;

        public SimPhase Phase => SimPhase.Projectiles;
        public string Name => "projectiles";

        public void Tick(World world)
        {
            if (_nearby == null) _nearby = new List<Unit>(world.Units.Capacity);
            foreach (Projectile p in world.Projectiles)
            {
                if (p.JustSpawned)
                {
                    p.JustSpawned = false;
                    continue;
                }

                if (p.Kind == ProjectileKind.Homing) StepHoming(world, p);
                else StepLine(world, p, _nearby);
            }
        }

        private static void StepHoming(World world, Projectile p)
        {
            if (!world.Units.TryGet(p.Target, out Unit? target) || target.Health <= 0f)
            {
                world.Projectiles.Despawn(p);
                return;
            }

            Vec2 toTarget = target.Position - p.Position;
            float distance = toTarget.Length;
            float step = p.Speed * StepSeconds;

            if (distance - target.Radius <= step)
            {
                world.Units.TryGet(p.Source, out Unit? source);
                AttackSystem.Hit(world, source, target, p.Amount); // homing projectiles are auto-attacks
                world.Projectiles.Despawn(p);
                return;
            }

            p.Position += toTarget * (step / distance);
        }

        private static void StepLine(World world, Projectile p, List<Unit> nearby)
        {
            if (!world.Units.TryGet(p.Source, out Unit? caster))
            {
                world.Projectiles.Despawn(p);
                return;
            }

            float step = p.Speed * StepSeconds;
            if (step > p.RangeLeft) step = p.RangeLeft;
            Vec2 start = p.Position;
            if (world.Terrain.Count > 0 && world.Terrain.FirstHit(start, p.Direction, step, out float wallAt))
            {
                step = wallAt; // hits before the wall still land; the wall stops the rest
                p.RangeLeft = step;
            }
            if (world.MapWalls != null && world.MapWalls.FirstHit(start, p.Direction, step, out float mapWallAt))
            {
                step = mapWallAt; // the map's own walls stop it the same way
                p.RangeLeft = step;
            }

            while (p.HitsLeft > 0)
            {
                Unit? next = FindNextHit(world, p, caster, start, step, nearby, out float along);
                if (next == null) break;

                p.RecordHit(next.Id);
                p.HitsLeft--;
                var ctx = new EffectContext(world, caster, p.Rank, next.Position, next);
                IEffect[] effects = p.OnHit;
                for (int i = 0; i < effects.Length; i++) effects[i].Apply(ctx);

                if (p.HitsLeft == 0)
                {
                    p.Position = start + p.Direction * along;
                    world.Projectiles.Despawn(p);
                    return;
                }
            }

            p.Position = start + p.Direction * step;
            p.RangeLeft -= step;
            if (p.RangeLeft <= 0f) world.Projectiles.Despawn(p);
        }

        /// <summary>
        /// The unhit unit this tick's path reaches first: its body comes within half the projectile's width of the
        /// segment. Ties go to the lower slot, so the choice is deterministic.
        /// </summary>
        private static Unit? FindNextHit(World world, Projectile p, Unit caster, Vec2 start, float step, List<Unit> nearby, out float bestAlong)
        {
            Unit? best = null;
            bestAlong = float.MaxValue;
            float halfWidth = p.Width * 0.5f;
            Vec2 dir = p.Direction;

            world.Spatial.QuerySegment(start, start + dir * step, halfWidth, nearby);
            for (int i = 0; i < nearby.Count; i++)
            {
                Unit unit = nearby[i];
                if (unit == caster || !EffectTargets.Matches(p.Team, unit, p.Affects) || p.HasHit(unit.Id)) continue;

                Vec2 offset = unit.Position - start;
                float along = offset.X * dir.X + offset.Y * dir.Y;
                float clamped = along < 0f ? 0f : (along > step ? step : along);
                Vec2 closest = start + dir * clamped;
                float reach = halfWidth + unit.Radius;
                if (Vec2.DistanceSquared(unit.Position, closest) > reach * reach) continue;

                if (clamped < bestAlong)
                {
                    best = unit;
                    bestAlong = clamped;
                }
            }
            return best;
        }
    }
}
