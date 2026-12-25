using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Don", "all": false }</c>. Hedda puts on the pelt she carries (<see cref="PeltState"/>): what it does, at this
    /// ability's rank. With <c>all</c> she wears the skins of all four beasts at once, at a rank higher by <see cref="Finer"/>.
    /// </summary>
    public sealed class DonEffect : IEffect
    {
        /// <summary>So that three ranks reach as far as the five her pelts have.</summary>
        public const int Finer = 2;

        public bool All { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            PeltRule? rule = ctx.Caster.Pelts.Rule;
            if (rule == null) return;
            if (!All)
            {
                Wear(ctx, rule[ctx.Caster.Pelts.Carried], ctx.Rank);
                return;
            }
            for (Pelt pelt = Pelt.Wolf; pelt <= Pelt.Boar; pelt++) Wear(ctx, rule[pelt], ctx.Rank + Finer);
        }

        private static void Wear(in EffectContext ctx, AbilityDefinition pelt, int rank)
        {
            var worn = new EffectContext(ctx.World, ctx.Caster, rank, ctx.Caster.Position, ctx.Caster);
            for (int i = 0; i < pelt.Effects.Count; i++) pelt.Effects[i].Apply(worn);
        }

        public static DonEffect Read(ObjectReader r) => new DonEffect { All = r.OptionalBool("all", false) };
    }
}
