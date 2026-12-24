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
                           bool reflected = false, GreatMonster great = GreatMonster.None)
        {
            Great = great;
            _reflected = reflected;
            Id = id;
            IdHash = Fnv1a.Hash(id);
            Definition = definition;
            Position = position;
            Mirrored = mirrored;
            RespawnTicks = respawnTicks;
            NextSpawnTick = firstSpawnTick;
            Members = new UnitId[definition.Members.Length];
        }

        public string Id { get; }
        public int IdHash { get; }
        /// <summary>Which great monster's pit this is; <see cref="GreatMonster.None"/> for an ordinary camp.</summary>
        public GreatMonster Great { get; }
        public CampDefinition Definition { get; }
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
