using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Step", "distance": 4.5 }</c>. The caster is at once where it was aimed, no further than the distance:
    /// through walls and bodies, rooted or not. Aimed into a wall it stands on the open ground nearest to there.
    /// </summary>
    public sealed class StepEffect : IEffect
    {
        public RankedValue Distance { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            Unit caster = ctx.Caster;
            Vec2 way = ctx.Point - caster.Position;
            float distance = Distance.At(ctx.Rank), aimed = way.Length;
            if (!(aimed > 0f)) return;
            caster.Facing = way * (1f / aimed);
            Vec2 to = aimed <= distance ? ctx.Point : caster.Position + caster.Facing * distance;
            Put(ctx.World, caster, to);
        }

        /// <summary>Sets a unit down on the open ground nearest to a point, on its way from there.</summary>
        internal static void Put(World world, Unit unit, Vec2 at)
        {
            if (world.Navigation != null && !world.Navigation.TryNearestOpen(at, out at)) return;
            unit.Position = at;
            unit.Path.Clear();
        }

        public static StepEffect Read(ObjectReader r)
        {
            var effect = new StepEffect { Distance = r.RequireRanked("distance") };
            if (effect.Distance.Min <= 0f) r.Error("distance must be positive");
            return effect;
        }
    }
}
