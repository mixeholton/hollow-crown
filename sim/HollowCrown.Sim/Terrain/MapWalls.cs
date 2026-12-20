using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;

namespace HollowCrown.Sim.Terrain
{
    /// <summary>
    /// The map's solid walls in exact geometry (the nav grid inflates them for bodies; this does not), for things
    /// that fly: line projectiles stop where they first touch one. Fixed for the match, so not hashed.
    /// </summary>
    public sealed class MapWalls
    {
        private readonly Vec2[][] _walls;
        private readonly Vec2[] _min;
        private readonly Vec2[] _max;

        public int Count => _walls.Length;

        public MapWalls(IReadOnlyList<Vec2[]> walls)
        {
            _walls = new Vec2[walls.Count][];
            _min = new Vec2[walls.Count];
            _max = new Vec2[walls.Count];
            for (int i = 0; i < walls.Count; i++)
            {
                Vec2[] wall = walls[i];
                _walls[i] = wall;
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                for (int k = 0; k < wall.Length; k++)
                {
                    if (wall[k].X < minX) minX = wall[k].X;
                    if (wall[k].Y < minY) minY = wall[k].Y;
                    if (wall[k].X > maxX) maxX = wall[k].X;
                    if (wall[k].Y > maxY) maxY = wall[k].Y;
                }
                _min[i] = new Vec2(minX, minY);
                _max[i] = new Vec2(maxX, maxY);
            }
        }

        public static MapWalls Build(MapDefinition map) => new MapWalls(map.Walls);

        /// <summary>The nearest point along the segment where it touches a wall (0 if it starts inside one).</summary>
        public bool FirstHit(Vec2 start, Vec2 dir, float length, out float along)
        {
            along = float.MaxValue;
            Vec2 end = start + dir * length;
            float lowX = start.X < end.X ? start.X : end.X, highX = start.X < end.X ? end.X : start.X;
            float lowY = start.Y < end.Y ? start.Y : end.Y, highY = start.Y < end.Y ? end.Y : start.Y;
            bool hit = false;
            for (int i = 0; i < _walls.Length; i++)
            {
                if (highX < _min[i].X || lowX > _max[i].X || highY < _min[i].Y || lowY > _max[i].Y) continue;
                if (!Geometry.SegmentFirstHitPolygon(start, dir, length, _walls[i], out float t) || t >= along) continue;
                along = t;
                hit = true;
            }
            return hit;
        }
    }
}
