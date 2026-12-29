using System;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Florian's beat on the ground round the player's own feet: a ring that closes in on another, and is there as the beat
    /// falls. As long as an ability would be in step the inner one is lit; under music it stays so. Two flat shapes, reused.
    /// </summary>
    public sealed class BeatView : IDisposable
    {
        /// <summary>How far out the ring begins and where it arrives, in metres.</summary>
        public const float Outer = 2.4f, Inner = 0.95f;
        /// <summary>Under the aim, over the circles that lie there.</summary>
        public const float Lift = 0.065f;
        private const float RingEdge = 0.07f, GoalEdge = 0.05f;

        public static readonly Color Waiting = new Color(0.86f, 0.80f, 0.65f, 0.35f), Lit = new Color(1.00f, 0.71f, 0.33f, 0.95f);

        private readonly Mesh _mesh;

        public BeatView(Transform? parent)
        {
            var source = Resources.Load<Material>(AimView.MaterialName);
            if (source == null) throw new InvalidOperationException($"no {AimView.MaterialName} in Resources: tools/unity.sh setup makes it");
            Root = new GameObject("Beat");
            if (parent != null) Root.transform.SetParent(parent, false);
            _mesh = AimView.Square("Beat square");
            Ring = new AimView.Shape("Ring", Root.transform, _mesh, source, RingEdge, 0f);
            Goal = new AimView.Shape("Goal", Root.transform, _mesh, source, GoalEdge, 0.1f);
        }

        public GameObject Root { get; }
        public AimView.Shape Ring { get; }
        public AimView.Shape Goal { get; }

        /// <param name="at">Where the player's own Claimant is drawn.</param>
        /// <param name="there">Whether it is there at all, and alive.</param>
        public void Apply(BeatPulse beat, Vec2 at, bool there)
        {
            if (beat == null) throw new ArgumentNullException(nameof(beat));
            if (!there || !beat.IsShown)
            {
                Ring.Hide();
                Goal.Hide();
                return;
            }
            var east = new Vec2(1f, 0f);
            Goal.Show(at, east, Inner, Inner, Inner, beat.IsOn ? Lit : Waiting, Lift);
            float radius = Outer + (Inner - Outer) * beat.Share;
            Color colour = beat.HasMusic ? Lit : Waiting;
            colour.a = Mathf.Lerp(0.1f, 0.9f, beat.Share); // it comes out of nowhere
            Ring.Show(at, east, radius, radius, radius, colour, Lift);
        }

        public void Dispose()
        {
            Object.DestroyImmediate(Root);
            Object.DestroyImmediate(Ring.Material);
            Object.DestroyImmediate(Goal.Material);
            Object.DestroyImmediate(_mesh);
        }
    }
}
