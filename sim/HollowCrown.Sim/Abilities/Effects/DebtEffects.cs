using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary><c>{ "type": "Lend", "amount": [20, …], "scaling": {…}, "area": {…} }</c>. Whoever it reaches owes Ambrose so much more (<see cref="DebtState"/>).</summary>
    public sealed class LendEffect : IAreaEffect
    {
        public RankedValue Amount { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;
        public Area Area { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            float amount = Amount.At(ctx.Rank) + Scaling.From(ctx.Caster.Stats);
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            foreach (Unit target in targets) if (target.CanOwe) target.Debt.Lend(ctx.Caster, amount, ctx.World.Tick);
        }

        public static LendEffect Read(ObjectReader r)
        {
            var effect = new LendEffect { Amount = r.RequireRanked("amount"), Scaling = Scaling.Read(r), Area = Area.Read(r) };
            if (effect.Amount.Min <= 0f) r.Error("amount must be positive");
            return effect;
        }
    }

    /// <summary>
    /// <c>{ "type": "Collect", "damageType": "Physical", "amount": [30, …], "share": [1, …], "scaling": {…}, "area": {…} }</c>. Every
    /// enemy in the area who owes Ambrose anything pays: the amount and such a share of the debt, as damage. The others go free.
    /// </summary>
    public sealed class CollectEffect : IAreaEffect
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
            float amount = Amount.At(ctx.Rank) + Scaling.From(ctx.Caster.Stats);
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            foreach (Unit target in targets)
                if (target.Debt.IsOwed && target.Debt.Lender == ctx.Caster.Id)
                    ctx.World.Combat.Deal(ctx.Caster, target, DamageType, amount + target.Debt.Settle() * Share.At(ctx.Rank), Ability);
        }

        public static CollectEffect Read(ObjectReader r)
        {
            var effect = new CollectEffect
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
}
