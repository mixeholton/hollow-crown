using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Grind", "share": 1, "holds": 0 }</c>. Rafe's blade is so much sharper at once, and for so many seconds
    /// nothing dulls it (<see cref="Units.EdgeState"/>).
    /// </summary>
    public sealed class GrindEffect : IEffect
    {
        public RankedValue Share { get; private set; }
        public RankedValue Holds { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            long holds = SimInfo.SecondsToTicks(Holds.At(ctx.Rank));
            ctx.Caster.Blade.Grind(Share.At(ctx.Rank), holds > 0 ? ctx.World.Tick + holds : 0);
        }

        public static GrindEffect Read(ObjectReader r)
        {
            var effect = new GrindEffect { Share = r.RequireRanked("share"), Holds = r.OptionalRanked("holds", 0f) };
            if (effect.Share.Min <= 0f || effect.Share.Max > 1f || effect.Holds.Min < 0f) r.Error("share must be above 0 and at most 1, holds not negative");
            return effect;
        }
    }
}
