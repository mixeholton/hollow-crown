using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Movement
{
    /// <summary>
    /// Bodies take up room (docs/BLUEPRINT.md §2.2). After everybody has walked, those that stand in another body are
    /// moved out of it.
    /// <list type="bullet">
    /// <item>Levies and monsters give way to everybody. Two alike share it; one that walks gives way more than one that
    /// stands and fights, but not all of it, so that a line opens for those behind.</item>
    /// <item>A Claimant gives way only while standing, only to another Claimant who stands, and slowly. Walking they
    /// go through friend and foe, so what a player's own machine foretells of a walk stays true; Levies part for them.</item>
    /// <item>Structures never move. The dead, those in the air and what has been set down take up no room.</item>
    /// </list>
    /// All are judged from where they stood when this began, so who is looked at first changes nothing, and one straight
    /// behind another passes on the side that is the same for a unit and its mirror image. Holds nothing between ticks.
    /// </summary>
    public sealed class CrowdSystem : ISimSystem
    {
        /// <summary>How near two bodies may stand, as a part of their radii together: a hand's breadth between them, since shields and pikes reach out.</summary>
        public const float Packing = 1.1f;
        /// <summary>The furthest one is moved in a tick, against what it walks in one: a Levy or monster, a Claimant.</summary>
        public const float MaxPush = 1.2f, MaxClaimantPush = 0.3f;
        /// <summary>What one that walks makes up for of the room shared with one that stands; that one does the rest.</summary>
        public const float WalkersPart = 0.7f;

        /// <summary>The widest body there is, the Throne's: whoever is kept clear of it must be found before he touches it.</summary>
        private const float Widest = 3f;
        private const float StepSeconds = (float)SimInfo.SecondsPerTick;

        private List<Unit>? _near;
        private Vec2[] _push = Array.Empty<Vec2>();

        public SimPhase Phase => SimPhase.Movement;
        public string Name => "crowd";

        public void Tick(World world)
        {
            if (_near == null) _near = new List<Unit>(world.Units.Capacity);
            if (_push.Length != world.Units.Capacity) _push = new Vec2[world.Units.Capacity];
            foreach (Unit unit in world.Units) _push[unit.Id.Index] = GivesWay(world, unit) ? Push(world, unit) : Vec2.Zero;
            foreach (Unit unit in world.Units)
            {
                Vec2 push = _push[unit.Id.Index];
                if (push != Vec2.Zero) Move(world.Navigation, unit, push);
            }
        }

        private static bool TakesRoom(Unit unit) => !unit.IsDead && unit.Role != UnitRole.Device && !unit.Displacement.IsActive;

        private static bool GivesWay(World world, Unit unit)
        {
            if (!TakesRoom(unit) || !unit.CanMove(world.Tick)) return false;
            if (unit.Role == UnitRole.Claimant) return !unit.Casting.IsActive && !Walks(world, unit);
            return unit.Role == UnitRole.Expendable;
        }

        private Vec2 Push(World world, Unit unit)
        {
            List<Unit> near = _near!;
            world.Spatial.QueryCircle(unit.Position, unit.Radius * Packing + Widest * (Packing - 1f), near);
            bool walks = Walks(world, unit);
            float most = unit.MoveSpeed(world.Tick) * StepSeconds * (unit.Role == UnitRole.Claimant ? MaxClaimantPush : MaxPush);
            Vec2 sum = Vec2.Zero;
            for (int i = 0; i < near.Count; i++)
            {
                Unit other = near[i];
                if (other == unit || !TakesRoom(other)) continue;
                float part = Part(world, unit, walks, other);
                if (part <= 0f) continue;
                Vec2 away = Away(unit, other, Heading(world, unit, walks, other), most) * part;
                // Nobody holds a walk up by standing in its way: past one that gives none it is moved aside, never back.
                float back = walks && part >= 1f ? Math.Min(0f, away.X * unit.Facing.X + away.Y * unit.Facing.Y) : 0f;
                sum += away - unit.Facing * back;
            }
            float length = sum.Length;
            return length > most ? sum * (most / length) : sum;
        }

        /// <summary>How much of the room two bodies share this one makes up for: all of it against one that gives none.</summary>
        private static float Part(World world, Unit unit, bool walks, Unit other)
        {
            bool otherWalks = Walks(world, other);
            if (unit.Role == UnitRole.Claimant && (other.Role != UnitRole.Claimant || otherWalks)) return 0f;
            if (!GivesWay(world, other) || other.Role != unit.Role) return 1f;
            return walks == otherWalks ? 0.5f : walks ? WalkersPart : 1f - WalkersPart;
        }

        /// <summary>The way the two go at each other, seen from this one: its own if it walks, else against the other's.</summary>
        private static Vec2 Heading(World world, Unit unit, bool walks, Unit other) =>
            walks ? unit.Facing : Walks(world, other) ? other.Facing * -1f : Vec2.Zero;

        /// <summary>Out of the other body; and, if one walks at the other, as far again to the side they pass on.</summary>
        private static Vec2 Away(Unit unit, Unit other, Vec2 heading, float most)
        {
            Vec2 from = unit.Position - other.Position;
            float distance = from.Length, shared = (unit.Radius + other.Radius) * Packing - distance;
            if (shared <= 0f) return Vec2.Zero;

            // The other team's side is the mirror image of this one's; two in the very same place part to both sides.
            if (distance < 1e-3f) return Side(unit.Team, unit.Facing) * (unit.TeamSerial < other.TeamSerial ? shared : -shared);
            Vec2 away = from * (1f / distance), side = Side(unit.Team, heading);
            float into = -(away.X * heading.X + away.Y * heading.Y);
            if (into <= 0f) return away * shared;
            float across = away.X * side.X + away.Y * side.Y;
            return away * shared + side * ((across < -0.05f ? -1f : 1f) * into * Math.Min(shared, most));
        }

        private static Vec2 Side(TeamId team, Vec2 ahead) => team == TeamId.Team1 ? new Vec2(-ahead.Y, ahead.X) : new Vec2(ahead.Y, -ahead.X);

        /// <summary>On its way somewhere, and not where it means to stay and fight.</summary>
        private static bool Walks(World world, Unit unit)
        {
            UnitOrder order = unit.Order;
            if (order.Type == OrderType.None || unit.Casting.IsActive) return false;
            if (order.Target == UnitId.None || !world.Units.TryGet(order.Target, out Unit? target)) return true;
            return unit.EdgeDistanceTo(target) > unit.Stats.Get(StatId.AttackRange) + 0.05f;
        }

        private static void Move(NavGrid? nav, Unit unit, Vec2 push)
        {
            if (nav == null)
            {
                unit.Position += push;
                return;
            }
            nav.TryMoveStraight(unit.Position, push, out Vec2 reached);
            UnitPath path = unit.Path;
            if (path.HasCorner)
            {
                // Somebody may stand on the corner itself: with the next one in sight it goes on to that. And no push takes it
                // out of sight of its way, between a body and a wall: there it goes through.
                if (path.Next + 1 < path.Count && nav.HasLineOfSight(reached, path[path.Next + 1])) path.Advance();
                else if (!nav.HasLineOfSight(reached, path.CurrentCorner)) return;
            }
            unit.Position = reached;
        }
    }
}
