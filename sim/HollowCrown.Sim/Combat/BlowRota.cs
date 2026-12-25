using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// What a Claimant's attacks do besides their damage, blow after blow and round again: Wat's every third blow,
    /// Piers's three arrowheads. A blow is an ability's effects on the unit struck; null is a blow like any other.
    /// Shared, immutable content.
    /// </summary>
    public sealed class BlowRota
    {
        /// <summary>Levels between one rank of the blows and the next.</summary>
        public const int LevelsPerRank = 5;

        public readonly AbilityDefinition?[] Blows;
        /// <summary>The count starts over with another target, or once none has landed for <see cref="Ticks"/>.</summary>
        public readonly bool SameTarget;
        public readonly long Ticks;

        public BlowRota(AbilityDefinition?[] blows, bool sameTarget, long ticks)
        {
            Blows = blows;
            SameTarget = sameTarget;
            Ticks = ticks;
        }

        public static int RankAt(AbilityDefinition blow, int level) => System.Math.Min(blow.MaxRank, 1 + (level - 1) / LevelsPerRank);
    }
}
