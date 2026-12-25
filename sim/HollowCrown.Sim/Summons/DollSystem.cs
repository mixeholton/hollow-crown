using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Summons
{
    /// <summary>
    /// Griselda's doll: made after an enemy, it stands on that enemy's side, so that what strikes enemies strikes it, and what
    /// strikes it is felt by the one it is made after (<see cref="Combat.CombatService"/>), as long as its thread holds
    /// (<see cref="ThreadState"/>). Any Claimant of that side who sets foot on it breaks it.
    /// </summary>
    public sealed class DollSystem : ISimSystem
    {
        /// <summary>From this far, in metres, it is under somebody's foot.</summary>
        public const float Edge = 0.9f;
        /// <summary>Nobody breaks it sooner: time for one blow at it.</summary>
        public const long StandsTicks = SimInfo.TicksPerSecond / 2;

        private List<Unit>? _near;

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "dolls";

        public void Tick(World world)
        {
            if (_near == null) _near = new List<Unit>(world.Units.Capacity);
            foreach (Unit doll in world.Units)
            {
                if (doll.Summon.Kind != SummonKind.Doll || doll.IsDead) continue;
                if (!doll.Thread.IsTied || (world.Tick >= doll.Summon.SinceTick + StandsTicks && IsTrodden(world, doll)))
                    world.Units.Despawn(doll.Id); // safe: the enumerator only reads slot flags
            }
        }

        private bool IsTrodden(World world, Unit doll)
        {
            world.Spatial.QueryCircle(doll.Position, Edge, _near!);
            for (int i = 0; i < _near!.Count; i++)
            {
                Unit unit = _near[i];
                if (unit.Role == UnitRole.Claimant && unit.Team == doll.Team && !unit.IsDead && !unit.Hidden.IsActive && Vec2.Distance(unit.Position, doll.Position) <= Edge) return true;
            }
            return false;
        }
    }
}
