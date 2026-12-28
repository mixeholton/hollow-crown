using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Shield", "amount": 100, "duration": 2, "scaling": { … }, "area": { … }, "affects": "Allies" }</c>.
    /// Every cast is its own shield source, so recasting stacks rather than refreshing.
    /// </summary>
    public sealed class ShieldEffect : IAreaEffect
    {
        public RankedValue Amount { get; private set; }
        public RankedValue Duration { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;
        public Area Area { get; private set; }
        public Affects Affects { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            float amount = Amount.At(ctx.Rank) + Scaling.From(ctx.Caster.Stats);
            long expiresAt = ctx.World.Tick + SimInfo.SecondsToTicks(Duration.At(ctx.Rank));
            var source = ctx.World.NewModifierSource();
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects, targets);
            EffectTargets.Once(targets);
            foreach (Unit target in targets)
            {
                target.Shields.Add(source, amount, expiresAt);
                ctx.World.Score.Acted(ctx.Caster, target, ctx.World.Tick);
            }
        }

        public static ShieldEffect Read(ObjectReader r)
        {
            var effect = new ShieldEffect
            {
                Amount = r.RequireRanked("amount"),
                Duration = r.RequireRanked("duration"),
                Scaling = Scaling.Read(r),
                Area = Area.Read(r),
                Affects = r.OptionalEnum("affects", Affects.Allies),
            };
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            return effect;
        }
    }
}
