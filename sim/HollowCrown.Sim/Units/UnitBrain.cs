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
        /// <summary>A tower: shoots enemies in range by priority (<see cref="Ai.BulwarkSystem"/>).</summary>
        Bulwark,
        /// <summary>A team's base. Never attacks; destroying it wins the match.</summary>
        Throne,
        /// <summary>A neutral camp monster: fights back, leashes, resets (<see cref="Ai.MonsterSystem"/>).</summary>
        Monster,
        /// <summary>The knight before a Throne (<see cref="Structures.KnightSystem"/>).</summary>
        Knight,
    }

    public enum BrainMode : byte
    {
        Idle,
        Fighting,
        /// <summary>Walking home after a leash; takes no damage and heals fully on arrival.</summary>
        Returning,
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

        /// <summary>A Bulwark's tier: 1 is the outermost. 0 for everything else.</summary>
        public int Tier { get; private set; }
        /// <summary>A structure's attack damage at minute 0 and its growth per minute.</summary>
        public float DamageBase { get; private set; }
        public float DamagePerMinute { get; private set; }
        /// <summary>True while a structure's footprint is shut in the navigation grid.</summary>
        public bool FootprintBlocked { get; internal set; }

        /// <summary>A monster's spot in its camp, or a knight's post.</summary>
        public Vec2 Home { get; private set; }
        /// <summary>A monster's camp (index into <see cref="World.Camps"/>).</summary>
        public int Group { get; private set; }
        public BrainMode Mode { get; internal set; }
        /// <summary>Attacks before this tick are forgotten (set when a monster resets).</summary>
        public long CalmSinceTick { get; internal set; }
        /// <summary>Who struck this monster lately; empty for everything else.</summary>
        public RecentAttackers Struck { get; } = new RecentAttackers();

        /// <summary>The Claimant a Bulwark is shooting at, and since when without a pause: it hits harder the longer.</summary>
        public UnitId HeatedBy { get; internal set; } = UnitId.None;
        public long HeatedSinceTick { get; internal set; }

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

        /// <summary>Makes the unit a Bulwark (lane and tier; no lane for one that guards the Throne) or a Throne (no lane).</summary>
        public void AssignStructure(BrainKind kind, Lane? lane, int tier, float damageBase, float damagePerMinute)
        {
            Kind = kind;
            Lane = lane;
            LaneHash = lane == null ? 0 : Fnv1a.Hash(lane.Id);
            Reverse = false;
            Waypoint = 0;
            NextScanTick = 0;
            Tier = tier;
            DamageBase = damageBase;
            DamagePerMinute = damagePerMinute;
            FootprintBlocked = false;
            HeatedBy = UnitId.None;
            HeatedSinceTick = 0;
        }

        public void AssignMonster(int camp, Vec2 home, long tick)
        {
            Clear();
            Kind = BrainKind.Monster;
            Group = camp;
            Home = home;
            CalmSinceTick = tick;
        }

        public void AssignKnight(Vec2 home)
        {
            Clear();
            Kind = BrainKind.Knight;
            Home = home;
        }

        public void Clear()
        {
            Home = Vec2.Zero;
            Group = 0;
            Mode = BrainMode.Idle;
            CalmSinceTick = 0;
            Struck.Clear();
            HeatedBy = UnitId.None;
            HeatedSinceTick = 0;
            Tier = 0;
            DamageBase = 0f;
            DamagePerMinute = 0f;
            FootprintBlocked = false;
            Kind = BrainKind.None;
            Lane = null;
            LaneHash = 0;
            Reverse = false;
            Waypoint = 0;
            NextScanTick = 0;
        }
    }
}
