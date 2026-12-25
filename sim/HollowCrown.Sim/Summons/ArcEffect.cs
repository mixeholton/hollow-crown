using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Summons
{
    /// <summary>
    /// <c>{ "type": "Arc", "reach": 9, "width": 1, "onHit": [ … ] }</c>. Lightning runs in straight lines between the caster
    /// and his rods, every two of them no further than <see cref="Reach"/> apart. An enemy on any of the lines is struck once.
    /// </summary>
    public sealed class ArcEffect : IEffect
    {
        /// <summary>The caster and his rods.</summary>
        public const int MostEnds = 8;

        public RankedValue Reach { get; private set; }
        public float Width { get; private set; }
        public IEffect[] OnHit { get; private set; } = Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            World world = ctx.World;
            Span<Vec2> ends = stackalloc Vec2[MostEnds];
            int count = 1;
            ends[0] = ctx.Caster.Position;
            foreach (Unit unit in world.Units)
                if (count < MostEnds && unit.Summon.Kind == SummonKind.Rod && unit.Summon.Owner == ctx.Caster.Id && !unit.IsDead) ends[count++] = unit.Position;

            List<Unit> near = world.ArcBuffer, struck = world.StruckBuffer;
            struck.Clear();
            float reach = Reach.At(ctx.Rank);
            for (int a = 0; a < count; a++)
                for (int b = a + 1; b < count; b++)
                {
                    if (Vec2.Distance(ends[a], ends[b]) > reach) continue;
                    world.Spatial.QuerySegment(ends[a], ends[b], Width * 0.5f, near);
                    for (int i = 0; i < near.Count; i++)
                        if (EffectTargets.Matches(ctx.Caster.Team, near[i], Affects.Enemies) && !struck.Contains(near[i])) struck.Add(near[i]);
                }
            for (int i = 0; i < struck.Count; i++)
            {
                var hit = new EffectContext(world, ctx.Caster, ctx.Rank, struck[i].Position, struck[i]);
                for (int e = 0; e < OnHit.Length; e++) OnHit[e].Apply(hit);
            }
        }

        /// <summary>Whether somebody at <paramref name="at"/> stands on one of the lines between these ends: for whoever has to judge it beforehand.</summary>
        public bool Crosses(ReadOnlySpan<Vec2> ends, int rank, Vec2 at, float radius)
        {
            float reach = Reach.At(rank), beside = Width * 0.5f + radius;
            for (int a = 0; a < ends.Length; a++)
                for (int b = a + 1; b < ends.Length; b++)
                {
                    Vec2 line = ends[b] - ends[a], to = at - ends[a];
                    float length = line.LengthSquared;
                    if (length > reach * reach) continue;
                    float along = length > 0f ? Math.Max(0f, Math.Min(1f, (to.X * line.X + to.Y * line.Y) / length)) : 0f;
                    if (Vec2.DistanceSquared(at, ends[a] + line * along) <= beside * beside) return true;
                }
            return false;
        }

        public static ArcEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new ArcEffect
            {
                Reach = r.RequireRanked("reach"),
                Width = r.RequireFloat("width"),
                OnHit = registry.ParseList(r, "onHit"),
            };
            if (effect.Reach.Min <= 0f || !(effect.Width > 0f)) r.Error("reach and width must be positive");
            return effect;
        }
    }
}
