using HollowCrown.Sim.Data;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Foretell", "share": 0.2, "duration": 4, "onTrue": [ … ], "onFalse": [ … ] }</c>. Foretells that
    /// the aimed enemy (Unit targeting) will lose <see cref="Share"/> of its max health within <see cref="Duration"/>,
    /// whoever deals it; what a shield takes is not lost. The moment it comes true the <see cref="OnTrue"/> effects
    /// land on it, if time runs out <see cref="OnFalse"/> (which may be empty). Settled by <see cref="ProphecySystem"/>.
    /// </summary>
    public sealed class ForetellEffect : IEffect
    {
        public RankedValue Share { get; private set; }
        public RankedValue Duration { get; private set; }
        public IEffect[] OnTrue { get; private set; } = System.Array.Empty<IEffect>();
        public IEffect[] OnFalse { get; private set; } = System.Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            Unit? target = ctx.Target;
            if (target == null || target.IsDead || target.Team == ctx.Caster.Team || target.Hidden.IsActive || EffectTargets.Swallowed(ctx, target)) return;
            long expires = ctx.World.Tick + System.Math.Max(1, SimInfo.SecondsToTicks(Duration.At(ctx.Rank)));
            target.Prophecy.Speak(ctx.Caster.Id, this, ctx.Rank, expires, Share.At(ctx.Rank) * target.Stats.Get(StatId.MaxHealth));
        }

        public static ForetellEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new ForetellEffect
            {
                Share = r.RequireRanked("share"),
                Duration = r.RequireRanked("duration"),
                OnTrue = registry.ParseList(r, "onTrue"),
                OnFalse = registry.ParseList(r, "onFalse"),
            };
            if (effect.Share.Min <= 0f || effect.Duration.Min <= 0f) r.Error("share and duration must be positive");
            if (effect.OnTrue.Length == 0) r.Error("a prophecy needs onTrue effects");
            return effect;
        }
    }
}
