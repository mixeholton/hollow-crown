using System;
using System.Collections.Generic;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Draws a <see cref="CastScene"/> (M7): a warning on the ground in its side's colour, as wide as it hits, filling up
    /// until the blow falls, and a burst in the ability's colour as it does. One that touches only a unit is drawn round
    /// its feet, wide enough to be seen past it. The objects are used again from frame to frame; nothing is allocated once
    /// there are as many as were ever shown at once.
    /// </summary>
    public sealed class CastGroundView : IDisposable
    {
        public const string MaterialName = "Cast";
        /// <summary>Over what lies on the ground and the missiles' marks, under the aim.</summary>
        public const float Lift = 0.065f;
        /// <summary>How far one round a body stands out from it.</summary>
        public const float BodyMargin = 0.45f;

        private static readonly int Side = Shader.PropertyToID("_BaseColor"), Inside = Shader.PropertyToID("_Inside"),
            Radius = Shader.PropertyToID("_Radius"), Windup = Shader.PropertyToID("_Windup"), Burst = Shader.PropertyToID("_Burst");

        public sealed class Spot
        {
            public readonly GameObject Object;
            public readonly Material Material;

            internal Spot(GameObject o, Material material) => (Object, Material) = (o, material);
            public bool Shown => Object.activeSelf;
        }

        private readonly GreyboxMaterials _materials;
        private readonly EffectLooks _looks;
        private readonly Material _source;
        private readonly Mesh _square;
        private readonly List<Spot> _spots = new List<Spot>();

        /// <param name="materials">As the player sees them (<see cref="GreyboxMaterials.SeenBy"/>): the own side blue.</param>
        public CastGroundView(Transform? parent, GreyboxMaterials materials, EffectLooks looks)
        {
            _materials = materials ?? throw new ArgumentNullException(nameof(materials));
            _looks = looks ?? throw new ArgumentNullException(nameof(looks));
            _source = Resources.Load<Material>(MaterialName);
            if (_source == null) throw new InvalidOperationException($"no {MaterialName} in Resources: tools/unity.sh setup makes it");
            Root = new GameObject("Casts");
            if (parent != null) Root.transform.SetParent(parent, false);
            _square = AimView.Square("Cast square");
        }

        public GameObject Root { get; }
        /// <summary>How many are shown, and how many objects there are.</summary>
        public int Count { get; private set; }
        public int Made => _spots.Count;
        public Spot SpotAt(int index) => _spots[index];

        public void Apply(CastScene scene)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            for (int i = 0; i < scene.Count; i++)
            {
                if (i == _spots.Count) _spots.Add(Make());
                Show(_spots[i], in scene[i]);
            }
            for (int i = scene.Count; i < Count; i++) _spots[i].Object.SetActive(false);
            Count = scene.Count;
        }

        private void Show(Spot spot, in SceneCast cast)
        {
            float radius = cast.OnBody ? cast.Radius + BodyMargin : cast.Radius;
            Transform t = spot.Object.transform;
            t.localPosition = MapSpace.ToWorld(cast.Centre, Lift);
            t.localScale = new Vector3(radius, 1f, radius);
            spot.Material.SetColor(Side, _materials.SideColour(cast.Team));
            spot.Material.SetColor(Inside, FieldView.Rgb(_looks[cast.Ability].Colour));
            spot.Material.SetFloat(Radius, radius);
            spot.Material.SetFloat(Windup, cast.Windup);
            spot.Material.SetFloat(Burst, cast.Age < 0f ? -1f : Mathf.Clamp01(cast.Age / CastScene.BurstSeconds));
            if (!spot.Object.activeSelf) spot.Object.SetActive(true);
        }

        private Spot Make()
        {
            var o = new GameObject("Cast");
            o.transform.SetParent(Root.transform, false);
            o.AddComponent<MeshFilter>().sharedMesh = _square;
            var material = new Material(_source) { name = "Cast" };
            var renderer = o.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            o.SetActive(false);
            return new Spot(o, material);
        }

        public void Dispose()
        {
            Object.DestroyImmediate(Root);
            foreach (Spot spot in _spots) Object.DestroyImmediate(spot.Material);
            Object.DestroyImmediate(_square);
        }
    }
}
