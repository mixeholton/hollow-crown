using System;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// What a bot does with a second body of its own in a fight: sends it behind whom the first strikes at, so that they have
    /// that one between them, and there it strikes too. Everywhere else its bodies are ordered as one.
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
            ref BotBody second = ref me.Others[0];
            Vec2 way = target.Position - me.Position;
            float apart = way.Length;
            if (apart > Begins || !(apart > 0f) || !second.HasHands) return;
            Vec2 stand = target.Position + way * ((target.Radius + Behind) / apart);
            bool there = IsBetween(me.Position, second.Position, in target);
            bool goes = !there && !BotSkills.Covered(context.Perception, me.Team, stand, drawsFire: target.Role == UnitRole.Claimant);
            Tell(context, me, ref second, goes ? UnitOrder.MoveTo(stand) : UnitOrder.AttackUnit(target.Id));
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

        private static void Tell(BotContext context, BotSelf me, ref BotBody body, UnitOrder order)
        {
            bool same = body.Told.Type == order.Type && body.Told.Target == order.Target && Vec2.DistanceSquared(body.Told.Point, order.Point) <= 1f;
            if (same && context.Tick - body.ToldAtTick < AgainTicks) return;
            (body.Told, body.ToldAtTick) = (order, context.Tick);
            const int Second = 2; // as Command.Body counts them
            context.Commands.Enqueue(order.Type == OrderType.Attack ? Command.Attack(me.Id, order.Target, Second) : Command.Move(me.Id, order.Point, Second));
        }
    }
}
