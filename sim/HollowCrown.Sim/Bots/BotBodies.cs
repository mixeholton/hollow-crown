using System;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// What a bot does with the other bodies of its own in a fight: sends a second behind whom the first strikes at, so that they
    /// have that one between them, and two to either side, a third of the way round. There they strike too. Everywhere else its
    /// bodies are ordered as one.
    /// </summary>
    public static class BotBodies
    {
        /// <summary>From further than this the first has not come to the fight yet, and the second goes with it.</summary>
        public const float Begins = 5f;
        /// <summary>How far behind the target it stands, beyond the target's own edge.</summary>
        public const float Behind = 1.1f;
        /// <summary>An order that seems to have come to nothing is given again after this.</summary>
        public const int AgainTicks = SimInfo.TicksPerSecond;

        public static void Surround(BotContext context, BotSelf me, in Sighting target)
        {
            if (me.OtherCount == 0) return;
            Vec2 way = target.Position - me.Position;
            float apart = way.Length;
            if (apart > Begins || !(apart > 0f)) return;
            way *= (target.Radius + Behind) / apart;
            for (int b = 0; b < me.OtherCount; b++)
            {
                ref BotBody body = ref me.Others[b];
                if (!body.HasHands) continue;
                Vec2 stand = target.Position + (me.OtherCount == 1 ? way : ToTheSide(way, b == LeftOf(me, target, way)));
                bool there = me.OtherCount == 1 ? IsBetween(me.Position, body.Position, in target) : Vec2.Distance(body.Position, stand) <= AtItsPlace;
                bool goes = !there && !BotSkills.Covered(context.Perception, me.Team, stand, drawsFire: target.Role == UnitRole.Claimant);
                Tell(context, me, ref body, b + 2, goes ? UnitOrder.MoveTo(stand) : UnitOrder.AttackUnit(target.Id)); // as Command.Body counts them
            }
        }

        /// <summary>So near to where it is to stand it stands there.</summary>
        private const float AtItsPlace = 0.9f;

        /// <summary>A sixth of a circle off the way through the target: with the first on this side of it, each a third from the next.</summary>
        private static Vec2 ToTheSide(Vec2 way, bool left)
        {
            const float Cos = 0.5f, Sin = 0.8660254f;
            float sin = left ? Sin : -Sin;
            return new Vec2(way.X * Cos - way.Y * sin, way.X * sin + way.Y * Cos);
        }

        /// <summary>Which of the two others goes left: whichever stands further to that side.</summary>
        private static int LeftOf(BotSelf me, in Sighting target, Vec2 way)
        {
            Vec2 a = me.Others[0].Position - target.Position, b = me.Others[1].Position - target.Position;
            return way.X * a.Y - way.Y * a.X >= way.X * b.Y - way.Y * b.X ? 0 : 1;
        }

        /// <summary>Whether the straight line from one body to the other runs through the target.</summary>
        public static bool IsBetween(Vec2 from, Vec2 to, in Sighting target)
        {
            Vec2 line = to - from, at = target.Position - from;
            float length = line.LengthSquared;
            if (!(length > 0f)) return false;
            float along = (at.X * line.X + at.Y * line.Y) / length;
            return along > 0f && along < 1f && Vec2.DistanceSquared(from + line * along, target.Position) <= target.Radius * target.Radius;
        }

        private static void Tell(BotContext context, BotSelf me, ref BotBody body, int number, UnitOrder order)
        {
            bool same = body.Told.Type == order.Type && body.Told.Target == order.Target && Vec2.DistanceSquared(body.Told.Point, order.Point) <= 1f;
            if (same && context.Tick - body.ToldAtTick < AgainTicks) return;
            (body.Told, body.ToldAtTick) = (order, context.Tick);
            context.Commands.Enqueue(order.Type == OrderType.Attack ? Command.Attack(me.Id, order.Target, number) : Command.Move(me.Id, order.Point, number));
        }
    }
}
