using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>Who a reel moves.</summary>
    public enum ReelPull : byte
    {
        /// <summary>The target is hauled toward the caster (a knockback: it cannot be refused by the target's dash).</summary>
        Target,
        /// <summary>The caster leaps straight away from the target (a dash).</summary>
        Self,
    }

    /// <summary>
    /// <c>{ "type": "Reel", "pull": "Target", "needs": 3, "distance": 5, "speed": 18, "otherwise": [ … ] }</c>
    /// (Unit targeting). Ilse spends the tethers her auto-attacks threaded to the aimed unit. With at least
    /// <see cref="Needs"/> of them she consumes all and the reel moves the target toward her (never past her) or
    /// her away from it; with fewer, the <see cref="Otherwise"/> effects land as a normal cast and the tethers stay.
    /// </summary>
    public sealed class ReelEffect : IFootEffect
    {
        public bool MovesCaster => Pull == ReelPull.Self;
        public ReelPull Pull { get; private set; }
        public int Needs { get; private set; }
        public RankedValue Distance { get; private set; }
        public RankedValue Speed { get; private set; }
        public IEffect[] Otherwise { get; private set; } = System.Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            Unit? target = ctx.Target;
            if (target == null) return;
            if (target.TethersFrom(ctx.Caster, ctx.World.Tick) < Needs)
            {
                for (int i = 0; i < Otherwise.Length; i++) Otherwise[i].Apply(ctx);
                return;
            }

            if (Pull == ReelPull.Target && EffectTargets.Swallowed(ctx, target)) return;
            if (Pull == ReelPull.Self && !ctx.Caster.CanMove(ctx.World.Tick)) return; // rooted: no leap, nothing spent
            target.ClearTethers();
            Vec2 apart = target.Position - ctx.Caster.Position;
            float gap = apart.Length;
            Vec2 direction = gap > 0f ? apart * (1f / gap) : ctx.Caster.Facing;
            float distance = Distance.At(ctx.Rank);
            float speed = Speed.At(ctx.Rank);
            if (Pull == ReelPull.Target)
            {
                float room = gap - target.Radius - ctx.Caster.Radius; // stop when the bodies meet
                if (room < distance) distance = room;
                target.Displacement.Start(DisplacementKind.Knockback, direction * -1f, speed, distance);
            }
            else
            {
                ctx.Caster.Displacement.Start(DisplacementKind.Dash, direction * -1f, speed, distance);
            }
        }

        public static ReelEffect Read(ObjectReader r, EffectRegistry registry)
        {
            float needs = r.RequireFloat("needs");
            var effect = new ReelEffect
            {
                Pull = r.RequireEnum<ReelPull>("pull"),
                Needs = (int)needs,
                Distance = r.RequireRanked("distance"),
                Speed = r.RequireRanked("speed"),
                Otherwise = registry.ParseList(r, "otherwise"),
            };
            if (effect.Needs < 1 || effect.Needs != needs) r.Error("needs must be a whole number from 1");
            if (effect.Distance.Min <= 0f) r.Error("distance must be positive");
            if (effect.Speed.Min <= 0f) r.Error("speed must be positive");
            return effect;
        }
    }
}
