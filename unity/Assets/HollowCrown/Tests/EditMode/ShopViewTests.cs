using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Items;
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
    /// The shop's window and the clicks on the HUD (M6 HUD c), with the Input System's test mouse and keyboard against
    /// a real match in this process: what is clicked is put to its shop. What may be bought for how much is
    /// <see cref="OwnShop"/>'s, tested with the sim.
    /// </summary>
    public class ShopViewTests : InputTestFixture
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
        private MatchSession _session = null!;
        private Unit _me = null!;
        private Snapshot _snapshot = null!;
        private OwnHud _hud = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private OwnHudView _view = null!;
        private ShopView _shop = null!;
        private HudInput _input = null!;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _keys = ControlBindings.CreateDefault();
            _keys.Enable();
            _driver = new ControlsDriver(_keys);
            _session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
            _me = _session.Team1[0];
            _controls = new PlayerControls(new ClaimantKits(Content, Wire), _me.Id, TeamId.Team1);
            for (int a = 0; a < Wire.ArchetypeCount; a++)
                if (Wire.Archetype(a) == _me.Archetype) _controls.Frame(a, _me.Position, true, new Vec2(20, 55), Pointed.None);
            _snapshot = new Snapshot();
            _hud = new OwnHud(Content, Wire);
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _target = new RenderTexture(Width, Height, 0);
            _settings.targetTexture = _target;
            _view = new OwnHudView(_document.rootVisualElement, _keys);
            _shop = new ShopView(_view.Screen, _hud.Shop, _keys);
            _input = new HudInput(_view, _shop);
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

        /// <summary>The commands asked for go to the match; it runs, and the HUD is drawn from it.</summary>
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
            _view.Apply(_hud);
            _shop.Apply(_hud);
            RuntimePanels.Layout();
        }

        private bool Frame() => _input.Frame(_driver, _controls, _hud, Width, Height);

        private void Open()
        {
            Press(_keyboard.pKey);
            Frame();
            Release(_keyboard.pKey);
            Frame();
            Assert.That(_shop.Shown, Is.True);
            Draw();
        }

        private void PointAt(VisualElement element)
        {
            Vector2 c = element.worldBound.center;
            Move(_mouse.position, new Vector2(c.x, Height - c.y));
        }

        private int Asked(VisualElement element, bool right = false)
        {
            PointAt(element);
            var button = right ? _mouse.rightButton : _mouse.leftButton;
            Press(button);
            Assert.That(Frame(), Is.True, "on the HUD");
            Release(button);
            Frame();
            return _controls.CommandCount;
        }

        private static int Piece(string id) => Content.Regalia.Get("regalia." + id).Index;

        [Test]
        public void P_opens_and_closes_it_and_Escape_closes_it()
        {
            Assert.That(_shop.Shown, Is.False);
            Open();
            Assert.That(_shop.Window.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Press(_keyboard.pKey);
            Frame();
            Assert.That(_shop.Shown, Is.False);
            Assert.That(_shop.Window.style.display.value, Is.EqualTo(DisplayStyle.None));
            Release(_keyboard.pKey);
            Open();
            Press(_keyboard.escapeKey);
            Frame();
            Assert.That(_shop.Shown, Is.False);
            Release(_keyboard.escapeKey);
            Press(_keyboard.escapeKey);
            Frame();
            Assert.That(_shop.Shown, Is.False, "Escape never opens it");
        }

        [Test]
        public void Every_piece_is_on_the_window_whole_and_clear_of_the_others()
        {
            Open();
            Rect screen = _view.Screen.worldBound, window = _shop.Window.worldBound;
            Assert.That(window.yMax, Is.LessThan(_view.Panel.worldBound.yMin), "clear of the panel");
            Assert.That(window.xMin >= screen.xMin && window.yMin >= screen.yMin && window.xMax < screen.center.x - 100f, Is.True, $"{window}: clear of the Claimant in the middle");
            for (int i = 0; i < Content.Regalia.Count; i++)
            {
                ShopCard card = _shop.Card(i);
                Rect r = card.Root.worldBound;
                Assert.That(card.Name.text, Is.EqualTo(HudText.Name(Content.Regalia[i].Id)));
                Assert.That(card.Price.text, Is.EqualTo(Content.Regalia[i].Cost.ToString()));
                Assert.That(card.Picture.Picture, Is.Not.Null.And.SameAs(Picture.Of(Content.Regalia[i].Id)));
                Assert.That(r.xMin >= window.xMin && r.xMax <= window.xMax && r.yMin >= window.yMin && r.yMax <= window.yMax, Is.True, card.Name.text);
                Assert.That(card.Name.worldBound.xMax, Is.LessThanOrEqualTo(r.xMax), card.Name.text + ": its name fits");
                Assert.That(card.Name.worldBound.yMax, Is.LessThanOrEqualTo(card.Price.worldBound.yMin + 2f), card.Name.text);
                Assert.That(card.Price.worldBound.yMax, Is.LessThanOrEqualTo(r.yMax + 1f), card.Name.text);
                int suits = ShopText.PlaceInBuild(_hud, Content.Regalia[i]);
                Assert.That(card.Place.text, Is.EqualTo(suits < 0 ? "" : (suits + 1).ToString()), card.Name.text);
                if (suits >= 0) Assert.That(card.Price.worldBound.xMax, Is.LessThanOrEqualTo(card.Place.worldBound.xMin), card.Name.text);
                Assert.That(_shop.PieceAt(r.center), Is.EqualTo(i));
                for (int j = 0; j < i; j++) Assert.That(r.Overlaps(_shop.Card(j).Root.worldBound), Is.False);
            }
            foreach (Label shelf in _shop.Shelves) Assert.That(shelf.worldBound.xMax, Is.LessThanOrEqualTo(window.xMax), shelf.text);
            for (int s = 0; s < Inventory.Slots; s++) Assert.That(_shop.HeldAt(_shop.Held(s).worldBound.center), Is.EqualTo(s));
            _shop.Show(false);
            Assert.That(_shop.PieceAt(_shop.Card(0).Root.worldBound.center), Is.EqualTo(-1), "shut, there is nothing to click");
        }

        [Test]
        public void What_the_pointer_rests_on_is_told_whole_and_stays_until_the_next()
        {
            Open();
            Assert.That(_shop.AboutMore.text, Does.StartWith("Rest the pointer"));
            Rect about = _shop.About.worldBound;
            for (int i = 0; i < Content.Regalia.Count; i++)
            {
                PointAt(_shop.Card(i).Root);
                Frame();
                RuntimePanels.Layout();
                RegaliaDefinition piece = Content.Regalia[i];
                Assert.That((_shop.AboutTitle.text, _shop.AboutGives.text, _shop.AboutMore.text), Is.EqualTo((HudText.Name(piece.Id), HudText.Stats(piece), ShopText.About(_hud, piece))));
                foreach (Label said in new[] { _shop.AboutGives, _shop.AboutMore })
                    Assert.That(said.worldBound.yMax <= about.yMax && said.worldBound.xMax <= about.xMax, Is.True, $"{piece.Id}: {said.text} at {said.worldBound} in {about}");
                Assert.That(_shop.AboutGives.worldBound.xMax, Is.LessThanOrEqualTo(_shop.AboutMore.worldBound.xMin), piece.Id);
            }
            string last = _shop.AboutTitle.text;
            PointAt(_shop.Note);
            Frame();
            Assert.That(_shop.AboutTitle.text, Is.EqualTo(last));

            Assert.That(_session.World.Shop!.TryBuy(_session.World, _me, Piece("pilgrim_boots")), Is.True);
            Draw();
            PointAt(_shop.Card(Piece("pilgrim_boots")).Root);
            Frame();
            Assert.That(_shop.AboutMore.text, Does.EndWith("You wear boots already."));
            Assert.That(_shop.Card(Piece("pilgrim_boots")).Root.style.opacity.value, Is.LessThan(1f));
            PointAt(_shop.Held(0));
            Frame();
            Assert.That(_shop.AboutMore.text, Is.EqualTo(ShopText.About(_hud, Content.Regalia[Piece("pilgrim_boots")], 0)));
            Assert.That(() => { _input.Frame(_driver, _controls, _hud, Width, Height); }, Is.Not.AllocatingGCMemory());
        }

        [TestCase(false)]
        [TestCase(true)]
        public void A_click_buys_a_piece_with_either_button_and_a_click_on_it_held_sells_it(bool right)
        {
            Open();
            int boots = Piece("pilgrim_boots");
            ShopCard card = _shop.Card(boots);
            Assert.That(card.Root.style.borderTopColor.value, Is.EqualTo(OwnHudView.Gold), "500 gold, 300 the price");
            Assert.That(Asked(card.Root, right), Is.EqualTo(1));
            Assert.That((_controls.Command(0).Type, _controls.Command(0).Slot), Is.EqualTo((CommandType.Buy, boots)));
            Step();
            Assert.That(_me.Regalia[0], Is.SameAs(Content.Regalia[boots]));
            Assert.That(_shop.Held(0).text, Is.EqualTo("Pilgrim Boots\nsells for 210"));
            Assert.That(_shop.PictureHeld(0).Picture, Is.SameAs(card.Picture.Picture));
            Assert.That(_shop.Card(Piece("courier_greaves")).Price.text, Is.EqualTo("600"), "the boots count");
            Assert.That(card.Root.style.borderTopColor.value, Is.EqualTo(OwnHudView.Trim));
            Assert.That(card.Price.style.color.value, Is.EqualTo(ShopView.TooDear));
            Assert.That(Asked(card.Root, right), Is.Zero, "200 gold: not asked for");
            Assert.That(Asked(_shop.Held(1), right), Is.Zero, "nothing there");
            Assert.That(Asked(_shop.Note, right), Is.Zero);
            Assert.That(Asked(_shop.Held(0), right), Is.EqualTo(1));
            Step();
            Assert.That(_me.Regalia[0], Is.Null);
            Assert.That(_me.Gold, Is.EqualTo(410));
            Assert.That(_shop.Held(0).text, Is.EqualTo(""));
            Assert.That(_shop.PictureHeld(0).Picture, Is.Null);
        }

        [Test]
        public void Away_from_the_fountain_it_shows_prices_and_sells_nothing()
        {
            Assert.That(_session.World.Shop!.TryBuy(_session.World, _me, Piece("ward_plate")), Is.True);
            Open();
            Assert.That(_shop.Note.text, Does.StartWith("Click a piece to buy it."));
            _session.World.Commands.Enqueue(Command.Move(_me.Id, new Vec2(4f, 72f)));
            Step(8 * 30);
            Assert.That(_shop.Note.text, Does.StartWith("You can buy and sell at your fountain"));
            Assert.That(Asked(_shop.Held(0)), Is.Zero);
            _session.World.Combat.Deal(null, _me, DamageType.True, 1e7f);
            Step(2);
            Assert.That(_shop.Note.text, Does.StartWith("Click a piece to buy it."), "the fallen may shop");
            Assert.That(Asked(_shop.Held(0)), Is.EqualTo(1));
        }

        [Test]
        public void A_click_on_the_plus_levels_the_ability()
        {
            Assert.That(Asked(_view.Ability(3).Root), Is.Zero, "the button itself asks for nothing");
            Assert.That(Asked(_view.Ability(1).Level), Is.EqualTo(1));
            Step();
            Assert.That(_me.Abilities[1].Rank, Is.EqualTo(1));
            Assert.That(Asked(_view.Ability(1).Level), Is.Zero, "no point left: the plus is gone");
        }

        [Test]
        public void Off_the_HUD_the_pointer_is_the_Claimants_and_before_a_match_there_is_no_HUD()
        {
            Open();
            Move(_mouse.position, new Vector2(Width / 2f, Height / 2f));
            Press(_mouse.leftButton);
            Assert.That(Frame(), Is.False);
            Assert.That(_controls.CommandCount, Is.Zero);
            PointAt(_shop.Card(0).Root);
            Assert.That(Frame(), Is.True);
            _shop.Show(false);
            Assert.That(Frame(), Is.False, "shut, the ground behind it is there again");
            Assert.That(_input.Frame(_driver, _controls, _hud, 0, 0), Is.False);

            _hud.Update(new Snapshot(), _me.Id);
            _view.Apply(_hud);
            Press(_keyboard.pKey);
            Assert.That(Frame(), Is.False);
            Assert.That(_shop.Shown, Is.False);
        }

        [Test]
        public void A_frame_without_news_allocates_nothing()
        {
            Open();
            Draw();
            _shop.Apply(_hud);
            Assert.That(() => _shop.Apply(_hud), Is.Not.AllocatingGCMemory());
            PointAt(_shop.Card(0).Root);
            Frame();
            Assert.That(() => { _input.Frame(_driver, _controls, _hud, Width, Height); }, Is.Not.AllocatingGCMemory());
        }
    }
}
