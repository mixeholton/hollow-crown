using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Vision
{
    /// <summary>
    /// Fog of war (docs/BLUEPRINT.md §2.2): which 1 m cells each team can see, rebuilt by <see cref="VisionSystem"/>.
    /// Every living unit with a sight range reveals the cells within it that a straight line from its own cell reaches
    /// without crossing a wall. Brush hides: a brush patch is opaque, and its cells unseen, to anyone not standing in
    /// that same patch; from inside a patch you see out. A unit is visible to a team if it is on that team or stands
    /// on a cell the team sees. Lines are integer Bresenham lines between cell centres, so results are exact and
    /// identical on every machine. Allocation-free after construction.
    /// </summary>
    public sealed class VisionGrid
    {
        public const float DefaultCellSize = 1f;

        private readonly bool[] _wall;
        private readonly ushort[] _brush;   // 0 = none, k = brush patch k - 1
        /// <summary>Brush with this update's shrouds over it, and the cells to put back at the next.</summary>
        private readonly ushort[] _patch;
        private readonly int[] _covered;
        private int _coveredCount;
        private readonly int[] _curtainStamp; // the update in which a curtain hangs in the cell
        private int _brushes;
        private readonly int[][] _seenStamp; // per team (index 0 = Team1, 1 = Team2): stamp of the last update that saw the cell
        private int _stamp;

        private VisionGrid(int columns, int rows, float cellSize)
        {
            Columns = columns;
            Rows = rows;
            CellSize = cellSize;
            _wall = new bool[columns * rows];
            _brush = new ushort[columns * rows];
            _patch = new ushort[columns * rows];
            _covered = new int[columns * rows];
            _curtainStamp = new int[columns * rows];
            _seenStamp = new[] { new int[columns * rows], new int[columns * rows] };
        }

        public int Columns { get; }
        public int Rows { get; }
        public float CellSize { get; }

        /// <summary>How many times visibility has been rebuilt.</summary>
        public int Updates => _stamp;

        public static VisionGrid Build(MapDefinition map, float cellSize = DefaultCellSize)
        {
            if (!(cellSize > 0f)) throw new ArgumentOutOfRangeException(nameof(cellSize));
            int columns = (int)Math.Ceiling(map.Width / cellSize), rows = (int)Math.Ceiling(map.Height / cellSize);
            var grid = new VisionGrid(columns, rows, cellSize);
            for (int row = 0; row < rows; row++)
            for (int col = 0; col < columns; col++)
            {
                Vec2 c = new Vec2((col + 0.5f) * cellSize, (row + 0.5f) * cellSize);
                int cell = row * columns + col;
                bool wall = !Geometry.Contains(map.Boundary, c);
                for (int w = 0; w < map.Walls.Count && !wall; w++) wall = Geometry.Contains(map.Walls[w], c);
                grid._wall[cell] = wall;
                for (int b = 0; b < map.Brush.Count; b++)
                    if (Geometry.Contains(map.Brush[b], c)) { grid._brush[cell] = (ushort)(b + 1); break; }
            }
            grid._brush.CopyTo(grid._patch, 0);
            grid._brushes = map.Brush.Count;
            return grid;
        }

        public bool TryCell(Vec2 p, out int col, out int row)
        {
            col = (int)Math.Floor(p.X / CellSize);
            row = (int)Math.Floor(p.Y / CellSize);
            return col >= 0 && row >= 0 && col < Columns && row < Rows;
        }

        /// <summary>The brush patch (0-based) at <paramref name="p"/>, or -1.</summary>
        public int BrushAt(Vec2 p) => TryCell(p, out int col, out int row) ? _brush[row * Columns + col] - 1 : -1;

        /// <summary>True if <paramref name="team"/> saw the cell holding <paramref name="p"/> at the last update.</summary>
        public bool Sees(TeamId team, Vec2 p)
        {
            int t = TeamIndex(team);
            if (t < 0) return true;
            return TryCell(p, out int col, out int row) && _seenStamp[t][row * Columns + col] == _stamp && _stamp > 0;
        }

        /// <summary>The same for one cell; false off the grid.</summary>
        public bool Sees(TeamId team, int col, int row)
        {
            int t = TeamIndex(team);
            if (t < 0) return true;
            return col >= 0 && row >= 0 && col < Columns && row < Rows && _seenStamp[t][row * Columns + col] == _stamp && _stamp > 0;
        }

        private static int TeamIndex(TeamId team) => team == TeamId.Team1 ? 0 : (team == TeamId.Team2 ? 1 : -1);

        /// <summary>
        /// Starts a new update: everything becomes unseen until revealed again. The world's own grid is
        /// <see cref="VisionSystem"/>'s alone to update; a client keeps one of its own.
        /// </summary>
        public void BeginUpdate()
        {
            _stamp++;
            for (int i = 0; i < _coveredCount; i++) _patch[_covered[i]] = _brush[_covered[i]];
            _coveredCount = 0;
        }

        /// <summary>
        /// Until the next update the circle is a bush of its own, number <paramref name="slot"/>: seen into only from
        /// inside, and not seen through. Before any <see cref="Reveal"/>. Where two meet the later one stands.
        /// </summary>
        public void Shroud(Vec2 center, float radius, int slot)
        {
            int c0 = Math.Max(0, (int)Math.Floor((center.X - radius) / CellSize)), c1 = Math.Min(Columns - 1, (int)Math.Floor((center.X + radius) / CellSize));
            int r0 = Math.Max(0, (int)Math.Floor((center.Y - radius) / CellSize)), r1 = Math.Min(Rows - 1, (int)Math.Floor((center.Y + radius) / CellSize));
            var patch = (ushort)(_brushes + 1 + slot);
            for (int row = r0; row <= r1; row++)
            for (int col = c0; col <= c1; col++)
            {
                int cell = row * Columns + col;
                if (_wall[cell] || Vec2.DistanceSquared(new Vec2((col + 0.5f) * CellSize, (row + 0.5f) * CellSize), center) > radius * radius) continue;
                if (_patch[cell] == _brush[cell]) _covered[_coveredCount++] = cell; // not covered yet by another
                _patch[cell] = patch;
            }
        }

        /// <summary>Until the next update nobody sees past the cells between the two ends, though what stands in them is seen.</summary>
        public void Curtain(Vec2 from, Vec2 to)
        {
            Vec2 along = to - from;
            int steps = Math.Max(1, (int)Math.Ceiling(along.Length / (CellSize * 0.25f)));
            int before = -1;
            for (int i = 0; i <= steps; i++)
            {
                if (!TryCell(from + along * (i / (float)steps), out int col, out int row)) continue;
                int cell = row * Columns + col;
                _curtainStamp[cell] = _stamp;
                // A line of sight slips between two cells that touch by a corner: hang one beside them too.
                if (before >= 0 && before / Columns != row && before % Columns != col) _curtainStamp[before / Columns * Columns + col] = _stamp;
                before = cell;
            }
        }

        /// <summary>Reveals what a unit of <paramref name="team"/> at <paramref name="position"/> sees.</summary>
        public void Reveal(TeamId team, Vec2 position, float sight)
        {
            int t = TeamIndex(team);
            if (t < 0 || !(sight > 0f) || !TryCell(position, out int oc, out int or)) return;
            int[] seen = _seenStamp[t];
            int origin = or * Columns + oc;
            int ownBrush = _patch[origin];
            seen[origin] = _stamp;

            int r = (int)Math.Ceiling(sight / CellSize);
            float limit = sight / CellSize;
            float limitSq = limit * limit;
            int c0 = Math.Max(0, oc - r), c1 = Math.Min(Columns - 1, oc + r);
            int r0 = Math.Max(0, or - r), r1 = Math.Min(Rows - 1, or + r);
            for (int row = r0; row <= r1; row++)
            for (int col = c0; col <= c1; col++)
            {
                int cell = row * Columns + col;
                if (seen[cell] == _stamp) continue; // a teammate already saw it this update
                int dx = col - oc, dy = row - or;
                if (dx * dx + dy * dy > limitSq) continue;
                int brush = _patch[cell];
                if (brush != 0 && brush != ownBrush) continue; // brush you are not in is never seen into
                if (LineIsClear(oc, or, col, row, ownBrush)) seen[cell] = _stamp;
            }
        }

        /// <summary>True if no cell strictly between the two is a wall or a brush patch other than the viewer's.</summary>
        private bool LineIsClear(int x0, int y0, int x1, int y1, int ownBrush)
        {
            int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;
            int x = x0, y = y0;
            while (true)
            {
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x += sx; }
                if (e2 <= dx) { err += dx; y += sy; }
                if (x == x1 && y == y1) return true;
                int cell = y * Columns + x;
                if (_wall[cell] || _curtainStamp[cell] == _stamp) return false;
                int brush = _patch[cell];
                if (brush != 0 && brush != ownBrush) return false;
            }
        }
    }
}
