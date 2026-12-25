using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Nails", "most": 3, "share": 0.8, "duration": [5, 6, 7] }</c>. For so long, each of Tamsin's attacks springs on so
    /// often and keeps such a share of its damage each time (<see cref="Units.SpringState"/>).
    /// </summary>
    public sealed class NailsEffect : IEffect
    {
        public RankedValue Most { get; private set; }
        public RankedValue Share { get; private set; }
        public RankedValue Duration { get; private set; }

        public void Apply(in EffectContext ctx) =>
            ctx.Caster.Spring.More((int)Most.At(ctx.Rank), Share.At(ctx.Rank), ctx.World.Tick + SimInfo.SecondsToTicks(Duration.At(ctx.Rank)));

        public static NailsEffect Read(ObjectReader r)
        {
            var effect = new NailsEffect { Most = r.RequireRanked("most"), Share = r.RequireRanked("share"), Duration = r.RequireRanked("duration") };
            if (effect.Most.Min < 1f || effect.Duration.Min <= 0f) r.Error("most must be from 1 and duration positive");
            if (effect.Share.Min <= 0f || effect.Share.Max > 1f) r.Error("share must be above 0 and at most 1");
            return effect;
        }
    }
}
