using System;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Swarm", "duration": 5, "every": 0.75, "reach": 8, "onSting": [ … ] }</c>. Bees go with an ally (or all in an
    /// <c>"area"</c>): whoever hurts it is stung, once in <see cref="Every"/> seconds (<see cref="SwarmSystem"/>).
    /// </summary>
    public sealed class SwarmEffect : IAreaEffect
    {
        public RankedValue Duration { get; private set; }
        public float Every { get; private set; }
        /// <summary>They fly no further than this from the ally, in metres.</summary>
        public float Reach { get; private set; }
        public IEffect[] OnSting { get; private set; } = Array.Empty<IEffect>();
        public Area Area { get; private set; }
        public Affects Affects => Affects.Allies;

        public void Apply(in EffectContext ctx)
        {
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Allies, targets);
            EffectTargets.Once(targets);
            long tick = ctx.World.Tick, until = tick + SimInfo.SecondsToTicks(Duration.At(ctx.Rank));
            foreach (Unit target in targets)
            {
                if (target.Role == UnitRole.Structure) continue;
                target.Swarm.Send(this, ctx.Rank, ctx.Caster.Id, tick, until);
                ctx.World.Score.Acted(ctx.Caster, target, tick);
            }
        }

        public static SwarmEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new SwarmEffect
            {
                Duration = r.RequireRanked("duration"),
                Every = r.RequireFloat("every"),
                Reach = r.RequireFloat("reach"),
                OnSting = registry.ParseList(r, "onSting"),
                Area = Area.Read(r),
            };
            if (effect.Duration.Min <= 0f || !(effect.Every > 0f) || !(effect.Reach > 0f)) r.Error("duration, every and reach must be positive");
            return effect;
        }
    }
}
