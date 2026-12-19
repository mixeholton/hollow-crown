using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// Owns every projectile in a match, created up front so launching never allocates. If the pool is full a
    /// launch is dropped and counted; size the pool so that never happens in a real match.
    /// </summary>
    public sealed class ProjectilePool
    {
        private readonly Projectile[] _slots;
        private int _searchStart;

        public ProjectilePool(int capacity)
        {
            _slots = new Projectile[capacity];
            for (int i = 0; i < capacity; i++) _slots[i] = new Projectile();
        }

        public int Capacity => _slots.Length;

        /// <summary>Projectiles currently in flight.</summary>
        public int Count { get; private set; }

        /// <summary>Launches lost to a full pool since the match started.</summary>
        public long Dropped { get; private set; }

        /// <summary>Launches a shot that chases <paramref name="target"/>. Returns false if the pool is full.</summary>
        public bool SpawnHoming(Unit source, Unit target, float speed, DamageType type, float amount)
        {
            if (Count == _slots.Length)
            {
                Dropped++;
                return false;
            }

            Projectile p = TakeFreeSlot();
            p.IsAlive = true;
            p.JustSpawned = true;
            p.Source = source.Id;
            p.Target = target.Id;
            p.Team = source.Team;
            p.Position = source.Position;
            p.Speed = speed;
            p.DamageType = type;
            p.Amount = amount;
            Count++;
            return true;
        }

        internal void Despawn(Projectile projectile)
        {
            if (!projectile.IsAlive) return;
            projectile.IsAlive = false;
            Count--;
        }

        /// <summary>Lowest free slot from the search start, so slot use is deterministic.</summary>
        private Projectile TakeFreeSlot()
        {
            for (int n = 0; n < _slots.Length; n++)
            {
                int i = (_searchStart + n) % _slots.Length;
                if (_slots[i].IsAlive) continue;
                _searchStart = (i + 1) % _slots.Length;
                return _slots[i];
            }
            throw new System.InvalidOperationException("Projectile count and slots disagree.");
        }

        /// <summary>Allocation-free iteration over projectiles in flight, in slot order.</summary>
        public Enumerator GetEnumerator() => new Enumerator(_slots);

        public struct Enumerator
        {
            private readonly Projectile[] _slots;
            private int _index;

            internal Enumerator(Projectile[] slots)
            {
                _slots = slots;
                _index = -1;
            }

            public Projectile Current => _slots[_index];

            public bool MoveNext()
            {
                while (++_index < _slots.Length)
                    if (_slots[_index].IsAlive) return true;
                return false;
            }
        }
    }
}
