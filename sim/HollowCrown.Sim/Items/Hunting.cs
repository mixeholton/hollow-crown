using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// What the camps of the Hollows are for (docs/BLUEPRINT.md §13, the hunter): Regalia of the hunt is sold to a
    /// Claimant whose role is <see cref="Role"/>, one piece at a time. It strikes monsters harder, heals by what it does
    /// to them, is paid more for them, and its finished pieces grow with every camp that falls near by. Any of a team may
    /// take the role at the shop, two as well as one.
    /// </summary>
    public static class Hunting
    {
        public const ClaimantRole Role = ClaimantRole.Jungle;

        /// <summary>The share more that a monster is worth to this Claimant, in gold and in experience.</summary>
        public static float Bounty(Unit claimant) => PieceOf(claimant)?.MonsterBounty ?? 0f;

        /// <summary>Whether it holds a piece of the hunt: then it cannot take another role.</summary>
        public static bool Holds(Unit claimant) => PieceOf(claimant) != null;

        private static RegaliaDefinition? PieceOf(Unit claimant)
        {
            for (int s = 0; s < Inventory.Slots; s++)
                if (claimant.Regalia[s] is RegaliaDefinition piece && piece.Kind == RegaliaKind.Hunt) return piece;
            return null;
        }

        /// <summary>Whether this fallen monster is the last of its camp. Of several that fall in one tick, one is.</summary>
        internal static bool EndsCamp(World world, Unit monster)
        {
            if (monster.Brain.Kind != BrainKind.Monster) return false;
            CampState camp = world.Camps[monster.Brain.Group];
            if (CampSystem.AnyAlive(world, camp)) return false;
            for (int m = camp.Members.Length - 1; m >= 0; m--)
                if (world.Units.TryGet(camp.Members[m], out Unit? other) && !other.DeathProcessed) return other == monster;
            return false;
        }
    }
}
