using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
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
        private TeamFog _fog = null!;
        private MatchSession _session = null!;
        private Snapshot _snapshot = null!;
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
            MatchSession session = _session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
            _me = session.Team1[0];
            _controls = new PlayerControls(new ClaimantKits(Content, Wire), _me.Id, TeamId.Team1);
            for (int a = 0; a < Wire.ArchetypeCount; a++)
                if (Wire.Archetype(a) == _me.Archetype) _controls.Frame(a, _me.Position, true, new Vec2(20, 64), Pointed.None);
            session.Match.Step();
            Snapshot snapshot = _snapshot = new Snapshot();
            snapshot.Capture(session.World, TeamId.Team1, Wire);
            _hud = new OwnHud(Content, Wire);
            _hud.Update(snapshot, _me.Id);
            _match = new ClientMatchView(Content, Wire, TeamId.Team1);
            _match.Update(snapshot);
            _model = new MiniMap(Content.Map, new UnitLooks(Content, Wire));
            _model.Update(_match, _me.Id);
            _fog = new TeamFog(Content.Map, new UnitLooks(Content, Wire));

            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _target = new RenderTexture(Width, Height, 0);
            _settings.targetTexture = _target;
            _view = new OwnHudView(_document.rootVisualElement, _keys);
            _view.Apply(_hud);
            _shop = new ShopView(_view.Screen, _hud, _keys);
            _map = new MiniMapView(_view.Screen, Content.Map, _model, _fog);

            _eye = new GameObject("Eye");
            _lens = _eye.AddComponent<Camera>();
            _lens.targetTexture = _target;
            _camera = new PlayerCamera(_lens, Content.Map);
            _camera.Rig.Locked = true;
            _input = new HudInput(_view, _shop, _map, _camera.Rig);
            Move(_mouse.position, new Vector2(Width / 2f, Height / 2f));
            RuntimePanels.Layout();
            Frame();
            Frame();
        }

        public override void TearDown()
        {
            _map.Dispose();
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
            HudFit fit = HudFit.Of(1f, Width, _view.Panel.worldBound.width, window.width, MiniMapView.Margin);
            Assert.That((fit.Scale, fit.Aside > -40f), Is.EqualTo((1f, true)), "the panel makes way for it, a little, and need not shrink");
            _shop.Show(true);
            RuntimePanels.Layout();
            Assert.That(window.Overlaps(_shop.Window.worldBound), Is.False);
            foreach (Vec2 p in new[] { new Vec2(1f, 1f), new Vec2(110f, 64f), new Vec2(219f, 160f) })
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
        public void The_ping_keys_point_out_the_place_on_the_map_under_the_pointer()
        {
            var far = new Vec2(100f, 70f);
            PointAt(far);
            Press(_keyboard.vKey);
            bool on = Drawn();
            _driver.Apply(_controls, !on);
            InputSystem.Update();
            Frame();
            Assert.That((on, _controls.CommandCount), Is.EqualTo((true, 1)), "once a press, and not on the ground behind it too");
            Assert.That((_controls.Command(0).Type, _controls.Command(0).Slot), Is.EqualTo((CommandType.Ping, (int)PingKind.Danger)));
            Assert.That(Vec2.Distance(_controls.Command(0).Point, far), Is.LessThan(0.5f));
            Release(_keyboard.vKey);
            Vector2 panel = _view.Panel.worldBound.center;
            Move(_mouse.position, new Vector2(panel.x, Height - panel.y));
            Press(_keyboard.gKey);
            on = Drawn();
            _driver.Apply(_controls, !on);
            Assert.That((on, _controls.CommandCount), Is.EqualTo((true, 1)), "the panel is no place");
        }

        [Test]
        public void The_servants_door_aimed_opens_where_the_map_is_clicked()
        {
            int door = 0;
            while (Content.Spells[door].Id != "spell.servants_door") door++;
            _controls.Hold(1, Content.Spells[door]);
            _controls.AbilityDown(SpellCatalogue.FirstSlot + 1, false);
            var far = new Vec2(140f, 64f);
            PointAt(far);
            Press(_mouse.leftButton);
            Assert.That(Frame(), Is.True);
            Assert.That((_controls.CommandCount, _controls.Command(0).Type, _controls.Command(0).Slot), Is.EqualTo((1, CommandType.Cast, SpellCatalogue.FirstSlot + 1)));
            Assert.That(Vec2.Distance(_controls.Command(0).Point, far), Is.LessThan(0.5f));
            Frame();
            Assert.That(_camera.Rig.Focus, Is.EqualTo(_me.Position), "the click was the door's, not the camera's");
        }

        /// <summary>The match some ticks on, and its fog.</summary>
        private void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++) _session.Match.Step();
            _snapshot.Capture(_session.World, TeamId.Team1, Wire);
            _fog.Update(_snapshot);
        }

        [Test]
        public void The_fog_lies_on_every_cell_the_team_does_not_see_and_moves_with_it()
        {
            Assert.That((_map.Fog.width, _map.Fog.height), Is.EqualTo((_fog.Columns, _fog.Rows)));
            Assert.That(_map.Fog.GetPixels32(), Is.All.EqualTo(MiniMapView.FogColour), "nothing seen before the first snapshot");
            var middle = new Vec2(110.5f, 64.5f);
            int Clear()
            {
                Color32[] cells = _map.Fog.GetPixels32();
                int clear = 0;
                for (int i = 0; i < cells.Length; i++)
                {
                    bool seen = _fog.Sees(i % _fog.Columns, i / _fog.Columns);
                    if (cells[i].a != (seen ? 0 : MiniMapView.FogColour.a)) Assert.Fail($"cell {i % _fog.Columns}, {i / _fog.Columns}: seen {seen}, alpha {cells[i].a}");
                    if (seen) clear++;
                }
                return clear;
            }
            Step(3);
            Frame();
            Assert.That(Clear(), Is.GreaterThan(500), "the own half's structures see");
            Assert.That(_map.Fog.GetPixel((int)_me.Position.X, (int)_me.Position.Y).a, Is.Zero);
            Assert.That(_map.Fog.GetPixel(110, 64).a, Is.GreaterThan(0f));
            _session.World.Lanterns.Add(TeamId.Team1, middle, 7f, _session.World.Tick + 300);
            Step(3);
            Frame();
            Clear();
            Assert.That(_map.Fog.GetPixel(110, 64).a, Is.Zero);
        }

        [Test]
        public void New_fog_allocates_nothing()
        {
            Step(3);
            Frame();
            Step(3);
            Assert.That(() => { _map.Apply(_lens); }, Is.Not.AllocatingGCMemory());
            Step(3);
            for (int i = 0; i < 3; i++) _session.Match.Step();
            _snapshot.Capture(_session.World, TeamId.Team1, Wire);
            Assert.That(() => { _fog.Update(_snapshot); }, Is.Not.AllocatingGCMemory());
            var watch = new System.Diagnostics.Stopwatch();
            for (int i = 0; i < 20; i++)
            {
                for (int t = 0; t < 3; t++) _session.Match.Step();
                _snapshot.Capture(_session.World, TeamId.Team1, Wire);
                watch.Start();
                _fog.Update(_snapshot);
                _map.Apply(_lens);
                watch.Stop();
            }
            TestContext.WriteLine($"new fog, worked out and drawn: {watch.Elapsed.TotalMilliseconds / 20:0.00} ms");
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
