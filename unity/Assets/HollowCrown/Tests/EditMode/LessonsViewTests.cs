using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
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
    /// The tutorial's panel (M10), clicked with the Input System's test mouse. What counts as done, and that somebody who
    /// does as it says comes to the end, is tested with the client.
    /// </summary>
    public class LessonsViewTests : InputTestFixture
    {
        private const int Width = 1920, Height = 1080;

        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static WireContent? _wire;
        private static WireContent Wire => _wire ??= new WireContent(Content);

        private Mouse _mouse = null!;
        private Keyboard _keyboard = null!;
        private InputActionMap _keys = null!;
        private ControlsDriver _driver = null!;
        private PlayerControls _controls = null!;
        private MatchSession _session = null!;
        private Unit _me = null!;
        private readonly Snapshot _snapshot = new Snapshot();
        private OwnHud _hud = null!;
        private PracticeHud _practice = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private OwnHudView _view = null!;
        private ShopView _shop = null!;
        private PracticeView _beside = null!;
        private ScoreView _score = null!;
        private LessonsView _panel = null!;
        private Lessons? _lessons;
        private HudInput _input = null!;

        public override void Setup()
        {
            base.Setup();
            _mouse = InputSystem.AddDevice<Mouse>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _keys = ControlBindings.CreateDefault();
            _keys.Enable();
            _driver = new ControlsDriver(_keys);
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _settings.targetTexture = _target = new RenderTexture(Width, Height, 0);
            Begin(PracticeGround.Create(Content, MatchConfig.Standard(3, 3)));
        }

        private void Begin(MatchSession session)
        {
            _session = session;
            _me = session.Team1[0];
            _controls = new PlayerControls(new ClaimantKits(Content, Wire), _me.Id, TeamId.Team1);
            for (int a = 0; a < Wire.ArchetypeCount; a++)
                if (Wire.Archetype(a) == _me.Archetype) _controls.Frame(a, _me.Position, true, _me.Position, Pointed.None);
            _hud = new OwnHud(Content, Wire);
            _practice = new PracticeHud();
            _document.rootVisualElement.Clear();
            _view = new OwnHudView(_document.rootVisualElement, _keys);
            _shop = new ShopView(_view.Screen, _hud, _keys);
            _beside = new PracticeView(_view.Screen, _keys);
            _score = new ScoreView(_view.Screen);
            _panel = new LessonsView(_view.Screen, _keys, _score.FeedList);
            _lessons = new Lessons(Content);
            _input = new HudInput(_view, _shop, score: _score, practice: _beside, lessons: _panel);
            Step();
        }

        public override void TearDown()
        {
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            _keys.Disable();
            _keys.Dispose();
            base.TearDown();
        }

        private void Step(int ticks = 1)
        {
            for (int i = 0; i < _controls.CommandCount; i++) _session.World.Commands.Enqueue(_controls.Command(i));
            _controls.ClearCommands();
            for (int t = 0; t < ticks; t++) _session.Match.Step();
            Draw();
        }

        private void Draw()
        {
            _snapshot.Capture(_session.World, TeamId.Team1, Wire);
            Assert.That(_hud.Update(_snapshot, _me.Id), Is.True);
            _practice.Update(_snapshot, _me.Id);
            _view.Apply(_hud);
            _shop.Apply(_hud);
            _lessons?.Update(_snapshot, _hud);
            _beside.Apply(_practice, _shop.Shown);
            _panel.Apply(_lessons);
            RuntimePanels.Layout();
        }

        private bool Frame() => _input.Frame(_driver, _controls, _hud, Width, Height);

        private bool Click(Vector2 at)
        {
            Move(_mouse.position, new Vector2(at.x, Height - at.y));
            Press(_mouse.leftButton);
            bool on = Frame();
            Release(_mouse.leftButton);
            Frame();
            Draw();
            return on;
        }

        [Test]
        public void It_says_what_to_do_and_how_far_one_is()
        {
            Assert.That((_panel.Shown, _panel.Count.text, _panel.Title.text, _panel.Progress.text), Is.EqualTo((true, "1 of 8", "Walk", "0 / 8 m")));
            Assert.That(_panel.Text.text, Does.StartWith("Right-click the ground").And.Contain("Space brings"));
            for (int i = 0; i < 5; i++)
            {
                _me.Position += new Vec2(-1f, 0f);
                Step();
            }
            Assert.That(_panel.Progress.text, Is.EqualTo("5 / 8 m"));
            for (int i = 0; i < 4; i++)
            {
                _me.Position += new Vec2(-1f, 0f);
                Step();
            }
            Assert.That((_panel.Title.text, _panel.Progress.text, _panel.Progress.style.color.value == OwnHudView.Text), Is.EqualTo(("Walk", "Done", false)));
            Step(60);
            Step();
            Assert.That((_panel.Count.text, _panel.Title.text, _panel.Progress.text), Is.EqualTo(("2 of 8", "Attack", "0 / 3")));
        }

        [Test]
        public void Its_button_goes_on_and_at_the_end_closes_it()
        {
            Assert.That(_score.FeedList.resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "it stands where the feed does");
            Vector2 skip = _panel.Skip.worldBound.center;
            for (int i = 2; i <= Lessons.Count; i++)
            {
                Assert.That((Click(skip), _controls.CommandCount, _panel.Count.text), Is.EqualTo((true, 0, i + " of 8")));
                Assert.That(_panel.Skip.style.borderTopColor.value, Is.Not.EqualTo(OwnHudView.Trim), "the pointer rests on it");
            }
            Click(skip);
            Assert.That((_panel.Count.text, _panel.Skip.Q<Label>().text, _panel.Text.text.Contains("Esc")), Is.EqualTo(("Over", "Close", true)));
            Click(skip);
            Assert.That((_panel.Shown, _panel.Covers(skip), _score.FeedList.resolvedStyle.display), Is.EqualTo((false, false, DisplayStyle.Flex)));
            Assert.That(Click(skip), Is.False, "the ground again");
        }

        [Test]
        public void A_click_beside_the_button_is_no_order_and_skips_nothing()
        {
            Assert.That((Click(_panel.Text.worldBound.center), _panel.Count.text), Is.EqualTo((true, "1 of 8")));
            Move(_mouse.position, new Vector2(Width / 2f, Height / 2f));
            Assert.That((Frame(), _panel.Skip.style.borderTopColor.value), Is.EqualTo((false, OwnHudView.Trim)));
        }

        [TestCase(1920, 1080)]
        [TestCase(1440, 1080)]
        public void Every_lesson_has_room_beside_the_shop(int width, int height)
        {
            var target = new RenderTexture(width, height, 0);
            _settings.targetTexture = target;
            _shop.Show(true);
            for (; ; _lessons!.Skip())
            {
                Draw();
                Rect window = _panel.Window.worldBound;
                foreach (VisualElement other in new[] { _shop.Window, _shop.Advice.Window, _shop.Spells.Window, _view.Panel })
                {
                    if (other == _shop.Spells.Window && width < Width) continue; // a 4:3 screen has no room for them beside the advice either
                    Assert.That(other.worldBound.width > 0f && !window.Overlaps(other.worldBound), Is.True, $"{_lessons!.Now} and {other.name}");
                }
                Label[] labels = _panel.Window.Query<Label>().ToList().Where(l => l.text.Length > 0).ToArray();
                foreach (Label label in labels)
                {
                    Rect parent = label.parent.worldBound, own = label.worldBound;
                    Assert.That(own.xMin >= parent.xMin && own.xMax <= parent.xMax && own.yMin >= parent.yMin && own.yMax <= parent.yMax - 2f, Is.True, label.text);
                }
                for (int i = 0; i < labels.Length; i++)
                    for (int j = 0; j < i; j++) Assert.That(labels[i].worldBound.Overlaps(labels[j].worldBound), Is.False, $"{labels[i].text} and {labels[j].text}");
                if (_lessons!.Now == Lesson.Over) break;
            }
            _settings.targetTexture = _target;
            target.Release();
            Object.DestroyImmediate(target);
        }

        [Test]
        public void There_is_none_where_nobody_learns_and_a_frame_without_news_allocates_nothing()
        {
            Assert.That(() => _panel.Apply(_lessons), Is.Not.AllocatingGCMemory());
            Vector2 on = _panel.Skip.worldBound.center;
            _panel.Point(on);
            Assert.That(() => _panel.Point(on), Is.Not.AllocatingGCMemory());
            _lessons = null;
            Draw();
            Assert.That((_panel.Shown, _panel.Window.resolvedStyle.display, _panel.Click(on)), Is.EqualTo((false, DisplayStyle.None, false)));
        }
    }
}
