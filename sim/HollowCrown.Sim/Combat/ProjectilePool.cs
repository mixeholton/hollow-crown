using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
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

        /// <summary>The match's own stream (<see cref="TakeFreeSlot"/>).</summary>
        internal Pcg32? Rng { get; set; }

        public ProjectilePool(int capacity)
        {
            _slots = new Projectile[capacity];
            for (int i = 0; i < capacity; i++) _slots[i] = new Projectile(i);
        }

        public int Capacity => _slots.Length;

        /// <summary>Projectiles currently in flight.</summary>
        public int Count { get; private set; }

        /// <summary>Launches lost to a full pool since the match started.</summary>
        public long Dropped { get; private set; }

        /// <summary>Launches a shot that chases <paramref name="target"/>. Returns false if the pool is full.</summary>
        public bool SpawnHoming(Unit source, Unit target, float speed, DamageType type, float amount, int springs = 0, bool bursts = false)
        {
            Projectile? p = Launch(source, speed);
            if (p == null) return false;
            p.Kind = ProjectileKind.Homing;
            p.Target = target.Id;
            p.DamageType = type;
            p.Amount = amount;
            p.Springs = springs;
            p.Bursts = bursts;
            return true;
        }

        /// <summary>A nail of Tamsin's sets out again from whom it has just struck.</summary>
        internal void SpringOn(Unit source, Vec2 from, Unit target, float speed, float amount, int springs)
        {
            Projectile? p = Launch(source, speed);
            if (p == null) return;
            p.Position = from;
            p.Kind = ProjectileKind.Homing;
            p.Target = target.Id;
            p.DamageType = DamageType.Physical;
            p.Amount = amount;
            p.Springs = springs;
            p.HasSprung = true;
        }

        /// <summary>
        /// Launches a skillshot from <paramref name="source"/> along <paramref name="direction"/>. It runs
        /// <paramref name="onHit"/> on up to <paramref name="maxHits"/> units it touches. Returns false if the pool is
        /// full or the values cannot fly.
        /// </summary>
        public bool SpawnLine(Unit source, Vec2 direction, float speed, float range, float width, int maxHits,
            Affects affects, int rank, IEffect[] onHit, string ability = "", float leap = 0f, bool returns = false, Vec2? from = null, float strength = 1f)
        {
            if (!(speed > 0f) || !(range > 0f) || width < 0f || maxHits < 1 || direction.LengthSquared <= 0f) return false;
            Projectile? p = Launch(source, speed);
            if (p == null) return false;
            p.Kind = ProjectileKind.Line;
            p.Direction = direction.Normalized;
            p.RangeLeft = range;
            p.Width = width;
            p.Leap = leap;
            p.Returns = returns;
            p.HitsLeft = maxHits < Projectile.MaxHits ? maxHits : Projectile.MaxHits;
            p.Affects = affects;
            p.Rank = rank;
            p.OnHit = onHit;
            p.Ability = ability;
            if (from != null) p.Position = from.Value;
            p.Strength = strength;
            return true;
        }

        private Projectile? Launch(Unit source, float speed)
        {
            if (Count == _slots.Length)
            {
                Dropped++;
                return null;
            }

            Projectile p = TakeFreeSlot(source);
            p.Reset();
            p.IsAlive = true;
            p.JustSpawned = true;
            p.Source = source.Id;
            p.Guise = source.Guise;
            p.Team = source.Team;
            p.Position = source.Position;
            p.Speed = speed;
            Count++;
            return p;
        }

        internal void Despawn(Projectile projectile)
        {
            if (!projectile.IsAlive) return;
            projectile.IsAlive = false;
            Count--;
        }

        /// <summary>
        /// Lowest free slot from the search start, so slot use is deterministic. For one with likenesses from anywhere: the slot
        /// is told, and in turn she would have the one before theirs.
        /// </summary>
        private Projectile TakeFreeSlot(Unit source)
        {
            int start = source.HasLikenesses && Rng != null ? Rng.NextInt(_slots.Length) : _searchStart;
            for (int n = 0; n < _slots.Length; n++)
            {
                int i = (start + n) % _slots.Length;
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
