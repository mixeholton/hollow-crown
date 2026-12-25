using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "AllBlows", "duration": 5 }</c>. For so long every attack of the caster's that lands is all the
    /// blows of its rota at once (<see cref="Combat.BlowRota"/>): Piers's three arrowheads on one shaft.
    /// </summary>
    public sealed class AllBlowsEffect : IEffect
    {
        public RankedValue Duration { get; private set; }

        public void Apply(in EffectContext ctx) => ctx.Caster.Blows.AllUntil = ctx.World.Tick + SimInfo.SecondsToTicks(Duration.At(ctx.Rank));

        public static AllBlowsEffect Read(ObjectReader r)
        {
            var effect = new AllBlowsEffect { Duration = r.RequireRanked("duration") };
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            return effect;
        }
    }
}
