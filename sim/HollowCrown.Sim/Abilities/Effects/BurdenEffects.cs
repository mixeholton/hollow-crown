using System;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "TakeOn", "area": {…} }</c>. Whatever enemies have laid on the friend aimed at, or on every friend there, that
    /// is neither a stun nor a throw, Capel takes upon himself (<see cref="BurdenState"/>). There it lasts a share of the time.
    /// </summary>
    public sealed class TakeOnEffect : IAreaEffect
    {
        public Area Area { get; private set; }
        public Affects Affects => Affects.Allies;

        public void Apply(in EffectContext ctx)
        {
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Allies, targets);
            foreach (Unit target in targets)
                if (target != ctx.Caster && Take(ctx.World, ctx.Caster, target)) ctx.World.Score.Acted(ctx.Caster, target, ctx.World.Tick);
        }

        private static bool Take(World world, Unit capel, Unit friend)
        {
            bool any = false;
            for (int i = 0; i < friend.Statuses.Count;)
            {
                StatusInstance s = friend.Statuses.At(i);
                long left = s.ExpiresAt - world.Tick;
                var load = new BurdenState.Load
                {
                    Kind = s.Kind, Magnitude = s.Magnitude, Ticks = Math.Max(left, capel.Burden.Rule.LeastTicks), Interval = s.IntervalTicks,
                    DamageType = s.DamageType, OnHim = world.NewModifierSource(),
                };
                if (!Goes(s.Kind) || !WashEffect.IsDirt(world, friend, s) || !capel.Burden.Take(load, world.Tick))
                {
                    i++;
                    continue;
                }
                any = true;
                friend.RemoveStatuses(s.Source);
                capel.ApplyStatus(s.Kind, load.OnHim, s.Caster, world.Tick, (long)Math.Ceiling(left * capel.Burden.Rule.Share), s.Magnitude, s.DamageType, s.IntervalTicks, s.Ability);
                i = 0;
            }
            return any;
        }

        /// <summary>A stun or a throw is over before anybody could take it, and what only changes a stat is no burden.</summary>
        public static bool Goes(StatusKind kind) => kind != StatusKind.Stun && kind != StatusKind.KnockUp && kind != StatusKind.StatModifier;

        public static TakeOnEffect Read(ObjectReader r) => new TakeOnEffect { Area = Area.Read(r) };
    }

    /// <summary><c>{ "type": "PassOn", "area": {…} }</c>. Every enemy there gets all that Capel bears, and he is rid of it. No stone does.</summary>
    public sealed class PassOnEffect : IAreaEffect
    {
        public string Ability { get; private set; } = "";
        public Area Area { get; private set; }
        public Affects Affects => Affects.Enemies;

        public void Apply(in EffectContext ctx)
        {
            Unit capel = ctx.Caster;
            BurdenState burden = capel.Burden;
            if (burden.Count == 0) return;
            var targets = ctx.World.TargetBuffer;
            EffectTargets.Collect(ctx, Area, Affects.Enemies, targets);
            bool any = false;
            foreach (Unit target in targets)
            {
                if (target.Role == UnitRole.Structure) continue;
                any = true;
                for (int i = 0; i < burden.Count; i++)
                {
                    BurdenState.Load load = burden.At(i);
                    target.ApplyStatus(load.Kind, ctx.World.NewModifierSource(), capel.Id, ctx.World.Tick, load.Ticks, load.Magnitude, load.DamageType, load.Interval, Ability);
                }
                ctx.World.Score.Acted(capel, target, ctx.World.Tick);
            }
            if (!any) return;
            for (int i = 0; i < burden.Count; i++) capel.RemoveStatuses(burden.At(i).OnHim);
            burden.Drop();
        }

        public static PassOnEffect Read(ObjectReader r) => new PassOnEffect { Ability = EffectOwner.AbilityOf(r.Path), Area = Area.Read(r) };
    }

    /// <summary>What Capel has borne long enough he drops.</summary>
    public sealed class BurdenSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "burdens";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
                if (unit.Burden.Count > 0 && world.Tick >= unit.Burden.DroppedAt) unit.Burden.Drop();
        }
    }
}
