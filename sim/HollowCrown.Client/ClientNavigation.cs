using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Structures;

namespace HollowCrown.Client
{
    /// <summary>
    /// The client's own copy of the walk grid, for predicting its Claimant's steps (docs/BLUEPRINT.md §3): built from
    /// the map as the server builds it, with every structure's footprint shut, and each footprint opened once the
    /// snapshots show that structure fallen. Raised terrain is not on the wire, so a wall an ability raises is missing
    /// here; the server's snapshots correct whatever that gets wrong.
    /// </summary>
    public sealed class ClientNavigation
    {
        private readonly Vec2[] _centres;
        private readonly float[] _radii;
        private readonly bool[] _open;
        private readonly Vec2[] _footprint = new Vec2[4];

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
    }
}
