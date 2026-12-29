using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Areas
{
    /// <summary>
    /// Owns every ground area in a match, created up front so spawning never allocates. A spawn into a full pool is
    /// dropped and counted.
    /// </summary>
    public sealed class AreaPool
    {
        private readonly GroundArea[] _slots;
        private int _searchStart;

        /// <summary>The match's own stream (<see cref="TakeFreeSlot"/>).</summary>
        internal Pcg32? Rng { get; set; }

        public AreaPool(int capacity)
        {
            _slots = new GroundArea[capacity];
            for (int i = 0; i < capacity; i++) _slots[i] = new GroundArea(i);
        }

        public int Capacity => _slots.Length;
        public int Count { get; private set; }
        public long Dropped { get; private set; }

        /// <summary>
        /// Places an area now (<paramref name="nowTick"/>). Its first pulse is <paramref name="delayTicks"/> later, then
        /// every <paramref name="intervalTicks"/>, while before <paramref name="nowTick"/> + <paramref name="durationTicks"/>.
        /// </summary>
        public bool Spawn(Unit source, Vec2 center, float radius, Affects affects, int rank, long nowTick,
            long delayTicks, long intervalTicks, long durationTicks, IEffect[] onPulse, int glyphKind = 0,
            float trampleRadius = 0f, string ability = "", bool contested = false, bool dark = false)
        {
            if (!(radius > 0f) || durationTicks <= 0 || delayTicks < 0) return false;
            if (Count == _slots.Length)
            {
                Dropped++;
                return false;
            }

            GroundArea a = TakeFreeSlot(source);
            a.IsAlive = true;
            a.Source = source.Id;
            a.Guise = source.Guise;
            a.Team = source.Team;
            a.Center = center;
            a.Radius = radius;
            a.Affects = affects;
            a.Rank = rank;
            a.NextPulseTick = nowTick + delayTicks;
            a.IntervalTicks = intervalTicks < 1 ? 1 : intervalTicks;
            a.EndTick = nowTick + durationTicks;
            a.OnPulse = onPulse;
            a.GlyphKind = glyphKind;
            a.Ability = ability;
            a.TrampleRadius = trampleRadius > 0f ? trampleRadius : 0f;
            a.IsContested = contested;
            a.IsDark = dark;
            Count++;
            return true;
        }

        internal void Despawn(GroundArea area)
        {
            if (!area.IsAlive) return;
            area.IsAlive = false;
            area.OnPulse = System.Array.Empty<IEffect>();
            area.GlyphKind = 0;
            area.Ability = "";
            Count--;
        }

        /// <summary>As <see cref="Combat.ProjectilePool"/> does it.</summary>
        private GroundArea TakeFreeSlot(Unit source)
        {
            int start = source.HasLikenesses && Rng != null ? Rng.NextInt(_slots.Length) : _searchStart;
            for (int n = 0; n < _slots.Length; n++)
            {
                int i = (start + n) % _slots.Length;
                if (_slots[i].IsAlive) continue;
                _searchStart = (i + 1) % _slots.Length;
                return _slots[i];
            }
            throw new System.InvalidOperationException("Area count and slots disagree.");
        }

        /// <summary>Allocation-free iteration over live areas, in slot order.</summary>
        public Enumerator GetEnumerator() => new Enumerator(_slots);

        public struct Enumerator
        {
            private readonly GroundArea[] _slots;
            private int _index;

            internal Enumerator(GroundArea[] slots)
            {
                _slots = slots;
                _index = -1;
            }

            public GroundArea Current => _slots[_index];

            public bool MoveNext()
            {
                while (++_index < _slots.Length)
                    if (_slots[_index].IsAlive) return true;
                return false;
            }
        }
    }
}
