using System;
using System.Collections.Generic;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Draws a <see cref="JourneyScene"/>: where somebody is about to go from, and where one is about to come out, a ring in
    /// the side's colour that fills up until the time has come, with a stand of candlelight on it that is seen over heads and
    /// walls. Where one comes out there is a ring on the small map too. The objects are used again from frame to frame.
    /// </summary>
    public sealed class JourneysView : IDisposable
    {
        public const string MaterialName = "Journey";
        /// <summary>Metres: over the casts' warnings; how wide; how high the light stands as it begins, at the end, and as it goes up.</summary>
        public const float Lift = 0.07f, Radius = 1.35f, Low = 1.6f, High = 4.2f, Highest = 7f;
        /// <summary>Across, on the small map, as it is made; it begins twice as wide.</summary>
        public const float MapSide = 16f;
        private const int Sides = 24;

        private static readonly int Side = Shader.PropertyToID("_BaseColor"), Light = Shader.PropertyToID("_Light"), Wide = Shader.PropertyToID("_Radius"),
            Share = Shader.PropertyToID("_Share"), Burst = Shader.PropertyToID("_Burst"), Coming = Shader.PropertyToID("_Coming"), Clock = Shader.PropertyToID("_Clock");

        public sealed class Spot
        {
            public readonly GameObject Object;
            public readonly Material Material;
            internal Spot(GameObject o, Material material) => (Object, Material) = (o, material);
            public bool Shown => Object.activeSelf;
        }

        private readonly GreyboxMaterials _materials;
        private readonly MiniMapView? _map;
        private readonly Material _source;
        private readonly Mesh _mesh;
        private readonly List<Spot> _spots = new List<Spot>();
        private readonly List<VisualElement> _rings = new List<VisualElement>();

        /// <param name="materials">As the player sees them: the own side blue.</param>
        /// <param name="map">The small map; null for none.</param>
        public JourneysView(Transform? parent, GreyboxMaterials materials, MiniMapView? map = null)
        {
            _materials = materials ?? throw new ArgumentNullException(nameof(materials));
            _map = map;
            _source = Resources.Load<Material>(MaterialName);
            if (_source == null) throw new InvalidOperationException($"no {MaterialName} in Resources: tools/unity.sh setup makes it");
            Root = new GameObject("Journeys");
            if (parent != null) Root.transform.SetParent(parent, false);
            _mesh = Shape();
        }

        public GameObject Root { get; }
        /// <summary>How many ends are shown, and how many rings on the small map.</summary>
        public int Count { get; private set; }
        public int OnMap { get; private set; }
        /// <summary>How many objects there are.</summary>
        public int Made => _spots.Count;
        public Spot SpotAt(int index) => _spots[index];
        public VisualElement RingAt(int index) => _rings[index];

        public void Apply(JourneyScene scene)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            int rings = 0;
            for (int i = 0; i < scene.Count; i++)
            {
                if (i == _spots.Count) _spots.Add(Make());
                Show(_spots[i], in scene[i]);
                if (_map != null && !scene[i].Leaving && scene[i].Age < 0f) Mark(_map, rings++, in scene[i]);
            }
            for (int i = scene.Count; i < Count; i++) _spots[i].Object.SetActive(false);
            for (int i = rings; i < OnMap; i++) _rings[i].style.display = DisplayStyle.None;
            (Count, OnMap) = (scene.Count, rings);
        }

        private void Show(Spot spot, in SceneJourneyEnd end)
        {
            float burst = end.Age < 0f ? -1f : Mathf.Clamp01(end.Age / JourneyScene.BurstSeconds);
            float height = burst < 0f ? Mathf.Lerp(Low, High, end.Share) : Mathf.Lerp(High, Highest, Mathf.Sqrt(burst));
            Transform t = spot.Object.transform;
            t.localPosition = MapSpace.ToWorld(end.Place, Lift);
            t.localScale = new Vector3(Radius, height, Radius);
            Material m = spot.Material;
            m.SetColor(Side, _materials.SideColour(end.Team));
            m.SetFloat(Share, end.Share);
            m.SetFloat(Burst, burst);
            m.SetFloat(Coming, end.Leaving ? 0f : 1f);
            m.SetFloat(Clock, end.Waited);
            if (!spot.Object.activeSelf) spot.Object.SetActive(true);
        }

        private void Mark(MiniMapView map, int index, in SceneJourneyEnd end)
        {
            if (index == _rings.Count) _rings.Add(Ring(map));
            VisualElement ring = _rings[index];
            Vector2 at = map.At(end.Place);
            ring.style.translate = new Translate(at.x - MapSide * 0.5f, at.y - MapSide * 0.5f);
            float size = 2f - end.Share;
            ring.style.scale = new Scale(new Vector3(size, size, 1f));
            Color side = _materials.SideColour(end.Team);
            ring.style.borderTopColor = ring.style.borderBottomColor = ring.style.borderLeftColor = ring.style.borderRightColor = side;
            ring.style.display = DisplayStyle.Flex;
        }

        private static VisualElement Ring(MiniMapView map)
        {
            var ring = new VisualElement { name = "journey", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform };
            IStyle s = ring.style;
            s.position = Position.Absolute;
            s.left = s.top = 0f;
            s.width = s.height = MapSide;
            s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 2.5f;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = MapSide * 0.5f;
            map.Map.Add(ring);
            return ring;
        }

        private Spot Make()
        {
            var o = new GameObject("Journey");
            o.transform.SetParent(Root.transform, false);
            o.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var material = new Material(_source) { name = "Journey" };
            material.SetFloat(Wide, Radius);
            material.SetColor(Light, FieldView.Rgb(MoteScene.Candle));
            var renderer = o.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            o.SetActive(false);
            return new Spot(o, material);
        }

        /// <summary>A square on the ground from −1 to 1, and a round wall one high within it; the first coordinate says which.</summary>
        private static Mesh Shape()
        {
            const float round = 0.94f;
            var places = new Vector3[4 + 2 * (Sides + 1)];
            var which = new Vector2[places.Length];
            var corners = new int[6 + 6 * Sides];
            for (int i = 0; i < 4; i++) places[i] = new Vector3((i & 1) * 2 - 1, 0f, (i >> 1) * 2 - 1);
            new[] { 0, 2, 1, 1, 2, 3 }.CopyTo(corners, 0);
            for (int i = 0; i <= Sides; i++)
            {
                float turn = 2f * Mathf.PI * i / Sides;
                for (int up = 0; up < 2; up++)
                {
                    int v = 4 + 2 * i + up;
                    places[v] = new Vector3(round * Mathf.Sin(turn), up, round * Mathf.Cos(turn));
                    which[v] = Vector2.right;
                }
                if (i == Sides) break;
                int at = 4 + 2 * i;
                new[] { at, at + 1, at + 2, at + 2, at + 1, at + 3 }.CopyTo(corners, 6 + 6 * i);
            }
            var mesh = new Mesh { name = "Journey", vertices = places, uv = which, triangles = corners };
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Dispose()
        {
            Object.DestroyImmediate(Root);
            foreach (Spot spot in _spots) Object.DestroyImmediate(spot.Material);
            foreach (VisualElement ring in _rings) ring.RemoveFromHierarchy();
            Object.DestroyImmediate(_mesh);
        }
    }
}
