using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>What is drawn on the ground for an aim (M7): each shape where the picture says, as large, in the colour of what a click would do.</summary>
    public class AimViewTests
    {
        private GameObject _root = null!;
        private AimView _view = null!;

        [SetUp]
        public void Build()
        {
            _root = new GameObject("Root");
            _view = new AimView(_root.transform);
        }

        [TearDown]
        public void Free()
        {
            _view.Dispose();
            Object.DestroyImmediate(_root);
        }

        private (bool Reach, bool Circle, bool Bar) Shown => (_view.Reach.Shown, _view.Circle.Shown, _view.Bar.Shown);

        /// <summary>Where a corner of the square ends up: x along the shape's length, z along its width, -1 to 1.</summary>
        private static Vec2 Corner(AimView.Shape shape, float x, float z) => MapSpace.ToSim(shape.Object.transform.TransformPoint(x, 0f, z));

        private static void Near(Vec2 actual, Vec2 expected) => Assert.That(Vec2.Distance(actual, expected), Is.LessThan(1e-3f), $"{actual}, not {expected}");

        [Test]
        public void Nothing_shows_until_something_is_aimed()
        {
            Assert.That(Shown, Is.EqualTo((false, false, false)));
            _view.Apply(new AimPicture { State = AimState.Ready, Reach = 5f, Radius = 2f, BarTo = new Vec2(3f, 0f), BarWidth = 1f });
            Assert.That(Shown, Is.EqualTo((true, true, true)));
            _view.Apply(default);
            Assert.That(Shown, Is.EqualTo((false, false, false)));
        }

        [Test]
        public void The_reach_and_the_circle_are_as_large_as_told_where_told()
        {
            _view.Apply(new AimPicture { State = AimState.TooFar, From = new Vec2(10f, 20f), Reach = 7f, Centre = new Vec2(18f, 21f), Radius = 3.5f });
            Assert.That(Shown, Is.EqualTo((true, true, false)));
            Near(Corner(_view.Reach, 1f, 0f), new Vec2(17f, 20f));
            Near(Corner(_view.Reach, 0f, 1f), new Vec2(10f, 27f));
            Near(Corner(_view.Circle, -1f, 0f), new Vec2(14.5f, 21f));
            Near(Corner(_view.Circle, 0f, -1f), new Vec2(18f, 17.5f));
            Assert.That(_view.Circle.Object.transform.position.y, Is.EqualTo(AimView.Lift).Within(1e-6f));
            Assert.That(_view.Circle.Material.GetVector("_Half"), Is.EqualTo(new Vector4(3.5f, 3.5f)));
            Assert.That(_view.Circle.Material.GetFloat("_Round"), Is.EqualTo(3.5f));
            Assert.That(_view.Circle.Material.GetColor("_BaseColor"), Is.EqualTo(AimView.TooFarColour));
            Assert.That(_view.Reach.Material.GetColor("_BaseColor"), Is.EqualTo(AimView.ReadyColour), "how far it reaches is true all the same");
        }

        [Test]
        public void A_bar_runs_from_one_point_to_the_other_and_round_ends_go_past_them()
        {
            Vec2 from = new Vec2(10f, 20f), to = new Vec2(16f, 28f), way = new Vec2(0.6f, 0.8f), side = new Vec2(-0.8f, 0.6f);
            var picture = new AimPicture { State = AimState.Ready, BarFrom = from, BarTo = to, BarWidth = 2f };
            _view.Apply(picture);
            Near(Corner(_view.Bar, 1f, 1f), to + side);
            Near(Corner(_view.Bar, -1f, -1f), from - side);
            Assert.That(_view.Bar.Material.GetFloat("_Round"), Is.Zero);

            picture.BarRound = true;
            _view.Apply(picture);
            Near(Corner(_view.Bar, 1f, 0f), to + way);
            Near(Corner(_view.Bar, -1f, 0f), from - way);
            Assert.That(_view.Bar.Material.GetFloat("_Round"), Is.EqualTo(1f));
            Assert.That(_view.Bar.Material.GetVector("_Half"), Is.EqualTo(new Vector4(6f, 1f)));

            picture.BarTo = from; // a dash on the spot: no way to draw
            _view.Apply(picture);
            Assert.That(_view.Bar.Shown, Is.False);
        }

        [Test]
        public void What_cannot_go_off_is_grey()
        {
            _view.Apply(new AimPicture { State = AimState.NotNow, Reach = 7f, Radius = 3f });
            Assert.That(_view.Reach.Material.GetColor("_BaseColor"), Is.EqualTo(AimView.NotNowColour));
            Assert.That(_view.Circle.Material.GetColor("_BaseColor"), Is.EqualTo(AimView.NotNowColour));
            _view.Apply(new AimPicture { State = AimState.NoTarget, Reach = 7f });
            Assert.That(Shown, Is.EqualTo((true, false, false)));
            Assert.That(_view.Reach.Material.GetColor("_BaseColor"), Is.EqualTo(AimView.ReadyColour));
        }

        [Test]
        public void The_shader_works_and_the_shapes_are_never_clicked_on_nor_cast_shadows()
        {
            foreach (AimView.Shape shape in new[] { _view.Reach, _view.Circle, _view.Bar })
            {
                Assert.That(shape.Material.shader.name, Is.EqualTo("HollowCrown/Aim"));
                Assert.That(shape.Material.shader.isSupported, Is.True);
                Assert.That(shape.Object.GetComponent<Collider>(), Is.Null);
                Assert.That(shape.Object.GetComponent<Renderer>().shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
            }
        }

        [Test]
        public void Aiming_allocates_nothing()
        {
            var picture = new AimPicture { State = AimState.Ready, Reach = 5f, Radius = 2f, BarTo = new Vec2(3f, 0f), BarWidth = 1f };
            void Frames()
            {
                for (int i = 0; i < 100; i++)
                {
                    picture.Centre = new Vec2(i, 1f);
                    _view.Apply(picture);
                }
            }
            Frames();
            Assert.That(Frames, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not));
        }
    }
}
