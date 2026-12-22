using System;
using HollowCrown.Client;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Objectives;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// The Hollow Crown (M6; greybox: a gold ring with five points). On the ground it lies where the news says, as big
    /// as the spot a right click claims it from (<see cref="PlayerControls.CrownPickRadius"/>); worn, it floats over
    /// the Crowned one as drawn, and is not shown while that one is not. One object, nothing allocated per frame.
    /// </summary>
    public sealed class CrownView : IDisposable
    {
        public const float RingHeight = 0.35f, PointHeight = 0.75f;
        /// <summary>Its size when worn, against 1 on the ground.</summary>
        public const float WornSize = 0.5f;
        /// <summary>How far over the ground it lies, and over the head of the one who wears it.</summary>
        public const float Lift = 0.15f;

        private readonly Mesh _mesh;

        public CrownView(Transform? parent, Material gold)
        {
            var mesh = new MeshData();
            float radius = PlayerControls.CrownPickRadius;
            mesh.AddCylinder(Vec2.Zero, radius, 0f, RingHeight, 20);
            for (int i = 0; i < 5; i++)
            {
                float turn = i * 2f * Mathf.PI / 5f;
                mesh.AddCylinder(new Vec2(Mathf.Cos(turn), Mathf.Sin(turn)) * (radius * 0.8f), radius * 0.18f, RingHeight, PointHeight, 6);
            }
            _mesh = mesh.ToMesh("Crown");
            Crown = new GameObject("Crown");
            if (parent != null) Crown.transform.SetParent(parent, false);
            Crown.AddComponent<MeshFilter>().sharedMesh = _mesh;
            Crown.AddComponent<MeshRenderer>().sharedMaterial = gold;
            Crown.SetActive(false);
        }

        public GameObject Crown { get; }
        public bool Shown => Crown.activeSelf;

        public void Apply(MatchNews news, UnitScene scene)
        {
            if (news.CrownStatus == CrownStatus.OnGround)
            {
                Show(MapSpace.ToWorld(news.CrownPosition, Lift), 1f);
                return;
            }
            int wearer = news.CrownStatus == CrownStatus.Carried ? scene.Find(news.CrownCarrier) : -1;
            if (wearer >= 0 && !scene[wearer].Dead) Show(MapSpace.ToWorld(scene[wearer].Position, UnitViews.ClaimantHeight + Lift), WornSize);
            else if (Crown.activeSelf) Crown.SetActive(false);
        }

        private void Show(Vector3 at, float size)
        {
            Crown.transform.localPosition = at;
            Crown.transform.localScale = new Vector3(size, size, size);
            if (!Crown.activeSelf) Crown.SetActive(true);
        }

        public void Dispose()
        {
            Object.DestroyImmediate(Crown);
            Object.DestroyImmediate(_mesh);
        }
    }
}
