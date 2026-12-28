using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Taper", "amount": [8, …], "scaling": {…}, "grow": 0.15, "duration": 5, "windproof": false, "area": {…} }</c>.
    /// Lights a candle for the allies it reaches: every half second it mends them, each time by so much more than the first,
    /// until an enemy Claimant's blow puts it out. A windproof one burns on.
    /// </summary>
    public sealed class TaperEffect : IAreaEffect
    {
        public RankedValue Amount { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;
        /// <summary>A share of the first, every time.</summary>
        public float Grow { get; private set; }
        public RankedValue Duration { get; private set; }
        public bool Windproof { get; private set; }
        public Area Area { get; private set; }
        public Affects Affects => Affects.Allies;

        /// <summary>All it mends if nobody puts it out, at the first rank of nothing but its amount: how many times the first half second.</summary>
        public float Whole(int rank)
        {
            int times = (int)(SimInfo.SecondsToTicks(Duration.At(rank)) / TaperState.EveryTicks);
            return times * (1f + Grow * (times - 1) * 0.5f);
        }

        public void Apply(in EffectContext ctx)
        {
            float amount = Amount.At(ctx.Rank) + Scaling.From(ctx.Caster.Stats);
            long tick = ctx.World.Tick, until = tick + SimInfo.SecondsToTicks(Duration.At(ctx.Rank));
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Allies, targets);
            EffectTargets.Once(targets, health: true);
            foreach (Unit target in targets)
            {
                if (target.Role != UnitRole.Claimant) continue;
                target.Taper.Light(this, ctx.Caster.Id, amount, tick, until);
                ctx.World.Score.Acted(ctx.Caster, target, tick);
            }
        }

        public static TaperEffect Read(ObjectReader r)
        {
            var effect = new TaperEffect
            {
                Amount = r.RequireRanked("amount"),
                Scaling = Scaling.Read(r),
                Grow = r.OptionalFloat("grow", 0f),
                Duration = r.RequireRanked("duration"),
                Windproof = r.OptionalBool("windproof", false),
                Area = Area.Read(r),
            };
            if (effect.Amount.Min <= 0f || effect.Duration.Min <= 0f || effect.Grow < 0f) r.Error("amount and duration must be positive and grow not negative");
            return effect;
        }
    }
}
