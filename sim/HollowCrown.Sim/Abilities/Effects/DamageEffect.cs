using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Damage", "damageType": "Magic", "amount": [80, 120], "scaling": { "abilityPower": 0.6 },
    /// "area": { … }, "affects": "Enemies" }</c>
    /// </summary>
    public sealed class DamageEffect : IAreaEffect
    {
        /// <summary>The ability it is written in: told with the damage.</summary>
        public string Ability { get; private set; } = "";
        public DamageType DamageType { get; private set; }
        public RankedValue Amount { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;
        public Area Area { get; private set; }
        public Affects Affects { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            float amount = (Amount.At(ctx.Rank) + Scaling.From(ctx.Caster.Stats)) * ctx.Strength;
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects, targets);
            foreach (Unit target in targets)
                ctx.World.Combat.Deal(ctx.Caster, target, DamageType, amount, Ability);
        }

        public static DamageEffect Read(ObjectReader r) => new DamageEffect
        {
            Ability = EffectOwner.AbilityOf(r.Path),
            DamageType = r.RequireEnum<DamageType>("damageType"),
            Amount = r.RequireRanked("amount"),
            Scaling = Scaling.Read(r),
            Area = Area.Read(r),
            Affects = r.OptionalEnum("affects", Affects.Enemies),
        };
    }
}
