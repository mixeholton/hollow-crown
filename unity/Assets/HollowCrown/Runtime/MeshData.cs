using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowCrown.View
{
    /// <summary>
    /// A mesh built from the sim's 2D shapes (walls, brush, lanes, footprints) in <see cref="MapSpace"/>: flat faces
    /// with one normal each, front faces wound clockwise as Unity draws them. Built once per map, not per frame.
    /// </summary>
    public sealed class MeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();

        private readonly List<int> _scratch = new List<int>();

        /// <summary>A flat face at <paramref name="height"/>, facing up.</summary>
        public void AddFlat(Vec2[] polygon, float height)
        {
            _scratch.Clear();
            Triangulate(polygon, _scratch);
            int first = Vertices.Count;
            for (int i = 0; i < polygon.Length; i++)
            {
                Vertices.Add(MapSpace.ToWorld(polygon[i], height));
                Normals.Add(Vector3.up);
            }
            // Counter-clockwise in the sim's plane looks counter-clockwise from above; Unity's front faces are clockwise.
            for (int i = 0; i < _scratch.Count; i += 3)
            {
                Triangles.Add(first + _scratch[i]);
                Triangles.Add(first + _scratch[i + 2]);
                Triangles.Add(first + _scratch[i + 1]);
            }
        }

        /// <summary>The upright sides of a polygon from <paramref name="bottom"/> to <paramref name="top"/>, facing out.</summary>
        public void AddSides(Vec2[] polygon, float bottom, float top)
        {
            bool counterClockwise = Geometry.SignedArea2(polygon) > 0f;
            for (int i = 0; i < polygon.Length; i++)
            {
                Vec2 a = polygon[i], b = polygon[(i + 1) % polygon.Length];
                if (!counterClockwise) (a, b) = (b, a);
                Vec2 along = b - a;
                if (along.LengthSquared <= 0f) continue;
                Vec2 outward = new Vec2(along.Y, -along.X).Normalized;
                Vector3 normal = MapSpace.ToWorld(outward);
                int first = Vertices.Count;
                Vertices.Add(MapSpace.ToWorld(a, bottom));
                Vertices.Add(MapSpace.ToWorld(b, bottom));
                Vertices.Add(MapSpace.ToWorld(b, top));
                Vertices.Add(MapSpace.ToWorld(a, top));
                for (int k = 0; k < 4; k++) Normals.Add(normal);
                Triangles.Add(first);
                Triangles.Add(first + 3);
                Triangles.Add(first + 2);
                Triangles.Add(first);
                Triangles.Add(first + 2);
                Triangles.Add(first + 1);
            }
        }

        /// <summary>A solid: the sides and a top face (the ground hides the bottom).</summary>
        public void AddPrism(Vec2[] polygon, float bottom, float top)
        {
            AddSides(polygon, bottom, top);
            AddFlat(polygon, top);
        }

        /// <summary>A flat band <paramref name="width"/> wide along a polyline, with round joints.</summary>
        public void AddStrip(Vec2[] waypoints, float width, float height, int jointSegments = 16)
        {
            float half = width * 0.5f;
            var quad = new Vec2[4];
            for (int i = 0; i + 1 < waypoints.Length; i++)
            {
                Vec2 a = waypoints[i], b = waypoints[i + 1];
                Vec2 along = b - a;
                if (along.LengthSquared <= 0f) continue;
                Vec2 n = new Vec2(-along.Y, along.X).Normalized * half;
                quad[0] = a - n;
                quad[1] = b - n;
                quad[2] = b + n;
                quad[3] = a + n;
                AddFlat(quad, height);
            }
            for (int i = 1; i + 1 < waypoints.Length; i++) AddFlat(Circle(waypoints[i], half, jointSegments), height);
        }

        public void AddDisc(Vec2 centre, float radius, float height, int segments = 24) =>
            AddFlat(Circle(centre, radius, segments), height);

        public void AddCylinder(Vec2 centre, float radius, float bottom, float top, int segments = 24) =>
            AddPrism(Circle(centre, radius, segments), bottom, top);

        /// <summary>A counter-clockwise polygon on the circle, its first point due east (so its bounds are the circle's).</summary>
        public static Vec2[] Circle(Vec2 centre, float radius, int segments)
        {
            if (segments < 3) throw new ArgumentOutOfRangeException(nameof(segments));
            var points = new Vec2[segments];
            for (int i = 0; i < segments; i++)
            {
                double angle = 2.0 * Math.PI * i / segments;
                points[i] = new Vec2(centre.X + (float)(radius * Math.Cos(angle)), centre.Y + (float)(radius * Math.Sin(angle)));
            }
            return points;
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh
            {
                name = name,
                indexFormat = Vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16,
            };
            mesh.SetVertices(Vertices);
            mesh.SetNormals(Normals);
            mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Ear clipping: the triangles of a simple polygon in either winding, as indices into it, each triangle
        /// counter-clockwise in the sim's plane. Collinear points are dropped. Throws for a polygon that is not simple.
        /// </summary>
        public static void Triangulate(Vec2[] polygon, List<int> triangles)
        {
            int n = polygon.Length;
            if (n < 3) throw new ArgumentException("a polygon needs three points", nameof(polygon));
            if (!Geometry.IsSimple(polygon)) throw new ArgumentException("the polygon crosses itself", nameof(polygon));
            var ring = new List<int>(n);
            bool counterClockwise = Geometry.SignedArea2(polygon) > 0f;
            for (int i = 0; i < n; i++) ring.Add(counterClockwise ? i : n - 1 - i);

            int guard = n * n + 8;
            while (ring.Count > 3)
            {
                if (--guard < 0) throw new ArgumentException("the polygon could not be triangulated", nameof(polygon));
                bool clipped = false;
                for (int i = 0; i < ring.Count; i++)
                {
                    int prev = ring[(i + ring.Count - 1) % ring.Count], cur = ring[i], next = ring[(i + 1) % ring.Count];
                    float turn = Geometry.Cross(polygon[prev], polygon[cur], polygon[next]);
                    if (turn == 0f)
                    {
                        ring.RemoveAt(i);
                        clipped = true;
                        break;
                    }
                    if (turn < 0f || AnyInside(polygon, ring, prev, cur, next)) continue;
                    triangles.Add(prev);
                    triangles.Add(cur);
                    triangles.Add(next);
                    ring.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) throw new ArgumentException("the polygon could not be triangulated", nameof(polygon));
            }
            if (Geometry.Cross(polygon[ring[0]], polygon[ring[1]], polygon[ring[2]]) > 0f)
            {
                triangles.Add(ring[0]);
                triangles.Add(ring[1]);
                triangles.Add(ring[2]);
            }
        }

        private static bool AnyInside(Vec2[] polygon, List<int> ring, int a, int b, int c)
        {
            for (int i = 0; i < ring.Count; i++)
            {
                int k = ring[i];
                if (k == a || k == b || k == c) continue;
                Vec2 p = polygon[k];
                if (polygon[k] == polygon[a] || polygon[k] == polygon[b] || polygon[k] == polygon[c]) continue;
                if (Geometry.Cross(polygon[a], polygon[b], p) >= 0f && Geometry.Cross(polygon[b], polygon[c], p) >= 0f &&
                    Geometry.Cross(polygon[c], polygon[a], p) >= 0f)
                    return true;
            }
            return false;
        }
    }
}
