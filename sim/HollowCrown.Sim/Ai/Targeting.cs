using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Ai
{
    /// <summary>Rules shared by every brain that picks fights.</summary>
    public static class Targeting
    {
        /// <summary>How long an attack on an allied Claimant counts as a call for help (2 s).</summary>
        public const int CallForHelpTicks = 60;

        /// <summary>
        /// True if <paramref name="candidate"/> (rank, distance) beats the best so far: lower rank, then nearer body,
        /// then the lower <see cref="Unit.TeamSerial"/>. Never slot order: the two teams' mirror-image units do not
        /// hold mirror-image slots, and stacked Levies tie on distance all the time.
        /// </summary>
        public static bool Beats(int rank, float distance, Unit candidate, int bestRank, float bestDistance, Unit? best) =>
            best == null || rank < bestRank ||
            (rank == bestRank && (distance < bestDistance || (distance == bestDistance && candidate.TeamSerial < best.TeamSerial)));

        /// <summary>
        /// Alive, not dead, attackable, on the other team, not neutral (brains leave monsters alone) and visible to
        /// <paramref name="unit"/>'s team (brains do not see through the fog).
        /// </summary>
        public static bool IsHostile(World world, Unit unit, Unit other) =>
            IsEnemy(unit, other) && other.Team != TeamId.Neutral && world.CanSee(unit.Team, other);

        /// <summary>
        /// What a player's attack-move may fight: as <see cref="IsHostile"/>, but monsters too (a player clears camps
        /// that way; the brains never do).
        /// </summary>
        public static bool IsFairForPlayer(World world, Unit unit, Unit other) => IsEnemy(unit, other) && world.CanSee(unit.Team, other);

        private static bool IsEnemy(Unit unit, Unit other) =>
            other.IsAlive && !other.IsDead && other.Health > 0f && !other.IsInvulnerable && !other.Hidden.IsActive &&
            other.Team != unit.Team && other.Role != UnitRole.Device; // a device is broken by who means to

        /// <summary>
        /// True if <paramref name="enemy"/> damaged an allied Claimant of <paramref name="self"/> in the last
        /// <see cref="CallForHelpTicks"/> ticks and that ally's body is within <paramref name="reach"/> of self's body.
        /// </summary>
        public static bool HasHurtAnAllyNearby(World world, Unit self, Unit enemy, float reach)
        {
            foreach (Unit ally in world.Units) // Claimants are few; a query here would clobber the caller's list
            {
                if (ally.Role != UnitRole.Claimant || ally.Team != self.Team || ally.IsDead) continue;
                if (ally.LastAttacker != enemy.Id || world.Tick - ally.LastAttackedAtTick > CallForHelpTicks) continue;
                if (self.EdgeDistanceTo(ally) <= reach) return true;
            }
            return false;
        }
    }
}
