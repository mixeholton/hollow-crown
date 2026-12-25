using System.Collections.Generic;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Summons
{
    /// <summary>
    /// What was summoned goes when its time is up. A rat runs at what its owner attacks, else at what it was let out at,
    /// else at the nearest enemy near its owner, and else at its owner's heels; it never goes far from them. Structures it
    /// leaves alone.
    /// </summary>
    public sealed class SummonSystem : ISimSystem
    {
        private const long ScanTicks = 5;
        /// <summary>Metres from its owner: how far a rat looks for something, and how far it follows it.</summary>
        public const float LookRange = 6f, Leash = 10f;
        /// <summary>It follows its owner this closely.</summary>
        private const float Heel = 2f;

        /// <summary>Where a hawk sits, from the middle of its quarry.</summary>
        public static readonly Vec2 Perch = new Vec2(0.35f, 0.35f);

        private List<Unit>? _near;

        public SimPhase Phase => SimPhase.Ai;
        public string Name => "summons";

        public void Tick(World world)
        {
            if (_near == null) _near = new List<Unit>(world.Units.Capacity);
            foreach (Unit unit in world.Units)
            {
                if (!unit.Summon.IsActive || unit.IsDead) continue;
                if (world.Tick >= unit.Summon.EndTick || !world.Units.TryGet(unit.Summon.Owner, out Unit? owner))
                {
                    world.Units.Despawn(unit.Id); // safe: the enumerator only reads slot flags
                    continue;
                }
                if (unit.Summon.Kind == SummonKind.Hawk)
                {
                    if (world.Units.TryGet(unit.Summon.Quarry, out Unit? quarry) && !quarry.IsDead && !quarry.Hidden.IsActive) unit.Position = quarry.Position + Perch;
                    else world.Units.Despawn(unit.Id);
                    continue;
                }
                if (unit.Summon.Kind == SummonKind.Rat && (world.Tick + unit.Id.Index) % ScanTicks == 0) Lead(world, unit, owner);
            }
        }

        /// <summary>The hawk of this falconer that is out; null for none.</summary>
        internal static Unit? HawkOf(World world, Unit falconer)
        {
            foreach (Unit unit in world.Units)
                if (unit.Summon.Kind == SummonKind.Hawk && unit.Summon.Owner == falconer.Id && !unit.IsDead) return unit;
            return null;
        }

        private void Lead(World world, Unit rat, Unit owner)
        {
            Unit? prey = (owner.Order.Type == OrderType.Attack ? Prey(world, rat, owner, owner.Order.Target) : null)
                ?? Prey(world, rat, owner, rat.Summon.Quarry) ?? Nearest(world, rat, owner);
            if (prey != null)
            {
                if (rat.Order.Type != OrderType.Attack || rat.Order.Target != prey.Id) rat.Order = UnitOrder.AttackUnit(prey.Id);
                return;
            }
            if (rat.EdgeDistanceTo(owner) > Heel) rat.Order = UnitOrder.MoveTo(owner.Position);
            else if (rat.Order.Type != OrderType.None) rat.StopOrders();
        }

        private static Unit? Prey(World world, Unit rat, Unit owner, UnitId id) =>
            world.Units.TryGet(id, out Unit? prey) && IsPrey(world, rat, prey) && Vec2.Distance(owner.Position, prey.Position) <= Leash ? prey : null;

        private static bool IsPrey(World world, Unit rat, Unit other) => other.Role != UnitRole.Structure && Targeting.IsFairForPlayer(world, rat, other);

        /// <summary>The enemy nearest to the rat of those near its owner; monsters only if it was let out at them.</summary>
        private Unit? Nearest(World world, Unit rat, Unit owner)
        {
            world.Spatial.QueryCircle(owner.Position, LookRange, _near!);
            Unit? best = null;
            float bestDistance = 0f;
            for (int i = 0; i < _near!.Count; i++)
            {
                Unit other = _near[i];
                if (other.Team == TeamId.Neutral || !IsPrey(world, rat, other)) continue;
                float distance = rat.EdgeDistanceTo(other);
                if (!Targeting.Beats(0, distance, other, 0, bestDistance, best)) continue;
                best = other;
                bestDistance = distance;
            }
            return best;
        }
    }
}
