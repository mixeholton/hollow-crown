using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Sear", "damageType": "Magic", "amount": 80, "scaling": { … }, "perSplash": 0.06, "area": { … } }</c>.
    /// Damage to enemies, more for every splash of acid on them (<see cref="CorrodeEffect"/>), which it leaves there.
    /// </summary>
    public sealed class SearEffect : IAreaEffect
    {
        /// <summary>The ability it is written in: told with the damage.</summary>
        public string Ability { get; private set; } = "";
        public DamageType DamageType { get; private set; }
        public RankedValue Amount { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;
        public RankedValue PerSplash { get; private set; }
        public Area Area { get; private set; }
        public Affects Affects => Affects.Enemies;

        public void Apply(in EffectContext ctx)
        {
            float amount = Amount.At(ctx.Rank) + Scaling.From(ctx.Caster.Stats), more = PerSplash.At(ctx.Rank);
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            foreach (Unit target in targets)
                ctx.World.Combat.Deal(ctx.Caster, target, DamageType, amount * (1f + more * target.Corrosion.Splashes), Ability);
        }

        public static SearEffect Read(ObjectReader r)
        {
            var effect = new SearEffect
            {
                Ability = EffectOwner.AbilityOf(r.Path),
                DamageType = r.RequireEnum<DamageType>("damageType"),
                Amount = r.RequireRanked("amount"),
                Scaling = Scaling.Read(r),
                PerSplash = r.RequireRanked("perSplash"),
                Area = Area.Read(r),
            };
            if (effect.PerSplash.Min <= 0f) r.Error("perSplash must be positive");
            return effect;
        }
    }
}
