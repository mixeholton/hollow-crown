using System.Collections.Generic;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "PutOut", "radius": 7 }</c>. Every device the enemy has set down around the aimed point is gone at
    /// once, seen or not (Vesper's Lantern: no small light and no trap outlasts hers).
    /// </summary>
    public sealed class PutOutEffect : IEffect
    {
        public RankedValue Radius { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            List<Unit> near = ctx.World.TargetBuffer;
            ctx.World.Spatial.QueryCircle(ctx.Point, Radius.At(ctx.Rank), near);
            for (int i = 0; i < near.Count; i++)
                if (near[i].Device.Definition != null && near[i].Team != ctx.Caster.Team && !near[i].IsDead) ctx.World.Units.Despawn(near[i].Id);
        }

        public static PutOutEffect Read(ObjectReader r)
        {
            var effect = new PutOutEffect { Radius = r.RequireRanked("radius") };
            if (effect.Radius.Min <= 0f) r.Error("radius must be positive");
            return effect;
        }
    }
}
