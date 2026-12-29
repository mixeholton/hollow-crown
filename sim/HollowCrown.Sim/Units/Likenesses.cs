using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// What a Claimant does with her likenesses (<see cref="Unit.IsLikeness"/>). The rule all of it keeps: the other side is told
    /// nothing that an honest player could not see. Whoever of it was after one of her bodies is, when the ids are dealt out
    /// anew, after the one that goes by that id now, for he sees no other.
    /// </summary>
    public static class Likenesses
    {
        /// <summary>How far from where she stood she and those she calls stand.</summary>
        public const float Ring = 0.8f;

        /// <summary>The nearest to a point that is there; null for none.</summary>
        public static Unit? Nearest(Unit first, Vec2 at)
        {
            Unit? best = null;
            for (int b = 1; b < Unit.MaxBodies; b++)
                if (first.BodyAt(b) is { IsLikeness: true, IsAway: false } body &&
                    (best == null || Vec2.DistanceSquared(body.Position, at) < Vec2.DistanceSquared(best.Position, at))) best = body;
            return best;
        }

        /// <summary>Calls so many, first those that are away, then the ones that would fade soonest; nobody can tell who of them went where.</summary>
        public static void Call(World world, Unit first, int count, long lasts)
        {
            Unit? one = count > 0 ? Next(first, null) : null, two = one != null && count > 1 ? Next(first, one) : null;
            if (one == null) return;
            int all = two == null ? 2 : 3;
            Unit At(int i) => i == 0 ? first : i == 1 ? one : two!;

            Span<UnitId> before = stackalloc UnitId[Unit.MaxBodies], ids = stackalloc UnitId[Unit.MaxBodies];
            for (int i = 0; i < all; i++) before[i] = ids[i] = At(i).Guise;
            for (int i = all - 1; i > 0; i--)
            {
                int j = world.Rng.NextInt(i + 1);
                (ids[i], ids[j]) = (ids[j], ids[i]);
            }

            Vec2 center = first.Position;
            float turn = world.Rng.NextFloat() * 2f * MathF.PI;
            for (int i = 0; i < all; i++)
            {
                Unit body = At(i);
                if (i > 0) body.Come(world.Tick + lasts);
                float angle = turn + 2f * MathF.PI * i / all;
                StepEffect.Put(world, body, center + new Vec2(MathF.Cos(angle), MathF.Sin(angle)) * Ring);
                body.Guise = ids[i];
                if (i > 0) body.Order = body.Order.Beside(body.Position - first.Position); // so that they do not jostle for one place
            }

            Span<UnitId> was = stackalloc UnitId[Unit.MaxBodies], now = stackalloc UnitId[Unit.MaxBodies];
            for (int i = 0; i < all; i++)
            {
                was[i] = At(i).Id;
                for (int j = 0; j < all; j++) if (ids[j] == before[i]) now[i] = At(j).Id;
            }
            Follow(world, first.Team, was.Slice(0, all), now.Slice(0, all));
        }

        private static Unit? Next(Unit first, Unit? but)
        {
            Unit? best = null;
            for (int b = 1; b < Unit.MaxBodies; b++)
                if (first.BodyAt(b) is { IsLikeness: true } body && body != but &&
                    (best == null || (body.IsAway && !best.IsAway) || (body.IsAway == best.IsAway && body.FadesAtTick < best.FadesAtTick))) best = body;
            return best;
        }

        /// <summary>She is the likeness from now on, and it is she; the other side sees nothing of it.</summary>
        internal static void Trade(World world, Unit first, Unit likeness)
        {
            Unit.TradePlaces(first, likeness);
            Span<UnitId> was = stackalloc UnitId[2], now = stackalloc UnitId[2];
            (was[0], was[1]) = (now[1], now[0]) = (first.Id, likeness.Id);
            Follow(world, first.Team, was, now);
        }

        /// <summary>Her likenesses are seen to cast with her, and what they do so does something, if less. Nobody is seen to cast what is secret.</summary>
        internal static void CastToo(World world, Unit first, int slot, AbilityDefinition ability, int rank, Vec2 point, Unit? target, long windup)
        {
            for (int b = 1; b < first.BodyCount; b++)
            {
                if (!(first.BodyAt(b) is { IsLikeness: true, IsAway: false } body) || body.Casting.IsActive || body.Displacement.IsActive || !body.CanCast(world.Tick)) continue;
                Vec2 toAim = point - body.Position;
                if (toAim.LengthSquared > 0f) body.Facing = toAim.Normalized;
                body.AfterCast = body.Order.Type == OrderType.Cast ? body.AfterCast : body.Order;
                body.Order = UnitOrder.CastAbility(slot, point, target?.Id ?? UnitId.None);
                body.Act = first.Act;
                world.Casts.Begin(body, ability, rank, point, target, world.Tick, windup);
                // One whose turn is after hers winds up for this tick yet.
                body.Casting.Start(slot, body.Position, point, target?.Id ?? UnitId.None, Math.Max(1, windup + (body.Id.Index > first.Id.Index ? 1 : 0)));
            }
        }

        /// <summary>Whoever of the others was after one goes on after what he took it for.</summary>
        private static void Follow(World world, TeamId hers, ReadOnlySpan<UnitId> was, ReadOnlySpan<UnitId> now)
        {
            foreach (Unit unit in world.Units)
            {
                if (unit.Team == hers) continue;
                unit.Order = Follow(unit.Order, was, now);
                unit.AfterCast = Follow(unit.AfterCast, was, now);
                if (unit.HeldCast.IsActive) unit.HeldCast = new HeldCast(Follow(unit.HeldCast.Order, was, now), unit.HeldCast.UntilTick, unit.HeldCast.IsOvertaken);
                if (unit.Casting.IsActive) unit.Casting.Follow(Follow(unit.Casting.Target, was, now));
                unit.LastAttacker = Follow(unit.LastAttacker, was, now);
                unit.Brain.HeatedBy = Follow(unit.Brain.HeatedBy, was, now);
                for (int i = 0; i < unit.Brain.Struck.Count; i++) unit.Brain.Struck.Rename(i, Follow(unit.Brain.Struck.Who(i), was, now));
            }
            foreach (Projectile shot in world.Projectiles)
                if (shot.Team != hers) shot.Target = Follow(shot.Target, was, now);
        }

        private static UnitOrder Follow(UnitOrder order, ReadOnlySpan<UnitId> was, ReadOnlySpan<UnitId> now) =>
            order.Target.IsNone ? order : order.WithTarget(Follow(order.Target, was, now));

        private static UnitId Follow(UnitId id, ReadOnlySpan<UnitId> was, ReadOnlySpan<UnitId> now)
        {
            for (int i = 0; i < was.Length; i++) if (was[i] == id) return now[i];
            return id;
        }
    }
}
