using HollowCrown.Client;
using HollowCrown.Sim.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>A cooling ability's dark sweep (<see cref="CooldownSweep"/>) over the whole of this element.</summary>
    public sealed class SweepElement : VisualElement
    {
        private static readonly Color32 Dark = new Color32(6, 6, 10, 205);

        private readonly Vec2[] _points = new Vec2[CooldownSweep.MaxPoints];
        private float _share;

        public SweepElement()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <summary>The share of the cooldown left; drawn anew only when it changes.</summary>
        public float Share
        {
            get => _share;
            set
            {
                if (value == _share) return;
                _share = value;
                MarkDirtyRepaint();
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            int n = CooldownSweep.Fill(_share, _points);
            if (n == 0) return;
            Rect r = contentRect;
            MeshWriteData mesh = context.Allocate(n, (n - 2) * 3);
            for (int i = 0; i < n; i++)
            {
                mesh.SetNextVertex(new Vertex
                {
                    position = new Vector3(r.x + _points[i].X * r.width, r.y + _points[i].Y * r.height, Vertex.nearZ),
                    tint = Dark,
                });
            }
            for (int i = 1; i < n - 1; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)i);
                mesh.SetNextIndex((ushort)(i + 1));
            }
        }
    }
}
