using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Settles oaths (see <see cref="OathEffect"/>): broken the tick the caster strays out of range, kept on the
    /// tick it expires, settled by the oath's rule when the sworn unit dies. Runs in Economy, after this tick's
    /// movement and damage.
    /// </summary>
    public sealed class OathSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "oaths";

        public void Tick(World world)
        {
            long tick = world.Tick;
            foreach (Unit unit in world.Units)
            {
                OathState oath = unit.Oath;
                if (!oath.IsActive) continue;
                OathEffect effect = oath.Effect!;
                if (unit.IsDead)
                {
                    oath.Clear();
                    continue;
                }

                bool alive = world.Units.TryGet(oath.SwornTo, out Unit? sworn) && !sworn.IsDead;
                OathOutcome? outcome = null;
                if (!alive) outcome = effect.IfTargetDies;
                else if (Vec2.Distance(unit.Position, sworn!.Position) > effect.Range.At(oath.Rank)) outcome = OathOutcome.Broken;
                else if (tick >= oath.ExpiresAt - 1) outcome = OathOutcome.Kept;
                if (outcome == null) continue;

                int rank = oath.Rank;
                oath.Clear();
                var ctx = new EffectContext(world, unit, rank, unit.Position, null); // a self-cast where the caster stands
                IEffect[] effects = outcome == OathOutcome.Kept ? effect.OnKept : effect.OnBroken;
                for (int i = 0; i < effects.Length; i++) effects[i].Apply(ctx);
            }
        }
    }
}
