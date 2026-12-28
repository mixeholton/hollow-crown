using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// <c>{ "type": "Vow", "bindRange": 6, "range": 8, "duration": 4, "share": 0.5, "onKept": [ … ] }</c> (Unit
    /// targeting, ally filter). Binds the aimed ally to the nearest other allied Claimant within
    /// <see cref="BindRange"/> of it, or to the caster herself without one: only alone she has nobody to bind to. While bound, <see cref="Share"/> of the damage
    /// either takes is dealt to the other instead. Broken (nothing happens) if either dies or they stray more than
    /// <see cref="Range"/> apart; kept after <see cref="Duration"/>, when <see cref="OnKept"/> lands on each of them
    /// as the caster's cast. Settled by <see cref="VowSystem"/>.
    /// </summary>
    public sealed class VowEffect : INeedEffect
    {
        public RankedValue BindRange { get; private set; }
        public RankedValue Range { get; private set; }
        public RankedValue Duration { get; private set; }
        public RankedValue Share { get; private set; }
        public IEffect[] OnKept { get; private set; } = System.Array.Empty<IEffect>();

        public bool IsMet(in EffectContext ctx) => ctx.Target != null && Other(ctx, ctx.Target) != null;

        /// <summary>Whom <paramref name="first"/> would be bound to; null for nobody.</summary>
        private Unit? Other(in EffectContext ctx, Unit first) =>
            Nearest(ctx.World, first, BindRange.At(ctx.Rank)) ?? (first == ctx.Caster ? null : ctx.Caster);

        public void Apply(in EffectContext ctx)
        {
            Unit? first = ctx.Target;
            if (first == null || first.Team != ctx.Caster.Team || !EffectTargets.Matches(ctx.Caster.Team, first, Affects.Allies)) return;
            Unit? second = Other(ctx, first);
            if (second == null) return;

            Break(first);
            Break(second);
            long expires = ctx.World.Tick + System.Math.Max(1, SimInfo.SecondsToTicks(Duration.At(ctx.Rank)));
            float share = Share.At(ctx.Rank);
            first.Vow.Bind(second, ctx.Caster.Id, this, ctx.Rank, expires, share);
            second.Vow.Bind(first, ctx.Caster.Id, this, ctx.Rank, expires, share);
            ctx.World.Score.Acted(ctx.Caster, first, ctx.World.Tick);
            ctx.World.Score.Acted(ctx.Caster, second, ctx.World.Tick);
        }

        /// <summary>Ends <paramref name="unit"/>'s vow, if any, for its partner too.</summary>
        internal static void Break(Unit unit) => unit.BreakVow();

        private static Unit? Nearest(World world, Unit first, float range)
        {
            var near = world.TargetBuffer;
            world.Spatial.QueryCircle(first.Position, range, near);
            Unit? best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < near.Count; i++)
            {
                Unit u = near[i];
                if (u.Whole == first.Whole || u.Role != UnitRole.Claimant || !EffectTargets.Matches(first.Team, u, Affects.Allies)) continue;
                float d = Vec2.DistanceSquared(u.Position, first.Position);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = u;
                }
            }
            return best;
        }

        public static VowEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new VowEffect
            {
                BindRange = r.RequireRanked("bindRange"),
                Range = r.RequireRanked("range"),
                Duration = r.RequireRanked("duration"),
                Share = r.RequireRanked("share"),
                OnKept = registry.ParseList(r, "onKept"),
            };
            if (effect.BindRange.Min <= 0f || effect.Range.Min <= 0f || effect.Duration.Min <= 0f)
                r.Error("bindRange, range and duration must be positive");
            if (effect.Share.Min < 0f || effect.Share.Max > 1f) r.Error("share must be between 0 and 1");
            return effect;
        }
    }
}
