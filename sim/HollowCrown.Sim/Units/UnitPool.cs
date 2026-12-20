using System;
using System.Diagnostics.CodeAnalysis;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Owns every <see cref="Unit"/> in a match. All units are created up front, so spawning, despawning
    /// and iterating never allocate. Iteration is in slot order, which keeps every system deterministic.
    /// </summary>
    public sealed class UnitPool
    {
        private readonly Unit[] _slots;
        private readonly int[] _generations;
        private readonly int[] _freeSlots;
        private int _freeCount;
        private int _highWater;
        private readonly int[] _spawnedPerTeam = new int[3]; // by TeamId: Neutral, Team1, Team2

        public UnitPool(int capacity)
        {
            if (capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity), capacity, "Capacity must be positive.");

            _slots = new Unit[capacity];
            _generations = new int[capacity];
            _freeSlots = new int[capacity];
            for (int i = 0; i < capacity; i++)
            {
                _slots[i] = new Unit(this);
                // Fill the free stack so slot 0 is handed out first.
                _freeSlots[i] = capacity - 1 - i;
            }
            _freeCount = capacity;
        }

        public int Capacity => _slots.Length;

        /// <summary>
        /// Changes whenever a unit spawns, despawns or moves, so caches of where units are (the spatial index) know
        /// when to rebuild.
        /// </summary>
        public int LayoutVersion { get; private set; }

        internal void NoteLayoutChanged() => LayoutVersion++;

        /// <summary>The unit in a slot, alive or not. For indexes that store slot numbers.</summary>
        internal Unit AtSlot(int index) => _slots[index];

        /// <summary>Number of living units.</summary>
        public int Count => Capacity - _freeCount;

        /// <summary>Takes a free slot and brings a unit to life in it.</summary>
        public Unit Spawn(TeamId team, Core.Vec2 position, float radius)
        {
            if (_freeCount == 0)
                throw new InvalidOperationException($"Unit pool is full ({Capacity} units).");

            int index = _freeSlots[--_freeCount];
            int generation = ++_generations[index];
            Unit unit = _slots[index];
            unit.Activate(new UnitId(index, generation), team, position, radius, ++_spawnedPerTeam[(int)team]);
            if (index >= _highWater) _highWater = index + 1;
            LayoutVersion++;
            return unit;
        }

        /// <summary>Kills the unit and frees its slot. Throws if the id is stale or already despawned.</summary>
        public void Despawn(UnitId id)
        {
            if (!TryGet(id, out Unit? unit))
                throw new InvalidOperationException($"{id} is not alive.");

            unit.Deactivate();
            _freeSlots[_freeCount++] = id.Index;
            LayoutVersion++;
        }

        /// <summary>Finds a living unit by id. Returns false for None, stale or dead ids.</summary>
        public bool TryGet(UnitId id, [NotNullWhen(true)] out Unit? unit)
        {
            unit = null;
            if (id.IsNone || (uint)id.Index >= (uint)_slots.Length) return false;
            if (_generations[id.Index] != id.Generation) return false;

            Unit candidate = _slots[id.Index];
            if (!candidate.IsAlive) return false;

            unit = candidate;
            return true;
        }

        /// <summary>Allocation-free iteration over living units, in slot order.</summary>
        public Enumerator GetEnumerator() => new Enumerator(this);

        public struct Enumerator
        {
            private readonly UnitPool _pool;
            private int _index;

            internal Enumerator(UnitPool pool)
            {
                _pool = pool;
                _index = -1;
            }

            public Unit Current => _pool._slots[_index];

            public bool MoveNext()
            {
                while (++_index < _pool._highWater)
                    if (_pool._slots[_index].IsAlive) return true;
                return false;
            }
        }
    }
}
