using HollowCrown.Sim.Data;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "ModifyStat", "stat": "moveSpeed", "kind": "PercentAdd", "value": 0.3, "duration": 2,
    /// "scaling": { … }, "area": { … }, "affects": "Allies" }</c>. A timed buff (or, with a negative value, a debuff
    /// such as armour shred). Recasting stacks a new modifier; each can be cleansed alone. A lost max-health buff
    /// lowers health to the new maximum.
    /// </summary>
    public sealed class ModifyStatEffect : IAreaEffect
    {
        public StatId Stat { get; private set; }
        public ModifierKind Kind { get; private set; }
        public RankedValue Value { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;
        public RankedValue Duration { get; private set; }
        public Area Area { get; private set; }
        public Affects Affects { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            int rank = ctx.Rank;
            float value = Value.At(rank) + Scaling.From(ctx.Caster.Stats);
            long duration = SimInfo.SecondsToTicks(Duration.At(rank));
            var modifier = new StatModifier(Stat, Kind, value, ctx.World.NewModifierSource());

            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects, targets);
            EffectTargets.Once(targets);
            foreach (Unit target in targets)
            {
                target.AddTimedModifier(modifier, ctx.Caster.Id, ctx.World.Tick, duration);
                ctx.World.Score.Acted(ctx.Caster, target, ctx.World.Tick);
            }
        }

        public static ModifyStatEffect Read(ObjectReader r)
        {
            string statName = r.RequireString("stat");
            var effect = new ModifyStatEffect
            {
                Kind = r.RequireEnum<ModifierKind>("kind"),
                Value = r.RequireRanked("value"),
                Scaling = Scaling.Read(r),
                Duration = r.RequireRanked("duration"),
                Area = Area.Read(r),
                Affects = r.OptionalEnum("affects", Affects.Allies),
            };
            if (Scaling.TryStatFromKey(statName, out StatId stat)) effect.Stat = stat;
            else if (statName.Length > 0) r.Error($"unknown stat \"{statName}\" (use names like moveSpeed, armor, attackSpeed)");
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            if (effect.Kind == ModifierKind.PercentMult && effect.Value.Min <= -1f) r.Error("a PercentMult value of -1 or less would zero or flip the stat");
            return effect;
        }
    }
}
