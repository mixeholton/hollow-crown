using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;

namespace HollowCrown.Tests
{
    /// <summary>Florian's beat on the ground.</summary>
    public class BeatViewTests
    {
        private static readonly int Colour = Shader.PropertyToID("_BaseColor");

        [Test]
        public void A_ring_closes_in_and_the_goal_is_lit_as_the_beat_falls()
        {
            var root = new GameObject("Root");
            var view = new BeatView(root.transform);
            try
            {
                var beat = new BeatPulse();
                var measure = new Measure(45, 6, 3, 0.25f, null!, null!);
                var at = new Vec2(12f, 30f);
                float Radius() => view.Ring.Object.transform.localScale.x;
                Color Goal() => view.Goal.Material.GetColor(Colour);

                view.Apply(beat, at, true);
                Assert.That((view.Ring.Shown, view.Goal.Shown), Is.EqualTo((false, false)), "nobody dances");

                beat.Update(measure, false, 90.0, 90);
                view.Apply(beat, at, true);
                Assert.That((view.Ring.Shown, view.Goal.Shown), Is.EqualTo((true, true)));
                Assert.That(Radius(), Is.EqualTo(BeatView.Outer).Within(1e-4f));
                Assert.That(Goal(), Is.EqualTo(BeatView.Lit));
                Assert.That(Vec2.Distance(MapSpace.ToSim(view.Ring.Object.transform.position), at), Is.LessThan(1e-3f));

                beat.Update(measure, false, 112.5, 113);
                view.Apply(beat, at, true);
                Assert.That(Radius(), Is.EqualTo((BeatView.Outer + BeatView.Inner) / 2f).Within(1e-4f));
                Assert.That(Goal(), Is.EqualTo(BeatView.Waiting));

                beat.Update(measure, false, 134.9, 135);
                view.Apply(beat, at, true);
                Assert.That(Radius(), Is.EqualTo(BeatView.Inner).Within(0.01f));
                Assert.That(Goal(), Is.EqualTo(BeatView.Lit));

                beat.Update(measure, true, 157.5, 158);
                view.Apply(beat, at, true);
                Assert.That(Goal(), Is.EqualTo(BeatView.Lit), "music");

                view.Apply(beat, at, false);
                Assert.That((view.Ring.Shown, view.Goal.Shown), Is.EqualTo((false, false)), "he is dead");
            }
            finally
            {
                view.Dispose();
                Object.DestroyImmediate(root);
            }
        }
    }
}
