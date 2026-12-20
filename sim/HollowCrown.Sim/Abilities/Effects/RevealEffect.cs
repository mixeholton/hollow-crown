using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Reveal", "radius": 7, "duration": 6 }</c>. Lights a lantern: the caster's team sees a circle
    /// around the aimed point for the duration, whoever stands there (see <see cref="Vision.VisionSources"/>).
    /// </summary>
    public sealed class RevealEffect : IEffect
    {
        public RankedValue Radius { get; private set; }
        public RankedValue Duration { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            long expires = ctx.World.Tick + System.Math.Max(1, SimInfo.SecondsToTicks(Duration.At(ctx.Rank)));
            ctx.World.Lanterns.Add(ctx.Caster.Team, ctx.Point, Radius.At(ctx.Rank), expires);
        }

        public static RevealEffect Read(ObjectReader r)
        {
            var effect = new RevealEffect { Radius = r.RequireRanked("radius"), Duration = r.RequireRanked("duration") };
            if (effect.Radius.Min <= 0f || effect.Duration.Min <= 0f) r.Error("radius and duration must be positive");
            return effect;
        }
    }
}
