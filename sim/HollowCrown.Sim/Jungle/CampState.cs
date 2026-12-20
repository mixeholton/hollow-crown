using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Jungle
{
    /// <summary>One camp on the map during a match: where it is, what spawns there, when, and who is alive. Hashed.</summary>
    public sealed class CampState
    {
        internal CampState(string id, CampDefinition definition, Vec2 position, bool mirrored, long firstSpawnTick, long respawnTicks)
        {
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
        public CampDefinition Definition { get; }
        public Vec2 Position { get; }
        /// <summary>True on the east half: member offsets are turned 180° so the jungle stays point-symmetric.</summary>
        public bool Mirrored { get; }
        public long RespawnTicks { get; }

        /// <summary>Tick of the next spawn; 0 while the camp is up (or cleared and not yet scheduled).</summary>
        public long NextSpawnTick { get; internal set; }

        /// <summary>The members of the current spawn (stale ids once they die).</summary>
        public UnitId[] Members { get; }

        public Vec2 HomeOf(int member)
        {
            Vec2 offset = Definition.Members[member].Offset;
            return Mirrored ? Position - offset : Position + offset;
        }
    }
}
