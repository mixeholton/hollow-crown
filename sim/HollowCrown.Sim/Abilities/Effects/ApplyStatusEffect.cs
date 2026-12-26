using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "ApplyStatus", "status": "Stun", "duration": 1, "area": { … }, "affects": "Enemies" }</c>.
    /// Slow adds <c>"magnitude": 0.3</c> (share of move speed removed). DamageOverTime adds <c>"magnitude"</c>
    /// (damage per pulse), <c>"damageType"</c>, <c>"interval"</c> and optional <c>"scaling"</c>; its damage is fixed
    /// when applied. Every application is its own source, so it can be cleansed alone. Timed stat changes use
    /// <see cref="ModifyStatEffect"/>.
    /// </summary>
    public sealed class ApplyStatusEffect : IAreaEffect
    {
        /// <summary>The ability it is written in: told with the damage.</summary>
        public string Ability { get; private set; } = "";
        public StatusKind Status { get; private set; }
        public RankedValue Duration { get; private set; }
        public RankedValue Magnitude { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;
        public DamageType DamageType { get; private set; }
        public RankedValue Interval { get; private set; }
        public Area Area { get; private set; }
        public Affects Affects { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            int rank = ctx.Rank;
            long now = ctx.World.Tick;
            long duration = SimInfo.SecondsToTicks(Duration.At(rank));
            float magnitude = Magnitude.At(rank) + Scaling.From(ctx.Caster.Stats);
            long interval = SimInfo.SecondsToTicks(Interval.At(rank));
            var source = ctx.World.NewModifierSource();

            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects, targets);
            foreach (Unit target in targets)
            {
                target.ApplyStatus(Status, source, ctx.Caster.Id, now, duration, magnitude, DamageType, interval, Ability);
                ctx.World.Score.Acted(ctx.Caster, target, ctx.World.Tick);
            }
        }

        public static ApplyStatusEffect Read(ObjectReader r)
        {
            var effect = new ApplyStatusEffect
            {
                Ability = EffectOwner.AbilityOf(r.Path),
                Status = r.RequireEnum<StatusKind>("status"),
                Duration = r.RequireRanked("duration"),
                Area = Area.Read(r),
                Affects = r.OptionalEnum("affects", Affects.Enemies),
            };
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");

            switch (effect.Status)
            {
                case StatusKind.Nearsight:
                case StatusKind.Slow:
                    effect.Magnitude = r.RequireRanked("magnitude");
                    if (effect.Magnitude.Min <= 0f || effect.Magnitude.Max > 1f) r.Error($"{effect.Status.ToString().ToLowerInvariant()} magnitude must be above 0 and at most 1");
                    break;
                case StatusKind.DamageOverTime:
                    effect.Magnitude = r.RequireRanked("magnitude");
                    effect.Scaling = Scaling.Read(r);
                    effect.DamageType = r.RequireEnum<DamageType>("damageType");
                    effect.Interval = r.RequireRanked("interval");
                    if (effect.Magnitude.Min <= 0f) r.Error("damage per pulse must be positive");
                    if (effect.Interval.Min < (float)SimInfo.SecondsPerTick * 0.5f) r.Error("interval must be at least one tick");
                    break;
                case StatusKind.StatModifier:
                    r.Error("use a ModifyStat effect for timed stat changes");
                    break;
            }
            return effect;
        }
    }
}
