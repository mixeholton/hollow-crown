using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Shatter", "damageType": "Physical", "amount": 120, "scaling": { … }, "perPlate": 60, "area": { … } }</c>.
    /// Hob bursts every plate he wears: damage to enemies, more for each of them.
    /// </summary>
    public sealed class ShatterEffect : IAreaEffect
    {
        /// <summary>The ability it is written in: told with the damage.</summary>
        public string Ability { get; private set; } = "";
        public DamageType DamageType { get; private set; }
        public RankedValue Amount { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;
        public RankedValue PerPlate { get; private set; }
        public Area Area { get; private set; }
        public Affects Affects => Affects.Enemies;

        public void Apply(in EffectContext ctx)
        {
            float amount = Amount.At(ctx.Rank) + Scaling.From(ctx.Caster.Stats) + PerPlate.At(ctx.Rank) * ctx.Caster.Plates.Count;
            ctx.Caster.Plates.Count = 0;
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            foreach (Unit target in targets) ctx.World.Combat.Deal(ctx.Caster, target, DamageType, amount, Ability);
        }

        public static ShatterEffect Read(ObjectReader r)
        {
            var effect = new ShatterEffect
            {
                Ability = EffectOwner.AbilityOf(r.Path),
                DamageType = r.RequireEnum<DamageType>("damageType"),
                Amount = r.RequireRanked("amount"),
                Scaling = Scaling.Read(r),
                PerPlate = r.RequireRanked("perPlate"),
                Area = Area.Read(r),
            };
            if (effect.PerPlate.Min <= 0f) r.Error("perPlate must be positive");
            return effect;
        }
    }
}
