using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "MarkHour", "seconds": 2.5, "most": 7, "speed": 30, "onStrike": [ … ] }</c>. Marks where the aimed
    /// enemy (Unit targeting) stands. When the hour strikes it is thrown back toward that place, <see cref="Most"/>
    /// metres at most, and the <see cref="OnStrike"/> effects land on it. Settled by <see cref="HourSystem"/>.
    /// </summary>
    public sealed class MarkHourEffect : IEffect
    {
        public RankedValue Seconds { get; private set; }
        public RankedValue Most { get; private set; }
        public RankedValue Speed { get; private set; }
        public IEffect[] OnStrike { get; private set; } = System.Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            Unit? target = ctx.Target;
            if (target == null || target.IsDead || target.Team == ctx.Caster.Team || target.Hidden.IsActive || EffectTargets.Swallowed(ctx, target)) return;
            target.Hour.Mark(ctx.Caster.Id, this, ctx.Rank, ctx.World.Tick + SimInfo.SecondsToTicks(Seconds.At(ctx.Rank)), target.Position);
            ctx.World.Score.Acted(ctx.Caster, target, ctx.World.Tick);
        }

        public static MarkHourEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new MarkHourEffect
            {
                Seconds = r.RequireRanked("seconds"),
                Most = r.RequireRanked("most"),
                Speed = r.RequireRanked("speed"),
                OnStrike = registry.ParseList(r, "onStrike"),
            };
            if (effect.Seconds.Min <= 0f || effect.Most.Min <= 0f || effect.Speed.Min <= 0f) r.Error("seconds, most and speed must be positive");
            return effect;
        }
    }
}
