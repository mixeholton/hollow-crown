using System;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Client
{
    /// <summary>
    /// What the player's team sees of the ground (M6 HUD e2), for the fog on the minimap and, later, over the map. The
    /// server sends no fog: this works it out as <see cref="VisionSystem"/> does, on a <see cref="VisionGrid"/> of its
    /// own, from the team's own units, which are in every snapshot, their sight as the content has it less what a
    /// Nearsight takes, and the team's lanterns. The same cells as the server's but for a unit so near a cell's edge
    /// that the wire's centimetre puts it on the other side. It decides nothing: who is seen is the server's word.
    /// Rebuilt when the server rebuilds its own, ten times a second; no allocation after construction.
    /// </summary>
    public sealed class TeamFog
    {
        private readonly UnitLooks _looks;
        private readonly VisionGrid _grid;
        private TeamId _team;
        private long _period = -1;

        public TeamFog(MapDefinition map, UnitLooks looks)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            _looks = looks ?? throw new ArgumentNullException(nameof(looks));
            _grid = VisionGrid.Build(map);
        }

        public int Columns => _grid.Columns;
        public int Rows => _grid.Rows;
        public float CellSize => _grid.CellSize;
        /// <summary>How many times it has been rebuilt: a view redraws when this changes.</summary>
        public int Updates => _grid.Updates;

        /// <summary>The team sees that cell; no cell before the first update.</summary>
        public bool Sees(int column, int row) => _grid.Updates > 0 && _grid.Sees(_team, column, row);
        public bool Sees(Vec2 ground) => _grid.Updates > 0 && _grid.Sees(_team, ground);

        /// <summary>Takes a newer snapshot; false, changing nothing, while the server's own fog is the same as at the last.</summary>
        public bool Update(Snapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            // The server rebuilds at ticks 1, 4, 7…: the first snapshot from each of those on.
            long period = (snapshot.Tick + VisionSystem.UpdateTicks - 1) / VisionSystem.UpdateTicks;
            if (period <= _period) return false;
            _period = period;
            _team = snapshot.Team;
            _grid.BeginUpdate();
            for (int i = 0; i < snapshot.AreaCount; i++)
                if (snapshot.Area(i).Dark) _grid.Shroud(snapshot.Area(i).Center, snapshot.Area(i).RadiusCm / (float)Quantize.CoordinateScale, snapshot.Area(i).Slot);
            for (int i = 0; i < snapshot.WallCount; i++)
                if (snapshot.Wall(i).Cloth) _grid.Curtain(snapshot.Wall(i).From, snapshot.Wall(i).To);
            for (int i = 0; i < snapshot.Count; i++)
            {
                ref readonly UnitView v = ref snapshot[i];
                if (v.Team == _team && !v.IsDead) _grid.Reveal(_team, v.Position, _looks[v.Archetype].Sight * (1f - v.Dim / 100f));
            }
            for (int i = 0; i < snapshot.LanternCount; i++)
            {
                ref readonly LanternView l = ref snapshot.Lantern(i);
                _grid.Reveal(_team, l.Center, l.RadiusCm / (float)Quantize.CoordinateScale);
            }
            return true;
        }
    }
}
