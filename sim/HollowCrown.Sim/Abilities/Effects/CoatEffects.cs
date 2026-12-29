using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary><c>{ "type": "EachBody", "do": [ … ] }</c>. Each body of the caster's that is there does it, where it stands.</summary>
    public sealed class EachBodyEffect : IEffect
    {
        public IEffect[] Do { get; private set; } = Array.Empty<IEffect>();

        public void Apply(in EffectContext ctx)
        {
            for (int b = 0; b < Unit.MaxBodies; b++)
            {
                if (!(ctx.Caster.BodyAt(b) is Unit body) || body.IsDead) continue;
                var its = new EffectContext(ctx.World, body, ctx.Rank, body.Position, null);
                foreach (IEffect effect in Do) effect.Apply(its);
            }
        }

        public static EachBodyEffect Read(ObjectReader r, EffectRegistry registry)
        {
            var effect = new EachBodyEffect { Do = registry.ParseList(r, "do") };
            if (effect.Do.Length == 0) r.Error("do needs at least one effect");
            return effect;
        }
    }

    /// <summary>
    /// <c>{ "type": "Surround", "reach": 8, "speed": 18 }</c>. The first runs through between the legs of the one aimed at and comes
    /// out behind it, and the others that are near enough run to either side: a third of the way round from each other.
    /// </summary>
    public sealed class SurroundEffect : IFootEffect
    {
        private static readonly Vec2 Turn = new Vec2(-0.5f, 0.8660254f); // a third of a circle

        public bool MovesCaster => true;
        public float Reach { get; private set; }
        public float Speed { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            Unit first = ctx.Caster.Whole;
            Unit? target = ctx.Target;
            if (target == null) return;
            Vec2 way = (target.Position - first.Position).Normalized;
            if (way == Vec2.Zero) way = first.Facing;
            var left = new Vec2(way.X * Turn.X - way.Y * Turn.Y, way.X * Turn.Y + way.Y * Turn.X);
            var right = new Vec2(way.X * Turn.X + way.Y * Turn.Y, -way.X * Turn.Y + way.Y * Turn.X);
            Run(ctx.World, first, target, way);
            Unit? second = first.BodyAt(1), third = first.BodyAt(2);
            if (second == null) return;
            Vec2 offset = second.Position - target.Position;
            bool isLeft = offset.X * left.X + offset.Y * left.Y >= offset.X * right.X + offset.Y * right.Y;
            Run(ctx.World, second, target, isLeft ? left : right);
            if (third != null) Run(ctx.World, third, target, isLeft ? right : left);
        }

        private void Run(World world, Unit body, Unit target, Vec2 side)
        {
            if (body.IsDead || !body.CanMove(world.Tick) || body.EdgeDistanceTo(target) > Reach) return;
            Vec2 way = target.Position + side * (target.Radius + body.Radius + 0.1f) - body.Position;
            if (!body.Displacement.Start(DisplacementKind.Dash, way, Speed, way.Length)) return;
            body.Facing = way.Normalized;
            body.Order = UnitOrder.AttackUnit(target.Id);
        }

        public static SurroundEffect Read(ObjectReader r)
        {
            var effect = new SurroundEffect { Reach = r.RequireFloat("reach"), Speed = r.RequireFloat("speed") };
            if (!(effect.Reach > 0f) || !(effect.Speed > 0f)) r.Error("reach and speed must be positive");
            return effect;
        }
    }

    /// <summary><c>{ "type": "Coat", "duration": 8 }</c>. The others climb back into the first one's coat (<see cref="Unit.CoatUntil"/>).</summary>
    public sealed class CoatEffect : IEffect
    {
        public RankedValue Duration { get; private set; }

        public void Apply(in EffectContext ctx)
        {
            Unit first = ctx.Caster.Whole;
            if (first.BodyCount > 1) first.PutOnCoat(ctx.World.Tick, SimInfo.SecondsToTicks(Duration.At(ctx.Rank)));
        }

        public static CoatEffect Read(ObjectReader r)
        {
            var effect = new CoatEffect { Duration = r.RequireRanked("duration") };
            if (effect.Duration.Min <= 0f) r.Error("duration must be positive");
            return effect;
        }
    }
}
