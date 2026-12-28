using System;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary><c>{ "type": "Refresh" }</c>. All the caster's own abilities but the ultimate are ready again; no trap and no spell is.</summary>
    public sealed class RefreshEffect : IEffect
    {
        public void Apply(in EffectContext ctx)
        {
            for (int slot = 0; slot < AbilitySlots.Count; slot++)
                if (slot != AbilitySlots.Ultimate && AbilitySlots.IsOwn(slot)) ctx.Caster.Abilities[slot].ReadyAtTick = Math.Min(ctx.Caster.Abilities[slot].ReadyAtTick, ctx.World.Tick);
        }

        public static RefreshEffect Read(ObjectReader r) => new RefreshEffect();
    }
}
