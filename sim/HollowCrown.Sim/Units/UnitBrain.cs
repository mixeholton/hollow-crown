using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;

namespace HollowCrown.Sim.Units
{
    public enum BrainKind : byte
    {
        /// <summary>Driven by commands only (players and bots).</summary>
        None,
        /// <summary>Walks a lane toward the enemy base and fights what it meets (<see cref="Ai.LevySystem"/>).</summary>
        Levy,
    }

    /// <summary>
    /// What drives a non-player unit. Plain data; the matching system in the Ai phase reads it and sets the unit's
    /// order, so movement and attacks work exactly as for a player's unit.
    /// </summary>
    public sealed class UnitBrain
    {
        public BrainKind Kind { get; private set; }
        /// <summary>The lane a Levy walks; its waypoints run from Team1's base to Team2's.</summary>
        public Lane? Lane { get; private set; }
        /// <summary>FNV-1a of the lane id, for the state hash.</summary>
        public int LaneHash { get; private set; }
        /// <summary>True for Team2's Levies, which walk the lane's waypoints backwards.</summary>
        public bool Reverse { get; private set; }
        /// <summary>Index, in walking order, of the waypoint the Levy is heading for.</summary>
        public int Waypoint { get; internal set; }
        /// <summary>Next tick at which the brain looks around for targets.</summary>
        public long NextScanTick { get; internal set; }

        public int RouteLength => Lane?.Waypoints.Length ?? 0;

        /// <summary>The <paramref name="index"/>-th waypoint in this unit's walking order.</summary>
        public Vec2 RoutePoint(int index)
        {
            Vec2[] points = Lane!.Waypoints;
            return Reverse ? points[points.Length - 1 - index] : points[index];
        }

        /// <summary>Makes the unit a Levy of <paramref name="team"/> walking <paramref name="lane"/> toward the enemy base.</summary>
        public void AssignLevy(Lane lane, TeamId team, long firstScanTick = 0)
        {
            Kind = BrainKind.Levy;
            Lane = lane;
            LaneHash = Fnv1a.Hash(lane.Id);
            Reverse = team == TeamId.Team2;
            Waypoint = 0;
            NextScanTick = firstScanTick;
        }

        public void Clear()
        {
            Kind = BrainKind.None;
            Lane = null;
            LaneHash = 0;
            Reverse = false;
            Waypoint = 0;
            NextScanTick = 0;
        }
    }
}
