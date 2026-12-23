using System;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Whom a click would hit (<see cref="PlayerControls.Meant"/>), marked before it is made: a bright ring in its side's
    /// colour round its feet, while <see cref="UnitViews"/> draws it lighter. Nothing allocates.
    /// </summary>
    public sealed class MeantView : IDisposable
    {
        /// <summary>Over the Bulwarks' rings and under what is aimed.</summary>
        public const float Lift = 0.07f;
        /// <summary>How far outside the body the ring lies, in metres.</summary>
        public const float Room = 0.22f;

        /// <summary>Candlelight, for the beasts of the Hollows.</summary>
        private static readonly Color OfNobody = new Color(1f, 0.71f, 0.33f);

        private readonly GreyboxMaterials _colours;
        private readonly Mesh _mesh;

        public MeantView(Transform? parent, GreyboxMaterials colours)
        {
            _colours = colours ?? throw new ArgumentNullException(nameof(colours));
            var source = Resources.Load<Material>(AimView.MaterialName);
            if (source == null) throw new InvalidOperationException($"no {AimView.MaterialName} in Resources: tools/unity.sh setup makes it");
            Root = new GameObject("Meant");
            if (parent != null) Root.transform.SetParent(parent, false);
            _mesh = AimView.Square("Meant square");
            Ring = new AimView.Shape("Ring", Root.transform, _mesh, source, 0.1f, 0.1f);
        }

        public GameObject Root { get; }
        public AimView.Shape Ring { get; }

        /// <param name="meant">Its place in the scene; −1 for nobody.</param>
        public void Apply(UnitScene scene, int meant)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (meant < 0)
            {
                Ring.Hide();
                return;
            }
            ref readonly SceneUnit u = ref scene[meant];
            Color colour = u.Team == TeamId.Neutral ? OfNobody : Color.Lerp(_colours.SideColour(u.Team), Color.white, 0.35f);
            colour.a = 0.95f;
            float radius = u.Radius + Room;
            Ring.Show(u.Position, new Vec2(1f, 0f), radius, radius, radius, colour, Lift);
        }

        public void Dispose()
        {
            Object.DestroyImmediate(Root);
            Object.DestroyImmediate(Ring.Material);
            Object.DestroyImmediate(_mesh);
        }
    }
}
