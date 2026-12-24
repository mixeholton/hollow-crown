using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// Which of many things are near a place: each is written into every square its box touches, so that whoever asks
    /// looks only through those of one square. For building the grounds, where every painted point asks.
    /// </summary>
    internal sealed class NearbyThings
    {
        private const float Square = 6f;

        private readonly float _west, _south;
        private readonly int _columns, _rows;
        private readonly List<int>?[] _squares;
        private static readonly List<int> Nothing = new List<int>();

        /// <param name="edge">How far beyond the map somebody may still ask.</param>
        public NearbyThings(float width, float height, float edge)
        {
            (_west, _south) = (-edge, -edge);
            _columns = Mathf.CeilToInt((width + 2f * edge) / Square) + 1;
            _rows = Mathf.CeilToInt((height + 2f * edge) / Square) + 1;
            _squares = new List<int>?[_columns * _rows];
        }

        public void Add(int thing, Vec2 a, Vec2 b, float reach)
        {
            int west = Column(Math.Min(a.X, b.X) - reach), east = Column(Math.Max(a.X, b.X) + reach);
            int south = Row(Math.Min(a.Y, b.Y) - reach), north = Row(Math.Max(a.Y, b.Y) + reach);
            for (int row = south; row <= north; row++)
                for (int column = west; column <= east; column++)
                    (_squares[row * _columns + column] ??= new List<int>()).Add(thing);
        }

        /// <summary>All whose box comes into the square of this place, and so all that reach it.</summary>
        public List<int> At(float x, float y) => _squares[Row(y) * _columns + Column(x)] ?? Nothing;

        private int Column(float x) => Mathf.Clamp(Mathf.FloorToInt((x - _west) / Square), 0, _columns - 1);
        private int Row(float y) => Mathf.Clamp(Mathf.FloorToInt((y - _south) / Square), 0, _rows - 1);
    }
}
