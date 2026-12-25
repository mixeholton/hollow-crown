using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "SpawnArea", "radius": 2.5, "duration": 3, "interval": 0.5, "delay": 0, "affects": "Enemies",
    /// "onPulse": [ { "type": "Damage", … } ] }</c>. Leaves a circle on the aimed point (the caster's position for
    /// self-cast) that runs <c>onPulse</c> on every matching unit inside, first after <c>delay</c> seconds and then
    /// every <c>interval</c> seconds while the area lasts. 3 s at 0.5 s from delay 0 is 6 pulses. With
    /// <c>"trampleRadius"</c> it is a seed: an enemy body within that radius before the first pulse destroys it. With <c>"contested": true</c> it is a
    /// standard, for whoever holds the ground. With <c>"dark": true</c> nobody outside sees into it, as into a bush, and
    /// it may do nothing else; with <c>"underCaster": true</c> it lies where the caster stands, whatever the aim.
    /// </summary>
    public sealed class SpawnAreaEffect : IEffect
    {
        public RankedValue Radius { get; private set; }
        public RankedValue Duration { get; private set; }
        public RankedValue Interval { get; private set; }
        public RankedValue Delay { get; private set; }
        /// <summary>Above 0: enemies stepping within this radius before the first pulse destroy the area (a seed).</summary>
        public RankedValue TrampleRadius { get; private set; }
        /// <summary>Blaise's standard: works only while his side holds the ground (<see cref="Areas.GroundArea.IsContested"/>).</summary>
        public bool Contested { get; private set; }
        public bool Dark { get; private set; }
        public bool UnderCaster { get; private set; }
        public Affects Affects { get; private set; }
        public IEffect[] OnPulse { get; private set; } = System.Array.Empty<IEffect>();
        /// <summary>The ability this effect belongs to, given to the area so clients know what to draw.</summary>
        public string Ability { get; private set; } = "";

        public void Apply(in EffectContext ctx)
        {
            int rank = ctx.Rank;
            ctx.World.Areas.Spawn(ctx.Caster, UnderCaster ? ctx.Caster.Position : ctx.Point, Radius.At(rank), Affects, rank, ctx.World.Tick,
                SimInfo.SecondsToTicks(Delay.At(rank)), SimInfo.SecondsToTicks(Interval.At(rank)),
                SimInfo.SecondsToTicks(Duration.At(rank)), OnPulse, trampleRadius: TrampleRadius.At(rank), ability: Ability, contested: Contested, dark: Dark);
        }

        public static SpawnAreaEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new SpawnAreaEffect
            {
                Radius = r.RequireRanked("radius"),
                Duration = r.RequireRanked("duration"),
                Interval = r.RequireRanked("interval"),
                Delay = r.OptionalRanked("delay", 0f),
                TrampleRadius = r.OptionalRanked("trampleRadius", 0f),
                Contested = r.OptionalBool("contested", false),
                Dark = r.OptionalBool("dark", false),
                UnderCaster = r.OptionalBool("underCaster", false),
                Affects = r.OptionalEnum("affects", Affects.Enemies),
                OnPulse = r.Has("onPulse") || !r.OptionalBool("dark", false) ? registry.ParseList(r, "onPulse") : System.Array.Empty<IEffect>(),
                Ability = EffectOwner.AbilityOf(r.Path),
            };
            if (effect.Radius.Min <= 0f) r.Error("radius must be positive");
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            if (effect.Interval.Min < (float)SimInfo.SecondsPerTick * 0.5f) r.Error("interval must be at least one tick");
            if (effect.Delay.Min < 0f) r.Error("delay cannot be negative");
            if (effect.TrampleRadius.Min < 0f) r.Error("trampleRadius cannot be negative");
            if (effect.OnPulse.Length == 0 && !effect.Dark) r.Error("onPulse needs at least one effect");
            return effect;
        }
    }
}
