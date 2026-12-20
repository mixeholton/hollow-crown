using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>What a sworn unit's death means for the oath.</summary>
    public enum OathOutcome : byte { Kept, Broken }

    /// <summary>
    /// <c>{ "type": "Oath", "range": 6, "duration": 4, "ifTargetDies": "Kept", "onKept": [ … ], "onBroken": [ … ] }</c>.
    /// Swears an oath to the aimed unit (Unit targeting): the caster must stay within <see cref="Range"/> of it
    /// (centre to centre) for <see cref="Duration"/>. Lasting the whole time keeps it; straying breaks it at once;
    /// the sworn unit dying settles it by <see cref="IfTargetDies"/>. The outcome's effects are a self-cast where
    /// the caster stands (give them a circle area to reach others). A new oath replaces the
    /// old one with no outcome; the caster dying ends it with none. Settled by <see cref="OathSystem"/>.
    /// </summary>
    public sealed class OathEffect : IEffect
    {
        public RankedValue Range { get; private set; }
        public RankedValue Duration { get; private set; }
        public OathOutcome IfTargetDies { get; private set; }
        public IEffect[] OnKept { get; private set; } = System.Array.Empty<IEffect>();
        public IEffect[] OnBroken { get; private set; } = System.Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            Unit? target = ctx.Target;
            if (target == null || target == ctx.Caster || target.IsDead) return;
            long expires = ctx.World.Tick + System.Math.Max(1, SimInfo.SecondsToTicks(Duration.At(ctx.Rank)));
            ctx.Caster.Oath.Swear(target.Id, this, ctx.Rank, expires);
        }

        public static OathEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new OathEffect
            {
                Range = r.RequireRanked("range"),
                Duration = r.RequireRanked("duration"),
                IfTargetDies = r.RequireEnum<OathOutcome>("ifTargetDies"),
                OnKept = registry.ParseList(r, "onKept"),
                OnBroken = registry.ParseList(r, "onBroken"),
            };
            if (effect.Range.Min <= 0f || effect.Duration.Min <= 0f) r.Error("range and duration must be positive");
            if (effect.OnKept.Length == 0 && effect.OnBroken.Length == 0) r.Error("an oath needs onKept or onBroken effects");
            return effect;
        }
    }
}
