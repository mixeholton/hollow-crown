using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Isolde's threads, pale and at the height of a waist, and the lines between Emeric's rods (<see cref="ArcScene"/>) on the ground, as wide as they strike: faint in his side's
    /// colour while they wait, and white hot for a moment as the lightning runs. The Sawyers' saw too: its blade at the height of
    /// a waist, and on the ground under it how wide it cuts.
    /// </summary>
    public sealed class ArcsView : IDisposable
    {
        public const float WaitingAlpha = 0.16f, StrikingAlpha = 0.95f;
        /// <summary>How much wider than it strikes the light is as it runs: 0 there, all of it around.</summary>
        public const float Edge = 0.05f, Fill = 0.35f;
        /// <summary>Metres over the ground.</summary>
        public const float ThreadLift = 1f;
        /// <summary>Metres wide as it is seen, and how far from each body it begins: at the hands.</summary>
        public const float BladeWidth = 0.22f, Hands = 0.5f;
        /// <summary>Nearer to each other than this they stand side by side, and what each holds of it is all there is to see.</summary>
        public const float Apart = 1.5f;
        private static readonly Color Thread = PalaceProps.Hex(0xF2E6C4), Lightning = PalaceProps.Hex(0xE6E9FF), Steel = PalaceProps.Hex(0xAEB4B6);

        private readonly GreyboxMaterials _colours;
        private readonly Material _source;
        private readonly Mesh _mesh;
        private readonly List<AimView.Shape> _lines = new List<AimView.Shape>(), _threads = new List<AimView.Shape>();

        public ArcsView(Transform? parent, GreyboxMaterials colours)
        {
            _colours = colours ?? throw new ArgumentNullException(nameof(colours));
            _source = Resources.Load<Material>(AimView.MaterialName);
            if (_source == null) throw new InvalidOperationException($"no {AimView.MaterialName} in Resources: tools/unity.sh setup makes it");
            Root = new GameObject("Arcs");
            if (parent != null) Root.transform.SetParent(parent, false);
            _mesh = AimView.Square("Arc square");
        }

        public GameObject Root { get; }
        public IReadOnlyList<AimView.Shape> Lines => _lines;
        public IReadOnlyList<AimView.Shape> Threads => _threads;

        public void Apply(ArcScene arcs)
        {
            if (arcs == null) throw new ArgumentNullException(nameof(arcs));
            int shown = 0, tied = 0;
            for (int i = 0; i < arcs.Count; i++)
            {
                ref readonly SceneArc a = ref arcs[i];
                Vec2 way = a.To - a.From;
                float length = way.Length;
                if (!(length > 0.1f)) continue;
                if (a.IsThread)
                {
                    if (tied == _threads.Count) _threads.Add(new AimView.Shape("Thread", Root.transform, _mesh, _source, 0f, 1f));
                    _threads[tied++].Show(a.From + way * 0.5f, way * (1f / length), length * 0.5f, a.Width * 0.5f, 0f, Thread, ThreadLift);
                    continue;
                }
                if (shown == _lines.Count) _lines.Add(new AimView.Shape("Arc", Root.transform, _mesh, _source, Edge, Fill));
                if (a.IsSaw && length > Apart)
                {
                    if (tied == _threads.Count) _threads.Add(new AimView.Shape("Thread", Root.transform, _mesh, _source, 0f, 1f));
                    _threads[tied++].Show(a.From + way * 0.5f, way * (1f / length), length * 0.5f - Hands, BladeWidth * 0.5f, 0f, Color.Lerp(Steel, Color.white, a.Strike), ThreadLift);
                }
                Color colour = Color.Lerp(_colours.SideColour(a.Team), Lightning, a.Strike);
                colour.a = Mathf.Lerp(WaitingAlpha, StrikingAlpha, a.Strike);
                _lines[shown++].Show(a.From + way * 0.5f, way * (1f / length), length * 0.5f, a.Width * 0.5f, 0f, colour, TowersView.Lift);
            }
            for (int i = shown; i < _lines.Count; i++) _lines[i].Hide();
            for (int i = tied; i < _threads.Count; i++) _threads[i].Hide();
        }

        public void Dispose()
        {
            Object.DestroyImmediate(Root);
            foreach (AimView.Shape line in _lines) Object.DestroyImmediate(line.Material);
            foreach (AimView.Shape thread in _threads) Object.DestroyImmediate(thread.Material);
            _lines.Clear();
            _threads.Clear();
            Object.DestroyImmediate(_mesh);
        }
    }
}
