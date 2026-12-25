using HollowCrown.Sim.Data;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Wash", "area": { … } }</c>. Takes off allies whatever an enemy has put on them: every status but being in
    /// the air, worsened stats, acid, an open wound. The statuses go into the caster's tub (<see cref="TubState"/>).
    /// </summary>
    public sealed class WashEffect : IAreaEffect
    {
        public Area Area { get; private set; }
        public Affects Affects => Affects.Allies;

        public void Apply(in EffectContext ctx)
        {
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Allies, targets);
            foreach (Unit target in targets) if (Wash(ctx.World, target, ctx.Caster.Tub)) ctx.World.Score.Acted(ctx.Caster, target, ctx.World.Tick);
        }

        /// <summary>Whether there was anything to wash.</summary>
        private static bool Wash(World world, Unit unit, TubState tub)
        {
            bool any = unit.Corrosion.Splashes > 0 || unit.Wound.IsOpen;
            unit.Corrosion.Clear();
            unit.Wound.Clear();
            for (int i = 0; i < unit.Statuses.Count;)
            {
                StatusInstance s = unit.Statuses.At(i);
                if (!IsDirt(world, unit, s))
                {
                    i++;
                    continue;
                }
                any = true;
                if (s.Kind != StatusKind.StatModifier) tub.Add(s, world.Tick);
                unit.RemoveStatuses(s.Source); // all of that application: what else it did comes off with it
                i = 0;
            }
            return any;
        }

        /// <summary>An enemy's, by the one who put it there; of one who has left, whatever does no good.</summary>
        public static bool IsDirt(World world, Unit unit, in StatusInstance s)
        {
            if (s.Kind == StatusKind.KnockUp || s.ExpiresAt <= world.Tick) return false;
            return world.Units.TryGet(s.Caster, out Unit? by) ? by.Team != unit.Team : s.Kind != StatusKind.StatModifier;
        }

        public static WashEffect Read(ObjectReader r) => new WashEffect { Area = Area.Read(r) };
    }
}
