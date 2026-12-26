using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Toll", "damageType": "Magic", "share": 1, "area": { … }, "onFull": [ … ] }</c>. Tobias lets out
    /// everything his bell has stored (<see cref="PealState"/>): <see cref="Share"/> of it hurts every enemy in the
    /// area, each in full, and the bell is empty. If it was full, the <see cref="OnFull"/> effects land too. An empty
    /// bell does nothing.
    /// </summary>
    public sealed class TollEffect : IAreaEffect
    {
        /// <summary>The ability it is written in: told with the damage.</summary>
        public string Ability { get; private set; } = "";
        public DamageType DamageType { get; private set; }
        public RankedValue Share { get; private set; }
        public Area Area { get; private set; }
        public IEffect[] OnFull { get; private set; } = System.Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            PealState peal = ctx.Caster.Peal;
            if (!(peal.Stored > 0f)) return;
            bool full = peal.IsFull(ctx.Caster.Stats.Get(Stats.StatId.MaxHealth));
            float amount = peal.Stored * Share.At(ctx.Rank);
            peal.Silence();
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            foreach (Unit target in targets) ctx.World.Combat.Deal(ctx.Caster, target, DamageType, amount, Ability);
            if (!full) return;
            for (int i = 0; i < OnFull.Length; i++) OnFull[i].Apply(ctx);
        }

        public static TollEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new TollEffect
            {
                Ability = EffectOwner.AbilityOf(r.Path),
                DamageType = r.RequireEnum<DamageType>("damageType"),
                Share = r.RequireRanked("share"),
                Area = Area.Read(r),
                OnFull = registry.ParseList(r, "onFull"),
            };
            if (effect.Share.Min <= 0f) r.Error("share must be positive");
            if (effect.Area.Shape == AreaShape.None) r.Error("a toll needs an area");
            return effect;
        }
    }
}
