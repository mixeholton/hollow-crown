using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary><c>{ "type": "Heal", "amount": 60, "scaling": { … }, "area": { … }, "affects": "Allies" }</c></summary>
    public sealed class HealEffect : IAreaEffect
    {
        public RankedValue Amount { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;
        public Area Area { get; private set; }
        public Affects Affects { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            float amount = Amount.At(ctx.Rank) + Scaling.From(ctx.Caster.Stats);
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects, targets);
            EffectTargets.Once(targets);
            foreach (Unit target in targets)
                ctx.World.Combat.Heal(ctx.Caster, target, amount);
        }

        public static HealEffect Read(ObjectReader r) => new HealEffect
        {
            Amount = r.RequireRanked("amount"),
            Scaling = Scaling.Read(r),
            Area = Area.Read(r),
            Affects = r.OptionalEnum("affects", Affects.Allies),
        };
    }
}
