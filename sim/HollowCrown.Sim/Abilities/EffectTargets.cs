using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    public enum AreaShape : byte { None, Circle, Line }

    /// <summary>Which units an effect touches, relative to the caster's team. Neutral units are enemies of both teams.</summary>
    public enum Affects : byte { Enemies, Allies, All }

    /// <summary>
    /// Where an effect lands. No area: the aimed unit, or the caster for self-cast. Circle: around the aimed point
    /// (the caster for self-cast). Line: from the caster toward the aimed point. A unit counts if any part of it
    /// is inside.
    /// </summary>
    public readonly struct Area
    {
        public readonly AreaShape Shape;
        public readonly float Radius;
        public readonly float Length;
        public readonly float Width;

        public Area(AreaShape shape, float radius, float length, float width)
        {
            Shape = shape;
            Radius = radius;
            Length = length;
            Width = width;
        }

        public static Area Read(ObjectReader owner)
        {
            ObjectReader? r = owner.OptionalObject("area");
            if (r == null || !r.IsObject) return default;

            AreaShape shape = r.RequireEnum<AreaShape>("shape");
            var area = default(Area);
            switch (shape)
            {
                case AreaShape.Circle:
                    area = new Area(shape, r.RequireFloat("radius"), 0f, 0f);
                    if (area.Radius <= 0f) r.Error("radius must be positive");
                    break;
                case AreaShape.Line:
                    area = new Area(shape, 0f, r.RequireFloat("length"), r.RequireFloat("width"));
                    if (area.Length <= 0f || area.Width <= 0f) r.Error("length and width must be positive");
                    break;
                case AreaShape.None:
                    r.Error("shape must be Circle or Line");
                    break;
            }
            r.ReportUnknownProperties();
            return area;
        }
    }

    /// <summary>Finds the units an effect applies to. Allocation-free: fills a caller-owned list.</summary>
    public static class EffectTargets
    {
        /// <summary>Whoever is there with two bodies is there once: a kindness, or a change of the stats they share, is not doubled.</summary>
        /// <param name="health">It goes to health or shields: a body with its own takes it for itself.</param>
        public static void Once(List<Unit> targets, bool health = false)
        {
            int kept = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                bool told = false;
                for (int j = 0; j < kept && !told; j++)
                {
                    told = targets[j].Whole == targets[i].Whole && !(health && targets[i].HasOwnHealth);
                    if (told && targets[j].IsLikeness) targets[j] = targets[i]; // her rather than what only looks like her
                }
                if (!told) targets[kept++] = targets[i];
            }
            targets.RemoveRange(kept, targets.Count - kept);
        }

        /// <summary>Whoever a kindness to health or shields goes to: each once (<see cref="Once"/>), but what somebody does for itself alone is for each of its bodies with its own health.</summary>
        public static void CollectKind(in EffectContext ctx, in Area area, Affects affects, List<Unit> results)
        {
            Collect(ctx, area, affects, results);
            Once(results, health: true);
            if (area.Shape != AreaShape.None || !ctx.Caster.HasOwnHealth || results.Count != 1 || results[0] != ctx.Caster) return;
            for (int b = 0; b < Unit.MaxBodies; b++)
                if (ctx.Caster.BodyAt(b) is Unit body && body != ctx.Caster && !body.IsAway) results.Add(body);
        }

        public static void Collect(in EffectContext ctx, in Area area, Affects affects, List<Unit> results)
        {
            results.Clear();
            Unit caster = ctx.Caster;

            if (area.Shape == AreaShape.None)
            {
                Unit single = ctx.Target ?? caster;
                if (IsAffected(caster, single, affects) && !Swallowed(ctx, single)) results.Add(single);
                return;
            }

            Vec2 origin = ctx.From.Position;
            Vec2 direction = (ctx.Point - origin).Normalized;
            if (direction == Vec2.Zero) direction = ctx.From.Facing;

            // Broad phase from the spatial index (slot order), then the exact shape test, compacting in place.
            if (area.Shape == AreaShape.Circle) ctx.World.Spatial.QueryCircle(ctx.Point, area.Radius, results);
            else ctx.World.Spatial.QuerySegment(origin, origin + direction * area.Length, area.Width * 0.5f, results);

            int kept = 0;
            for (int i = 0; i < results.Count; i++)
            {
                Unit unit = results[i];
                if (!IsAffected(caster, unit, affects)) continue;
                if (area.Shape != AreaShape.Circle && !InLine(origin, direction, area, unit)) continue;
                if (Swallowed(ctx, unit)) continue;
                results[kept++] = unit;
            }
            results.RemoveRange(kept, results.Count - kept);
        }

        /// <summary>
        /// Whether what an enemy's ability does to this unit is lost in one of Hob's plates (<see cref="PlateState"/>): asked only
        /// of whom it does land on, for it breaks the plate. What finds its target by itself asks here.
        /// </summary>
        public static bool Swallowed(in EffectContext ctx, Unit unit) =>
            unit.Plates.Most > 0 && !ctx.IsBlow && unit.Team != ctx.Caster.Team && unit.Plates.Swallows(ctx.Caster, ctx.World.Tick);

        private static bool InLine(Vec2 origin, Vec2 direction, in Area area, Unit unit)
        {
            Vec2 offset = unit.Position - origin;
            float along = offset.X * direction.X + offset.Y * direction.Y;
            if (along < -unit.Radius || along > area.Length + unit.Radius) return false;
            float across = offset.X * direction.Y - offset.Y * direction.X;
            return (across < 0 ? -across : across) <= area.Width * 0.5f + unit.Radius;
        }

        private static bool IsAffected(Unit caster, Unit unit, Affects affects) => Matches(caster.Team, unit, affects);

        /// <summary>True if <paramref name="unit"/> is alive and on the side <paramref name="affects"/> picks for <paramref name="team"/>.</summary>
        public static bool Matches(TeamId team, Unit unit, Affects affects)
        {
            if (!unit.IsAlive || unit.IsDead || unit.Health <= 0f || unit.Hidden.IsActive) return false; // nothing reaches inside a Levy
            if (unit.Role == UnitRole.Device) return unit.Summon.Kind == Summons.SummonKind.Doll && affects == Affects.Enemies && unit.Team != team; // only a blow breaks a device
            switch (affects)
            {
                case Affects.Enemies: return unit.Team != team;
                case Affects.Allies: return unit.Team == team;
                default: return true;
            }
        }
    }
}
