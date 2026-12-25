using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Jungle
{
    /// <summary>The monsters a whole team goes for. Each has pits of its own on the map.</summary>
    public enum GreatMonster : byte { None, Gaoler, Hound }

    /// <summary>One camp on the map during a match: where it is, what spawns there, when, and who is alive. Hashed.</summary>
    public sealed class CampState
    {
        internal CampState(string id, CampDefinition definition, Vec2 position, bool mirrored, long firstSpawnTick, long respawnTicks,
                           bool reflected = false)
            : this(id, new[] { definition }, position, mirrored, firstSpawnTick, respawnTicks, reflected, GreatMonster.None, 0) { }

        /// <summary>A pit: one of these kinds at a time, an elder from <paramref name="elderFromTick"/> on (0: never).</summary>
        internal CampState(string id, CampDefinition[] kinds, Vec2 position, bool mirrored, long firstSpawnTick, long respawnTicks,
                           bool reflected, GreatMonster great, long elderFromTick)
        {
            Great = great;
            _kinds = kinds;
            _came = new int[kinds.Length];
            _elderFromTick = elderFromTick;
            _reflected = reflected;
            Id = id;
            IdHash = Fnv1a.Hash(id);
            Position = position;
            Mirrored = mirrored;
            RespawnTicks = respawnTicks;
            NextSpawnTick = firstSpawnTick;
            Members = new UnitId[Definition.Members.Length];
        }

        public string Id { get; }
        public int IdHash { get; }
        /// <summary>Which great monster's pit this is; <see cref="GreatMonster.None"/> for an ordinary camp.</summary>
        public GreatMonster Great { get; }
        /// <summary>What is there, or comes next.</summary>
        public CampDefinition Definition => _kinds[Kind];
        private readonly CampDefinition[] _kinds;
        private readonly int[] _came;
        private readonly long _elderFromTick;

        /// <summary>How many kinds may come here; 1 for an ordinary camp.</summary>
        public int Kinds => _kinds.Length;
        /// <summary>Which of them is there or comes next: everybody is told.</summary>
        public int Kind { get; private set; }
        /// <summary>Whether that one is an elder.</summary>
        public bool IsElder { get; private set; }
        /// <summary>How often this kind has been chosen.</summary>
        public int Came(int kind) => _came[kind];

        /// <summary>
        /// Sets when the next one comes and draws its kind: of those that came least often, so that all have been here
        /// before one is here again, and never the same twice running.
        /// </summary>
        internal void Await(long tick, Pcg32 rng)
        {
            NextSpawnTick = tick;
            IsElder = _elderFromTick > 0 && tick >= _elderFromTick;
            if (_kinds.Length == 1) return;
            int last = NextAfterAny ? Kind : -1, least = int.MaxValue, choice = 0;
            for (int k = 0; k < _kinds.Length; k++)
                if (k != last) least = System.Math.Min(least, _came[k]);
            for (int k = 0; k < _kinds.Length; k++)
                if (k != last && _came[k] == least) choice++;
            choice = rng.NextInt(choice);
            for (int k = 0; k < _kinds.Length; k++)
            {
                if (k == last || _came[k] != least || choice-- > 0) continue;
                Kind = k;
                break;
            }
            _came[Kind]++;
        }

        private bool NextAfterAny
        {
            get
            {
                for (int k = 0; k < _came.Length; k++)
                    if (_came[k] > 0) return true;
                return false;
            }
        }
        public Vec2 Position { get; }
        /// <summary>
        /// True on the east half: member offsets are mirrored as the map is (turned 180°, or reflected across the centre
        /// line) so the jungle stays symmetric.
        /// </summary>
        public bool Mirrored { get; }
        private readonly bool _reflected;
        public long RespawnTicks { get; }

        /// <summary>Tick of the next spawn; 0 while the camp is up (or cleared and not yet scheduled).</summary>
        public long NextSpawnTick { get; internal set; }

        /// <summary>The members of the current spawn (stale ids once they die).</summary>
        public UnitId[] Members { get; }

        public Vec2 HomeOf(int member)
        {
            Vec2 offset = Definition.Members[member].Offset;
            if (!Mirrored) return Position + offset;
            return _reflected ? new Vec2(Position.X - offset.X, Position.Y + offset.Y) : Position - offset;
        }
    }
}
