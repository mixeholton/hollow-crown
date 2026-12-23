using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The player's camera (M6): what it shows, and the keys and the pointer that move it. Its rules are
    /// <see cref="CameraRig"/>'s, tested with the sim.
    /// </summary>
    public class PlayerCameraTests : InputTestFixture
    {
        private const double Frame = 1.0 / 60;
        private static readonly Vec2 Own = new Vec2(60, 40);

        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private Keyboard _keyboard = null!;
        private Mouse _mouse = null!;
        private InputActionMap _map = null!;
        private ControlsDriver _driver = null!;
        private GameObject _object = null!;
        private RenderTexture _screen = null!;
        private Camera _camera = null!;
        private PlayerCamera _view = null!;
        private double _now;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _map = ControlBindings.CreateDefault();
            _map.Enable();
            _driver = new ControlsDriver(_map);
            _object = new GameObject("Camera");
            _camera = _object.AddComponent<Camera>();
            _screen = new RenderTexture(1920, 1080, 0);
            _camera.targetTexture = _screen; // a screen of a known size
            _view = new PlayerCamera(_camera, Content.Map);
            Assert.That(_view.Rig.Locked, Is.False, "free at first: Space held shows the own Claimant");
            _view.Rig.Locked = true;
            _now = 0;
            Set(_mouse.position, new Vector2(960, 540));
        }

        public override void TearDown()
        {
            _camera.targetTexture = null;
            Object.DestroyImmediate(_object);
            _screen.Release();
            Object.DestroyImmediate(_screen);
            _map.Disable();
            _map.Dispose();
            base.TearDown();
        }

        private void Run(int frames, bool focused = true, bool seen = true)
        {
            for (int f = 0; f < frames; f++)
            {
                _now += Frame;
                _view.Frame(_now, _driver, focused, seen ? Own : (Vec2?)null, true);
                InputSystem.Update(); // a press is one frame's
            }
        }

        private Vec2 Middle()
        {
            Assert.That(GroundPick.TryPick(_camera, new Vector2(960, 540), out Vec2 ground), Is.True);
            return ground;
        }

        [Test]
        public void Until_its_Claimant_is_drawn_the_camera_is_the_scenes()
        {
            _object.transform.position = new Vector3(1, 2, 3);
            Run(3, seen: false);
            Assert.That(_object.transform.position, Is.EqualTo(new Vector3(1, 2, 3)));
            Run(1);
            Assert.That(Vec2.Distance(Middle(), Own), Is.LessThan(0.01f));
        }

        [Test]
        public void It_shows_the_ground_a_player_acts_on()
        {
            Run(1);
            (float East, float North)[] shown = { (0, -9), (0, 15), (16, 0), (-16, 0), (11, 11), (-11, 11), (11, -8), (-11, -8) };
            foreach ((float east, float north) in shown)
            {
                Vector3 at = _camera.WorldToViewportPoint(MapSpace.ToWorld(Own + new Vec2(east, north)));
                Assert.That(at.z, Is.GreaterThan(_camera.nearClipPlane));
                Assert.That(at.x, Is.InRange(0f, 1f), $"{east} m east, {north} m north");
                Assert.That(at.y, Is.InRange(0f, 1f), $"{east} m east, {north} m north");
            }
            Vector3 north10 = _camera.WorldToViewportPoint(MapSpace.ToWorld(Own + new Vec2(0, 10)));
            Assert.That(north10.y, Is.GreaterThan(0.6f), "north is up");
            Assert.That(north10.x, Is.EqualTo(0.5f).Within(1e-3f));
        }

        [Test]
        public void Y_unlocks_it_and_the_pointer_at_the_right_edge_pans_east()
        {
            Run(1);
            Set(_mouse.position, new Vector2(1919, 540));
            Run(30);
            Assert.That(Vec2.Distance(Middle(), Own), Is.LessThan(0.01f), "locked");

            Press(_keyboard.yKey, queueEventOnly: true);
            InputSystem.Update();
            Run(60);
            Assert.That(_view.Rig.Locked, Is.False, "once a press, however long it is held");
            Vec2 panned = Middle();
            Assert.That(panned.X - Own.X, Is.InRange(0.85f * CameraRig.PanMetresPerSecond, CameraRig.PanMetresPerSecond));
            Assert.That(panned.Y, Is.EqualTo(Own.Y).Within(0.01f));

            Run(60, focused: false);
            Assert.That(Middle().X - panned.X, Is.LessThan(3f), "another window has the pointer: it only coasts out");
            Release(_keyboard.yKey);
            Press(_keyboard.yKey, queueEventOnly: true);
            InputSystem.Update();
            Run(60);
            Assert.That(_view.Rig.Locked, Is.True);
            Assert.That(Vec2.Distance(Middle(), Own), Is.LessThan(0.01f), "back");
        }

        [Test]
        public void A_big_hit_shakes_it_a_little_and_leaves_it_where_it_was()
        {
            Run(10);
            Vector3 still = _camera.transform.position;
            Quaternion down = _camera.transform.rotation;
            float most = 0f;
            for (int f = 0; f <= 12; f++)
            {
                _view.Shake = 1f - f / 12f;
                Run(1);
                float far = Vector3.Distance(_camera.transform.position, still);
                Assert.That(far, Is.LessThan(PlayerCamera.ShakeMetres * 1.42f * _view.Shake + 1e-4f));
                most = Mathf.Max(most, far);
            }
            Assert.That(most, Is.GreaterThan(0.05f));
            Assert.That(Vector3.Distance(_camera.transform.position, still), Is.LessThan(1e-4f));
            Assert.That(_camera.transform.rotation, Is.EqualTo(down));
        }

        [Test]
        public void Space_held_centres_it()
        {
            Run(1);
            _view.Rig.Locked = false;
            Set(_mouse.position, new Vector2(960, 0));
            Run(20);
            Assert.That(Middle().Y, Is.LessThan(Own.Y - 5f), "south");
            Press(_keyboard.spaceKey);
            Run(60);
            Assert.That(Vec2.Distance(Middle(), Own), Is.LessThan(0.02f));
            Release(_keyboard.spaceKey);
            Run(20);
            Assert.That(Middle().Y, Is.LessThan(Own.Y - 5f), "and let go, the edge pans again");
            Assert.That(_view.Rig.Locked, Is.False);
        }
    }
}
