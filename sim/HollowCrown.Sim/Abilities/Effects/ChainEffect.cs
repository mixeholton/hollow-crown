using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Chain", "length": 4, "slack": 3.5, "duration": [3, …], "every": 1, "onJerk": [...], "area": {…} }</c>. Godwin
    /// chains an enemy to himself: one that gets further from him than the chain is long is jerked back, and the list befalls
    /// it, no oftener than so many seconds; the chain breaks when one of them is that much further off at once.
    /// </summary>
    public sealed class ChainEffect : IAreaEffect
    {
        public float Length { get; private set; }
        public float Slack { get; private set; }
        public RankedValue Duration { get; private set; }
        public float Every { get; private set; }
        public IEffect[] OnJerk { get; private set; } = Array.Empty<IEffect>();
        public Area Area { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            long lasts = SimInfo.SecondsToTicks(Duration.At(ctx.Rank));
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            foreach (Unit target in targets)
            {
                if (target.Role == UnitRole.Structure || target.Role == UnitRole.Device) continue;
                target.Chain.Put(ctx.Caster.Id, Length, Slack, ctx.World.Tick + lasts, lasts, SimInfo.SecondsToTicks(Every), ctx.Rank, OnJerk);
                ctx.World.Score.Acted(ctx.Caster, target, ctx.World.Tick);
            }
        }

        public static ChainEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new ChainEffect
            {
                Length = r.RequireFloat("length"),
                Slack = r.RequireFloat("slack"),
                Duration = r.RequireRanked("duration"),
                Every = r.RequireFloat("every"),
                OnJerk = registry.ParseList(r, "onJerk"),
                Area = Area.Read(r),
            };
            if (!(effect.Length > 0f) || !(effect.Slack > 0f) || effect.Duration.Min <= 0f || !(effect.Every > 0f)) r.Error("length, slack, duration and every must be positive");
            return effect;
        }
    }
}
