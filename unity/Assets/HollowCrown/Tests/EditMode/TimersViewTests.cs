using System.IO;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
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
    /// <summary>The times things come back, on the minimap and over their places; which times those are is <see cref="ReturnsClock"/>'s, tested with the sim.</summary>
    public class TimersViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private GameObject _eye = null!;
        private Camera _camera = null!;
        private InputActionMap _keys = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private MiniMapView _map = null!;
        private TimersView _view = null!;
        private MatchSession _session = null!;
        private WireContent _wire = null!;
        private ClientMatchView _match = null!;
        private ReturnsClock _clock = null!;

        [SetUp]
        public void Build()
        {
            _eye = new GameObject("Eye");
            _camera = _eye.AddComponent<Camera>();
            _camera.aspect = 16f / 9f;
            _keys = ControlBindings.CreateDefault();
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _target = new RenderTexture(1920, 1080, 0);
            _settings.targetTexture = _target;
            var panel = new OwnHudView(_document.rootVisualElement, _keys);
            new UnitBarsView(panel.Screen);
            _session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
            _wire = new WireContent(Content);
            var looks = new UnitLooks(Content, _wire);
            _match = new ClientMatchView(Content, _wire, TeamId.Team1);
            _clock = new ReturnsClock(Content);
            _map = new MiniMapView(panel.Screen, Content.Map, new MiniMap(Content.Map, looks), new TeamFog(Content.Map, looks));
            _view = new TimersView(panel.Screen, _map);
            PlayerCamera.Look(_camera, Camp("west_wolves").Position);
            RunTo(1);
            var hud = new OwnHud(Content, _wire);
            hud.Update(Take(), _session.Team1[0].Id);
            panel.Apply(hud);
            RuntimePanels.Layout();
            _view.Apply(_clock, _camera);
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
            return snapshot;
        }

        private void RunTo(float second)
        {
            while (_session.World.Tick < second * 30f)
            {
                _session.Match.Step();
                if (_session.World.Tick % 3 != 0) continue;
                Snapshot snapshot = Take();
                _match.Update(snapshot);
                _clock.Update(snapshot, _match);
            }
            _view.Apply(_clock, _camera);
        }

        private CampState Camp(string id) => _session.World.Camps.Find(c => c.Id == id);

        private int IndexOf(Vec2 place)
        {
            for (int i = 0; i < _clock.Count; i++) if (Vec2.Distance(_clock[i].Position, place) < 0.1f) return i;
            throw new AssertionException($"nothing at {place}");
        }

        private static bool On(VisualElement e) => e.style.display == DisplayStyle.Flex;
        private static Vector2 Corner(VisualElement e) => new Vector2(e.style.translate.value.x.value, e.style.translate.value.y.value);

        [Test]
        public void The_time_stands_on_the_minimap_and_over_the_place_the_camera_shows()
        {
            RunTo(10f);
            Assert.That(_view.Count, Is.EqualTo(_clock.Count));
            for (int i = 0; i < _clock.Count; i++)
            {
                ReturnMark mark = _clock[i];
                bool shows = mark.State == ReturnState.Waiting && mark.Kind != ReturnKind.Crown; // that is nearly twenty minutes away
                Assert.That(On(_view.OnMap(i)), Is.EqualTo(shows), mark.Kind.ToString());
                if (!shows) continue;
                Vector2 at = Corner(_view.OnMap(i)) + new Vector2(TimersView.MapWidth, TimersView.MapHeight) * 0.5f + _map.Map.worldBound.position;
                Assert.That(Vector2.Distance(at, _map.PlaceOf(mark.Position)), Is.LessThan(1f));
                Vector3 seen = _camera.WorldToViewportPoint(MapSpace.ToWorld(mark.Position));
                bool shown = seen.z > 0f && seen.x > 0f && seen.x < 1f && seen.y > 0f && seen.y < 1f;
                Assert.That(On(_view.Over(i)), Is.EqualTo(shown), $"{mark.Kind} at {mark.Position}");
                if (!shown) continue;
                Vector2 middle = Corner(_view.Over(i)) + new Vector2(TimersView.PlateWidth, TimersView.PlateHeight) * 0.5f;
                Assert.That(Vector2.Distance(middle, new Vector2(seen.x * 1920f, (1f - seen.y) * 1080f)), Is.LessThan(1f));
            }
            int wolves = IndexOf(Camp("west_wolves").Position), hound = IndexOf(_session.World.Camps.Find(c => c.Great == GreatMonster.Hound).Position);
            Assert.That((On(_view.Over(wolves)), _view.OnMap(wolves).text, _view.Over(wolves).text), Is.EqualTo((true, "1:20", "1:20")));
            Assert.That(_view.OnMap(hound).text, Is.EqualTo("4:50"));
            RunTo(31f);
            Assert.That(_view.OnMap(wolves).text, Is.EqualTo("59"), "under a minute, seconds alone");
        }

        [Test]
        public void It_lights_up_at_the_end_and_a_camp_that_is_there_is_a_mark()
        {
            int own = IndexOf(Camp("west_wolves").Position), theirs = IndexOf(Camp("east_wolves").Position);
            RunTo(60f);
            Color before = _view.OnMap(own).style.color.value;
            Assert.That((On(_view.Mark(own)), On(_view.Mark(theirs))), Is.EqualTo((false, false)));
            RunTo(80f);
            Assert.That(_view.OnMap(own).style.color.value, Is.Not.EqualTo(before).And.EqualTo((Color)PalaceProps.Candlelight));
            RunTo(92f);
            Assert.That((On(_view.OnMap(own)), On(_view.Over(own)), On(_view.Mark(own)), _view.Mark(own).IsOpen), Is.EqualTo((false, false, true, false)));
            Assert.That((On(_view.OnMap(theirs)), On(_view.Mark(theirs)), _view.Mark(theirs).IsOpen), Is.EqualTo((false, true, true)), "nobody has looked");
            Vector2 at = Corner(_view.Mark(own)) + Vector2.one * TimersView.MarkSide * 0.5f + _map.Map.worldBound.position;
            Assert.That(Vector2.Distance(at, _map.PlaceOf(_clock[own].Position)), Is.LessThan(1f));
            foreach (UnitId id in Camp("west_wolves").Members)
                if (_session.World.Units.TryGet(id, out Unit? wolf)) _session.World.Combat.Deal(null, wolf!, DamageType.True, 1e7f);
            RunTo(94f);
            Assert.That((On(_view.OnMap(own)), On(_view.Over(own)), On(_view.Mark(own))), Is.EqualTo((true, true, false)));
            Assert.That(_view.OnMap(own).style.color.value, Is.EqualTo(before), "a long way off again");
        }

        [Test]
        public void The_Crown_s_time_stands_there_for_the_last_two_minutes()
        {
            GameContent soon = GameContent.Load(p => File.ReadAllText(Path.Combine(ContentSource.Folder, p)).Replace("\"spawnSeconds\": 1200", "\"spawnSeconds\": 130"));
            _session = MatchFactory.Create(soon, MatchConfig.Standard(1, 3));
            _match = new ClientMatchView(soon, _wire, TeamId.Team1);
            _clock = new ReturnsClock(soon);
            RunTo(9f);
            int crown = IndexOf(_session.World.Crown!.Dais);
            Assert.That((_clock[crown].Seconds, On(_view.OnMap(crown))), Is.EqualTo((121, false)));
            RunTo(10f);
            Assert.That((On(_view.OnMap(crown)), _view.OnMap(crown).text), Is.EqualTo((true, "2:00")));
        }

        [Test]
        public void No_two_times_on_the_minimap_lie_over_one_another()
        {
            RunTo(5f);
            RuntimePanels.Layout();
            for (int i = 0; i < _view.Count; i++)
                for (int j = 0; j < i; j++)
                {
                    if (!On(_view.OnMap(i)) || !On(_view.OnMap(j))) continue;
                    Vector2 apart = Corner(_view.OnMap(i)) - Corner(_view.OnMap(j));
                    Assert.That(Mathf.Abs(apart.x) > 30f || Mathf.Abs(apart.y) > 15f, Is.True, $"{_clock[i].Kind} {i} and {_clock[j].Kind} {j}: {apart}");
                }
        }

        [Test]
        public void A_frame_allocates_nothing()
        {
            RunTo(20f);
            for (int i = 0; i < 3; i++) _view.Apply(_clock, _camera);
            Assert.That(() => _view.Apply(_clock, _camera), Is.Not.AllocatingGCMemory());
        }
    }
}
