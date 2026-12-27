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
    /// <summary>What the team points out, over the ground, at the screen's edge and on the minimap.</summary>
    public class PingsViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private static readonly Vec2 Looks = new Vec2(110f, 64f);

        private GameObject _eye = null!;
        private Camera _camera = null!;
        private InputActionMap _keys = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private MiniMapView _map = null!;
        private PingsView _view = null!;
        private MatchSession _session = null!;
        private WireContent _wire = null!;
        private ScoreHud _score = null!;
        private readonly PingsHud _pings = new PingsHud();

        [SetUp]
        public void Build()
        {
            _eye = new GameObject("Eye");
            _camera = _eye.AddComponent<Camera>();
            _camera.aspect = 16f / 9f;
            PlayerCamera.Look(_camera, Looks);
            _keys = ControlBindings.CreateDefault();
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _target = new RenderTexture(1920, 1080, 0);
            _settings.targetTexture = _target;
            var panel = new OwnHudView(_document.rootVisualElement, _keys);
            new UnitBarsView(panel.Screen);
            _session = MatchFactory.Create(Content, MatchConfig.Standard(5, 3));
            _wire = new WireContent(Content);
            _score = new ScoreHud(Content, _wire);
            var looks = new UnitLooks(Content, _wire);
            _map = new MiniMapView(panel.Screen, Content.Map, new MiniMap(Content.Map, looks), new TeamFog(Content.Map, looks));
            _view = new PingsView(panel.Screen, _map);
            _session.Match.Step();
            Snapshot first = Take();
            var hud = new OwnHud(Content, _wire);
            hud.Update(first, _session.Team1[0].Id);
            panel.Apply(hud);
            RuntimePanels.Layout();
        }

        [TearDown]
        public void Free()
        {
            _map.Dispose();
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            _keys.Dispose();
            Object.DestroyImmediate(_eye);
        }

        private Snapshot Take()
        {
            var snapshot = new Snapshot();
            snapshot.Capture(_session.World, TeamId.Team1, _wire);
            _score.Update(snapshot, _session.Team1[0].Id);
            _pings.Update(snapshot, _score);
            return snapshot;
        }

        private void Ping(int seat, Vec2 at, PingKind kind) => _session.World.Commands.Enqueue(Command.Ping(_session.Team1[seat].Id, at, kind));

        private void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++) _session.Match.Step();
            Take();
            _view.Apply(_pings, _camera);
        }

        private static bool On(VisualElement e) => e.style.display == DisplayStyle.Flex;
        private static Vector2 Corner(VisualElement e) => new Vector2(e.style.translate.value.x.value, e.style.translate.value.y.value);
        private Vector2 Middle(int index) => Corner(_view.Over(index)) + new Vector2(PingsView.Side, PingsView.Side) * 0.5f;

        [Test]
        public void A_sign_stands_on_the_place_and_on_the_map_with_who_and_what()
        {
            Run(1);
            Assert.That((_view.Count, On(_view.Over(0)), On(_view.OnMap(0)), On(_view.Words(0))), Is.EqualTo((0, false, false, false)));
            Vec2 here = Looks + new Vec2(4f, 2f);
            Ping(1, here, PingKind.Here);
            Ping(0, Looks - new Vec2(5f, 1f), PingKind.Danger);
            Run(1);
            Assert.That((_view.Count, On(_view.Over(0)), On(_view.OnMap(1)), On(_view.Words(1)), On(_view.Over(2))), Is.EqualTo((2, true, true, true, false)));
            Assert.That((_view.Words(0).text, _view.Over(0).Kind, _view.OnMap(0).Kind), Is.EqualTo(("Brakka: danger", PingKind.Danger, PingKind.Danger)));
            Assert.That((_view.Words(1).text, _view.Over(1).Kind, _view.OnMap(1).Kind), Is.EqualTo((_pings[1].Name + ": come here", PingKind.Here, PingKind.Here)));
            Assert.That(_pings[1].Name, Is.Not.Empty);
            Vector3 seen = _camera.WorldToViewportPoint(MapSpace.ToWorld(here));
            Assert.That(Vector2.Distance(Middle(1), new Vector2(seen.x * 1920f, (1f - seen.y) * 1080f)), Is.LessThan(1f));
            Assert.That(_view.IsInSight(1), Is.True);
            Vector2 onMap = Corner(_view.OnMap(1)) + new Vector2(PingsView.MapSide, PingsView.MapSide) * 0.5f + _map.Map.worldBound.position;
            Assert.That(Vector2.Distance(onMap, _map.PlaceOf(here)), Is.LessThan(1f));
        }

        [Test]
        public void It_beats_then_stands_still_and_fades_at_the_end()
        {
            Ping(0, Looks, PingKind.Here);
            Run(2);
            Assert.That((_view.Over(0).style.scale.value.value.x, _view.Over(0).style.opacity.value), Is.EqualTo((1.5f, 1f)).Using<(float, float)>((a, b) => Mathf.Abs(a.Item1 - b.Item1) < 0.1f && a.Item2 == b.Item2 ? 0 : 1));
            Run(45);
            Assert.That((_view.Over(0).style.scale.value.value.x, _view.Over(0).style.opacity.value), Is.EqualTo((1f, 1f)));
            Run(Snapshot.PingTicks - 47 - 6);
            Assert.That(_view.Over(0).style.opacity.value, Is.InRange(0.1f, 0.6f));
            Run(8);
            Assert.That((_view.Count, On(_view.Over(0)), On(_view.OnMap(0)), On(_view.Words(0))), Is.EqualTo((0, false, false, false)));
        }

        [Test]
        public void Out_of_the_picture_it_stays_at_the_edge_on_the_way_there()
        {
            Vector2 middle = new Vector2(960f, (PingsView.EdgeTop + 1080f - PingsView.EdgeBottom) * 0.5f);
            foreach (Vec2 way in new[] { new Vec2(90f, 0f), new Vec2(-90f, 0f), new Vec2(0f, 60f), new Vec2(0f, -20f), new Vec2(0f, -60f), new Vec2(80f, -55f), new Vec2(-80f, 55f) })
            {
                Ping(0, Looks + way, PingKind.Danger);
                Run(1);
                Vector2 at = Middle(0);
                Assert.That(_view.IsInSight(0), Is.False, $"{way}");
                Assert.That((at.x, at.y), Is.EqualTo((Mathf.Clamp(at.x, PingsView.EdgeSide - 1f, 1921f - PingsView.EdgeSide), Mathf.Clamp(at.y, PingsView.EdgeTop - 1f, 1081f - PingsView.EdgeBottom))), $"{way}");
                if (Mathf.Abs(way.X) > 1f) Assert.That(Mathf.Sign(at.x - middle.x), Is.EqualTo(Mathf.Sign(way.X)), $"{way}");
                else Assert.That(Mathf.Sign(middle.y - at.y), Is.EqualTo(Mathf.Sign(way.Y)), $"{way}");
                Run(TicksBetween);
            }
        }

        /// <summary>So that the next one is not one too many.</summary>
        private const int TicksBetween = 80;

        [Test]
        public void Showing_them_allocates_nothing()
        {
            for (int i = 0; i < 5; i++) Ping(i, Looks + new Vec2(i, 40f * i), (PingKind)(i % 2));
            Run(1);
            Assert.That(_view.Count, Is.EqualTo(5));
            Assert.That(() => { _view.Apply(_pings, _camera); }, Is.Not.AllocatingGCMemory());
        }
    }
}
