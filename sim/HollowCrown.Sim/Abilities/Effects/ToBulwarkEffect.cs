using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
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
            Vec2 from = ctx.Caster.Position;
            StepEffect.Put(ctx.World, ctx.Caster, Where(ctx.World, ctx.Caster, ctx.Point));
            ctx.World.Journeys.Add(ctx.World, ctx.Caster, JourneyWay.Bulwark, from);
        }

        /// <summary>Where whoever aims there now comes out.</summary>
        public static Vec2 Where(World world, Unit caster, Vec2 point)
        {
            Unit? gate = Nearest(world, caster.Team, point);
            if (gate == null) return caster.RespawnPoint;
            Vec2 home = (caster.RespawnPoint - gate.Position).Normalized;
            return gate.Position + home * (gate.Radius + caster.Radius + Beside);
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
