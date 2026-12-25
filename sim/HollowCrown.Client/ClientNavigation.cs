using System;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Terrain;

namespace HollowCrown.Client
{
    /// <summary>
    /// The client's own copy of the walk grid, for predicting its Claimant's steps (docs/BLUEPRINT.md §3): built from
    /// the map as the server builds it, with every structure's footprint shut, and each footprint opened once the
    /// snapshots show that structure fallen. The walls raised during the match stand here while the newest snapshot has
    /// them; one the team does not see yet is missing, and the server's snapshots correct whatever that gets wrong.
    /// </summary>
    public sealed class ClientNavigation
    {
        private readonly Vec2[] _centres;
        private readonly float[] _radii;
        private readonly bool[] _open;
        private readonly Vec2[] _footprint = new Vec2[4];
        private readonly TerrainWalls _walls = new TerrainWalls(Snapshot.MaxWalls);
        private readonly WallView[] _raised = new WallView[Snapshot.MaxWalls];

        public ClientNavigation(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            MapDefinition map = content.Map;
            Grid = NavGrid.Build(map);
            int count = map.Structures.Count;
            _centres = new Vec2[count];
            _radii = new float[count];
            _open = new bool[count];
            for (int i = 0; i < count; i++)
            {
                StructurePlacement p = map.Structures[i];
                bool throne = p.Kind == StructureKind.Throne;
                _centres[i] = p.Position;
                _radii[i] = content.Structures.Get(throne ? "throne" : $"bulwark.tier{p.Tier}").Radius;
                Grid.SetBlocked(StructureSetup.Footprint(Grid, _centres[i], _radii[i], _footprint), true);
            }
        }

        public NavGrid Grid { get; }

        /// <summary>The structures, in the map's order (the server's spawn order, and <see cref="ClientMatchView.Structure"/>'s).</summary>
        public int StructureCount => _centres.Length;

        /// <summary>True once structure <paramref name="index"/>'s footprint has been opened.</summary>
        public bool IsOpened(int index) => _open[index];

        /// <summary>
        /// Opens the footprint of every structure the view now knows has fallen (<see cref="ClientMatchView.HasFallen"/>).
        /// A fallen structure never stands again, so each opens once. True if the grid changed.
        /// </summary>
        public bool Update(ClientMatchView view)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (view.StructureCount != _centres.Length) throw new ArgumentException("the view is of another map", nameof(view));
            bool changed = false;
            for (int i = 0; i < _centres.Length; i++)
            {
                if (_open[i] || !view.HasFallen(i)) continue;
                Grid.SetBlocked(StructureSetup.Footprint(Grid, _centres[i], _radii[i], _footprint), false);
                _open[i] = true;
                changed = true;
            }
            return changed;
        }

        /// <summary>
        /// The walls of <paramref name="snapshot"/>, the newest, and no others: the ground they shut is shut here by the
        /// same code as on the server. True if the grid changed.
        /// </summary>
        public bool UpdateWalls(Snapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            bool same = snapshot.WallCount == _walls.Count;
            for (int i = 0; same && i < _walls.Count; i++) same = Same(in snapshot.Wall(i), in _raised[i]);
            if (same) return false;
            _walls.Expire(Grid, long.MaxValue);
            for (int i = 0; i < snapshot.WallCount; i++)
            {
                ref readonly WallView w = ref snapshot.Wall(i);
                Vec2 along = w.To - w.From;
                float length = along.Length;
                along *= 1f / length;
                _walls.Raise(Grid, (w.From + w.To) * 0.5f, new Vec2(along.Y, -along.X), length, w.ThicknessCm / (float)Quantize.CoordinateScale, w.Until, w.Team, w.Cloth);
                _raised[i] = w;
            }
            return true;
        }

        private static bool Same(in WallView a, in WallView b) =>
            a.From == b.From && a.To == b.To && a.ThicknessCm == b.ThicknessCm && a.Until == b.Until && a.Cloth == b.Cloth;
    }
}
