using System.Collections.Generic;
using HollowCrown.Sim.Core;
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
    /// Ties go to the nearer body, then the lower slot. A Levy keeps its target until it dies or gets further than
    /// <see cref="LeashRange"/>; only a call for help makes it switch early. Without a target it walks on along the
    /// lane, skipping waypoints it is already past (so a chase never makes it walk back), and stops at the last one.
    /// Neutral units (monsters) are never targeted.
    /// </summary>
    public sealed class LevySystem : ISimSystem
    {
        public const float AcquireRange = 7f;
        public const float LeashRange = 10f;
        public const int ScanTicks = 8;
        public const int CallForHelpTicks = 60;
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
                    if (Rank(world, unit, current) == RankCallForHelp) continue;
                    Unit? helper = FindTarget(world, unit, callForHelpOnly: true);
                    if (helper != null) unit.Order = UnitOrder.AttackUnit(helper.Id);
                    continue;
                }

                // No target: look now if the old one just went away, otherwise on the regular beat.
                bool lostTarget = unit.Order.Type == OrderType.Attack;
                if (lostTarget || tick >= brain.NextScanTick)
                {
                    brain.NextScanTick = tick + ScanTicks;
                    Unit? found = FindTarget(world, unit, callForHelpOnly: false);
                    if (found != null)
                    {
                        unit.Order = UnitOrder.AttackUnit(found.Id);
                        continue;
                    }
                }
                FollowLane(unit, brain);
            }
        }

        /// <summary>The unit's attack target if it is still worth chasing.</summary>
        private static Unit? CurrentTarget(World world, Unit unit)
        {
            if (unit.Order.Type != OrderType.Attack) return null;
            if (!world.Units.TryGet(unit.Order.Target, out Unit? target) || !IsHostile(unit, target)) return null;
            return unit.EdgeDistanceTo(target) <= LeashRange ? target : null;
        }

        private static bool IsHostile(Unit unit, Unit other) =>
            other.IsAlive && !other.IsDead && other.Health > 0f && other.Team != unit.Team && other.Team != TeamId.Neutral;

        private Unit? FindTarget(World world, Unit unit, bool callForHelpOnly)
        {
            List<Unit> nearby = _nearby!;
            world.Spatial.QueryCircle(unit.Position, AcquireRange, nearby);

            Unit? best = null;
            int bestRank = RankNone;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < nearby.Count; i++) // slot order, so a full tie goes to the lower slot
            {
                Unit other = nearby[i];
                if (!IsHostile(unit, other)) continue;
                int rank = Rank(world, unit, other);
                if (callForHelpOnly && rank != RankCallForHelp) continue;
                float distance = unit.EdgeDistanceTo(other);
                if (rank < bestRank || (rank == bestRank && distance < bestDistance))
                {
                    best = other;
                    bestRank = rank;
                    bestDistance = distance;
                }
            }
            return best;
        }

        private int Rank(World world, Unit unit, Unit enemy)
        {
            switch (enemy.Role)
            {
                case UnitRole.Structure: return RankStructure;
                case UnitRole.Claimant: return HasHurtAnAllyNearby(world, unit, enemy) ? RankCallForHelp : RankClaimant;
                default: return RankExpendable;
            }
        }

        /// <summary>True if <paramref name="enemy"/> recently damaged an allied Claimant within reach of this Levy.</summary>
        private static bool HasHurtAnAllyNearby(World world, Unit levy, Unit enemy)
        {
            // A second query would clobber the caller's list, so look at allies directly; Claimants are few.
            foreach (Unit ally in world.Units)
            {
                if (ally.Role != UnitRole.Claimant || ally.Team != levy.Team || ally.IsDead) continue;
                if (ally.LastAttacker != enemy.Id || world.Tick - ally.LastAttackedAtTick > CallForHelpTicks) continue;
                if (levy.EdgeDistanceTo(ally) <= AcquireRange) return true;
            }
            return false;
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
