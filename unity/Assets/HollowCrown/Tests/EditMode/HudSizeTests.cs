using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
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
    /// <summary>The HUD at the sizes the player can set, on narrow and wide screens. How large it may be is <see cref="HudFit"/>'s, tested with the sim.</summary>
    public class HudSizeTests : InputTestFixture
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static WireContent? _wire;
        private static WireContent Wire => _wire ??= new WireContent(Content);

        private int _width, _height;
        private Mouse _mouse = null!;
        private InputActionMap _keys = null!;
        private MatchSession _session = null!;
        private OwnHud _hud = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private OwnHudView _view = null!;
        private ShopView _shop = null!;
        private MiniMapView _map = null!;
        private ScoreView _score = null!;
        private EventsView _events = null!;
        private HudSize _size = null!;

        /// <summary>A panel of that size with a match's first moments on it, one fallen, and something announced.</summary>
        private void Begin(int width, int height)
        {
            (_width, _height) = (width, height);
            _mouse = InputSystem.AddDevice<Mouse>();
            _keys = ControlBindings.CreateDefault();
            _keys.Enable();
            _session = MatchFactory.Create(Content, MatchConfig.Standard(5, 3));
            Unit me = _session.Team1[0];
            _session.Match.Step();
            _session.World.Combat.Deal(me, _session.Team2[0], DamageType.True, 1e6f);
            _session.Match.Step();
            var snapshot = new Snapshot();
            snapshot.Capture(_session.World, TeamId.Team1, Wire);
            _hud = new OwnHud(Content, Wire);
            _hud.Update(snapshot, me.Id);
            var known = new ClientMatchView(Content, Wire, TeamId.Team1);
            known.Update(snapshot);
            var looks = new UnitLooks(Content, Wire);
            var model = new MiniMap(Content.Map, looks);
            model.Update(known, me.Id);
            var score = new ScoreHud(Content, Wire);
            score.Update(snapshot, me.Id);
            var events = new EventsHud(Content, Wire);
            events.Update(known);

            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _target = new RenderTexture(width, height, 0);
            _settings.targetTexture = _target;
            _view = new OwnHudView(_document.rootVisualElement, _keys);
            _view.Apply(_hud);
            _shop = new ShopView(_view.Screen, _hud, _keys);
            _map = new MiniMapView(_view.Screen, Content.Map, model, new TeamFog(Content.Map, looks));
            _score = new ScoreView(_view.Screen);
            _score.Apply(score);
            _events = new EventsView(_view.Screen);
            _events.Apply(events);
            _events.Title.text = "The Gaoler of Lashes is awake";
            _events.Detail.text = "A line of words long enough to take all the width that an announcement is ever given up there, and then some more";
            _events.Said.style.display = DisplayStyle.Flex;
            _size = new HudSize(_view, _map, _score, _events);
        }

        public override void TearDown()
        {
            _map.Dispose();
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            _keys.Disable();
            _keys.Dispose();
            base.TearDown();
        }

        /// <summary>Two frames: the first finds how wide everything is.</summary>
        private void Draw(float wanted, bool crowded = false)
        {
            for (int i = 0; i < 2; i++)
            {
                _size.Apply(wanted, crowded);
                RuntimePanels.Layout();
            }
        }

        private static bool Within(Rect whole, Rect part) => part.xMin >= whole.xMin - 0.5f && part.xMax <= whole.xMax + 0.5f && part.yMin >= whole.yMin - 0.5f && part.yMax <= whole.yMax + 0.5f;

        [TestCase(1920, 1080, 0.8f, 0.8f)]
        [TestCase(1920, 1080, 1f, 1f)]
        [TestCase(1920, 1080, 1.2f, 1.2f)]
        [TestCase(1280, 720, 1.2f, 1.2f)]
        [TestCase(2560, 1080, 1.2f, 1.2f)]
        [TestCase(1440, 1080, 0.8f, 0.8f)]
        [TestCase(1440, 1080, 1f, 0.91f)]
        [TestCase(1440, 1080, 1.2f, 0.91f)]
        public void Every_part_grows_from_its_own_edge_and_none_lies_on_another(int width, int height, float wanted, float scale)
        {
            Begin(width, height);
            RuntimePanels.Layout();
            float panelBefore = _view.Panel.worldBound.width, mapBefore = _map.Window.worldBound.width;
            Draw(wanted);
            Rect whole = _view.Screen.worldBound, panel = _view.Panel.worldBound, map = _map.Window.worldBound;
            Assert.That(_size.Fit.Scale, Is.EqualTo(scale).Within(0.01f));
            Assert.That((panel.width / panelBefore, map.width / mapBefore), Is.EqualTo((_size.Fit.Scale, _size.Fit.Scale)).Using<(float, float)>((a, b) => Mathf.Abs(a.Item1 - b.Item1) + Mathf.Abs(a.Item2 - b.Item2) < 0.01f ? 0 : 1));
            Assert.That(panel.yMax, Is.EqualTo(whole.yMax).Within(1f), "at the foot");
            Assert.That(whole.xMax - map.xMax, Is.EqualTo(MiniMapView.Margin).Within(1f));
            Assert.That(whole.yMax - map.yMax, Is.EqualTo(MiniMapView.Margin).Within(1f));
            Assert.That(map.xMin - panel.xMax, Is.GreaterThan(10f), "beside one another");
            Assert.That(panel.xMin, Is.GreaterThan(whole.xMin + 10f));
            if (_size.Fit.Aside == 0f) Assert.That(panel.center.x, Is.EqualTo(whole.center.x).Within(1f));

            Rect clock = _view.Clock.worldBound, own = _score.OwnTally.worldBound, enemy = _score.EnemyTally.worldBound, strip = _events.Strip.worldBound, said = _events.Said.worldBound;
            Rect feed = _score.Feed(0).Root.worldBound;
            foreach (Rect part in new[] { clock, strip, said }) Assert.That(part.center.x, Is.EqualTo(whole.center.x).Within(1f));
            Assert.That(whole.center.x - own.center.x, Is.EqualTo(enemy.center.x - whole.center.x).Within(1f));
            foreach (Rect part in new[] { panel, map, clock, own, enemy, strip, said, feed }) Assert.That(part.width > 0f && Within(whole, part), Is.True, $"{part} in {whole}");
            Assert.That((own.xMax <= clock.xMin, enemy.xMin >= clock.xMax), Is.EqualTo((true, true)), "the tallies beside the clock");
            Assert.That((clock.yMin, own.yMin, enemy.yMin), Is.EqualTo((whole.yMin, whole.yMin, whole.yMin)));
            Assert.That((strip.yMin >= clock.yMax, said.yMin >= strip.yMax, said.xMax < feed.xMin), Is.EqualTo((true, true, true)), $"{clock}, {strip}, {said}, {feed}");
            Assert.That(whole.xMax - feed.xMax, Is.EqualTo(12f).Within(1f));
        }

        [TestCase(1920, 1080, 1.2f)]
        [TestCase(1920, 1080, 0.8f)]
        [TestCase(1440, 1080, 1f)]
        public void What_is_clicked_is_what_one_sees_and_its_words_stay_over_the_panel(int width, int height, float wanted)
        {
            Begin(width, height);
            Draw(wanted);
            var input = new HudInput(_view, _shop, _map);
            var driver = new ControlsDriver(_keys);
            bool On(Vector2 place)
            {
                Rect whole = _view.Screen.worldBound;
                Move(_mouse.position, new Vector2((place.x - whole.x) / whole.width * _width, (1f - (place.y - whole.y) / whole.height) * _height));
                return input.Frame(driver, null, _hud, _width, _height);
            }
            Rect panel = _view.Panel.worldBound, map = _map.Window.worldBound;
            Assert.That((On(panel.min + new Vector2(4f, 4f)), On(panel.min - new Vector2(4f, -4f)), On(new Vector2(panel.xMax - 20f, panel.yMin - 4f))), Is.EqualTo((true, false, false)));
            Assert.That((On(map.min + new Vector2(4f, 4f)), On(map.min - new Vector2(4f, 4f))), Is.EqualTo((true, false)));
            foreach (Vec2 p in new[] { new Vec2(18f, 64f), new Vec2(110f, 64f), new Vec2(202f, 64f) })
                Assert.That(Vec2.Distance(_map.GroundAt(_map.PlaceOf(p)), p), Is.LessThan(0.01f));
            Assert.That(_view.LevelAt(_view.Ability(0).Level.worldBound.center), Is.Zero);

            foreach (VisualElement over in new VisualElement[] { _view.Stats.Root, _view.LevelRing, _view.Ability(0).Root, _view.Ability(7).Root })
            {
                On(over.worldBound.center);
                RuntimePanels.Layout();
                Rect hint = _view.Hint.Root.worldBound, at = over.worldBound;
                Assert.That(_view.Hint.Shown, Is.True);
                Assert.That(hint.width, Is.EqualTo(HintView.Width * _size.Fit.Scale).Within(1f));
                Assert.That((hint.xMin >= panel.xMin, hint.xMax <= panel.xMax, hint.yMax < panel.yMin, hint.yMin > 0f), Is.EqualTo((true, true, true, true)), $"{hint} over {panel}");
                Assert.That(hint.xMin <= at.center.x && hint.xMax >= at.center.x, Is.True, "over what it speaks of");
            }
        }

        [Test]
        public void The_shop_has_its_room_and_a_frame_costs_nothing()
        {
            Begin(1920, 1080);
            _shop.Show(true);
            _shop.Apply(_hud);
            Draw(1.2f, crowded: true);
            Assert.That((_size.Fit.Scale, _map.Window.worldBound.Overlaps(_shop.Window.worldBound), _view.Panel.worldBound.Overlaps(_shop.Window.worldBound)), Is.EqualTo((1f, false, false)));
            Draw(0.9f, crowded: true);
            Assert.That(_size.Fit.Scale, Is.EqualTo(0.9f), "smaller stays smaller");
            Draw(1.1f);
            Assert.That(_size.Fit.Scale, Is.EqualTo(1.1f));
            Assert.That(() => _size.Apply(1.1f, false), Is.Not.AllocatingGCMemory());
        }
    }
}
