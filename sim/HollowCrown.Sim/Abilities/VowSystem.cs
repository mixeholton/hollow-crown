using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Settles Mother Wren's vows (see <see cref="VowEffect"/>): broken when a partner is gone or they stray
    /// too far apart, kept on the tick it expires (each partner then gets the reward, cast by the abbess, or by
    /// themselves if she has left the match). Runs in Economy, after this tick's movement and damage.
    /// </summary>
    public sealed class VowSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "vows";

        public void Tick(World world)
        {
            long tick = world.Tick;
            foreach (Unit unit in world.Units)
            {
                VowState vow = unit.Vow;
                if (!vow.IsActive) continue;
                Unit? partner = vow.LivingPartner;
                if (partner == null) // a death breaks it at once (Unit.ClearCombatState); this catches a partner gone from the match
                {
                    VowEffect.Break(unit);
                    continue;
                }

                VowEffect effect = vow.Effect!;
                int rank = vow.Rank;
                if (Vec2.Distance(unit.Position, partner.Position) > effect.Range.At(rank))
                {
                    VowEffect.Break(unit);
                    continue;
                }
                if (tick < vow.ExpiresAt - 1) continue;

                UnitId abbessId = vow.Abbess;
                VowEffect.Break(unit);
                Reward(world, abbessId, effect, rank, unit);
                Reward(world, abbessId, effect, rank, partner);
            }
        }

        private static void Reward(World world, UnitId abbessId, VowEffect effect, int rank, Unit bound)
        {
            Unit caster = world.Units.TryGet(abbessId, out Unit? abbess) ? abbess! : bound;
            var ctx = new EffectContext(world, caster, rank, bound.Position, bound);
            for (int i = 0; i < effect.OnKept.Length; i++) effect.OnKept[i].Apply(ctx);
        }
    }
}
