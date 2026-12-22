using HollowCrown.Sim.Data;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Deploy", "setupSeconds": 0.75, "packSeconds": 1.25, "range": 5, "damage": [0.2, 0.3, 0.4] }</c>
    /// (Self). Rook's toggle. Mobile: she sets the ballista up: rooted from now on, gaining <see cref="Range"/> metres
    /// of attack range and <see cref="Damage"/> (percent) attack damage, but unable to shoot for the set-up time.
    /// Deployed: she packs it up: the bonuses go at once, and she can neither move nor shoot for the pack time.
    /// Cast while still packing: nothing happens. Death packs it instantly.
    /// </summary>
    public sealed class DeployEffect : IEffect
    {
        public RankedValue SetupSeconds { get; private set; }
        public RankedValue PackSeconds { get; private set; }
        public RankedValue Range { get; private set; }
        public RankedValue Damage { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            Unit rook = ctx.Caster;
            long tick = ctx.World.Tick;
            if (rook.BallistaDeployed)
            {
                rook.PackBallista(tick + SimInfo.SecondsToTicks(PackSeconds.At(ctx.Rank)));
                return;
            }
            if (tick < rook.BallistaReadyTick) return; // still packing

            ModifierSource source = ctx.World.NewModifierSource();
            rook.Stats.AddModifier(new StatModifier(StatId.AttackRange, ModifierKind.Flat, Range.At(ctx.Rank), source));
            rook.Stats.AddModifier(new StatModifier(StatId.AttackDamage, ModifierKind.PercentAdd, Damage.At(ctx.Rank), source));
            rook.BallistaDeployed = true;
            if (rook.Order.Type == OrderType.Move) rook.Order = UnitOrder.None; // or packing would send her on an old walk
            rook.BallistaSource = source;
            rook.BallistaReadyTick = tick + SimInfo.SecondsToTicks(SetupSeconds.At(ctx.Rank));
        }

        public static DeployEffect Read(ObjectReader r)
        {
            var effect = new DeployEffect
            {
                SetupSeconds = r.RequireRanked("setupSeconds"),
                PackSeconds = r.RequireRanked("packSeconds"),
                Range = r.RequireRanked("range"),
                Damage = r.RequireRanked("damage"),
            };
            if (effect.SetupSeconds.Min < 0f || effect.PackSeconds.Min < 0f) r.Error("setupSeconds and packSeconds cannot be negative");
            if (effect.Range.Min < 0f || effect.Damage.Min < 0f) r.Error("range and damage cannot be negative");
            return effect;
        }
    }
}
