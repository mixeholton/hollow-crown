using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Wound", "perMetre": 20, "scaling": { … }, "duration": 4, "area": { … } }</c>. Enemies bleed for every
    /// metre they walk (<see cref="WoundSystem"/>).
    /// </summary>
    public sealed class WoundEffect : IAreaEffect
    {
        /// <summary>The ability it is written in: told with the damage.</summary>
        public string Ability { get; private set; } = "";
        public RankedValue PerMetre { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;
        public RankedValue Duration { get; private set; }
        public Area Area { get; private set; }
        public Affects Affects => Affects.Enemies;

        public void Apply(in EffectContext ctx)
        {
            float perMetre = PerMetre.At(ctx.Rank) + Scaling.From(ctx.Caster.Stats);
            long now = ctx.World.Tick, closes = now + SimInfo.SecondsToTicks(Duration.At(ctx.Rank));
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            foreach (Unit target in targets)
            {
                if (target.Role == UnitRole.Structure) continue;
                target.Wound.Cut(ctx.Caster.Id, perMetre, closes, target.Position, now, Ability);
                ctx.World.Score.Acted(ctx.Caster, target, now);
            }
        }

        public static WoundEffect Read(ObjectReader r)
        {
            var effect = new WoundEffect
            {
                Ability = EffectOwner.AbilityOf(r.Path),
                PerMetre = r.RequireRanked("perMetre"),
                Scaling = Scaling.Read(r),
                Duration = r.RequireRanked("duration"),
                Area = Area.Read(r),
            };
            if (effect.PerMetre.Min <= 0f || effect.Duration.Min <= 0f) r.Error("perMetre and duration must be positive");
            return effect;
        }
    }
}
