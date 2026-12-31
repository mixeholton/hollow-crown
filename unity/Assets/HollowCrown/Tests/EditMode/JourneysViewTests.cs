using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>"Better way to other player can see u are teleporting": a ring and a light at each end, and a ring on the small map where one comes out.</summary>
    public class JourneysViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private GreyboxMaterials _materials = null!, _seen = null!;
        private GameObject _root = null!;
        private InputActionMap _keys = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private MiniMapView _map = null!;
        private JourneysView _view = null!;
        private MatchSession _session = null!;
        private WireContent _wire = null!;
        private JourneyScene _scene = null!;
        private readonly SnapshotInterpolator _now = new SnapshotInterpolator();
        private SnapshotHistory _history = null!;

        [SetUp]
        public void Build()
        {
            _materials = GreyboxMaterials.CreateDefault();
            _seen = _materials.SeenBy(TeamId.Team2);
            _root = new GameObject("Root");
            _wire = new WireContent(Content);
            var looks = new UnitLooks(Content, _wire);
            _keys = ControlBindings.CreateDefault();
            _document = OwnHudView.CreateDocument(null);
            _document.panelSettings = _settings = Object.Instantiate(_document.panelSettings);
            _settings.targetTexture = _target = new RenderTexture(1920, 1080, 0);
            var panel = new OwnHudView(_document.rootVisualElement, _keys);
            _map = new MiniMapView(panel.Screen, Content.Map, new MiniMap(Content.Map, looks), new TeamFog(Content.Map, looks));
            _view = new JourneysView(_root.transform, _seen, _map);
            _session = MatchFactory.Create(Content, new MatchConfig { Team1 = new[] { "claimant.vesper" }, Team2 = new[] { "claimant.brakka" }, Seed = 7 });
            _scene = new JourneyScene(Content);
            _history = new SnapshotHistory();
            _session.Match.Step();
            var hud = new OwnHud(Content, _wire);
            hud.Update(_history.Capture(_session.World, TeamId.Team2, _wire), Me.Id);
            panel.Apply(hud);
            RuntimePanels.Layout();
        }

        [TearDown]
        public void Free()
        {
            _view.Dispose();
            _map.Dispose();
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            _keys.Dispose();
            Object.DestroyImmediate(_root);
            foreach (Material? m in _materials.All)
                if (m != null) Object.DestroyImmediate(m);
        }

        private Unit Me => _session.Team2[0];
        private Unit Foe => _session.Team1[0];

        private void Play(int ticks)
        {
            for (int t = 0; t < ticks; t++)
            {
                _session.Match.Step();
                _history.Capture(_session.World, TeamId.Team2, _wire);
            }
            Assert.That(_now.Update(_history, (uint)_session.World.Tick, _session.World.Tick), Is.True);
            _history.TryGet((uint)_session.World.Tick, out Snapshot newest);
            _scene.Update(_now, newest, Me.Id);
            _view.Apply(_scene);
        }

        [Test]
        public void An_enemys_recall_stands_in_his_colour_fills_up_and_shoots_up_as_he_goes()
        {
            var road = new Vec2(104f, 64f);
            Foe.Position = road;
            Me.Position = road + new Vec2(6f, 0f);
            Play(8);
            Assert.That((_view.Count, _view.Made), Is.EqualTo((0, 0)));
            _session.World.Commands.Enqueue(Command.Recall(Foe.Id));
            Play(61);
            Assert.That((_view.Count, _view.OnMap), Is.EqualTo((1, 0)), "nobody knows where to");
            JourneysView.Spot spot = _view.SpotAt(0);
            Assert.That(Vector3.Distance(spot.Object.transform.position, MapSpace.ToWorld(road, JourneysView.Lift)), Is.LessThan(0.03f));
            Assert.That(spot.Material.GetColor("_BaseColor"), Is.EqualTo(_seen.SideColour(TeamId.Team1)));
            Assert.That(spot.Material.GetFloat("_Share"), Is.EqualTo(0.25f).Within(0.01f));
            Assert.That((spot.Material.GetFloat("_Burst"), spot.Material.GetFloat("_Coming")), Is.EqualTo((-1f, 0f)));
            float height = spot.Object.transform.localScale.y;
            Play(120);
            Assert.That(spot.Material.GetFloat("_Share"), Is.EqualTo(0.75f).Within(0.01f));
            Assert.That(spot.Object.transform.localScale.y, Is.GreaterThan(height + 1f));
            Play(59 + 6);
            Assert.That(spot.Material.GetFloat("_Burst"), Is.InRange(0.15f, 0.4f));
            Assert.That(spot.Object.transform.localScale.y, Is.GreaterThan(JourneysView.High + 0.5f));
            Play(40);
            Assert.That((_view.Count, _view.Made, spot.Shown), Is.EqualTo((0, 1, false)));
        }

        [Test]
        public void Where_one_comes_out_there_is_a_ring_on_the_small_map_that_draws_in()
        {
            Passage way = Content.Map.Passages.First(p => p.Team == TeamId.Team2);
            Me.Position = way.Door;
            Play(5);
            Assert.That((_view.Count, _view.OnMap), Is.EqualTo((2, 1)));
            Assert.That(_view.SpotAt(1).Material.GetFloat("_Coming"), Is.EqualTo(1f));
            Assert.That(Vector3.Distance(_view.SpotAt(1).Object.transform.position, MapSpace.ToWorld(way.Exit, JourneysView.Lift)), Is.LessThan(0.03f));
            VisualElement ring = _view.RingAt(0);
            Assert.That(ring.parent, Is.SameAs(_map.Map));
            Assert.That(ring.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Translate at = ring.style.translate.value;
            Vector2 place = _map.At(way.Exit);
            Assert.That(place.x, Is.GreaterThan(20f), "it is laid out");
            Assert.That(at.x.value + JourneysView.MapSide / 2f, Is.EqualTo(place.x).Within(0.5f));
            Assert.That(at.y.value + JourneysView.MapSide / 2f, Is.EqualTo(place.y).Within(0.5f));
            float size = ring.style.scale.value.value.x;
            Play(30);
            Assert.That(ring.style.scale.value.value.x, Is.InRange(1f, size - 0.4f));
            Play(20);
            Assert.That((_view.OnMap, ring.style.display.value), Is.EqualTo((0, DisplayStyle.None)));
            _view.Dispose();
            Assert.That(ring.parent, Is.Null);
            _view = new JourneysView(_root.transform, _seen);
        }
    }
}
