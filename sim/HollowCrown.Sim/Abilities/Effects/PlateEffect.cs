using System;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary><c>{ "type": "Plate", "count": 1 }</c>. So many plates out of the kiln, never more than Hob can wear (<see cref="Units.PlateState"/>).</summary>
    public sealed class PlateEffect : IEffect
    {
        public RankedValue Count { get; private set; }

        public void Apply(in EffectContext ctx) =>
            ctx.Caster.Plates.Count = Math.Min(ctx.Caster.Plates.Most, ctx.Caster.Plates.Count + (int)Count.At(ctx.Rank));

        public static PlateEffect Read(ObjectReader r)
        {
            var effect = new PlateEffect { Count = r.OptionalRanked("count", 1f) };
            if (effect.Count.Min < 1f) r.Error("count must be from 1");
            return effect;
        }
    }
}
