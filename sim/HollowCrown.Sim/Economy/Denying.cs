using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Economy
{
    /// <summary>
    /// Denying (the owner's third playtest): a Claimant may put down a Levy of its own side that is down to
    /// <see cref="Below"/> of its health. Its gold is worth <see cref="GoldShare"/> of itself then, and the enemy's Claimants near by share only
    /// <see cref="ExperienceShare"/> of the experience it would have been worth to them.
    /// </summary>
    public static class Denying
    {
        public const float Below = 0.5f;
        public const float ExperienceShare = 0.5f;
        /// <summary>The owner, 2026-12-29: "a minor money when killing your own lane creatures".</summary>
        public const float GoldShare = 0.25f;

        public static bool May(Unit who, Unit levy) =>
            who.Role == UnitRole.Claimant && levy.Team == who.Team && levy.Brain.Kind == BrainKind.Levy && !levy.IsDead &&
            levy.Health <= Below * levy.Stats.Get(Stats.StatId.MaxHealth);
    }
}
