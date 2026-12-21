using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Movement
{
    /// <summary>
    /// Carries out move orders (walk to a point and stop exactly on it), attack orders (walk toward the target until
    /// it is in attack range) and casts (walk until the aim is in range). Speed is the MoveSpeed stat less the
    /// strongest slow; stunned, rooted and knocked-up units keep their order but do not walk. A dash or knockback in
    /// progress replaces the unit's own movement for that tick; its order is kept and resumes afterwards.
    /// <para>
    /// With <see cref="World.Navigation"/> set, units walk planned paths around walls: a move plans once per
    /// destination (and again after a terrain change), a chase walks straight while it can see its goal and otherwise
    /// plans at most every <see cref="ChaseRepathTicks"/> ticks. Dashes and knockbacks stop at the last open point
    /// before a wall. A unit found on shut ground (new terrain raised on it) is moved to the nearest open point;
    /// structures never move. Without navigation the field is open and units walk straight lines.
    /// </para>
    /// </summary>
    public sealed class MovementSystem : ISimSystem
    {
        /// <summary>A chase plans again no sooner than this (0.2 s), unless its path ran out or the terrain changed.</summary>
        public const int ChaseRepathTicks = 6;
        /// <summary>After a failed search the same goal is not searched again for this long (0.5 s).</summary>
        public const int UnreachableRetryTicks = 15;
        /// <summary>A chase plans again when its goal has moved further than this from the planned goal.</summary>
        public const float GoalDrift = 0.5f;

        private const float StepSeconds = (float)SimInfo.SecondsPerTick;

        private readonly List<Vec2> _corners = new List<Vec2>(256);
        /// <summary>Where every unit stood when this tick's movement began, by slot.</summary>
        private Vec2[] _startOfTick = Array.Empty<Vec2>();

        public SimPhase Phase => SimPhase.Movement;
        public string Name => "movement";

        public void Tick(World world)
        {
            NavGrid? nav = world.Navigation;
            // Chasers aim at where their targets stood when the tick began, not where an earlier slot has just
            // walked them: otherwise the unit moving second always sees a closer target than the one moving first,
            // and two mirror-image fighters stop mirroring each other (BLUEPRINT §8, map symmetry).
            if (_startOfTick.Length != world.Units.Capacity) _startOfTick = new Vec2[world.Units.Capacity];
            foreach (Unit unit in world.Units) _startOfTick[unit.Id.Index] = unit.Position;

            foreach (Unit unit in world.Units)
            {
                if (unit.IsDead) continue;

                if (nav != null && unit.Role != UnitRole.Structure && !nav.IsOpen(unit.Position))
                {
                    if (nav.TryNearestOpen(unit.Position, out Vec2 open)) unit.Position = open;
                    unit.Path.Clear();
                }

                if (unit.Displacement.IsActive)
                {
                    Displace(nav, unit);
                    continue;
                }

                if (!unit.CanMove(world.Tick)) continue; // order kept; resumes when free

                switch (unit.Order.Type)
                {
                    case OrderType.Move:
                        MoveToPoint(world, nav, unit);
                        break;
                    case OrderType.Attack:
                        ChaseIntoRange(world, nav, unit);
                        break;
                    case OrderType.AttackMove:
                        if (unit.Order.Target != UnitId.None) ChaseIntoRange(world, nav, unit);
                        else MoveToPoint(world, nav, unit);
                        break;
                    case OrderType.Cast:
                        WalkIntoCastRange(world, nav, unit);
                        break;
                    case OrderType.Claim:
                        WalkToCrown(world, nav, unit);
                        break;
                }
            }
        }

        /// <summary>Steps a dash or knockback; a wall in the way ends it at the last open point.</summary>
        private static void Displace(NavGrid? nav, Unit unit)
        {
            Vec2 delta = unit.Displacement.Step(StepSeconds);
            unit.Path.Clear(); // the unit is off its route; plan again afterwards
            if (nav == null)
            {
                unit.Position += delta;
                return;
            }
            bool clear = nav.TryMoveStraight(unit.Position, delta, out Vec2 reached);
            unit.Position = reached;
            if (!clear) unit.Displacement.Clear();
        }

        private void MoveToPoint(World world, NavGrid? nav, Unit unit)
        {
            float step = unit.MoveSpeed(world.Tick) * StepSeconds;
            if (step <= 0f) return;
            Vec2 goal = unit.Order.Point;

            if (nav == null)
            {
                if (StepStraight(unit, goal, step))
                {
                    unit.Position = goal;
                    unit.Order = UnitOrder.None;
                }
                return;
            }

            UnitPath path = unit.Path;
            bool planned = path.IsValid && path.Goal == goal && path.NavRevision == nav.Revision && path.HasCorner;
            if (!planned && !Plan(world, nav, unit, goal, 0))
            {
                unit.Order = UnitOrder.None; // nowhere to go
                return;
            }

            if (WalkPath(unit, step) && path.IsComplete)
            {
                unit.Order = UnitOrder.None;
                path.Clear();
            }
        }

        /// <summary>Walks toward a cast's aim until it is in the ability's range. Stands still during a wind-up.</summary>
        private void WalkIntoCastRange(World world, NavGrid? nav, Unit unit)
        {
            if (unit.Casting.IsActive) return;
            UnitOrder order = unit.Order;
            AbilityDefinition? ability = unit.Abilities[order.Slot].Definition;
            if (ability == null) return;
            if (!CastRules.TryResolveAim(world, unit, ability, order.Point, order.Target, out Vec2 point, out Unit? target)) return;
            if (target != null) point = _startOfTick[target.Id.Index]; // as a chase does: where it stood when the tick began

            if (CastRules.InRange(unit, ability, point, target)) return;
            float gap = CastRules.RangeGap(unit, ability, point, target);
            Approach(world, nav, unit, point, Math.Min(unit.MoveSpeed(world.Tick) * StepSeconds, gap));
        }

        /// <summary>Walks toward the crown on the ground until within claim range (a little inside, to stay there).</summary>
        private void WalkToCrown(World world, NavGrid? nav, Unit unit)
        {
            Objectives.CrownState? crown = world.Crown;
            if (crown == null || crown.Status != Objectives.CrownStatus.OnGround) return;
            float gap = Vec2.Distance(unit.Position, crown.Position) - crown.Rules.ClaimRange * 0.9f;
            if (gap <= 0f) return;
            Approach(world, nav, unit, crown.Position, Math.Min(unit.MoveSpeed(world.Tick) * StepSeconds, gap));
        }

        /// <summary>Walks toward an attack target until its edge is within attack range, never further, judged from where
        /// the target stood at the start of the tick.</summary>
        private void ChaseIntoRange(World world, NavGrid? nav, Unit unit)
        {
            if (!world.Units.TryGet(unit.Order.Target, out Unit? target)) return;

            Vec2 targetAt = _startOfTick[target.Id.Index];
            float gap = Vec2.Distance(unit.Position, targetAt) - unit.Radius - target.Radius - unit.Stats.Get(StatId.AttackRange);
            if (gap <= 0f) return;
            Approach(world, nav, unit, targetAt, Math.Min(unit.MoveSpeed(world.Tick) * StepSeconds, gap));
        }

        /// <summary>
        /// Moves up to <paramref name="distance"/> toward a goal that may move: straight while in sight, otherwise
        /// along a rationed path. A path is never shorter than the straight line, so walking the straight-line gap
        /// along it cannot overshoot range.
        /// </summary>
        private void Approach(World world, NavGrid? nav, Unit unit, Vec2 goal, float distance)
        {
            if (distance <= 0f) return;
            if (nav == null || nav.HasLineOfSight(unit.Position, goal))
            {
                unit.Path.Clear();
                StepStraight(unit, goal, distance);
                return;
            }

            UnitPath path = unit.Path;
            long tick = world.Tick;
            bool stale = path.NavRevision != nav.Revision;
            bool due = tick >= path.RepathAtTick;
            bool replan = path.IsValid
                ? stale || !path.HasCorner || (due && Vec2.Distance(path.Goal, goal) > GoalDrift)
                : stale || due;
            if (replan && !Plan(world, nav, unit, goal, tick + ChaseRepathTicks)) return;
            if (path.HasCorner) WalkPath(unit, distance);
        }

        private bool Plan(World world, NavGrid nav, Unit unit, Vec2 goal, long repathAtTick)
        {
            if (nav.TryFindPath(unit.Position, goal, _corners))
            {
                unit.Path.Set(goal, _corners, repathAtTick, nav.Revision);
                return true;
            }
            unit.Path.SetUnreachable(goal, world.Tick + UnreachableRetryTicks, nav.Revision);
            return false;
        }

        /// <summary>Steps up to <paramref name="distance"/> straight at <paramref name="goal"/>; true if it got there.</summary>
        private static bool StepStraight(Unit unit, Vec2 goal, float distance)
        {
            Vec2 toGoal = goal - unit.Position;
            float length = toGoal.Length;
            if (length <= 0f) return true;
            Vec2 direction = toGoal * (1f / length);
            unit.Facing = direction;
            if (length <= distance)
            {
                unit.Position = goal;
                return true;
            }
            unit.Position += direction * distance;
            return false;
        }

        /// <summary>Walks up to <paramref name="distance"/> through the path's corners, carrying leftover distance round
        /// each corner so speed is exact. True once the last corner is reached.</summary>
        private static bool WalkPath(Unit unit, float distance)
        {
            UnitPath path = unit.Path;
            while (distance > 0f && path.HasCorner)
            {
                Vec2 corner = path.CurrentCorner;
                Vec2 toCorner = corner - unit.Position;
                float length = toCorner.Length;
                if (length > 0f) unit.Facing = toCorner * (1f / length);
                if (length <= distance)
                {
                    unit.Position = corner;
                    distance -= length;
                    path.Advance();
                }
                else
                {
                    unit.Position += unit.Facing * distance;
                    distance = 0f;
                }
            }
            return !path.HasCorner;
        }
    }
}
