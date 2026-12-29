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

                if (p.Kind == ProjectileKind.Homing) StepHoming(world, p, _nearby);
                else StepLine(world, p, _nearby);
            }
        }

        private static void StepHoming(World world, Projectile p, List<Unit> nearby)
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
                bool struck = target.Role != UnitRole.Device && target.Role != UnitRole.Structure; // from stone nothing springs
                if (p.HasSprung) world.Combat.Deal(source, target, p.DamageType, p.Amount);
                else AttackSystem.Hit(world, source, target, p.Amount, p.Bursts); // homing projectiles are auto-attacks
                world.Projectiles.Despawn(p);
                if (p.Springs > 0 && struck && source != null) SpringOn(world, source, target, p.Speed, p.Amount, p.Springs - 1, nearby);
                return;
            }

            p.Position += toTarget * (step / distance);
        }

        /// <summary>Tamsin's nail goes on to the enemy nearest to whom it struck, that her side sees.</summary>
        private static void SpringOn(World world, Unit source, Unit from, float speed, float amount, int springs, List<Unit> nearby)
        {
            world.Spatial.QueryCircle(from.Position, source.Spring.Reach, nearby);
            Unit? best = null;
            float bestDistance = 0f;
            for (int i = 0; i < nearby.Count; i++)
            {
                Unit u = nearby[i];
                if (u == from || !EffectTargets.Matches(source.Team, u, Affects.Enemies) || u.Role == UnitRole.Structure || !world.CanSee(source.Team, u)) continue;
                float distance = from.EdgeDistanceTo(u);
                if (!Ai.Targeting.Beats(0, distance, u, 0, bestDistance, best)) continue;
                best = u;
                bestDistance = distance;
            }
            if (best != null) world.Projectiles.SpringOn(source, from.Position, best, speed, amount * source.Spring.ShareAt(world.Tick), springs);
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
            if (world.Terrain.Count > 0 && world.Terrain.FirstHit(start, p.Direction, step, out float wallAt, p.Team))
            {
                step = wallAt; // hits before the wall still land; the wall stops the rest
                p.RangeLeft = step;
                p.Returns = false;
            }
            if (world.MapWalls != null && world.MapWalls.FirstHit(start, p.Direction, step, out float mapWallAt))
            {
                step = mapWallAt; // the map's own walls stop it the same way
                p.RangeLeft = step;
                p.Returns = false;
            }

            Unit? glass = p.Leap > 0f ? GlassOnTheWay(world, p, start, ref step) : null;
            while (p.HitsLeft > 0)
            {
                Unit? next = FindNextHit(world, p, caster, start, step, nearby, out float along);
                if (next == null) break;

                p.RecordHit(next.Id);
                p.HitsLeft--;
                var ctx = new EffectContext(world, caster, p.Rank, next.Position, next, strength: p.Strength);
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
            if (glass != null) LeapOn(world, p, glass, nearby);
            if (p.RangeLeft > 0f) return;
            if (p.Returns) p.SwingBack(caster.Position);
            else world.Projectiles.Despawn(p);
        }

        /// <summary>The caster's own looking-glass that this tick's path meets, and the step cut short there; null for none.</summary>
        private static Unit? GlassOnTheWay(World world, Projectile p, Vec2 start, ref float step)
        {
            Unit? found = null;
            foreach (Unit unit in world.Units)
            {
                if (unit.Summon.Kind != Summons.SummonKind.Glass || unit.Summon.Owner != p.Source || unit.IsDead) continue;
                Vec2 offset = unit.Position - start;
                float along = offset.X * p.Direction.X + offset.Y * p.Direction.Y, reach = p.Width * 0.5f + unit.Radius;
                if (along < 0f || along > step || Vec2.DistanceSquared(unit.Position, start + p.Direction * along) > reach * reach) continue;
                found = unit;
                step = along;
            }
            return found;
        }

        /// <summary>From the glass at the nearest enemy its side sees that it has not struck yet; straight on if there is none.</summary>
        private static void LeapOn(World world, Projectile p, Unit glass, List<Unit> nearby)
        {
            world.Spatial.QueryCircle(glass.Position, p.Leap, nearby);
            Unit? best = null;
            float bestDistance = 0f;
            for (int i = 0; i < nearby.Count; i++)
            {
                Unit u = nearby[i];
                if (!EffectTargets.Matches(p.Team, u, Affects.Enemies) || u.Role == UnitRole.Structure || p.HasHit(u.Id) || !world.CanSee(p.Team, u)) continue;
                float distance = glass.EdgeDistanceTo(u);
                if (!Ai.Targeting.Beats(0, distance, u, 0, bestDistance, best)) continue;
                best = u;
                bestDistance = distance;
            }
            if (best == null || best.Position == glass.Position) return;
            p.Position = glass.Position;
            p.Direction = (best.Position - glass.Position).Normalized;
            p.RangeLeft = p.Leap;
            p.Leap = 0f;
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
