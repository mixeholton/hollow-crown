using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Ai
{
    /// <summary>
    /// Levy behaviour (docs/BLUEPRINT.md §13). Each Levy walks its lane toward the enemy base and fights what it
    /// meets. Every <see cref="ScanTicks"/> ticks (and at once when its target is gone) it looks for enemies whose
    /// bodies are within <see cref="AcquireRange"/> and picks, in this order:
    /// <list type="number">
    /// <item>an enemy Claimant who damaged an allied Claimant near this Levy in the last <see cref="CallForHelpTicks"/>
    /// ticks ("call for help": Levies defend their Claimants);</item>
    /// <item>the nearest enemy Levy or other expendable unit;</item>
    /// <item>the nearest enemy Claimant;</item>
    /// <item>the nearest enemy structure.</item>
    /// </list>
    /// Ties go to the nearer body, then the lower team serial (<see cref="Targeting.Beats"/>). A Levy keeps its target until it dies or gets further than
    /// <see cref="LeashRange"/>, with three exceptions: a call for help takes over at once; one it has not reached yet is
    /// let go for a nearer one, since its fellows may stand in the way; and a Claimant who no longer
    /// is one is let go for any Levy in reach (else one trade turns a whole wave on him all the way home; a structure
    /// is kept, or sieges stall: docs/BLUEPRINT.md §13). Without a target it walks on along the
    /// lane, skipping waypoints it is already past (so a chase never makes it walk back). In the enemy's base
    /// (<see cref="BaseReach"/> from the lane's end) it makes for the nearest structure (or knight) that can be hurt, wherever that
    /// stands: a wave never waits before a Throne that is still guarded. With none left it stops at the end.
    /// Nobody further than <see cref="LaneReach"/> from its lane and outside that base is attacked or followed. Neutral units (monsters) are never targeted.
    /// </summary>
    public sealed class LevySystem : ISimSystem
    {
        public const float AcquireRange = 7f;
        public const float LeashRange = 10f;
        /// <summary>How far from the middle of its lane an enemy may stand and still be its business: the lane, and a step beside it.</summary>
        public const float LaneReach = 7f;
        /// <summary>How far from a lane's end the enemy's base goes: both guards of the Throne from every lane.</summary>
        public const float BaseReach = 14f;
        public const int ScanTicks = 8;
        public const int CallForHelpTicks = Targeting.CallForHelpTicks;
        public const float WaypointReach = 1.5f;

        private const int RankCallForHelp = 0, RankExpendable = 1, RankClaimant = 2, RankStructure = 3, RankNone = int.MaxValue;

        private List<Unit>? _nearby;

        public SimPhase Phase => SimPhase.Ai;
        public string Name => "levies";

        public void Tick(World world)
        {
            if (_nearby == null) _nearby = new List<Unit>(world.Units.Capacity);
            long tick = world.Tick;

            foreach (Unit unit in world.Units)
            {
                UnitBrain brain = unit.Brain;
                if (brain.Kind != BrainKind.Levy || unit.IsDead) continue;

                Unit? current = CurrentTarget(world, unit);
                if (current != null)
                {
                    if (tick < brain.NextScanTick) continue;
                    brain.NextScanTick = tick + ScanTicks;
                    int rank = Rank(world, unit, current);
                    if (rank == RankCallForHelp) continue;
                    // One it has not reached yet is let go for one nearer by: its fellows may stand in the way.
                    bool onTheWay = rank == RankExpendable && unit.EdgeDistanceTo(current) > unit.Stats.Get(StatId.AttackRange) + 0.05f;
                    Unit? better = FindTarget(world, unit, below: rank == RankClaimant || onTheWay ? RankClaimant : RankExpendable);
                    if (better != null) unit.Order = UnitOrder.AttackUnit(better.Id);
                    continue;
                }

                // No target: look now if the old one just went away, otherwise on the regular beat.
                bool lostTarget = unit.Order.Type == OrderType.Attack, look = lostTarget || tick >= brain.NextScanTick;
                if (look)
                {
                    brain.NextScanTick = tick + ScanTicks;
                    Unit? found = FindTarget(world, unit, below: RankNone);
                    if (found != null)
                    {
                        unit.Order = UnitOrder.AttackUnit(found.Id);
                        continue;
                    }
                }
                if (!IsInTheBase(unit, unit.Position) || !MakeForAStructure(world, unit, look)) FollowLane(unit, brain);
            }
        }

        /// <summary>The unit's attack target if it is still worth chasing.</summary>
        private static Unit? CurrentTarget(World world, Unit unit)
        {
            if (unit.Order.Type != OrderType.Attack) return null;
            if (!world.Units.TryGet(unit.Order.Target, out Unit? target) || !Targeting.IsHostile(world, unit, target)) return null;
            return unit.EdgeDistanceTo(target) <= LeashRange && IsOnLane(unit, target) ? target : null;
        }

        /// <summary>The best enemy in reach of a rank before <paramref name="below"/>; null if there is none.</summary>
        private Unit? FindTarget(World world, Unit unit, int below)
        {
            List<Unit> nearby = _nearby!;
            world.Spatial.QueryCircle(unit.Position, AcquireRange, nearby);

            Unit? best = null;
            int bestRank = RankNone;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < nearby.Count; i++)
            {
                Unit other = nearby[i];
                if (!Targeting.IsHostile(world, unit, other) || world.Practice?.IsDummy(other) == true) continue;
                int rank = Rank(world, unit, other);
                if (rank >= below || !IsOnLane(unit, other)) continue;
                float distance = unit.EdgeDistanceTo(other);
                if (Targeting.Beats(rank, distance, other, bestRank, bestDistance, best))
                {
                    best = other;
                    bestRank = rank;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private static bool IsInTheBase(Unit unit, Vec2 point) =>
            unit.Brain.RouteLength > 0 && Vec2.Distance(point, unit.Brain.RoutePoint(unit.Brain.RouteLength - 1)) <= BaseReach;

        /// <summary>
        /// Walks to the nearest enemy structure that can be hurt; false if there is none. It need not be in sight: where a
        /// structure stands and whether it has fallen everybody knows.
        /// </summary>
        private static bool MakeForAStructure(World world, Unit unit, bool look)
        {
            if (!look && unit.Order.Type == OrderType.Move) return true; // on the way there, or to the end if there is none
            Unit? best = null;
            float bestDistance = float.MaxValue;
            foreach (Unit other in world.Units)
            {
                if ((other.Role != UnitRole.Structure && other.Brain.Kind != BrainKind.Knight) || other.IsDead || other.IsInvulnerable || other.Team == unit.Team || !IsInTheBase(unit, other.Position)) continue;
                float distance = unit.EdgeDistanceTo(other);
                if (!Targeting.Beats(0, distance, other, 0, bestDistance, best)) continue;
                best = other;
                bestDistance = distance;
            }
            if (best == null) return false;
            if (unit.Order.Type != OrderType.Move || unit.Order.Point != best.Position) unit.Order = UnitOrder.MoveTo(best.Position);
            return true;
        }

        /// <summary>Levies keep to their lane: whoever leaves it is let go. Structures stand on it, or in the base at its end.</summary>
        private static bool IsOnLane(Unit unit, Unit enemy) =>
            enemy.Role == UnitRole.Structure || unit.Brain.Lane == null || IsInTheBase(unit, enemy.Position) || Geometry.DistanceToPolyline(enemy.Position, unit.Brain.Lane.Waypoints) <= LaneReach;

        private int Rank(World world, Unit unit, Unit enemy)
        {
            switch (enemy.Role)
            {
                case UnitRole.Structure: return RankStructure;
                case UnitRole.Claimant: return Targeting.HasHurtAnAllyNearby(world, unit, enemy, AcquireRange) ? RankCallForHelp : RankClaimant;
                default: return RankExpendable;
            }
        }

        private static void FollowLane(Unit unit, UnitBrain brain)
        {
            int count = brain.RouteLength;
            if (count == 0) return;

            // Skip waypoints already reached or already passed (nearer to the next one than this one is).
            while (brain.Waypoint < count - 1)
            {
                Vec2 here = brain.RoutePoint(brain.Waypoint), next = brain.RoutePoint(brain.Waypoint + 1);
                bool reached = Vec2.Distance(unit.Position, here) <= WaypointReach;
                bool passed = Vec2.Distance(unit.Position, next) < Vec2.Distance(here, next);
                if (!reached && !passed) break;
                brain.Waypoint++;
            }

            Vec2 goal = brain.RoutePoint(brain.Waypoint);
            if (brain.Waypoint == count - 1 && Vec2.Distance(unit.Position, goal) <= WaypointReach * 0.5f)
            {
                if (unit.Order.Type == OrderType.Move) unit.Order = UnitOrder.None; // end of the lane: wait there
                return;
            }
            if (unit.Order.Type != OrderType.Move || unit.Order.Point != goal) unit.Order = UnitOrder.MoveTo(goal);
        }
    }
}
