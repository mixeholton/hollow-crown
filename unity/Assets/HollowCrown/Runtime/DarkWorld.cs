using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// The night over whatever the player's team does not see (the owner's wish after the second playtest): the cells of
    /// <see cref="TeamFog"/> as one small texture for all the game's shaders (Shaders/Greyed.hlsl), eased, so that light
    /// comes and goes instead of jumping ten times a second. A wall is lit a little way in from the ground beside it, or
    /// its top would lie in the dark over a bright foot. The numbers outlive a scene, so disposing sets them back.
    /// </summary>
    public sealed class DarkWorld : IDisposable
    {
        /// <summary>How long a cell takes from dark to bright, and back.</summary>
        public const float EaseSeconds = 0.25f;
        /// <summary>How far into a wall the light of the ground beside it reaches, in cells.</summary>
        public const float IntoWalls = 2.3f;
        public static readonly int CellsId = Shader.PropertyToID("_HollowFog"), PlaceId = Shader.PropertyToID("_HollowFogPlace");

        private readonly TeamFog _fog;
        private readonly byte[] _shown, _wanted;
        private readonly int[] _open, _wall; // pairs: when the first is seen, the second, in a wall, is lit too
        private int _update;
        private bool _settled = true;
        private double _last;

        public DarkWorld(MapDefinition map, TeamFog fog)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            _fog = fog ?? throw new ArgumentNullException(nameof(fog));
            _shown = new byte[fog.Columns * fog.Rows];
            _wanted = new byte[fog.Columns * fog.Rows];
            (_open, _wall) = BesideWalls(map, fog);
            Cells = new Texture2D(fog.Columns, fog.Rows, TextureFormat.R8, false, true)
            {
                name = "Seen", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
        }

        /// <summary>What is drawn: a pixel to a cell from the south west, 1 seen, 0 in the dark.</summary>
        public Texture2D Cells { get; }

        /// <summary>Nothing is dark before the first snapshot; the first stands at once.</summary>
        public void Apply(double now)
        {
            if (_fog.Updates == 0) return;
            bool first = _update == 0;
            float seconds = Mathf.Max(0f, (float)(now - _last));
            _last = now;
            if (_fog.Updates != _update)
            {
                _update = _fog.Updates;
                Want();
            }
            if (_settled) return;
            int step = first ? 255 : Mathf.CeilToInt(255f * Mathf.Min(1f, seconds / EaseSeconds));
            if (step == 0) return;
            Ease(step);
            Cells.GetPixelData<byte>(0).CopyFrom(_shown);
            Cells.Apply(false);
            if (!first) return;
            Shader.SetGlobalTexture(CellsId, Cells);
            Shader.SetGlobalVector(PlaceId, new Vector4(1f / (_fog.Columns * _fog.CellSize), 1f / (_fog.Rows * _fog.CellSize), 1f, 0f));
        }

        public void Dispose()
        {
            Shader.SetGlobalVector(PlaceId, Vector4.zero);
            Shader.SetGlobalTexture(CellsId, Texture2D.whiteTexture);
            UnityEngine.Object.DestroyImmediate(Cells);
        }

        private void Want()
        {
            int cell = 0;
            for (int row = 0; row < _fog.Rows; row++)
                for (int column = 0; column < _fog.Columns; column++)
                    _wanted[cell++] = _fog.Sees(column, row) ? (byte)255 : (byte)0;
            for (int i = 0; i < _open.Length; i++)
                if (_wanted[_open[i]] != 0) _wanted[_wall[i]] = 255;
            _settled = false;
        }

        private void Ease(int step)
        {
            bool settled = true;
            for (int i = 0; i < _shown.Length; i++)
            {
                int is_ = _shown[i], to = _wanted[i];
                if (is_ == to) continue;
                is_ = to > is_ ? Math.Min(to, is_ + step) : Math.Max(to, is_ - step);
                _shown[i] = (byte)is_;
                if (is_ != to) settled = false;
            }
            _settled = settled;
        }

        private static (int[] Open, int[] Wall) BesideWalls(MapDefinition map, TeamFog fog)
        {
            var isOpen = new bool[fog.Columns * fog.Rows];
            for (int cell = 0; cell < isOpen.Length; cell++)
                isOpen[cell] = map.IsWalkable(new Vec2(cell % fog.Columns + 0.5f, cell / fog.Columns + 0.5f) * fog.CellSize);
            List<int> open = new List<int>(), wall = new List<int>();
            int reach = Mathf.FloorToInt(IntoWalls);
            for (int cell = 0; cell < isOpen.Length; cell++)
            {
                if (isOpen[cell]) continue;
                int column = cell % fog.Columns, row = cell / fog.Columns;
                for (int y = -reach; y <= reach; y++)
                    for (int x = -reach; x <= reach; x++)
                    {
                        if (x * x + y * y > IntoWalls * IntoWalls || column + x < 0 || column + x >= fog.Columns || row + y < 0 || row + y >= fog.Rows) continue;
                        int beside = cell + y * fog.Columns + x;
                        if (!isOpen[beside]) continue;
                        open.Add(beside);
                        wall.Add(cell);
                    }
            }
            return (open.ToArray(), wall.ToArray());
        }
    }
}
