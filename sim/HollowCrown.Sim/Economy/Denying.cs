using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Economy
{
    /// <summary>
    /// Denying (the owner's third playtest): a Claimant may put down a Levy of its own side that is down to
    /// <see cref="Below"/> of its health. Nobody gets gold for it, and the enemy's Claimants near by share only
    /// <see cref="ExperienceShare"/> of the experience it would have been worth to them.
    /// </summary>
    public static class Denying
    {
        public const float Below = 0.5f;
        public const float ExperienceShare = 0.5f;

        public static bool May(Unit who, Unit levy) =>
            who.Role == UnitRole.Claimant && levy.Team == who.Team && levy.Brain.Kind == BrainKind.Levy && !levy.IsDead &&
            levy.Health <= Below * levy.Stats.Get(Stats.StatId.MaxHealth);
    }
}
