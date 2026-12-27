using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Rise", "range": 14, "onRise": [ … ] }</c>. Wilmot goes down where he stands and comes up out of the one of his
    /// graves nearest to where he aimed, no further than <see cref="Range"/> from him; it is filled in, and these happen about him.
    /// Without such a grave it is not cast.
    /// </summary>
    public sealed class RiseEffect : IFootEffect, INeedEffect
    {
        public bool MovesCaster => true;
        public RankedValue Range { get; private set; }
        public IEffect[] OnRise { get; private set; } = Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            Unit caster = ctx.Caster;
            if (!caster.CanMove(ctx.World.Tick)) return; // rooted, stunned or knocked up
            Unit? grave = Grave(ctx);
            if (grave == null) return;
            Vec2 at = grave.Position;
            ctx.World.Units.Despawn(grave.Id);
            StepEffect.Put(ctx.World, caster, at);
            var up = new EffectContext(ctx.World, caster, ctx.Rank, caster.Position, null);
            for (int i = 0; i < OnRise.Length; i++) OnRise[i].Apply(up);
        }

        public bool IsMet(in EffectContext ctx) => Grave(ctx) != null;

        private Unit? Grave(in EffectContext ctx)
        {
            Unit caster = ctx.Caster;
            Unit? grave = null;
            float range = Range.At(ctx.Rank);
            foreach (Unit unit in ctx.World.Units)
            {
                if (unit.Summon.Kind != SummonKind.Grave || unit.Summon.Owner != caster.Id || unit.IsDead || Vec2.Distance(unit.Position, caster.Position) > range) continue;
                if (grave == null || Vec2.DistanceSquared(unit.Position, ctx.Point) < Vec2.DistanceSquared(grave.Position, ctx.Point)) grave = unit;
            }
            return grave;
        }

        public static RiseEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new RiseEffect { Range = r.RequireRanked("range"), OnRise = registry.ParseList(r, "onRise") };
            if (effect.Range.Min <= 0f) r.Error("range must be positive");
            return effect;
        }
    }
}
