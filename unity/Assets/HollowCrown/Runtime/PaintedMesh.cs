using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowCrown.View
{
    /// <summary>How a painted thing moves by itself (Shaders/Palace.shader).</summary>
    public enum PaintedMotion : byte
    {
        /// <summary>Sways in the wind.</summary>
        Wind = 0,
        /// <summary>Licks upwards.</summary>
        Flame = 1,
        /// <summary>Falls (or rises, with a negative way to go), turning, and begins again.</summary>
        Mote = 2,
        /// <summary>Pecks now and then.</summary>
        Bird = 3,
        /// <summary>A body's leg or arm: swings to and fro as it walks (<see cref="HollowCrown.Client.BodyMotion"/>).</summary>
        Step = 4,
        /// <summary>A wing.</summary>
        Flap = 5,
        /// <summary>A throwing arm: follows the blow.</summary>
        Throw = 6,
    }

    /// <summary>
    /// A mesh put together from many small painted things, each in its own place: colour, candlelight, glow and motion go
    /// into the vertices, so that everything of one part of the map is a single draw (HollowCrown/Palace). A face shows
    /// both its sides, so it does not matter which way round its corners come. Used while the map is built, never per frame.
    /// </summary>
    public sealed class PaintedMesh
    {
        private readonly List<Vector3> _vertices = new List<Vector3>(), _normals = new List<Vector3>();
        private readonly List<Color32> _colours = new List<Color32>();
        private readonly List<Vector4> _more = new List<Vector4>();
        private readonly List<int> _triangles = new List<int>();
        private readonly Func<Vector3, float> _candlelight;
        private Matrix4x4 _place = Matrix4x4.identity;

        /// <param name="candlelight">How much of it falls on a place in the world, 0 to 1.</param>
        public PaintedMesh(Func<Vector3, float> candlelight) => _candlelight = candlelight ?? throw new ArgumentNullException(nameof(candlelight));

        public int VertexCount => _vertices.Count;
        public int TriangleCount => _triangles.Count / 3;

        // The brush: what the next faces are painted with.
        public Color Colour { get; set; } = Color.white;
        /// <summary>1 shines by itself, whatever the light.</summary>
        public float Glow { get; set; }
        public float Phase { get; set; }
        public PaintedMotion Motion { get; set; }
        /// <summary>How far it moves, in metres for each metre from <see cref="StillAt"/> up or down; 0 stands still.</summary>
        public float Sway { get; set; }
        /// <summary>The height, in the thing's own space, that does not move.</summary>
        public float StillAt { get; set; }

        /// <summary>The next faces are in the space of a thing standing here: +Z the way it looks, +Y up.</summary>
        public void Place(Vec2 at, float foot, Vec2 facing, float scale, float phase)
        {
            _place = Matrix4x4.TRS(MapSpace.ToWorld(at, foot), Quaternion.LookRotation(MapSpace.ToWorld(facing), Vector3.up), Vector3.one * scale);
            Still();
            Phase = phase;
        }

        /// <summary>The next faces are in the world's own space.</summary>
        public void PlaceInWorld()
        {
            _place = Matrix4x4.identity;
            Still();
            Phase = 0f;
        }

        /// <summary>The next faces neither move nor glow.</summary>
        public void Still()
        {
            Sway = 0f;
            StillAt = 0f;
            Glow = 0f;
            Motion = PaintedMotion.Wind;
        }

        public void Moving(PaintedMotion motion, float sway, float stillAt)
        {
            Motion = motion;
            Sway = sway;
            StillAt = stillAt;
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 normal = Normal(a, b, c);
            int first = _vertices.Count;
            Corner(a, normal);
            Corner(b, normal);
            Corner(c, normal);
            _triangles.Add(first);
            _triangles.Add(first + 1);
            _triangles.Add(first + 2);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 normal = Normal(a, b, c);
            int first = _vertices.Count;
            Corner(a, normal);
            Corner(b, normal);
            Corner(c, normal);
            Corner(d, normal);
            _triangles.Add(first);
            _triangles.Add(first + 1);
            _triangles.Add(first + 2);
            _triangles.Add(first);
            _triangles.Add(first + 2);
            _triangles.Add(first + 3);
        }

        /// <summary>A box without its underside, turned by <paramref name="yaw"/> degrees about its middle.</summary>
        public void Box(Vector3 foot, float width, float height, float depth, float yaw = 0f)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 x = turn * new Vector3(width * 0.5f, 0f, 0f), z = turn * new Vector3(0f, 0f, depth * 0.5f), y = new Vector3(0f, height, 0f);
            Vector3 a = foot - x - z, b = foot - x + z, c = foot + x + z, d = foot + x - z;
            Quad(a + y, b + y, c + y, d + y);
            Quad(a, a + y, d + y, d);
            Quad(d, d + y, c + y, c);
            Quad(c, c + y, b + y, b);
            Quad(b, b + y, a + y, a);
        }

        /// <summary>A round bar, or a cone where a radius is 0, with its far end closed.</summary>
        public void Bar(Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides)
        {
            Vector3 along = (to - from).normalized;
            Vector3 u = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(along, u);
            for (int i = 0; i < sides; i++)
            {
                Vector3 p = Around(u, v, i, sides), q = Around(u, v, i + 1, sides);
                if (fromRadius <= 0f) Triangle(from, to + p * toRadius, to + q * toRadius);
                else if (toRadius <= 0f) Triangle(from + p * fromRadius, to, from + q * fromRadius);
                else Quad(from + p * fromRadius, to + p * toRadius, to + q * toRadius, from + q * fromRadius);
                if (toRadius > 0f) Triangle(to, to + p * toRadius, to + q * toRadius);
            }
        }

        /// <summary>A flat ring on the ground, or a disc where <paramref name="inner"/> is 0.</summary>
        public void Ring(Vector3 centre, float inner, float outer, int sides)
        {
            for (int i = 0; i < sides; i++)
            {
                Vector3 p = Around(Vector3.right, Vector3.forward, i, sides), q = Around(Vector3.right, Vector3.forward, i + 1, sides);
                if (inner <= 0f) Triangle(centre, centre + p * outer, centre + q * outer);
                else Quad(centre + p * inner, centre + p * outer, centre + q * outer, centre + q * inner);
            }
        }

        /// <summary>One small flake that travels <paramref name="fall"/> metres down (up, if below 0) and begins again.</summary>
        public void Mote(Vector3 at, float size, float fall, float phase)
        {
            Vector3 middle = _place.MultiplyPoint3x4(at);
            int first = _vertices.Count;
            for (int i = 0; i < 4; i++)
            {
                _vertices.Add(middle);
                // Its place round the middle; the shader turns and shrinks it.
                _normals.Add(new Vector3(i == 0 || i == 3 ? -size : size, 0f, i < 2 ? -size * 0.7f : size * 0.7f));
                _colours.Add(Painted(middle));
                _more.Add(new Vector4(Glow, phase, fall, (float)PaintedMotion.Mote));
            }
            _triangles.Add(first);
            _triangles.Add(first + 1);
            _triangles.Add(first + 2);
            _triangles.Add(first);
            _triangles.Add(first + 2);
            _triangles.Add(first + 3);
        }

        /// <summary>A vertex of a surface made by hand (the ground), with what the shader reads for it.</summary>
        public int Vertex(Vector3 at, Vector3 normal, Vector4 more)
        {
            _vertices.Add(at);
            _normals.Add(normal);
            _colours.Add(Painted(at));
            _more.Add(more);
            return _vertices.Count - 1;
        }

        public void Face(int a, int b, int c)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = _vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colours);
            mesh.SetUVs(0, _more);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(new Vector3(6f, 2f, 6f)); // what the wind carries is still seen
            mesh.bounds = bounds;
            return mesh;
        }

        private static Vector3 Around(Vector3 u, Vector3 v, int i, int sides)
        {
            float angle = 2f * Mathf.PI * i / sides;
            return u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
        }

        private Vector3 Normal(Vector3 a, Vector3 b, Vector3 c) => _place.MultiplyVector(Vector3.Cross(b - a, c - a)).normalized;

        private Color32 Painted(Vector3 world)
        {
            Color32 colour = Colour;
            colour.a = (byte)(Mathf.Clamp01(_candlelight(world)) * 255f);
            return colour;
        }

        private void Corner(Vector3 local, Vector3 normal)
        {
            Vector3 world = _place.MultiplyPoint3x4(local);
            _vertices.Add(world);
            _normals.Add(normal);
            _colours.Add(Painted(world));
            _more.Add(new Vector4(Glow, Phase, Sway * Mathf.Abs(local.y - StillAt), (float)Motion));
        }
    }
}
