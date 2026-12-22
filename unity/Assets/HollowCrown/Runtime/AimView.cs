using System;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Draws an <see cref="AimPicture"/> on the ground (M7): the reach as a thin ring round the caster, and the circle
    /// and the bar where the ability lands. White when the click casts it, amber when the Claimant has to walk first,
    /// grey when it cannot go off. Three flat shapes, reused; nothing allocates.
    /// </summary>
    public sealed class AimView : IDisposable
    {
        public const string MaterialName = "Aim";
        /// <summary>Over the ground, the lanes and the camps' places, under everybody's feet.</summary>
        public const float Lift = 0.07f;
        public const float ReachEdge = 0.06f, ShapeEdge = 0.09f, ReachFill = 0.04f, ShapeFill = 0.28f;

        public static readonly Color ReadyColour = new Color(0.93f, 0.97f, 1.00f, 0.90f);
        public static readonly Color TooFarColour = new Color(1.00f, 0.70f, 0.25f, 0.90f);
        public static readonly Color NotNowColour = new Color(0.42f, 0.43f, 0.48f, 0.85f);

        private static readonly int Half = Shader.PropertyToID("_Half"), Round = Shader.PropertyToID("_Round"),
            Edge = Shader.PropertyToID("_Edge"), Fill = Shader.PropertyToID("_Fill"), Colour = Shader.PropertyToID("_BaseColor");

        /// <summary>One flat shape and its own material.</summary>
        public sealed class Shape
        {
            public readonly GameObject Object;
            public readonly Material Material;

            internal Shape(string name, Transform root, Mesh mesh, Material source, float edge, float fill)
            {
                Object = new GameObject(name);
                Object.transform.SetParent(root, false);
                Object.AddComponent<MeshFilter>().sharedMesh = mesh;
                Material = new Material(source) { name = name };
                Material.SetFloat(Edge, edge);
                Material.SetFloat(Fill, fill);
                var renderer = Object.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                Object.SetActive(false);
            }

            public bool Shown => Object.activeSelf;

            internal void Hide()
            {
                if (Object.activeSelf) Object.SetActive(false);
            }

            /// <summary>A box round <paramref name="centre"/>, its length along <paramref name="way"/>.</summary>
            internal void Show(Vec2 centre, Vec2 way, float halfLength, float halfWidth, float round, Color colour, float lift = Lift)
            {
                Transform t = Object.transform;
                t.localPosition = MapSpace.ToWorld(centre, lift);
                t.localRotation = Quaternion.LookRotation(MapSpace.ToWorld(new Vec2(-way.Y, way.X)), Vector3.up); // its x along the way
                t.localScale = new Vector3(halfLength, 1f, halfWidth);
                Material.SetVector(Half, new Vector4(halfLength, halfWidth));
                Material.SetFloat(Round, round);
                Material.SetColor(Colour, colour);
                if (!Object.activeSelf) Object.SetActive(true);
            }
        }

        private readonly Mesh _mesh;

        public AimView(Transform? parent)
        {
            var source = Resources.Load<Material>(MaterialName);
            if (source == null) throw new InvalidOperationException($"no {MaterialName} in Resources: tools/unity.sh setup makes it");
            Root = new GameObject("Aim");
            if (parent != null) Root.transform.SetParent(parent, false);
            _mesh = Square("Aim square");
            Reach = new Shape("Reach", Root.transform, _mesh, source, ReachEdge, ReachFill);
            Circle = new Shape("Circle", Root.transform, _mesh, source, ShapeEdge, ShapeFill);
            Bar = new Shape("Bar", Root.transform, _mesh, source, ShapeEdge, ShapeFill);
        }

        /// <summary>A square on the ground from -1 to 1.</summary>
        internal static Mesh Square(string name) => new Mesh
        {
            name = name,
            vertices = new[] { new Vector3(-1, 0, -1), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, -1) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 },
        };

        public GameObject Root { get; }
        public Shape Reach { get; }
        public Shape Circle { get; }
        public Shape Bar { get; }

        public static Color ColourOf(AimState state) =>
            state == AimState.TooFar ? TooFarColour : state == AimState.NotNow ? NotNowColour : ReadyColour;

        public void Apply(in AimPicture picture)
        {
            Color colour = ColourOf(picture.State);
            bool any = picture.State != AimState.None;
            Vec2 east = new Vec2(1f, 0f);
            if (any && picture.Reach > 0f)
                Reach.Show(picture.From, east, picture.Reach, picture.Reach, picture.Reach, picture.State == AimState.NotNow ? NotNowColour : ReadyColour);
            else Reach.Hide();

            if (any && picture.Radius > 0f) Circle.Show(picture.Centre, east, picture.Radius, picture.Radius, picture.Radius, colour);
            else Circle.Hide();

            Vec2 way = picture.BarTo - picture.BarFrom;
            float length = way.Length;
            if (any && picture.BarWidth > 0f && length > 0f)
            {
                float half = picture.BarWidth * 0.5f, round = picture.BarRound ? half : 0f;
                Bar.Show((picture.BarFrom + picture.BarTo) * 0.5f, way * (1f / length), length * 0.5f + round, half, round, colour);
            }
            else Bar.Hide();
        }

        public void Dispose()
        {
            Object.DestroyImmediate(Root);
            Object.DestroyImmediate(Reach.Material);
            Object.DestroyImmediate(Circle.Material);
            Object.DestroyImmediate(Bar.Material);
            Object.DestroyImmediate(_mesh);
        }
    }
}
