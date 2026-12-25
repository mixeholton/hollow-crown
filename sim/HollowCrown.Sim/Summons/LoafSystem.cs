using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Summons
{
    /// <summary>
    /// Beatrice's loaves: the first Claimant to come by has one that has lain for <see cref="CoolTicks"/>. A friend who is hurt eats
    /// it and is mended (<see cref="Unit.Bread"/>); an enemy treads it into the ground; a friend who is whole leaves it.
    /// </summary>
    public sealed class LoafSystem : ISimSystem
    {
        /// <summary>From this far, in metres, it is had.</summary>
        public const float Edge = 0.9f;
        public const long CoolTicks = SimInfo.TicksPerSecond / 2;

        private List<Unit>? _near;

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "loaves";

        public void Tick(World world)
        {
            if (_near == null) _near = new List<Unit>(world.Units.Capacity);
            foreach (Unit loaf in world.Units)
            {
                if (loaf.Summon.Kind != SummonKind.Loaf || loaf.IsDead || world.Tick < loaf.Summon.SinceTick + CoolTicks) continue;
                Unit? first = First(world, loaf);
                if (first == null) continue;
                world.Units.TryGet(loaf.Summon.Owner, out Unit? baker);
                Vec2 at = loaf.Position;
                bool eaten = first.Team == loaf.Team;
                world.Units.Despawn(loaf.Id); // safe: the enumerator only reads slot flags
                if (!eaten || baker?.Bread == null) continue;
                var ctx = new EffectContext(world, baker, BlowRota.RankAt(baker.Bread, baker.Stats.Level), at, first);
                for (int i = 0; i < baker.Bread.Effects.Count; i++) baker.Bread.Effects[i].Apply(ctx);
            }
        }

        private Unit? First(World world, Unit loaf)
        {
            world.Spatial.QueryCircle(loaf.Position, Edge, _near!);
            Unit? best = null;
            float bestDistance = Edge;
            for (int i = 0; i < _near!.Count; i++)
            {
                Unit unit = _near[i];
                float distance = Vec2.Distance(unit.Position, loaf.Position);
                if (unit.Role != UnitRole.Claimant || distance > bestDistance || !EffectTargets.Matches(loaf.Team, unit, Affects.All)) continue;
                if (unit.Team == loaf.Team && unit.Health >= unit.Stats.Get(Stats.StatId.MaxHealth) - 1f) continue;
                if (best != null && distance == bestDistance) continue;
                best = unit;
                bestDistance = distance;
            }
            return best;
        }
    }
}
