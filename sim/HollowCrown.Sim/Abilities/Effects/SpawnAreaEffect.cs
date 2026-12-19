using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "SpawnArea", "radius": 2.5, "duration": 3, "interval": 0.5, "delay": 0, "affects": "Enemies",
    /// "onPulse": [ { "type": "Damage", … } ] }</c>. Leaves a circle on the aimed point (the caster's position for
    /// self-cast) that runs <c>onPulse</c> on every matching unit inside, first after <c>delay</c> seconds and then
    /// every <c>interval</c> seconds while the area lasts. 3 s at 0.5 s from delay 0 is 6 pulses.
    /// </summary>
    public sealed class SpawnAreaEffect : IEffect
    {
        public RankedValue Radius { get; private set; }
        public RankedValue Duration { get; private set; }
        public RankedValue Interval { get; private set; }
        public RankedValue Delay { get; private set; }
        public Affects Affects { get; private set; }
        public IEffect[] OnPulse { get; private set; } = System.Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            int rank = ctx.Rank;
            ctx.World.Areas.Spawn(ctx.Caster, ctx.Point, Radius.At(rank), Affects, rank, ctx.World.Tick,
                SimInfo.SecondsToTicks(Delay.At(rank)), SimInfo.SecondsToTicks(Interval.At(rank)),
                SimInfo.SecondsToTicks(Duration.At(rank)), OnPulse);
        }

        public static SpawnAreaEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new SpawnAreaEffect
            {
                Radius = r.RequireRanked("radius"),
                Duration = r.RequireRanked("duration"),
                Interval = r.RequireRanked("interval"),
                Delay = r.OptionalRanked("delay", 0f),
                Affects = r.OptionalEnum("affects", Affects.Enemies),
                OnPulse = registry.ParseList(r, "onPulse"),
            };
            if (effect.Radius.Min <= 0f) r.Error("radius must be positive");
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            if (effect.Interval.Min < (float)SimInfo.SecondsPerTick * 0.5f) r.Error("interval must be at least one tick");
            if (effect.Delay.Min < 0f) r.Error("delay cannot be negative");
            if (effect.OnPulse.Length == 0) r.Error("onPulse needs at least one effect");
            return effect;
        }
    }
}
