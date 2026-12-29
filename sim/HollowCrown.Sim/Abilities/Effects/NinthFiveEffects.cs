using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary><c>{ "type": "TakePost" }</c>. Ingram takes post where he stands, with every watch kept already.</summary>
    public sealed class TakePostEffect : IEffect
    {
        public void Apply(in EffectContext ctx)
        {
            PostState post = ctx.Caster.Post;
            if (post.Rule.IsAny) post.Take(ctx.Caster.Position, ctx.World.Tick, post.Rule.Most);
        }

        public static TakePostEffect Read(ObjectReader r) => new TakePostEffect();
    }

    /// <summary><c>{ "type": "Express", "duration": 5 }</c>. So long every blow of Tibb's is a delivery, on whomever.</summary>
    public sealed class ExpressEffect : IEffect
    {
        public RankedValue Duration { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            if (ctx.Caster.Round.Sooner > 0) ctx.Caster.Round.ExpressUntil = ctx.World.Tick + SimInfo.SecondsToTicks(Duration.At(ctx.Rank));
        }

        public static ExpressEffect Read(ObjectReader r)
        {
            var effect = new ExpressEffect { Duration = r.RequireRanked("duration") };
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            return effect;
        }
    }

    /// <summary><c>{ "type": "TurnTide" }</c>. Alard's tide turns now.</summary>
    public sealed class TurnTideEffect : IEffect
    {
        public void Apply(in EffectContext ctx)
        {
            if (ctx.Caster.Tide.Rule.IsAny) ctx.Caster.Tide.Turn(ctx.Caster, ctx.World);
        }

        public static TurnTideEffect Read(ObjectReader r) => new TurnTideEffect();
    }

    /// <summary>
    /// <c>{ "type": "Ferry", "distance": 5, "speed": 14, "within": 2.5, "most": 1, "aboard": [ … ] }</c>. The caster dashes and
    /// takes along the nearest Claimants of its side who can move, each as far and the same way; <c>aboard</c> lands on the caster and
    /// on each of them. One who is casting stays at it.
    /// </summary>
    public sealed class FerryEffect : IFootEffect
    {
        /// <summary>A whole side but the ferryman.</summary>
        public const int MostAboard = 4;

        public bool MovesCaster => true;
        public RankedValue Distance { get; private set; }
        public RankedValue Speed { get; private set; }
        public float Within { get; private set; }
        public int Most { get; private set; }
        public IEffect[] Aboard { get; private set; } = System.Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            Unit caster = ctx.Caster;
            if (!caster.CanMove(ctx.World.Tick)) return;
            Vec2 aim = ctx.Point - caster.Position;
            Vec2 way = aim.LengthSquared > 0f ? aim.Normalized : caster.Facing;
            List<Unit> near = ctx.World.StruckBuffer; // the effects themselves use the other buffer
            ctx.World.Spatial.QueryCircle(caster.Position, Within, near);
            Board(ctx, near);
            Go(ctx, caster, way);
            for (int i = 0; i < near.Count; i++) Go(ctx, near[i], way);
        }

        /// <summary>Leaves the nearest who may come, the nearest first; of two as near, the one of the lower slot.</summary>
        private void Board(in EffectContext ctx, List<Unit> near)
        {
            Vec2 from = ctx.Caster.Position;
            int aboard = 0;
            for (int i = 0; i < near.Count; i++)
            {
                Unit who = near[i];
                if (who.Whole == ctx.Caster.Whole || who.Role != UnitRole.Claimant || !EffectTargets.Matches(ctx.Caster.Team, who, Affects.Allies)) continue;
                if (!who.CanMove(ctx.World.Tick) || who.Casting.IsActive || who.Displacement.IsActive) continue;
                int at = aboard++;
                for (; at > 0 && (near[at - 1].Position - from).LengthSquared > (who.Position - from).LengthSquared; at--) near[at] = near[at - 1];
                near[at] = who;
            }
            aboard = System.Math.Min(aboard, Most);
            near.RemoveRange(aboard, near.Count - aboard);
        }

        private void Go(in EffectContext ctx, Unit who, Vec2 way)
        {
            if (!who.Displacement.Start(DisplacementKind.Dash, way, Speed.At(ctx.Rank), Distance.At(ctx.Rank))) return;
            who.Facing = way;
            var one = new EffectContext(ctx.World, ctx.Caster, ctx.Rank, who.Position, who);
            for (int i = 0; i < Aboard.Length; i++) Aboard[i].Apply(one);
        }

        public static FerryEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new FerryEffect
            {
                Distance = r.RequireRanked("distance"),
                Speed = r.RequireRanked("speed"),
                Within = r.RequireFloat("within"),
                Most = r.OptionalInt("most", 1),
                Aboard = r.Has("aboard") ? registry.ParseList(r, "aboard") : System.Array.Empty<IEffect>(),
            };
            if (effect.Distance.Min <= 0f || effect.Speed.Min <= 0f || !(effect.Within > 0f)) r.Error("distance, speed and within must be positive");
            if (effect.Most < 1 || effect.Most > MostAboard) r.Error($"most must be between 1 and {MostAboard}");
            return effect;
        }
    }
}
