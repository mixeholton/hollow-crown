using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Likeness", "count": 1, "duration": 8 }</c>. So many of the caster's likenesses step out of her, for so many
    /// seconds; those that are there already are called again (<see cref="Likenesses.Call"/>).
    /// </summary>
    public sealed class LikenessEffect : IEffect
    {
        public int Count { get; private set; } = 1;
        public RankedValue Duration { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            if (ctx.Caster.IsLikeness || ctx.Caster.IsDead) return; // it has none of its own
            Likenesses.Call(ctx.World, ctx.Caster, Count, SimInfo.SecondsToTicks(Duration.At(ctx.Rank)));
        }

        public static LikenessEffect Read(ObjectReader r)
        {
            var effect = new LikenessEffect { Count = r.OptionalInt("count", 1), Duration = r.RequireRanked("duration") };
            if (effect.Count < 1 || effect.Count >= Unit.MaxBodies) r.Error($"count must be 1 to {Unit.MaxBodies - 1}");
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            return effect;
        }
    }

    /// <summary>
    /// <c>{ "type": "Trade" }</c>. The caster and the likeness nearest to where she points are the other from now on: place,
    /// health and all it was doing (<see cref="Likenesses.Trade"/>). Without one there is no cast.
    /// </summary>
    public sealed class TradeEffect : INeedEffect
    {
        public bool IsMet(in EffectContext ctx) => Likenesses.Nearest(ctx.Caster, ctx.Point) != null;

        public void Apply(in EffectContext ctx)
        {
            if (Likenesses.Nearest(ctx.Caster, ctx.Point) is Unit likeness) Likenesses.Trade(ctx.World, ctx.Caster, likeness);
        }

        public static TradeEffect Read(ObjectReader r) => new TradeEffect();
    }
}
