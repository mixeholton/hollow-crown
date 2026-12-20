using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "HideInLevy", "duration": 6, "onBurst": [ … ], "onExposed": [ … ] }</c>. The caster climbs into
    /// the aimed allied Levy (Unit targeting, ally filter). Inside, it moves with the host and cannot be seen by the
    /// enemy, targeted, hurt or touched by any effect. Any order, or the time running out, bursts it out at the
    /// host with <see cref="OnBurst"/>; the host dying throws it out with <see cref="OnExposed"/> instead (the
    /// counter-play: kill the wave). Outcomes are self-casts where the caster lands. Run by <see cref="HideSystem"/>.
    /// </summary>
    public sealed class HideInLevyEffect : IEffect
    {
        public RankedValue Duration { get; private set; }
        public IEffect[] OnBurst { get; private set; } = System.Array.Empty<IEffect>();
        public IEffect[] OnExposed { get; private set; } = System.Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            Unit? host = ctx.Target;
            Unit caster = ctx.Caster;
            if (host == null || host == caster || host.IsDead || host.Team != caster.Team || host.Brain.Kind != BrainKind.Levy) return;
            if (caster.Hidden.IsActive) return;
            long expires = ctx.World.Tick + System.Math.Max(1, SimInfo.SecondsToTicks(Duration.At(ctx.Rank)));
            caster.Hidden.Enter(host.Id, this, ctx.Rank, expires);
            caster.IsInvulnerable = true;
            caster.Order = UnitOrder.None;
            caster.Path.Clear();
            caster.Position = host.Position;
        }

        public static HideInLevyEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new HideInLevyEffect
            {
                Duration = r.RequireRanked("duration"),
                OnBurst = registry.ParseList(r, "onBurst"),
                OnExposed = registry.ParseList(r, "onExposed"),
            };
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            return effect;
        }
    }
}
