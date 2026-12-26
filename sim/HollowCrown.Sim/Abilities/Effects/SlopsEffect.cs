using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Slops", "most": 1.5, "area": { … } }</c>. Empties the caster's tub over enemies: each has all that was in
    /// it for as long as it had left to run, <see cref="Most"/> seconds at most.
    /// </summary>
    public sealed class SlopsEffect : IAreaEffect
    {
        /// <summary>The ability it is written in: told with the damage.</summary>
        public string Ability { get; private set; } = "";
        public RankedValue Most { get; private set; }
        public Area Area { get; private set; }
        public Affects Affects => Affects.Enemies;

        public void Apply(in EffectContext ctx)
        {
            World world = ctx.World;
            TubState tub = ctx.Caster.Tub;
            long most = SimInfo.SecondsToTicks(Most.At(ctx.Rank));
            var targets = world.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            foreach (Unit target in targets)
            {
                if (target.Role == UnitRole.Structure) continue;
                for (int i = 0; i < tub.Count; i++)
                {
                    Dirt d = tub[i];
                    target.ApplyStatus(d.Kind, world.NewModifierSource(), ctx.Caster.Id, world.Tick, Math.Min(most, d.Ticks), d.Magnitude, d.DamageType, d.Interval, Ability);
                }
            }
            tub.Clear();
        }

        public static SlopsEffect Read(ObjectReader r)
        {
            var effect = new SlopsEffect { Ability = EffectOwner.AbilityOf(r.Path), Most = r.RequireRanked("most"), Area = Area.Read(r) };
            if (effect.Most.Min <= 0f) r.Error("most must be positive");
            return effect;
        }
    }
}
