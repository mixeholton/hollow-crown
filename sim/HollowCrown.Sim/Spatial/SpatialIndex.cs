using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Spatial
{
    /// <summary>
    /// Finds the units near a point or inside a box without looking at every unit (docs/BLUEPRINT.md §2.2).
    /// A spatial hash: unit centres are binned in square cells, and cells are hashed into a fixed number of buckets,
    /// so the map needs no bounds and memory never grows. The index rebuilds itself on the first query after any
    /// unit moved, spawned or despawned (the unit pool keeps a layout version; a rebuild is a counting sort, O(units
    /// + buckets)), so it can never be stale. Results are always in slot order, exactly as iterating the pool would
    /// give them, so replacing a full scan with a query never changes which unit wins a tie. Allocation-free.
    /// </summary>
    public sealed class SpatialIndex
    {
        public const float DefaultCellSize = 4f;
        private const int BucketCount = 1024; // power of two
        private const int BucketMask = BucketCount - 1;
        private const int MaxCellCoordinate = 1 << 20;

        private readonly UnitPool _pool;
        private readonly float _cellSize;
        private readonly int[] _bucketStart = new int[BucketCount + 1];
        private readonly int[] _bucketFill = new int[BucketCount];
        private readonly int[] _bucketVisited = new int[BucketCount];
        private readonly int[] _entries;
        private readonly int[] _candidates;
        private int _visitStamp;
        private int _builtVersion = -1;
        private float _maxRadius;

        public SpatialIndex(UnitPool pool, float cellSize = DefaultCellSize)
        {
            if (!(cellSize > 0f) || float.IsInfinity(cellSize)) throw new ArgumentOutOfRangeException(nameof(cellSize));
            _pool = pool;
            _cellSize = cellSize;
            _entries = new int[pool.Capacity];
            _candidates = new int[pool.Capacity];
        }

        /// <summary>How many times the index has been rebuilt (for tests and profiling).</summary>
        public int Rebuilds { get; private set; }

        /// <summary>
        /// Every living unit whose body touches the circle (centre distance ≤ <paramref name="radius"/> + the unit's
        /// radius), in slot order. Dead-but-not-despawned units are included; callers filter by team and state.
        /// </summary>
        public void QueryCircle(Vec2 centre, float radius, List<Unit> results)
        {
            results.Clear();
            if (!(radius >= 0f)) return;
            EnsureBuilt();
            float reach = radius + _maxRadius;
            int count = Gather(centre.X - reach, centre.Y - reach, centre.X + reach, centre.Y + reach);
            for (int i = 0; i < count; i++)
            {
                Unit unit = _pool.AtSlot(_candidates[i]);
                float r = radius + unit.Radius;
                if (Vec2.DistanceSquared(unit.Position, centre) <= r * r) results.Add(unit);
            }
        }

        /// <summary>
        /// Every living unit whose body may overlap the box (its centre within the box grown by the unit's radius),
        /// in slot order. A broad phase: callers make the exact test for lines and segments.
        /// </summary>
        public void QueryBox(float minX, float minY, float maxX, float maxY, List<Unit> results)
        {
            results.Clear();
            if (!(maxX >= minX) || !(maxY >= minY)) return;
            EnsureBuilt();
            int count = Gather(minX - _maxRadius, minY - _maxRadius, maxX + _maxRadius, maxY + _maxRadius);
            for (int i = 0; i < count; i++)
            {
                Unit unit = _pool.AtSlot(_candidates[i]);
                Vec2 p = unit.Position;
                float r = unit.Radius;
                if (p.X >= minX - r && p.X <= maxX + r && p.Y >= minY - r && p.Y <= maxY + r) results.Add(unit);
            }
        }

        /// <summary>Box around the segment from <paramref name="a"/> to <paramref name="b"/>, grown by <paramref name="margin"/>.</summary>
        public void QuerySegment(Vec2 a, Vec2 b, float margin, List<Unit> results) =>
            QueryBox(Math.Min(a.X, b.X) - margin, Math.Min(a.Y, b.Y) - margin, Math.Max(a.X, b.X) + margin, Math.Max(a.Y, b.Y) + margin, results);

        // ------------------------------------------------------------------ internals

        private int CellOf(float v)
        {
            float c = (float)Math.Floor(v / _cellSize);
            if (!(c > -MaxCellCoordinate)) return -MaxCellCoordinate; // also NaN
            if (c > MaxCellCoordinate) return MaxCellCoordinate;
            return (int)c;
        }

        private static int Bucket(int cx, int cy) => (int)(((uint)cx * 73856093u) ^ ((uint)cy * 19349663u)) & BucketMask;

        private void EnsureBuilt()
        {
            if (_builtVersion == _pool.LayoutVersion) return;
            _builtVersion = _pool.LayoutVersion;
            Rebuilds++;

            Array.Clear(_bucketStart, 0, _bucketStart.Length);
            _maxRadius = 0f;
            foreach (Unit unit in _pool)
            {
                _bucketStart[Bucket(CellOf(unit.Position.X), CellOf(unit.Position.Y)) + 1]++;
                if (unit.Radius > _maxRadius) _maxRadius = unit.Radius;
            }
            for (int b = 0; b < BucketCount; b++) _bucketStart[b + 1] += _bucketStart[b];
            Array.Copy(_bucketStart, _bucketFill, BucketCount);
            foreach (Unit unit in _pool) // slot order, so each bucket's entries are in slot order
                _entries[_bucketFill[Bucket(CellOf(unit.Position.X), CellOf(unit.Position.Y))]++] = unit.Id.Index;
        }

        /// <summary>Slot indices of units in buckets covering the box, deduplicated and sorted.</summary>
        private int Gather(float minX, float minY, float maxX, float maxY)
        {
            int count = 0;
            int x0 = CellOf(minX), y0 = CellOf(minY), x1 = CellOf(maxX), y1 = CellOf(maxY);
            long cells = (long)(x1 - x0 + 1) * (y1 - y0 + 1);
            if (cells >= BucketCount)
            {
                // A huge query touches every bucket anyway: take every unit, already in slot order.
                foreach (Unit unit in _pool) _candidates[count++] = unit.Id.Index;
                return count;
            }

            _visitStamp++;
            for (int cy = y0; cy <= y1; cy++)
            for (int cx = x0; cx <= x1; cx++)
            {
                int bucket = Bucket(cx, cy);
                if (_bucketVisited[bucket] == _visitStamp) continue; // two cells can share a bucket
                _bucketVisited[bucket] = _visitStamp;
                for (int e = _bucketStart[bucket]; e < _bucketStart[bucket + 1]; e++) _candidates[count++] = _entries[e];
            }
            if (count > 1) Array.Sort(_candidates, 0, count);
            return count;
        }
    }
}
