using System;
using HollowCrown.Sim.Data;

namespace HollowCrown.Sim.Abilities
{
    /// <summary><c>{ "type": "Heat", "add": 2 }</c>. Osric's iron is so much hotter at once (<see cref="Units.HeatState"/>).</summary>
    public sealed class HeatEffect : IEffect
    {
        public RankedValue Add { get; private set; }

        public void Apply(in EffectContext ctx) => ctx.Caster.Heat.Add((int)Add.At(ctx.Rank), ctx.World.Tick);

        public static HeatEffect Read(ObjectReader r)
        {
            var effect = new HeatEffect { Add = r.RequireRanked("add") };
            if (effect.Add.Min < 1f) r.Error("add must be from 1");
            return effect;
        }
    }

    /// <summary>
    /// <c>{ "type": "Quench", "on": [ … ] }</c>. If the caster's iron is white hot, these too, and it is cold; otherwise nothing.
    /// </summary>
    public sealed class QuenchEffect : IEffect
    {
        public IEffect[] On { get; private set; } = Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            if (!ctx.Caster.Heat.IsWhite) return;
            ctx.Caster.Heat.Quench();
            for (int i = 0; i < On.Length; i++) On[i].Apply(ctx);
        }

        public static QuenchEffect Read(ObjectReader r, EffectRegistry registry) => new QuenchEffect { On = registry.ParseList(r, "on") };
    }
}
