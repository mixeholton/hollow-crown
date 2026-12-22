using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UIElements;
using Is = NUnit.Framework.Is;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The minimap on screen (M6 HUD e): where it is, the camera's view on it, and the clicks, with the Input System's
    /// test mouse and the player's own camera. What it marks is <see cref="MiniMap"/>'s, tested with the sim.
    /// </summary>
    public class MiniMapViewTests : InputTestFixture
    {
        private const int Width = 1920, Height = 1080;

        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static WireContent? _wire;
        private static WireContent Wire => _wire ??= new WireContent(Content);

        private Keyboard _keyboard = null!;
        private Mouse _mouse = null!;
        private InputActionMap _keys = null!;
        private ControlsDriver _driver = null!;
        private PlayerControls _controls = null!;
        private Unit _me = null!;
        private OwnHud _hud = null!;
        private ClientMatchView _match = null!;
        private MiniMap _model = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private OwnHudView _view = null!;
        private ShopView _shop = null!;
        private MiniMapView _map = null!;
        private GameObject _eye = null!;
        private PlayerCamera _camera = null!;
        private Camera _lens = null!;
        private HudInput _input = null!;
        private double _now;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _keys = ControlBindings.CreateDefault();
            _keys.Enable();
            _driver = new ControlsDriver(_keys);
            MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
            _me = session.Team1[0];
            _controls = new PlayerControls(new ClaimantKits(Content, Wire), _me.Id, TeamId.Team1);
            for (int a = 0; a < Wire.ArchetypeCount; a++)
                if (Wire.Archetype(a) == _me.Archetype) _controls.Frame(a, _me.Position, true, new Vec2(20, 55), Pointed.None);
            session.Match.Step();
            var snapshot = new Snapshot();
            snapshot.Capture(session.World, TeamId.Team1, Wire);
            _hud = new OwnHud(Content, Wire);
            _hud.Update(snapshot, _me.Id);
            _match = new ClientMatchView(Content, Wire, TeamId.Team1);
            _match.Update(snapshot);
            _model = new MiniMap(Content.Map, new UnitLooks(Content, Wire));
            _model.Update(_match, _me.Id);

            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _target = new RenderTexture(Width, Height, 0);
            _settings.targetTexture = _target;
            _view = new OwnHudView(_document.rootVisualElement, _keys);
            _view.Apply(_hud);
            _shop = new ShopView(_view.Screen, _hud.Shop, _keys);
            _map = new MiniMapView(_view.Screen, Content.Map, _model);

            _eye = new GameObject("Eye");
            _lens = _eye.AddComponent<Camera>();
            _lens.targetTexture = _target;
            _camera = new PlayerCamera(_lens, Content.Map);
            _input = new HudInput(_view, _shop, _map, _camera.Rig);
            Move(_mouse.position, new Vector2(Width / 2f, Height / 2f));
            RuntimePanels.Layout();
            Frame();
            Frame();
        }

        public override void TearDown()
        {
            Object.DestroyImmediate(_eye);
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            _keys.Disable();
            _keys.Dispose();
            base.TearDown();
        }

        /// <summary>One frame as the runner has it, and the input system's next: whether the pointer is on the HUD.</summary>
        private bool Frame()
        {
            bool on = Drawn();
            InputSystem.Update(); // what was pressed this frame is only held in the next
            return on;
        }

        private bool Drawn()
        {
            bool on = _input.Frame(_driver, _controls, _hud, Width, Height);
            _camera.Frame(_now += 1.0 / 60, _driver, true, _me.Position, !_me.IsDead);
            _map.Apply(_lens);
            return on;
        }

        private void PointAt(Vec2 ground)
        {
            Vector2 at = _map.PlaceOf(ground);
            Move(_mouse.position, new Vector2(at.x, Height - at.y));
        }

        [Test]
        public void It_is_in_the_corner_whole_true_to_the_map_and_clear_of_the_rest()
        {
            Rect window = _map.Window.worldBound, map = _map.Map.worldBound;
            Assert.That(window.xMax, Is.EqualTo(Width - MiniMapView.Margin).Within(0.5f));
            Assert.That(window.yMax, Is.EqualTo(Height - MiniMapView.Margin).Within(0.5f));
            Assert.That(map.width / map.height, Is.EqualTo(Content.Map.Width / Content.Map.Height).Within(0.01f));
            Assert.That(window.xMin, Is.GreaterThan(_view.Panel.worldBound.xMax + 20f));
            _shop.Show(true);
            RuntimePanels.Layout();
            Assert.That(window.Overlaps(_shop.Window.worldBound), Is.False);
            foreach (Vec2 p in new[] { new Vec2(1f, 1f), new Vec2(80f, 55f), new Vec2(159f, 100f) })
            {
                Assert.That(map.Contains(_map.PlaceOf(p)), Is.True);
                Assert.That(Vec2.Distance(_map.GroundAt(_map.PlaceOf(p)), p), Is.LessThan(0.01f));
            }
            Assert.That(_map.PlaceOf(new Vec2(10f, 100f)).y, Is.LessThan(_map.PlaceOf(new Vec2(10f, 10f)).y), "north is up");
        }

        [Test]
        public void The_outline_is_the_ground_the_camera_shows()
        {
            Assert.That(_map.HasEye, Is.True);
            var corners = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            for (int i = 0; i < 4; i++)
            {
                Vector3 seen = _lens.WorldToViewportPoint(MapSpace.ToWorld(_map.Corner(i)));
                Assert.That(Vector2.Distance(seen, corners[i]), Is.LessThan(1e-3f), $"corner {i}");
            }
            Assert.That(_map.Corner(1).Y - _map.Corner(0).Y, Is.InRange(20f, 30f), "about 24 m of ground, bottom to top");
        }

        [Test]
        public void A_left_press_looks_there_follows_the_pointer_and_lets_go()
        {
            var far = new Vec2(120f, 30f);
            PointAt(far);
            Assert.That(Frame(), Is.True, "no order on the ground behind it");
            Assert.That(_camera.Rig.Focus, Is.EqualTo(_me.Position), "pointing is not looking");
            Press(_mouse.leftButton);
            Frame();
            Assert.That(Vec2.Distance(_camera.Rig.Focus, far), Is.LessThan(0.5f));
            PointAt(new Vec2(60f, 80f));
            Frame();
            Assert.That(Vec2.Distance(_camera.Rig.Focus, new Vec2(60f, 80f)), Is.LessThan(0.5f), "dragged");
            Move(_mouse.position, new Vector2(Width / 2f, Height / 2f));
            Assert.That(Frame(), Is.False);
            Assert.That(_camera.Rig.Focus.X, Is.Zero.Within(0.01f), "off it, the nearest place on it");
            Release(_mouse.leftButton);
            Frame();
            Assert.That(_camera.Rig.Focus, Is.EqualTo(_me.Position), "locked: back to the own Claimant");
            _camera.Rig.Locked = false;
            PointAt(far);
            Press(_mouse.leftButton);
            Frame();
            Release(_mouse.leftButton);
            for (int f = 0; f < 10; f++) Frame();
            Assert.That(Vec2.Distance(_camera.Rig.Focus, far), Is.LessThan(0.5f), "free: it stays");
            Assert.That(_controls.CommandCount, Is.Zero);
        }

        [Test]
        public void A_press_that_began_elsewhere_does_not_look()
        {
            Press(_mouse.leftButton);
            Frame();
            PointAt(new Vec2(120f, 30f));
            Frame();
            Assert.That(_camera.Rig.Focus, Is.EqualTo(_me.Position));
        }

        [Test]
        public void A_right_click_walks_there_and_an_aimed_attack_move_goes_there()
        {
            var far = new Vec2(100f, 70f);
            PointAt(far);
            Press(_mouse.rightButton);
            Assert.That(Frame(), Is.True);
            Frame();
            Assert.That(_controls.CommandCount, Is.EqualTo(1), "once a press");
            Assert.That(_controls.Command(0).Type, Is.EqualTo(CommandType.Move));
            Assert.That(Vec2.Distance(_controls.Command(0).Point, far), Is.LessThan(0.5f));
            Assert.That(_camera.Rig.Focus, Is.EqualTo(_me.Position), "the camera stays");
            Release(_mouse.rightButton);
            _controls.ClearCommands();
            _controls.AttackMoveKey();
            Press(_mouse.leftButton);
            Frame();
            Assert.That((_controls.CommandCount, _controls.Command(0).Type), Is.EqualTo((1, CommandType.AttackMove)));
            Assert.That(Vec2.Distance(_controls.Command(0).Point, far), Is.LessThan(0.5f));
            Frame();
            Assert.That(_camera.Rig.Focus, Is.EqualTo(_me.Position), "that click was the order's, held or not");
        }

        [Test]
        public void A_frame_allocates_nothing()
        {
            PointAt(new Vec2(120f, 30f));
            Press(_mouse.leftButton);
            Frame();
            Frame();
            Assert.That(() => { Drawn(); }, Is.Not.AllocatingGCMemory());
        }
    }
}
