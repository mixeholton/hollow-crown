using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Maps
{
    /// <summary>
    /// The servants' way out of a base: a door at home, and where it comes out on a lane, beside the team's own Bulwark that
    /// keeps it. One way only, for that team only, and shut for good once its keeper has fallen (<see cref="Economy.PassageSystem"/>).
    /// </summary>
    public sealed class Passage
    {
        /// <summary>How near the door's middle a Claimant's own must be, in metres.</summary>
        public const float DoorRadius = 2f;
        /// <summary>The tier of the Bulwark that keeps it.</summary>
        public const int KeeperTier = 2;
        /// <summary>It comes out no farther than this from its keeper, who watches over it.</summary>
        public const float MaxExitDistance = 7f;

        public Passage(TeamId team, string lane, Vec2 door, Vec2 exit)
        {
            Team = team;
            Lane = lane;
            Door = door;
            Exit = exit;
        }

        public TeamId Team { get; }
        public string Lane { get; }
        public Vec2 Door { get; }
        public Vec2 Exit { get; }

        public bool IsKeptBy(TeamId team, string? lane, int tier) => team == Team && tier == KeeperTier && lane == Lane;
        public bool IsAtDoor(Vec2 at) => Vec2.DistanceSquared(at, Door) <= DoorRadius * DoorRadius;
    }
}
