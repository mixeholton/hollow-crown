using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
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
    /// The panel of a practice match (M10), clicked with the Input System's test mouse against such a match in this
    /// process. What the match grants is tested with the sim, what is counted with the client.
    /// </summary>
    public class PracticeViewTests : InputTestFixture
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
        private PracticeView _panel = null!;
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
            _panel = new PracticeView(_view.Screen, _keys);
            _input = new HudInput(_view, _shop, practice: _panel);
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
            _panel.Apply(_practice, _shop.Shown || _hud.IsDead);
            RuntimePanels.Layout();
        }

        private bool Frame() => _input.Frame(_driver, _controls, _hud, Width, Height);

        /// <summary>A click on the button that asks for this; true if it was no order to the Claimant.</summary>
        private bool Click(PracticeAsk ask)
        {
            Vector2 at = _panel.ButtonOf(ask)!.worldBound.center;
            Move(_mouse.position, new Vector2(at.x, Height - at.y));
            Press(_mouse.leftButton);
            bool on = Frame();
            Release(_mouse.leftButton);
            Frame();
            return on;
        }

        [Test]
        public void Every_button_asks_the_match_for_what_it_says()
        {
            foreach (PracticeAsk ask in new[] { PracticeAsk.Level, PracticeAsk.LastLevel, PracticeAsk.Gold, PracticeAsk.Health, PracticeAsk.CooldownsOff, PracticeAsk.LeviesOn, PracticeAsk.CooldownsOn, PracticeAsk.LeviesOff, PracticeAsk.Gather })
            {
                Assert.That(_panel.ButtonOf(ask), Is.Not.Null, ask.ToString());
                Assert.That((Click(ask), _controls.CommandCount), Is.EqualTo((true, 1)), ask.ToString());
                Command asked = _controls.Command(0);
                Assert.That((asked.Type, asked.Slot, asked.Unit), Is.EqualTo((CommandType.Practise, (int)ask, _me.Id)));
                Step();
                Assert.That(_session.World.Commands.Rejected, Is.Zero, ask.ToString());
            }
            Assert.That((_me.Stats.Level, _me.Gold > PracticeGround.Gold), Is.EqualTo((18, true)));
        }

        [Test]
        public void What_is_on_is_edged_in_gold_and_says_so()
        {
            VisualElement cooldowns = _panel.ButtonOf(PracticeAsk.CooldownsOff)!, levies = _panel.ButtonOf(PracticeAsk.LeviesOn)!;
            Assert.That((cooldowns.Q<Label>().text, levies.Q<Label>().text), Is.EqualTo(("No cooldowns: off", "Levies: off")));
            Click(PracticeAsk.CooldownsOff);
            Step();
            Move(_mouse.position, new Vector2(Width / 2f, Height / 2f));
            Assert.That(Frame(), Is.False);
            Assert.That((cooldowns.Q<Label>().text, levies.Q<Label>().text), Is.EqualTo(("No cooldowns: on", "Levies: off")));
            Assert.That((cooldowns.style.borderTopColor.value, levies.style.borderTopColor.value), Is.EqualTo((OwnHudView.Gold, OwnHudView.Trim)));
            Assert.That((_panel.ButtonOf(PracticeAsk.CooldownsOn), _panel.ButtonOf(PracticeAsk.CooldownsOff)), Is.EqualTo((cooldowns, (VisualElement?)null)));
        }

        [Test]
        public void It_tells_what_ones_blows_did()
        {
            Assert.That((_panel.Damage.text, _panel.Rate.text), Is.EqualTo(("Hit a dummy", "and read here what it does")));
            _session.World.Combat.Deal(_me, _session.Team2[0], DamageType.True, 100f);
            _practice = new PracticeHud(); // the blow is of the tick just heard
            Draw();
            Assert.That((_panel.Damage.text, _panel.Rate.text), Is.EqualTo(("100 damage", "the largest hit 100")));
            Step(60);
            _session.Match.Step();
            _session.World.Combat.Deal(_me, _session.Team2[0], DamageType.True, 300f);
            _session.World.Combat.Deal(_me, _session.Team2[1], DamageType.True, 450f);
            Draw();
            Assert.That(_panel.Damage.text, Is.EqualTo("850 damage in 2.0 s"));
            Assert.That(_panel.Rate.text, Is.EqualTo("418 a second, the largest hit 450"));
        }

        [TestCase(1920, 1080)]
        [TestCase(1440, 1080)]
        public void Everything_has_room_and_none_of_it_is_under_the_players_panel(int width, int height)
        {
            var target = new RenderTexture(width, height, 0);
            _settings.targetTexture = target;
            _session.World.Combat.Deal(_me, _session.Team2[0], DamageType.True, 100_000f);
            Click(PracticeAsk.CooldownsOff);
            Step();
            Rect window = _panel.Window.worldBound;
            Assert.That(window.Overlaps(_view.Panel.worldBound), Is.False);
            Label[] labels = _panel.Window.Query<Label>().ToList().ToArray();
            Assert.That(labels.Length, Is.EqualTo(11));
            foreach (Label label in labels)
            {
                Rect parent = label.parent.worldBound, own = label.worldBound;
                Assert.That(own.xMin >= parent.xMin && own.xMax <= parent.xMax && own.yMin >= parent.yMin && own.yMax <= parent.yMax, Is.True, label.text);
            }
            for (int i = 0; i < labels.Length; i++)
                for (int j = 0; j < i; j++) Assert.That(labels[i].worldBound.Overlaps(labels[j].worldBound), Is.False, $"{labels[i].text} and {labels[j].text}");
            _settings.targetTexture = _target;
            target.Release();
            Object.DestroyImmediate(target);
        }

        [Test]
        public void It_makes_room_for_the_shop_and_there_is_none_in_any_other_match()
        {
            Assert.That((_panel.Shown, _panel.Note.text), Is.EqualTo((true, "The shop is open everywhere (P)")));
            Vector2 at = _panel.ButtonOf(PracticeAsk.Gold)!.worldBound.center;
            Press(_keyboard.pKey);
            Frame();
            Release(_keyboard.pKey);
            Draw();
            Assert.That((_shop.Shown, _hud.Shop.IsOpen, _panel.Shown, _panel.Covers(at), _panel.AskAt(at)), Is.EqualTo((true, true, false, false, (PracticeAsk?)null)));
            _shop.Show(false);
            Draw();
            Assert.That((_panel.Shown, _panel.AskAt(at)), Is.EqualTo((true, (PracticeAsk?)PracticeAsk.Gold)));

            Begin(MatchFactory.Create(Content, MatchConfig.Standard(3, 3)));
            Assert.That((_panel.Shown, _panel.Window.resolvedStyle.display, _panel.AskAt(at)), Is.EqualTo((false, DisplayStyle.None, (PracticeAsk?)null)));
        }

        [Test]
        public void A_frame_without_news_allocates_nothing()
        {
            Draw();
            Assert.That(() => _panel.Apply(_practice, false), Is.Not.AllocatingGCMemory());
            Vector2 on = _panel.ButtonOf(PracticeAsk.Gold)!.worldBound.center;
            _panel.Point(on);
            Assert.That(() => _panel.Point(on), Is.Not.AllocatingGCMemory());
        }
    }
}
