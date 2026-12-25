using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Tie", "reach": 6, "snap": 8, "share": 0.3, "duration": 5 }</c>. Isolde's thread (<see cref="ThreadState"/>) from
    /// the aimed enemy to the nearest other one of its side within <see cref="Reach"/> that her side sees, a Claimant before
    /// anyone else; with nobody there, none. With an <c>"area"</c>, all in it are tied in a ring, each to the next.
    /// </summary>
    public sealed class TieEffect : IAreaEffect
    {
        public RankedValue Reach { get; private set; }
        public float Snap { get; private set; }
        public RankedValue Share { get; private set; }
        public RankedValue Duration { get; private set; }
        public Area Area { get; private set; }
        public Affects Affects => Affects.Enemies;

        public void Apply(in EffectContext ctx)
        {
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            for (int i = targets.Count - 1; i >= 0; i--) if (!targets[i].CanOwe) targets.RemoveAt(i);
            if (Area.Shape == AreaShape.None && targets.Count == 1)
            {
                Unit? other = Nearest(ctx, targets[0]);
                if (other != null && !EffectTargets.Swallowed(ctx, other)) targets.Add(other);
            }
            if (targets.Count < 2) return;
            long lasts = SimInfo.SecondsToTicks(Duration.At(ctx.Rank));
            for (int i = 0; i < targets.Count; i++)
            {
                targets[i].Thread.Tie(targets[(i + 1) % targets.Count], ctx.Caster.Id, Share.At(ctx.Rank), Snap, ctx.World.Tick + lasts, lasts);
                ctx.World.Score.Acted(ctx.Caster, targets[i], ctx.World.Tick);
            }
        }

        private Unit? Nearest(in EffectContext ctx, Unit from)
        {
            List<Unit> near = ctx.World.ArcBuffer;
            float reach = Reach.At(ctx.Rank);
            ctx.World.Spatial.QueryCircle(from.Position, reach, near);
            Unit? best = null;
            for (int i = 0; i < near.Count; i++)
            {
                Unit u = near[i];
                if (u == from || u.Team != from.Team || !u.CanOwe || !EffectTargets.Matches(ctx.Caster.Team, u, Affects.Enemies)) continue;
                if (Vec2.Distance(u.Position, from.Position) > reach || !ctx.World.CanSee(ctx.Caster.Team, u)) continue;
                if (best == null || Before(u, best, from.Position)) best = u;
            }
            return best;
        }

        /// <summary>A Claimant first, then the nearer; the lower slot when nothing else tells them apart.</summary>
        private static bool Before(Unit a, Unit b, Vec2 from)
        {
            bool first = a.Role == UnitRole.Claimant, second = b.Role == UnitRole.Claimant;
            return first != second ? first : Vec2.DistanceSquared(a.Position, from) < Vec2.DistanceSquared(b.Position, from);
        }

        public static TieEffect Read(ObjectReader r)
        {
            var effect = new TieEffect
            {
                Reach = r.RequireRanked("reach"),
                Snap = r.RequireFloat("snap"),
                Share = r.RequireRanked("share"),
                Duration = r.RequireRanked("duration"),
                Area = Area.Read(r),
            };
            if (effect.Reach.Min <= 0f || effect.Snap < effect.Reach.Max || effect.Duration.Min <= 0f) r.Error("reach and duration must be positive and snap no less than reach");
            if (effect.Share.Min <= 0f || effect.Share.Max > 1f) r.Error("share must be above 0 and at most 1");
            return effect;
        }
    }

    /// <summary>
    /// <c>{ "type": "Tighten", "speed": 16, "onMeet": [ … ] }</c>. Everyone the caster has tied is thrown to the middle of its thread,
    /// which is then gone, and suffers these.
    /// </summary>
    public sealed class TightenEffect : IEffect
    {
        public float Speed { get; private set; }
        public IEffect[] OnMeet { get; private set; } = Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            World world = ctx.World;
            List<Unit> tied = world.StruckBuffer;
            tied.Clear();
            foreach (Unit unit in world.Units)
                if (unit.Thread.Weaver == ctx.Caster.Id && !unit.IsDead) tied.Add(unit);
            for (int i = 0; i < tied.Count; i++) Pull(ctx, tied[i]);
        }

        private void Pull(in EffectContext ctx, Unit unit)
        {
            Unit? other = unit.Thread.LivingOther;
            unit.Thread.Clear();
            if (other == null || unit.Hidden.IsActive || EffectTargets.Swallowed(ctx, unit)) return;
            Vec2 way = other.Position - unit.Position;
            float gap = way.Length - unit.Radius - other.Radius;
            if (gap > 0f) unit.Displacement.Start(DisplacementKind.Knockback, way * (1f / way.Length), Speed, gap * 0.5f);
            var meets = new EffectContext(ctx.World, ctx.Caster, ctx.Rank, unit.Position, unit);
            for (int i = 0; i < OnMeet.Length; i++) OnMeet[i].Apply(meets);
        }

        public static TightenEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new TightenEffect { Speed = r.RequireFloat("speed"), OnMeet = registry.ParseList(r, "onMeet") };
            if (!(effect.Speed > 0f)) r.Error("speed must be positive");
            return effect;
        }
    }
}
