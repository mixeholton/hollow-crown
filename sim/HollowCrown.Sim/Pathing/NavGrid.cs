using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;

namespace HollowCrown.Sim.Pathing
{
    /// <summary>
    /// Where units can walk, as a fine grid built from the map's walls (docs/BLUEPRINT.md §2.2). A cell is blocked
    /// when its centre is outside the boundary, inside a wall, or closer than <see cref="Clearance"/> to any wall or
    /// boundary edge, so a unit's centre on an open cell keeps its body clear of stone. Paths are A* over cells
    /// (8 directions, no corner cutting) smoothed by line-of-sight string pulling. A grid, rather than a triangle
    /// mesh, handles overlapping walls for free and lets abilities raise and drop terrain at run time (Brakka's
    /// walls) by flipping cells. All searches are allocation-free after construction and fully deterministic.
    /// </summary>
    public sealed class NavGrid
    {
        public const float DefaultCellSize = 0.5f;
        public const float DefaultClearance = 0.6f;

        private const float Sqrt2 = 1.41421356f;

        private readonly bool[] _blocked;   // walls (never change) or at least one obstacle
        private readonly bool[] _walls;     // shut by the map itself
        private readonly int[] _obstacles;  // run-time obstacle layers per cell

        // A* working memory, sized once. Stamps avoid clearing arrays between searches.
        private readonly float[] _g;
        private readonly int[] _parent;
        private readonly int[] _openStamp;
        private readonly int[] _closedStamp;
        private readonly int[] _heap;
        private readonly int[] _heapIndex;
        private readonly float[] _f;
        private readonly int[] _rawPath;
        private int _heapCount;
        private int _stamp;

        private NavGrid(int columns, int rows, float cellSize, float clearance)
        {
            Columns = columns;
            Rows = rows;
            CellSize = cellSize;
            Clearance = clearance;
            int n = columns * rows;
            _blocked = new bool[n];
            _walls = new bool[n];
            _obstacles = new int[n];
            _g = new float[n];
            _f = new float[n];
            _parent = new int[n];
            _openStamp = new int[n];
            _closedStamp = new int[n];
            _heap = new int[n];
            _heapIndex = new int[n];
            _rawPath = new int[n];
        }

        public int Columns { get; }
        public int Rows { get; }
        public float CellSize { get; }
        /// <summary>Minimum distance kept between a unit's centre and any wall.</summary>
        public float Clearance { get; }

        /// <summary>Bumped by every terrain change, so paths planned before it can be told apart. Part of the state hash.</summary>
        public int Revision { get; private set; }

        /// <summary>Cells expanded by the last search (for profiling and tests).</summary>
        public int LastExpanded { get; private set; }

        public static NavGrid Build(MapDefinition map, float cellSize = DefaultCellSize, float clearance = DefaultClearance) =>
            Build(map.Width, map.Height, map.Boundary, map.Walls, cellSize, clearance);

        public static NavGrid Build(float width, float height, Vec2[] boundary, IReadOnlyList<Vec2[]> walls,
            float cellSize = DefaultCellSize, float clearance = DefaultClearance)
        {
            if (!(cellSize > 0f) || clearance < 0f) throw new ArgumentOutOfRangeException(nameof(cellSize));
            int columns = (int)Math.Ceiling(width / cellSize);
            int rows = (int)Math.Ceiling(height / cellSize);
            var grid = new NavGrid(columns, rows, cellSize, clearance);

            // Bounding boxes grown by the clearance let most cells skip most walls.
            var boxes = new (float MinX, float MinY, float MaxX, float MaxY)[walls.Count];
            for (int w = 0; w < walls.Count; w++)
            {
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                foreach (Vec2 p in walls[w])
                {
                    minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y);
                    maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y);
                }
                boxes[w] = (minX - clearance, minY - clearance, maxX + clearance, maxY + clearance);
            }

            for (int row = 0; row < rows; row++)
            for (int col = 0; col < columns; col++)
            {
                Vec2 c = grid.CellCentre(col, row);
                bool blocked = !Geometry.Contains(boundary, c) || NearEdges(c, boundary, clearance);
                for (int w = 0; w < walls.Count && !blocked; w++)
                {
                    var b = boxes[w];
                    if (c.X < b.MinX || c.X > b.MaxX || c.Y < b.MinY || c.Y > b.MaxY) continue;
                    blocked = Geometry.Contains(walls[w], c) || NearEdges(c, walls[w], clearance);
                }
                grid._blocked[row * columns + col] = blocked;
                grid._walls[row * columns + col] = blocked;
            }
            return grid;
        }

        private static bool NearEdges(Vec2 p, Vec2[] polygon, float distance)
        {
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
                if (Geometry.DistanceToSegment(p, polygon[j], polygon[i]) < distance) return true;
            return false;
        }

        // ------------------------------------------------------------------ cells

        public Vec2 CellCentre(int col, int row) => new Vec2((col + 0.5f) * CellSize, (row + 0.5f) * CellSize);

        private Vec2 CellCentre(int cell) => CellCentre(cell % Columns, cell / Columns);

        private bool TryCell(Vec2 p, out int cell)
        {
            int col = (int)Math.Floor(p.X / CellSize), row = (int)Math.Floor(p.Y / CellSize);
            cell = row * Columns + col;
            return col >= 0 && row >= 0 && col < Columns && row < Rows;
        }

        private bool IsOpenCell(int col, int row) =>
            col >= 0 && row >= 0 && col < Columns && row < Rows && !_blocked[row * Columns + col];

        /// <summary>True if a unit's centre may stand at <paramref name="p"/>.</summary>
        public bool IsOpen(Vec2 p) => TryCell(p, out int cell) && !_blocked[cell];

        /// <summary>
        /// Run-time terrain and footprints. <paramref name="blocked"/> = true adds one obstacle layer to every cell whose
        /// centre lies in the polygon; false removes one layer. A cell is shut while it has any layer or is part of a
        /// map wall, so overlapping obstacles and walls are never opened by removing another obstacle. Remove exactly
        /// the polygons you added.
        /// </summary>
        public void SetBlocked(Vec2[] polygon, bool blocked)
        {
            // Only cells inside the polygon's bounding box can change.
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < polygon.Length; i++)
            {
                minX = Math.Min(minX, polygon[i].X);
                minY = Math.Min(minY, polygon[i].Y);
                maxX = Math.Max(maxX, polygon[i].X);
                maxY = Math.Max(maxY, polygon[i].Y);
            }
            int col0 = Math.Max(0, (int)Math.Floor(minX / CellSize)), col1 = Math.Min(Columns - 1, (int)Math.Floor(maxX / CellSize));
            int row0 = Math.Max(0, (int)Math.Floor(minY / CellSize)), row1 = Math.Min(Rows - 1, (int)Math.Floor(maxY / CellSize));
            for (int row = row0; row <= row1; row++)
            for (int col = col0; col <= col1; col++)
            {
                if (!Geometry.Contains(polygon, CellCentre(col, row))) continue;
                int cell = row * Columns + col;
                if (blocked) _obstacles[cell]++;
                else if (_obstacles[cell] > 0) _obstacles[cell]--;
                _blocked[cell] = _walls[cell] || _obstacles[cell] > 0;
            }
            Revision++;
        }

        /// <summary>
        /// The furthest point along the straight move from <paramref name="from"/> by <paramref name="delta"/> that
        /// stays on open cells, sampled every quarter cell. Returns false if the move had to stop short.
        /// </summary>
        public bool TryMoveStraight(Vec2 from, Vec2 delta, out Vec2 reached)
        {
            reached = from;
            float length = delta.Length;
            if (length <= 0f) return true;
            int samples = Math.Max(1, (int)Math.Ceiling(length / (CellSize * 0.25f)));
            for (int i = 1; i <= samples; i++)
            {
                Vec2 p = i == samples ? from + delta : from + delta * ((float)i / samples);
                if (!IsOpen(p)) return false;
                reached = p;
            }
            return true;
        }

        /// <summary>The open cell centre nearest to <paramref name="p"/>, searching outward up to 8 m.</summary>
        public bool TryNearestOpen(Vec2 p, out Vec2 open)
        {
            open = p;
            if (IsOpen(p)) return true;
            int col = (int)Math.Floor(p.X / CellSize), row = (int)Math.Floor(p.Y / CellSize);
            int maxRing = (int)Math.Ceiling(8f / CellSize);
            for (int ring = 1; ring <= maxRing; ring++)
            {
                float best = float.MaxValue;
                bool found = false;
                for (int dy = -ring; dy <= ring; dy++)
                for (int dx = -ring; dx <= ring; dx++)
                {
                    if (Math.Abs(dx) != ring && Math.Abs(dy) != ring) continue; // the ring's edge only
                    if (!IsOpenCell(col + dx, row + dy)) continue;
                    Vec2 c = CellCentre(col + dx, row + dy);
                    float d = Vec2.DistanceSquared(c, p);
                    if (d < best) { best = d; open = c; found = true; }
                }
                if (found) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ line of sight

        /// <summary>
        /// True if the straight segment a–b crosses only open cells (exact grid traversal; passing exactly through a
        /// cell corner needs both side cells open, so no squeezing between diagonal walls).
        /// </summary>
        public bool HasLineOfSight(Vec2 a, Vec2 b)
        {
            float ax = a.X / CellSize, ay = a.Y / CellSize, bx = b.X / CellSize, by = b.Y / CellSize;
            int col = (int)Math.Floor(ax), row = (int)Math.Floor(ay);
            int endCol = (int)Math.Floor(bx), endRow = (int)Math.Floor(by);
            if (!IsOpenCell(col, row) || !IsOpenCell(endCol, endRow)) return false;

            float dx = bx - ax, dy = by - ay;
            int stepX = dx > 0 ? 1 : (dx < 0 ? -1 : 0), stepY = dy > 0 ? 1 : (dy < 0 ? -1 : 0);
            float tDeltaX = stepX != 0 ? Math.Abs(1f / dx) : float.MaxValue;
            float tDeltaY = stepY != 0 ? Math.Abs(1f / dy) : float.MaxValue;
            float tMaxX = stepX > 0 ? (col + 1 - ax) * tDeltaX : (stepX < 0 ? (ax - col) * tDeltaX : float.MaxValue);
            float tMaxY = stepY > 0 ? (row + 1 - ay) * tDeltaY : (stepY < 0 ? (ay - row) * tDeltaY : float.MaxValue);

            int guard = Columns + Rows + 4;
            while ((col != endCol || row != endRow) && guard-- > 0)
            {
                if (Math.Abs(tMaxX - tMaxY) < 1e-6f)
                {
                    // Through a corner: both side cells must be open.
                    if (!IsOpenCell(col + stepX, row) || !IsOpenCell(col, row + stepY)) return false;
                    col += stepX; row += stepY;
                    tMaxX += tDeltaX; tMaxY += tDeltaY;
                }
                else if (tMaxX < tMaxY) { col += stepX; tMaxX += tDeltaX; }
                else { row += stepY; tMaxY += tDeltaY; }
                if (!IsOpenCell(col, row)) return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ A*

        /// <summary>
        /// Finds a path from <paramref name="start"/> to <paramref name="goal"/>. Fills <paramref name="path"/> with
        /// the corners to walk through, ending at the goal (or the nearest open point to it); the start is not
        /// included. A start or goal inside blocked cells is moved to the nearest open point first. Returns false,
        /// leaving the list empty, if no path exists. Give the list enough capacity up front to keep the search
        /// allocation-free.
        /// </summary>
        public bool TryFindPath(Vec2 start, Vec2 goal, List<Vec2> path)
        {
            path.Clear();
            LastExpanded = 0;
            if (!TryNearestOpen(start, out Vec2 from) || !TryNearestOpen(goal, out Vec2 to)) return false;

            if (HasLineOfSight(from, to))
            {
                path.Add(to);
                return true;
            }

            TryCell(from, out int startCell);
            TryCell(to, out int goalCell);
            if (!Search(startCell, goalCell)) return false;

            // The search links corners directly (any-angle), so the parent chain is already the corner list.
            int count = 0;
            for (int c = goalCell; c != startCell; c = _parent[c]) _rawPath[count++] = c;

            // The real start and goal are not cell centres: drop corners they can see past, keep the ones they need.
            Vec2 anchor = from;
            if (!HasLineOfSight(from, CellCentre(_rawPath[count - 1])))
            {
                anchor = CellCentre(startCell);
                path.Add(anchor);
            }
            for (int i = count - 1; i >= 1; i--)
            {
                Vec2 corner = CellCentre(_rawPath[i]);
                if (HasLineOfSight(anchor, CellCentre(_rawPath[i - 1]))) continue;
                anchor = corner;
                path.Add(anchor);
            }
            if (!HasLineOfSight(anchor, to)) path.Add(CellCentre(goalCell));
            path.Add(to);
            return true;
        }

        /// <summary>
        /// Lazy Theta*: A* whose nodes may take any earlier node they can see as parent, giving near-shortest
        /// any-angle paths without a smoothing pass that can only cut corners the grid search happened to choose.
        /// Line of sight is checked once per expansion (lazily) instead of once per neighbour.
        /// </summary>
        private bool Search(int startCell, int goalCell)
        {
            _stamp++;
            _heapCount = 0;
            Vec2 goalPoint = CellCentre(goalCell);

            _g[startCell] = 0f;
            _parent[startCell] = startCell;
            Push(startCell, Heuristic(startCell, goalPoint));

            while (_heapCount > 0)
            {
                int cell = Pop();
                int col = cell % Columns, row = cell / Columns;

                // Lazy check: the parent was assumed visible when this cell was reached; if not, settle for the
                // best already-closed neighbour instead.
                int parent = _parent[cell];
                if (parent != cell && !HasLineOfSight(CellCentre(parent), CellCentre(cell)))
                {
                    float best = float.MaxValue;
                    for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        if (!IsStep(col, row, dx, dy)) continue;
                        int n = (row + dy) * Columns + col + dx;
                        if (_closedStamp[n] != _stamp) continue;
                        float g = _g[n] + (dx != 0 && dy != 0 ? Sqrt2 : 1f);
                        if (g < best || (g == best && n < _parent[cell])) { best = g; _parent[cell] = n; }
                    }
                    _g[cell] = best;
                }

                if (cell == goalCell) return true;
                _closedStamp[cell] = _stamp;
                LastExpanded++;

                int origin = _parent[cell];
                Vec2 originPoint = CellCentre(origin);
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    if (!IsStep(col, row, dx, dy)) continue;
                    int next = (row + dy) * Columns + col + dx;
                    if (_closedStamp[next] == _stamp) continue;

                    // Optimistically link to this cell's parent (path 2 of Theta*); verified when expanded.
                    float g = _g[origin] + Vec2.Distance(originPoint, CellCentre(next)) / CellSize;
                    if (_openStamp[next] == _stamp && g >= _g[next]) continue;

                    _g[next] = g;
                    _parent[next] = origin;
                    float f = g + Heuristic(next, goalPoint);
                    if (_openStamp[next] == _stamp) DecreaseKey(next, f);
                    else Push(next, f);
                }
            }
            return false;
        }

        /// <summary>A legal 8-direction step: the target is open and a diagonal does not cut a blocked corner.</summary>
        private bool IsStep(int col, int row, int dx, int dy) =>
            IsOpenCell(col + dx, row + dy) &&
            (dx == 0 || dy == 0 || (IsOpenCell(col + dx, row) && IsOpenCell(col, row + dy)));

        /// <summary>Straight-line distance in cells: admissible for any-angle paths, so the search stays near-optimal.</summary>
        private float Heuristic(int cell, Vec2 goalPoint) => Vec2.Distance(CellCentre(cell), goalPoint) / CellSize;

        // Binary min-heap on f; ties go to the larger g (deeper node), then the lower cell index, for determinism.
        private bool Less(int a, int b)
        {
            if (_f[a] != _f[b]) return _f[a] < _f[b];
            if (_g[a] != _g[b]) return _g[a] > _g[b];
            return a < b;
        }

        private void Push(int cell, float f)
        {
            _openStamp[cell] = _stamp;
            _f[cell] = f;
            _heap[_heapCount] = cell;
            _heapIndex[cell] = _heapCount;
            SiftUp(_heapCount++);
        }

        private int Pop()
        {
            int top = _heap[0];
            _heapCount--;
            if (_heapCount > 0)
            {
                _heap[0] = _heap[_heapCount];
                _heapIndex[_heap[0]] = 0;
                SiftDown(0);
            }
            _openStamp[top] = 0; // no longer in the open list
            return top;
        }

        private void DecreaseKey(int cell, float f)
        {
            _f[cell] = f;
            SiftUp(_heapIndex[cell]);
        }

        private void SiftUp(int i)
        {
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (!Less(_heap[i], _heap[parent])) break;
                Swap(i, parent);
                i = parent;
            }
        }

        private void SiftDown(int i)
        {
            while (true)
            {
                int left = 2 * i + 1, right = left + 1, smallest = i;
                if (left < _heapCount && Less(_heap[left], _heap[smallest])) smallest = left;
                if (right < _heapCount && Less(_heap[right], _heap[smallest])) smallest = right;
                if (smallest == i) return;
                Swap(i, smallest);
                i = smallest;
            }
        }

        private void Swap(int i, int j)
        {
            int a = _heap[i], b = _heap[j];
            _heap[i] = b; _heap[j] = a;
            _heapIndex[b] = i; _heapIndex[a] = j;
        }
    }
}
