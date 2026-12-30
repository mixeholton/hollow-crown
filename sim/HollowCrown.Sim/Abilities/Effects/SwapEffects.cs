using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary><c>{ "type": "Swap" }</c>. Pell and the one it lands on change places: a Claimant or a Levy, for a beast will not be told where to stand.</summary>
    public sealed class SwapEffect : IEffect
    {
        public void Apply(in EffectContext ctx)
        {
            Unit? other = ctx.Target;
            if (other == null || ctx.Caster.IsDead || !Goes(other) || !EffectTargets.Matches(ctx.Caster.Team, other, Affects.Enemies) || EffectTargets.Swallowed(ctx, other)) return;
            Vec2 mine = ctx.Caster.Position, its = other.Position;
            Place(ctx.World, ctx.Caster, its);
            Place(ctx.World, other, mine);
            ctx.World.Score.Acted(ctx.Caster, other, ctx.World.Tick);
        }

        internal static bool Goes(Unit unit) => unit.Role == UnitRole.Claimant || (unit.Role == UnitRole.Expendable && unit.Brain.Kind != BrainKind.Monster && unit.Brain.Kind != BrainKind.Knight);

        internal static void Place(World world, Unit unit, Vec2 at)
        {
            unit.Displacement.Clear(); // whatever carried it was going from the other place
            StepEffect.Put(world, unit, at);
        }

        public static SwapEffect Read(ObjectReader r) => new SwapEffect();
    }

    /// <summary><c>{ "type": "Shuffle", "area": {…} }</c>. The enemy Claimants there each go where the next stands, the last where the first did; one alone changes places with Pell.</summary>
    public sealed class ShuffleEffect : IAreaEffect
    {
        public Area Area { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            List<Unit> caught = ctx.World.StruckBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, caught);
            for (int i = caught.Count - 1; i >= 0; i--) if (caught[i].Role != UnitRole.Claimant) caught.RemoveAt(i);
            if (caught.Count == 0) return;
            if (caught.Count == 1 && !ctx.Caster.IsDead) caught.Add(ctx.Caster);
            Vec2 first = caught[0].Position;
            for (int i = 0; i < caught.Count; i++)
            {
                SwapEffect.Place(ctx.World, caught[i], i + 1 < caught.Count ? caught[i + 1].Position : first);
                if (caught[i] != ctx.Caster) ctx.World.Score.Acted(ctx.Caster, caught[i], ctx.World.Tick);
            }
        }

        public static ShuffleEffect Read(ObjectReader r) => new ShuffleEffect { Area = Area.Read(r) };
    }
}
