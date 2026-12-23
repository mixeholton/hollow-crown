using HollowCrown.Sim.Core;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Terrain
{
    /// <summary>
    /// Walls raised during a match (Brakka's masonry): rectangles that are real terrain until they expire. They shut
    /// their cells on the navigation grid (grown by the grid's clearance, as static walls are), so units walk around
    /// them and are pushed out of them, and the stone itself stops line
    /// projectiles (skillshots) of both teams. Homing projectiles (auto-attacks, Bulwark shots) and sight pass over.
    /// A fixed number of slots, so raising one never allocates. Hashed.
    /// </summary>
    public sealed class TerrainWalls
    {
        public const int DefaultCapacity = 16;

        private readonly Vec2[][] _corners;
        /// <summary>The same walls grown by the grid's clearance: the ground they shut, so bodies do not clip the stone.</summary>
        private readonly Vec2[][] _shut;
        private readonly long[] _expiresAt;
        private readonly bool[] _active;
        private readonly TeamId[] _team;

        public TerrainWalls(int capacity = DefaultCapacity)
        {
            _corners = new Vec2[capacity][];
            _shut = new Vec2[capacity][];
            for (int i = 0; i < capacity; i++)
            {
                _corners[i] = new Vec2[4];
                _shut[i] = new Vec2[4];
            }
            _expiresAt = new long[capacity];
            _active = new bool[capacity];
            _team = new TeamId[capacity];
        }

        public int Capacity => _active.Length;
        public int Count { get; private set; }
        /// <summary>Walls refused because every slot was taken.</summary>
        public long Refused { get; private set; }

        public bool IsActive(int slot) => _active[slot];
        public long ExpiresAt(int slot) => _expiresAt[slot];
        public Vec2 Corner(int slot, int corner) => _corners[slot][corner];
        /// <summary>Whose wall it is. It stops both sides alike: for clients to draw it, not hashed.</summary>
        public TeamId TeamAt(int slot) => _team[slot];
        /// <summary>The two ends of its middle line.</summary>
        public Vec2 End(int slot, bool far) => far ? (_corners[slot][1] + _corners[slot][2]) * 0.5f : (_corners[slot][0] + _corners[slot][3]) * 0.5f;
        public float Thickness(int slot) => Vec2.Distance(_corners[slot][0], _corners[slot][3]);

        /// <summary>
        /// Raises a wall <paramref name="length"/> long and <paramref name="thickness"/> thick, centred on
        /// <paramref name="centre"/> and running across <paramref name="facing"/> (a unit vector), until
        /// <paramref name="expiresAt"/>. Returns false if every slot is in use.
        /// </summary>
        public bool Raise(NavGrid? nav, Vec2 centre, Vec2 facing, float length, float thickness, long expiresAt,
            TeamId team = TeamId.Neutral)
        {
            int slot = -1;
            for (int i = 0; i < _active.Length && slot < 0; i++) if (!_active[i]) slot = i;
            if (slot < 0)
            {
                Refused++;
                return false;
            }
            Rectangle(_corners[slot], centre, facing, length, thickness);
            float grow = nav == null ? 0f : nav.Clearance * 2f;
            Rectangle(_shut[slot], centre, facing, length + grow, thickness + grow);
            _expiresAt[slot] = expiresAt;
            _team[slot] = team;
            _active[slot] = true;
            Count++;
            nav?.SetBlocked(_shut[slot], true);
            return true;
        }

        private static void Rectangle(Vec2[] c, Vec2 centre, Vec2 facing, float length, float thickness)
        {
            var across = new Vec2(-facing.Y, facing.X) * (length * 0.5f);
            Vec2 depth = facing * (thickness * 0.5f);
            c[0] = centre - across - depth;
            c[1] = centre + across - depth;
            c[2] = centre + across + depth;
            c[3] = centre - across + depth;
        }

        /// <summary>Takes down every wall whose time is up (its last tick is <see cref="ExpiresAt"/> − 1).</summary>
        public void Expire(NavGrid? nav, long tick)
        {
            for (int i = 0; i < _active.Length; i++)
            {
                if (!_active[i] || tick < _expiresAt[i]) continue;
                _active[i] = false;
                Count--;
                nav?.SetBlocked(_shut[i], false);
            }
        }

        /// <summary>How far along a segment the first standing wall is; false if the segment misses them all.</summary>
        public bool FirstHit(Vec2 start, Vec2 dir, float length, out float along)
        {
            along = float.MaxValue;
            bool hit = false;
            for (int i = 0; i < _active.Length; i++)
            {
                if (!_active[i] || !Geometry.SegmentEntersConvex(start, dir, length, _corners[i], out float t) || t >= along) continue;
                along = t;
                hit = true;
            }
            return hit;
        }
    }
}
