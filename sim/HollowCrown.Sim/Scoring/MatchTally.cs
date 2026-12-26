using System;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Scoring
{
    /// <summary>What one Claimant did in the whole match.</summary>
    public struct SeatTally
    {
        /// <summary>What shields and health of enemy Claimants, and what their Bulwarks and Throne, lost by it.</summary>
        public float ToClaimants, ToBuildings;
        /// <summary>What its own shields and health lost to others than its own side.</summary>
        public float Taken;
        /// <summary>The health it gave back, to itself and to others.</summary>
        public float Healed;
        /// <summary>All the gold it was paid; what it sold is not earned.</summary>
        public int Gold;
        /// <summary>Levies and monsters it struck the last blow on.</summary>
        public int LastHits;
    }

    /// <summary>
    /// What each Claimant did in the match, for telling the players when it is over (docs/BLUEPRINT.md §3, End of the match).
    /// Nothing in the match reads it, so it is not part of the state hash. The seats are <see cref="MatchScore"/>'s.
    /// </summary>
    public sealed class MatchTally
    {
        private readonly SeatTally[] _seats = new SeatTally[MatchScore.MaxSeats];

        public ref readonly SeatTally this[int seat] => ref _seats[seat];

        /// <summary>Notes what shields and health of <paramref name="target"/> lost to somebody who is not of its side.</summary>
        internal void Harmed(Unit? source, Unit target, float amount)
        {
            if (target.Seat >= 0) _seats[target.Seat].Taken += amount;
            if (source == null || source.Seat < 0) return;
            if (target.Role == UnitRole.Claimant) _seats[source.Seat].ToClaimants += amount;
            else if (target.Role == UnitRole.Structure) _seats[source.Seat].ToBuildings += amount;
        }

        internal void Healed(Unit? source, float amount)
        {
            if (source != null && source.Seat >= 0) _seats[source.Seat].Healed += amount;
        }

        /// <summary>Gives a unit gold it has earned.</summary>
        internal void Pay(Unit unit, int gold)
        {
            unit.Gold += gold;
            if (unit.Seat >= 0) _seats[unit.Seat].Gold += gold;
        }

        internal void LastHit(Unit killer)
        {
            if (killer.Seat >= 0) _seats[killer.Seat].LastHits++;
        }
    }
}
