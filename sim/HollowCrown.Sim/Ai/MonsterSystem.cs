using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Ai
{
    /// <summary>
    /// Neutral camp monsters (docs/BLUEPRINT.md §13). A camp is peaceful until someone hurts one of its members;
    /// then every member attacks whoever hurt the camp most recently (within the last 2 s) and sticks to that target
    /// while it stays valid, so one Claimant can hold a camp's attention. When the target is more than
    /// <see cref="Reach"/> from that home, or has led the monster more than <see cref="LeashRange"/> from it, the monster
    /// turns on whoever else hurt the camp in the last 2 s from within that distance; with nobody, it gives up:
    /// it walks home taking no damage, and on arrival heals fully and forgets the fight. So a camp cannot be dragged
    /// away, pulling it out of reach resets it, but one attacker walking off does not reset it for the rest. When a
    /// target dies, the camp turns on the next most recent attacker, or calms down.
    /// </summary>
    public sealed class MonsterSystem : ISimSystem
    {
        public const float LeashRange = 8f;
        /// <summary>How far from the camp a target may stand and still be gone for.</summary>
        public const float Reach = LeashRange + 4f;
        public const float HomeReach = 0.5f;

        public SimPhase Phase => SimPhase.Ai;
        public string Name => "monsters";

        public void Tick(World world)
        {
            long tick = world.Tick;
            foreach (Unit unit in world.Units)
            {
                UnitBrain brain = unit.Brain;
                if (brain.Kind != BrainKind.Monster || unit.IsDead) continue;

                if (brain.Mode == BrainMode.Returning)
                {
                    if (Vec2.Distance(unit.Position, brain.Home) <= HomeReach)
                    {
                        brain.Mode = BrainMode.Idle;
                        brain.CalmSinceTick = tick;
                        unit.IsInvulnerable = false;
                        unit.RestoreFullHealth();
                        unit.Order = UnitOrder.None;
                    }
                    else if (unit.Order.Type != OrderType.Move || unit.Order.Point != brain.Home) unit.Order = UnitOrder.MoveTo(brain.Home);
                    continue;
                }

                Unit? target = null;
                if (unit.Order.Type == OrderType.Attack && world.Units.TryGet(unit.Order.Target, out Unit? t) && IsFair(t)) target = t;
                if (target == null) target = Attacker(world, unit, Reach) ?? Attacker(world, unit, float.MaxValue);

                if (target == null)
                {
                    if (brain.Mode == BrainMode.Fighting) StartReturning(unit); // the fight is over: go home and heal
                    continue;
                }

                // Its target walked off, or led it to the end of its leash: turn on whoever else is still at the camp.
                bool strayed = Vec2.Distance(unit.Position, brain.Home) > LeashRange;
                float reach = strayed ? LeashRange : Reach;
                if (Vec2.Distance(target.Position, brain.Home) > reach) target = Attacker(world, unit, reach);
                if (target == null)
                {
                    StartReturning(unit);
                    continue;
                }

                brain.Mode = BrainMode.Fighting;
                if (unit.Order.Type != OrderType.Attack || unit.Order.Target != target.Id) unit.Order = UnitOrder.AttackUnit(target.Id);
            }
        }

        private static bool IsFair(Unit target) => target.IsAlive && !target.IsDead && target.Health > 0f && !target.IsInvulnerable;

        private static void StartReturning(Unit unit)
        {
            unit.Brain.Mode = BrainMode.Returning;
            unit.IsInvulnerable = true;
            unit.Order = UnitOrder.MoveTo(unit.Brain.Home);
        }

        /// <summary>
        /// Whoever most recently hurt any member of this monster's camp, since it last calmed down, of those within
        /// <paramref name="reach"/> of its home; of two in the same tick the one nearer to that home.
        /// </summary>
        private static Unit? Attacker(World world, Unit unit, float reach)
        {
            if (unit.Brain.Group < 0 || unit.Brain.Group >= world.Camps.Count) return null;
            CampState camp = world.Camps[unit.Brain.Group];
            Unit? best = null;
            long bestTick = long.MinValue;
            float bestFar = float.MaxValue;
            for (int m = 0; m < camp.Members.Length; m++)
            {
                if (!world.Units.TryGet(camp.Members[m], out Unit? mate)) continue;
                RecentAttackers struck = mate.Brain.Struck;
                for (int i = 0; i < struck.Count; i++)
                {
                    long when = struck.When(i);
                    if (when <= unit.Brain.CalmSinceTick || world.Tick - when > Targeting.CallForHelpTicks || when < bestTick) continue;
                    if (!world.Units.TryGet(struck.Who(i), out Unit? attacker) || !IsFair(attacker)) continue;
                    float far = Vec2.Distance(attacker.Position, unit.Brain.Home);
                    if (far > reach || (when == bestTick && far >= bestFar)) continue;
                    best = attacker;
                    bestTick = when;
                    bestFar = far;
                }
            }
            return best;
        }
    }
}
