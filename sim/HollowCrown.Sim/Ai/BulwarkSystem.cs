using System.Collections.Generic;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Ai
{
    /// <summary>
    /// Bulwark (tower) targeting (docs/BLUEPRINT.md §13). A Bulwark shoots enemies whose bodies are within its
    /// AttackRange. It keeps its target while that target stays in range and alive, except that an enemy Claimant who
    /// hurt an allied Claimant inside its range in the last 2 s takes over at once ("don't fight under their tower").
    /// Otherwise a new target is, in order: the nearest enemy Levy or other expendable unit, then the nearest enemy
    /// Claimant. Structures and neutral monsters are never targeted. It looks around every <see cref="ScanTicks"/>
    /// ticks, and at once when its target is gone. Its damage grows with whole minutes of match time.
    /// </summary>
    public sealed class BulwarkSystem : ISimSystem
    {
        public const int ScanTicks = 4;

        private const int RankCallForHelp = 0, RankExpendable = 1, RankClaimant = 2, RankNone = int.MaxValue;

        private List<Unit>? _nearby;

        public SimPhase Phase => SimPhase.Ai;
        public string Name => "bulwarks";

        public void Tick(World world)
        {
            if (_nearby == null) _nearby = new List<Unit>(world.Units.Capacity);
            long tick = world.Tick;
            int minutes = (int)(tick / (SimInfo.TicksPerSecond * 60));

            foreach (Unit unit in world.Units)
            {
                UnitBrain brain = unit.Brain;
                if (brain.Kind != BrainKind.Bulwark || unit.IsDead) continue;

                float range = unit.Stats.Get(StatId.AttackRange);
                Unit? current = null;
                if (unit.Order.Type == OrderType.Attack && world.Units.TryGet(unit.Order.Target, out Unit? t) &&
                    Targeting.IsHostile(world, unit, t) && t.Role != UnitRole.Structure && unit.EdgeDistanceTo(t) <= range)
                    current = t;

                bool lost = current == null && unit.Order.Type == OrderType.Attack;
                if (current != null && tick < brain.NextScanTick) continue;
                if (current == null && !lost && tick < brain.NextScanTick) continue;
                brain.NextScanTick = tick + ScanTicks;

                float damage = brain.DamageBase + brain.DamagePerMinute * minutes;
                if (unit.Stats.Get(StatId.AttackDamage) != damage) unit.Stats.SetBase(StatId.AttackDamage, damage);

                if (current != null && Rank(world, unit, current, range) == RankCallForHelp) continue;
                Unit? best = FindTarget(world, unit, range, callForHelpOnly: current != null);
                if (best != null) unit.Order = UnitOrder.AttackUnit(best.Id);
                else if (current == null) unit.Order = UnitOrder.None;
            }
        }

        private Unit? FindTarget(World world, Unit unit, float range, bool callForHelpOnly)
        {
            List<Unit> nearby = _nearby!;
            world.Spatial.QueryCircle(unit.Position, range + unit.Radius, nearby); // bodies within range of this body

            Unit? best = null;
            int bestRank = RankNone;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < nearby.Count; i++)
            {
                Unit other = nearby[i];
                if (!Targeting.IsHostile(world, unit, other) || other.Role == UnitRole.Structure) continue;
                int rank = Rank(world, unit, other, range);
                if (callForHelpOnly && rank != RankCallForHelp) continue;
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

        private static int Rank(World world, Unit bulwark, Unit enemy, float range)
        {
            if (enemy.Role != UnitRole.Claimant) return RankExpendable;
            return Targeting.HasHurtAnAllyNearby(world, bulwark, enemy, range) ? RankCallForHelp : RankClaimant;
        }
    }
}
