using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Vision
{
    /// <summary>
    /// Sight that belongs to no unit: Lady Vesper's lanterns (docs/BLUEPRINT.md §13). Each reveals a circle for a
    /// team until it expires. A fixed number of slots, so placing one never allocates; hashed.
    /// </summary>
    public sealed class VisionSources
    {
        public const int DefaultCapacity = 32;

        private readonly TeamId[] _team;
        private readonly Vec2[] _centre;
        private readonly float[] _radius;
        private readonly long[] _expiresAt;

        public VisionSources(int capacity = DefaultCapacity)
        {
            _team = new TeamId[capacity];
            _centre = new Vec2[capacity];
            _radius = new float[capacity];
            _expiresAt = new long[capacity];
        }

        public int Capacity => _team.Length;
        public int Count { get; private set; }
        public long Refused { get; private set; }

        public bool IsActive(int slot) => _expiresAt[slot] > 0;
        public TeamId TeamAt(int slot) => _team[slot];
        public Vec2 CentreAt(int slot) => _centre[slot];
        public float RadiusAt(int slot) => _radius[slot];
        public long ExpiresAt(int slot) => _expiresAt[slot];

        /// <summary>Reveals a circle for <paramref name="team"/> through tick <paramref name="expiresAt"/> − 1.</summary>
        public bool Add(TeamId team, Vec2 centre, float radius, long expiresAt)
        {
            for (int i = 0; i < _team.Length; i++)
            {
                if (_expiresAt[i] > 0) continue;
                _team[i] = team;
                _centre[i] = centre;
                _radius[i] = radius;
                _expiresAt[i] = expiresAt;
                Count++;
                return true;
            }
            Refused++;
            return false;
        }

        internal void Expire(long tick)
        {
            for (int i = 0; i < _team.Length; i++)
            {
                if (_expiresAt[i] == 0 || tick < _expiresAt[i]) continue;
                _expiresAt[i] = 0;
                Count--;
            }
        }
    }
}
