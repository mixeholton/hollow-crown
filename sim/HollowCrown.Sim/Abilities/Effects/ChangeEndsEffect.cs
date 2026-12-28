using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "ChangeEnds" }</c>. A Claimant's bodies change places: each stands where the next stood. Whoever casts it
    /// must be free to move; the others are pulled along, rooted or not.
    /// </summary>
    public sealed class ChangeEndsEffect : IFootEffect
    {
        public bool MovesCaster => true;

        public void Apply(in EffectContext ctx)
        {
            Unit first = ctx.Caster.Whole;
            if (first.BodyCount < 2 || !ctx.Caster.CanMove(ctx.World.Tick)) return;
            Vec2 start = first.Position;
            for (int b = 0; b < first.BodyCount; b++)
                SwapEffect.Place(ctx.World, first.BodyAt(b)!, first.BodyAt(b + 1)?.Position ?? start);
        }

        public static ChangeEndsEffect Read(ObjectReader r) => new ChangeEndsEffect();
    }
}
