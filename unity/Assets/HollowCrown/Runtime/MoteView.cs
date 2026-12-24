using System;
using System.Runtime.InteropServices;
using HollowCrown.Client;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Draws a <see cref="MoteScene"/>: every mote is one square turned to the camera, all of them in one mesh with one
    /// material, so a fight costs one draw however much flies about. Light adds to the picture, chips and smoke cover it.
    /// Nothing is allocated from frame to frame.
    /// </summary>
    public sealed class MoteView : IDisposable
    {
        public const string MaterialName = "Mote";

        /// <summary>One corner as the shader reads it (Mote.shader).</summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct Corner
        {
            public Vector3 Centre;
            public Color32 Colour;
            /// <summary>Which corner, −1 or 1 each way; half its size in metres; radians it has turned.</summary>
            public Vector4 Square;
            /// <summary>Metres a second, and its <see cref="MoteShape"/>.</summary>
            public Vector4 Flight;
        }

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
        };

        private const MeshUpdateFlags Quietly = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
        private NativeArray<Corner> _corners;
        private readonly Mesh _mesh;

        public MoteView(Transform? parent)
        {
            var material = Resources.Load<Material>(MaterialName);
            if (material == null) throw new InvalidOperationException($"no {MaterialName} in Resources: tools/unity.sh setup makes it");
            _corners = new NativeArray<Corner>(MoteScene.MaxMotes * 4, Allocator.Persistent);
            _mesh = new Mesh { name = "Motes" };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(_corners.Length, Layout);
            var indices = new ushort[MoteScene.MaxMotes * 6];
            for (int i = 0; i < MoteScene.MaxMotes; i++)
                for (int k = 0; k < 6; k++) indices[i * 6 + k] = (ushort)(i * 4 + (k == 0 || k == 3 ? 0 : k == 1 ? 1 : k == 5 ? 3 : 2));
            _mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            _mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
            _mesh.subMeshCount = 1;
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0), Quietly);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f); // wherever they are; the scene leaves out what is far away
            Root = new GameObject("Motes");
            if (parent != null) Root.transform.SetParent(parent, false);
            Root.AddComponent<MeshFilter>().sharedMesh = _mesh;
            Renderer = Root.AddComponent<MeshRenderer>();
            Renderer.sharedMaterial = material;
            Renderer.shadowCastingMode = ShadowCastingMode.Off;
            Renderer.receiveShadows = false;
        }

        public GameObject Root { get; }
        public MeshRenderer Renderer { get; }
        public Mesh Mesh => _mesh;
        /// <summary>How many are drawn.</summary>
        public int Count { get; private set; }
        /// <summary>As last written: four to a mote.</summary>
        public Corner CornerAt(int index) => _corners[index];

        public void Apply(MoteScene scene)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (scene.Count == 0 && Count == 0) return;
            Count = scene.Count;
            for (int i = 0; i < Count; i++) Write(i * 4, in scene[i]);
            _mesh.SetVertexBufferData(_corners, 0, 0, Count * 4, 0, Quietly);
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, Count * 6), Quietly);
            Renderer.enabled = Count > 0;
        }

        private void Write(int at, in SceneMote m)
        {
            float left = Mathf.Clamp01(1f - m.Age / m.Life), size = m.Size * 0.5f, there;
            switch (m.Shape)
            {
                case MoteShape.Spark: (size, there) = (size * (0.45f + 0.55f * left), m.Size > 1f ? Mathf.Min(1f, 1.4f / m.Size) * left : left); break; // a wide flash is no brighter than a small one
                case MoteShape.Smoke: (size, there) = (size * (1.7f - 1.1f * left), 0.7f * left * Mathf.Min(1f, m.Age * 10f)); break;
                default: there = Mathf.Min(1f, left * 4f); break;
            }
            var corner = new Corner
            {
                Centre = MapSpace.ToWorld(m.Position, m.Height), Flight = new Vector4(m.Speed.X, m.Climb, m.Speed.Y, (float)m.Shape),
                Colour = new Color32((byte)(m.Colour >> 16), (byte)(m.Colour >> 8), (byte)m.Colour, (byte)(255f * there)),
            };
            for (int k = 0; k < 4; k++)
            {
                corner.Square = new Vector4(k == 1 || k == 2 ? 1f : -1f, k >= 2 ? 1f : -1f, size, m.Spin);
                _corners[at + k] = corner;
            }
        }

        public void Dispose()
        {
            if (_corners.IsCreated) _corners.Dispose();
            Object.DestroyImmediate(Root);
            Object.DestroyImmediate(_mesh);
        }
    }
}
