using System;
using System.Collections.Generic;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Crash", "damageType": "Physical", "perMetre": [5, …], "onFull": […], "area": {…} }</c>. All the way Hugh has
    /// gathered (<see cref="RollState"/>) goes into the enemies there: so much damage for each metre, and the rest if it was full.
    /// </summary>
    public sealed class CrashEffect : IAreaEffect
    {
        /// <summary>The ability it is written in: told with the damage.</summary>
        public string Ability { get; private set; } = "";
        public DamageType DamageType { get; private set; }
        public RankedValue PerMetre { get; private set; }
        public IEffect[] OnFull { get; private set; } = Array.Empty<IEffect>();
        public Area Area { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            bool full = ctx.Caster.Roll.IsFull;
            float amount = ctx.Caster.Roll.Spend(ctx.World.Tick) * PerMetre.At(ctx.Rank);
            if (amount <= 0f) return;
            List<Unit> met = ctx.World.StruckBuffer; // the effects themselves use the other buffer
            EffectTargets.Collect(ctx, Area, Affects.Enemies, met);
            for (int u = 0; u < met.Count; u++)
            {
                ctx.World.Combat.Deal(ctx.Caster, met[u], DamageType, amount, Ability);
                if (!full || met[u].Health <= 0f) continue;
                var one = new EffectContext(ctx.World, ctx.Caster, ctx.Rank, met[u].Position, met[u]);
                for (int i = 0; i < OnFull.Length; i++) OnFull[i].Apply(one);
            }
        }

        public static CrashEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new CrashEffect
            {
                Ability = EffectOwner.AbilityOf(r.Path),
                DamageType = r.RequireEnum<DamageType>("damageType"),
                PerMetre = r.RequireRanked("perMetre"),
                OnFull = r.Has("onFull") ? registry.ParseList(r, "onFull") : Array.Empty<IEffect>(),
                Area = Area.Read(r),
            };
            if (effect.PerMetre.Min <= 0f) r.Error("perMetre must be positive");
            return effect;
        }
    }

    /// <summary><c>{ "type": "Grease", "duration": 3, "full": false }</c>. So long neither a turn nor a stand costs Hugh his way; if full, he has all of it at once and no blow uses it up.</summary>
    public sealed class GreaseEffect : IEffect
    {
        public RankedValue Duration { get; private set; }
        public bool Full { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            if (ctx.Caster.Roll.Rule.IsAny) ctx.Caster.Roll.Grease(ctx.World.Tick + SimInfo.SecondsToTicks(Duration.At(ctx.Rank)), Full);
        }

        public static GreaseEffect Read(ObjectReader r)
        {
            var effect = new GreaseEffect { Duration = r.RequireRanked("duration"), Full = r.OptionalBool("full", false) };
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            return effect;
        }
    }
}
