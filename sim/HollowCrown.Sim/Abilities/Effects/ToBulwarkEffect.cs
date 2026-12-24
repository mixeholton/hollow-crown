using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "ToBulwark" }</c>. The caster comes out beside whichever standing Bulwark of its own side is nearest to
    /// the aimed point, on the side towards home. With none left it comes out at home.
    /// </summary>
    public sealed class ToBulwarkEffect : IEffect
    {
        /// <summary>How far from the Bulwark's edge it comes out, in metres.</summary>
        public const float Beside = 1.2f;

        public void Apply(in EffectContext ctx)
        {
            Unit caster = ctx.Caster;
            Unit? gate = Nearest(ctx.World, caster.Team, ctx.Point);
            if (gate == null)
            {
                StepEffect.Put(ctx.World, caster, caster.RespawnPoint);
                return;
            }
            Vec2 home = (caster.RespawnPoint - gate.Position).Normalized;
            StepEffect.Put(ctx.World, caster, gate.Position + home * (gate.Radius + caster.Radius + Beside));
        }

        public static Unit? Nearest(World world, TeamId team, Vec2 point)
        {
            Unit? best = null;
            float least = float.MaxValue;
            foreach (Unit unit in world.Units)
            {
                if (unit.Brain.Kind != BrainKind.Bulwark || unit.Team != team || unit.IsDead) continue;
                float d = Vec2.DistanceSquared(unit.Position, point);
                if (d > least || (d == least && unit.TeamSerial > best!.TeamSerial)) continue;
                best = unit;
                least = d;
            }
            return best;
        }

        public static ToBulwarkEffect Read(ObjectReader r) => new ToBulwarkEffect();
    }
}
