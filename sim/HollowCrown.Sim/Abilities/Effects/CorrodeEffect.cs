using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Corrode", "share": 0.03, "most": 10, "seconds": 3, "area": { … } }</c>. A splash of Aldous's acid on
    /// every enemy it lands on: see <see cref="CorrosionState"/>.
    /// </summary>
    public sealed class CorrodeEffect : IAreaEffect
    {
        public RankedValue Share { get; private set; }
        public int Most { get; private set; }
        public RankedValue Seconds { get; private set; }
        public Area Area { get; private set; }
        public Affects Affects => Affects.Enemies;

        public void Apply(in EffectContext ctx)
        {
            long heals = ctx.World.Tick + SimInfo.SecondsToTicks(Seconds.At(ctx.Rank));
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            foreach (Unit target in targets)
            {
                target.Corrosion.Splash(Share.At(ctx.Rank), Most, heals);
                ctx.World.Score.Acted(ctx.Caster, target, ctx.World.Tick);
            }
        }

        public static CorrodeEffect Read(ObjectReader r)
        {
            var effect = new CorrodeEffect
            {
                Share = r.RequireRanked("share"),
                Most = r.OptionalInt("most", 1),
                Seconds = r.RequireRanked("seconds"),
                Area = Area.Read(r),
            };
            if (effect.Share.Min <= 0f || effect.Most < 1 || effect.Share.Max * effect.Most >= 1f) r.Error("share and most must be positive and together leave some of the armor");
            if (effect.Seconds.Min <= 0f) r.Error("seconds must be positive");
            return effect;
        }
    }
}
