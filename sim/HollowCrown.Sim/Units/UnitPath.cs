using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// The corners a unit is walking through, as last planned by the movement system. Part of the match state (it
    /// decides where the unit goes next and when it plans again), so it is hashed. Fixed capacity: a longer route
    /// keeps its first corners and is planned again when they run out.
    /// </summary>
    public sealed class UnitPath
    {
        public const int Capacity = 32;

        private readonly Vec2[] _corners = new Vec2[Capacity];

        /// <summary>True while the corners lead toward <see cref="Goal"/>.</summary>
        public bool IsValid { get; private set; }
        /// <summary>The point the path was planned to.</summary>
        public Vec2 Goal { get; private set; }
        public int Count { get; private set; }
        /// <summary>Index of the corner being walked toward.</summary>
        public int Next { get; private set; }
        /// <summary>Earliest tick at which a chase may plan again (searches are rationed).</summary>
        public long RepathAtTick { get; private set; }
        /// <summary>The navigation grid revision the path was planned on; a terrain change makes it stale.</summary>
        public int NavRevision { get; private set; }

        /// <summary>False if the planned route had more corners than fit; it is planned again when they run out.</summary>
        public bool IsComplete { get; private set; }

        public bool HasCorner => IsValid && Next < Count;
        public Vec2 CurrentCorner => _corners[Next];
        public Vec2 this[int index] => (uint)index < (uint)Count ? _corners[index] : throw new ArgumentOutOfRangeException(nameof(index));

        internal void Set(Vec2 goal, List<Vec2> corners, long repathAtTick, int navRevision)
        {
            int count = Math.Min(corners.Count, Capacity);
            for (int i = 0; i < count; i++) _corners[i] = corners[i];
            Count = count;
            IsComplete = corners.Count <= Capacity;
            Next = 0;
            Goal = goal;
            IsValid = true;
            RepathAtTick = repathAtTick;
            NavRevision = navRevision;
        }

        /// <summary>Records a failed search: no corners, and no new search before <paramref name="repathAtTick"/>.</summary>
        internal void SetUnreachable(Vec2 goal, long repathAtTick, int navRevision)
        {
            Clear();
            Goal = goal;
            RepathAtTick = repathAtTick;
            NavRevision = navRevision;
        }

        internal void Advance() => Next++;

        public void Clear()
        {
            IsValid = false;
            IsComplete = false;
            Goal = Vec2.Zero;
            Count = 0;
            Next = 0;
            RepathAtTick = 0;
            NavRevision = 0;
        }
    }
}
