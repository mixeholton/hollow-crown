using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Broach", "damageType": "Physical", "amount": [40, …], "share": 0.8, "area": {…} }</c>. Cuthbert staves in his
    /// cask: every enemy in the area is hurt by the amount and by a share of what was in it, and he is rid of it.
    /// </summary>
    public sealed class BroachEffect : IAreaEffect
    {
        /// <summary>The ability it is written in: told with the damage.</summary>
        public string Ability { get; private set; } = "";
        public DamageType DamageType { get; private set; }
        public RankedValue Amount { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;
        public RankedValue Share { get; private set; }
        public Area Area { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            float amount = Amount.At(ctx.Rank) + Scaling.From(ctx.Caster.Stats) + ctx.Caster.Cask.Empty() * Share.At(ctx.Rank);
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            foreach (Unit target in targets) ctx.World.Combat.Deal(ctx.Caster, target, DamageType, amount, Ability);
        }

        public static BroachEffect Read(ObjectReader r)
        {
            var effect = new BroachEffect
            {
                Ability = EffectOwner.AbilityOf(r.Path),
                DamageType = r.RequireEnum<DamageType>("damageType"),
                Amount = r.RequireRanked("amount"),
                Scaling = Scaling.Read(r),
                Share = r.RequireRanked("share"),
                Area = Area.Read(r),
            };
            if (effect.Share.Min <= 0f) r.Error("share must be positive");
            return effect;
        }
    }

    /// <summary><c>{ "type": "Brim", "share": [0.6, …], "duration": 5 }</c>. For so long, so much of every blow runs into his cask.</summary>
    public sealed class BrimEffect : IEffect
    {
        public RankedValue Share { get; private set; }
        public RankedValue Duration { get; private set; }

        public void Apply(in EffectContext ctx) => ctx.Caster.Cask.OpenWide(Share.At(ctx.Rank), ctx.World.Tick + SimInfo.SecondsToTicks(Duration.At(ctx.Rank)));

        public static BrimEffect Read(ObjectReader r)
        {
            var effect = new BrimEffect { Share = r.RequireRanked("share"), Duration = r.RequireRanked("duration") };
            if (effect.Share.Min <= 0f || effect.Share.Max >= 1f) r.Error("share must be above 0 and below 1");
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            return effect;
        }
    }
}
