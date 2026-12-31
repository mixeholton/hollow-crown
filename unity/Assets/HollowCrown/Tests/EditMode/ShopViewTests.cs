using System;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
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
                if (Wire.Archetype(a) == _me.Archetype) _controls.Frame(a, _me.Position, true, new Vec2(20, 64), Pointed.None);
            _snapshot = new Snapshot();
            _hud = new OwnHud(Content, Wire);
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _target = new RenderTexture(Width, Height, 0);
            _settings.targetTexture = _target;
            _view = new OwnHudView(_document.rootVisualElement, _keys);
            _shop = new ShopView(_view.Screen, _hud, _keys);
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

        /// <summary>A click on the shelf of spells, and what the match made of it.</summary>
        private (string?, string?) Chosen(VisualElement element)
        {
            Asked(element);
            Step();
            return (_me.Abilities[SpellCatalogue.FirstSlot].Definition?.Id, _me.Abilities[SpellCatalogue.FirstSlot + 1].Definition?.Id);
        }

        [Test]
        public void A_click_on_a_place_and_one_on_a_spell_put_it_there()
        {
            Open();
            SpellsView spells = _shop.Spells;
            string Id(int i) => Content.Spells[i].Id;
            Assert.That(Chosen(spells.Card(2)), Is.EqualTo((Id(2), (string?)null)));
            Assert.That(Chosen(spells.Card(5)), Is.EqualTo((Id(2), Id(5))), "on to the empty place");
            Assert.That(spells.Card(2).style.borderTopColor.value, Is.EqualTo(OwnHudView.Gold));
            Assert.That(spells.Card(3).style.borderTopColor.value, Is.EqualTo(OwnHudView.Trim));
            Assert.That((spells.NameAt(0).text, spells.NameAt(1).text), Is.EqualTo((HudText.Name(Id(2)), HudText.Name(Id(5)))));
            Assert.That(Chosen(spells.Place(0)), Is.EqualTo((Id(2), Id(5))), "that only picks the place");
            Assert.That(spells.Place(0).style.borderTopColor.value, Is.EqualTo(ShopView.Begins));
            Assert.That(Chosen(spells.Card(8)), Is.EqualTo((Id(8), Id(5))));
            Assert.That(Asked(spells.Card(8)), Is.Zero, "it is there");
        }

        [Test]
        public void The_spell_under_the_pointer_is_explained_and_away_from_the_shop_none_is_chosen()
        {
            Open();
            SpellsView spells = _shop.Spells;
            for (int i = 0; i < Content.Spells.Count; i++)
            {
                PointAt(spells.Card(i));
                Assert.That(Frame(), Is.True, "no order goes through it");
                Assert.That(spells.Title.text, Is.EqualTo(HudText.Name(Content.Spells[i].Id)));
                Assert.That(spells.Words.text, Is.EqualTo(AbilityText.Of(Content.Spells[i], 1, _hud.Stats)));
                RuntimePanels.Layout();
                Assert.That(spells.Words.MeasureTextSize(spells.Words.text, spells.Words.resolvedStyle.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y,
                    Is.LessThanOrEqualTo(spells.Words.resolvedStyle.height + 1f), $"{spells.Title.text}: it all fits");
            }
            string open = spells.Note.text;
            _me.Position = new Vec2(60, 64);
            Step();
            Assert.That(spells.Note.text, Is.Not.EqualTo(open));
            Assert.That(Asked(spells.Card(0)), Is.Zero);
        }

        [Test]
        public void A_click_on_a_role_takes_it_and_opens_the_hunts_shelf()
        {
            Open();
            SpellsView spells = _shop.Spells;
            ShopCard knife = _shop.Card(Piece("skinning_knife"));
            Assert.That(spells.Role(_me.Calling).style.borderTopColor.value, Is.EqualTo(OwnHudView.Gold));
            Assert.That(Asked(spells.Role(_me.Calling)), Is.Zero, "it has it");
            Assert.That(knife.Root.style.opacity.value, Is.LessThan(1f), "not sold to it");
            Assert.That(Asked(spells.Role(ClaimantRole.Jungle)), Is.EqualTo(1));
            Step();
            Assert.That(_me.Calling, Is.EqualTo(ClaimantRole.Jungle));
            Assert.That(spells.Role(ClaimantRole.Jungle).style.borderTopColor.value, Is.EqualTo(OwnHudView.Gold));
            Assert.That(spells.Role(ClaimantRole.Mid).style.borderTopColor.value, Is.EqualTo(OwnHudView.Trim));
            Assert.That(knife.Root.style.opacity.value, Is.EqualTo(1f));
            Assert.That(Asked(knife.Root), Is.EqualTo(1));
            Step();
            Assert.That(_me.Regalia.Holds(Content.Regalia.Get("regalia.skinning_knife")), Is.True);
            Assert.That(spells.Role(ClaimantRole.Mid).style.opacity.value, Is.LessThan(1f));
            Assert.That(Asked(spells.Role(ClaimantRole.Mid)), Is.Zero, "with the hunt's own in hand");
        }

        [Test]
        public void The_role_under_the_pointer_is_explained()
        {
            Open();
            SpellsView spells = _shop.Spells;
            foreach (ClaimantRole role in (ClaimantRole[])Enum.GetValues(typeof(ClaimantRole)))
            {
                VisualElement button = spells.Role(role);
                PointAt(button);
                Assert.That(Frame(), Is.True, "no order goes through it");
                Assert.That((spells.Title.text, spells.Words.text.StartsWith(HudText.Duty(role), StringComparison.Ordinal)), Is.EqualTo((HudText.Role(role), true)));
                RuntimePanels.Layout();
                Assert.That(spells.Words.MeasureTextSize(spells.Words.text, spells.Words.resolvedStyle.width, VisualElement.MeasureMode.Exactly, 0, VisualElement.MeasureMode.Undefined).y,
                    Is.LessThanOrEqualTo(spells.Words.resolvedStyle.height + 1f), $"{role}: it all fits");
                var label = (Label)button;
                Assert.That(label.MeasureTextSize(label.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, Is.LessThanOrEqualTo(label.contentRect.width), label.text);
                Assert.That(Within(button.worldBound, spells.Window.worldBound), Is.True, label.text);
            }
        }

        [Test]
        public void The_three_windows_of_the_shop_stand_side_by_side()
        {
            Open();
            Rect left = _shop.Window.worldBound, middle = _shop.Spells.Window.worldBound, right = _shop.Advice.Window.worldBound;
            Assert.That(left.xMax, Is.LessThan(middle.xMin));
            Assert.That(middle.xMax, Is.LessThan(right.xMin));
            Assert.That(middle.yMax, Is.LessThan(_view.Panel.worldBound.yMin));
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

        /// <summary>Gold as in a long match, and the level for draughts.</summary>
        private void Enrich(int gold)
        {
            EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(9));
            Unit purse = _session.World.Units.Spawn(TeamId.Team2, _me.Position + new Vec2(1f, 0f), 0.3f);
            purse.Stats.SetBase(StatId.MaxHealth, 10f);
            purse.RestoreFullHealth();
            purse.GoldBounty = gold;
            _session.World.Combat.Deal(_me, purse, DamageType.True, 1e5f);
            Step();
        }

        private void Buy(string id)
        {
            Assert.That(_session.World.Shop!.TryBuy(_session.World, _me, Piece(id)), Is.True, id);
            Draw();
        }

        private static bool Within(Rect r, Rect whole) => r.xMin >= whole.xMin - 0.5f && r.xMax <= whole.xMax + 0.5f && r.yMin >= whole.yMin - 0.5f && r.yMax <= whole.yMax + 0.5f;

        private static int Piece(string id) => Content.Regalia.Get("regalia." + id).Index;

        [Test]
        public void The_undo_button_is_there_after_a_trade_takes_it_back_and_moves_nothing()
        {
            Enrich(3000);
            Open();
            Rect slots = _shop.Held(0).worldBound;
            Assert.That(_shop.Undo.style.visibility.value, Is.EqualTo(Visibility.Hidden));
            Assert.That(Asked(_shop.Undo), Is.Zero, "nothing to undo");
            Buy("iron_band");
            Assert.That((_shop.Undo.style.visibility.value, _shop.Undo.text), Is.EqualTo((Visibility.Visible, "Undo: Iron Band bought")));
            Assert.That(_shop.Held(0).worldBound, Is.EqualTo(slots));
            Assert.That(Within(_shop.Undo.worldBound, _shop.Window.worldBound) && _shop.Undo.worldBound.yMax <= slots.yMin + 0.5f, Is.True);
            typeof(Unit).GetProperty(nameof(Unit.Gold))!.SetValue(_me, 700);
            Buy("regicide");
            Assert.That(_shop.Undo.text, Is.EqualTo("Undo: parts of Regicide bought"));
            typeof(Unit).GetProperty(nameof(Unit.Gold))!.SetValue(_me, 3000);
            Buy("regicide");
            Assert.That(_shop.Undo.text, Is.EqualTo("Undo: Regicide bought"), "the whole of it now");
            Assert.That(Within(_shop.Undo.worldBound, _shop.Window.worldBound), Is.True);
            foreach (int _ in new[] { 1, 2 })
            {
                Assert.That(Asked(_shop.Undo), Is.EqualTo(1));
                Step();
            }
            Assert.That(_shop.Undo.text, Is.EqualTo("Undo: Iron Band bought"));
            int gold = _me.Gold;
            Assert.That(Asked(_shop.Held(0)), Is.EqualTo(1));
            Step();
            Assert.That((_me.Regalia[0], _shop.Undo.text), Is.EqualTo(((RegaliaDefinition?)null, "Undo: Iron Band sold")));
            Assert.That(Asked(_shop.Undo), Is.EqualTo(1));
            Step();
            Assert.That((_me.Regalia[0]?.Index, _me.Gold), Is.EqualTo(((int?)Piece("iron_band"), gold)));
        }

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
            Rect screen = _view.Screen.worldBound, window = _shop.Window.worldBound, middle = _shop.Spells.Window.worldBound;
            Assert.That(window.yMax, Is.LessThan(_view.Panel.worldBound.yMin), "clear of the panel");
            Assert.That(window.yMax, Is.LessThanOrEqualTo(_view.Who.worldBound.yMin), "and of the name on its edge");
            Assert.That(window.xMin >= screen.xMin && window.yMin >= screen.yMin && window.xMax < screen.center.x - 100f, Is.True, $"{window}: clear of the Claimant in the middle");
            for (int i = 0; i < Content.Regalia.Count; i++)
            {
                ShopCard card = _shop.Card(i);
                Rect r = card.Root.worldBound;
                Assert.That(card.Name.text, Is.EqualTo(HudText.Name(Content.Regalia[i].Id)));
                Assert.That(card.Price.text, Is.EqualTo((_hud.Shop[i].PartsPrice > 0 ? _hud.Shop[i].PartsPrice + " of " : "") + Content.Regalia[i].Cost));
                Assert.That(card.Picture.Picture, Is.Not.Null.And.SameAs(Picture.Of(Content.Regalia[i].Id)));
                Assert.That(Within(r, Content.Regalia[i].Kind == RegaliaKind.Hunt ? middle : window), Is.True, card.Name.text + ": the hunt's under the roles, the rest in its own window");
                Assert.That(card.Name.worldBound.xMax, Is.LessThanOrEqualTo(r.xMax), card.Name.text + ": its name fits");
                Assert.That(card.Name.worldBound.yMax, Is.LessThanOrEqualTo(card.Price.worldBound.yMin + 2f), card.Name.text);
                Assert.That(card.Price.worldBound.yMax, Is.LessThanOrEqualTo(r.yMax + 1f), card.Name.text);
                Assert.That(card.Place.text, Is.EqualTo(ShopText.Badge(_hud, Content.Regalia[i])), card.Name.text);
                Assert.That(card.Place.worldBound.xMax, Is.LessThanOrEqualTo(r.xMax), card.Name.text);
                if (card.Place.text.Length > 0) Assert.That(card.Price.worldBound.xMax, Is.LessThanOrEqualTo(card.Place.worldBound.xMin), card.Name.text);
                Assert.That(_shop.PieceAt(r.center), Is.EqualTo(i));
                for (int j = 0; j < i; j++) Assert.That(r.Overlaps(_shop.Card(j).Root.worldBound), Is.False);
            }
            foreach (string id in new[] { "flensing_knife", "rendering_cauldron", "quarrymans_yoke", "steelyard" })
                Assert.That(_shop.Card(Piece(id)).Root.worldBound.y, Is.EqualTo(_shop.Card(Piece("kings_portion")).Root.worldBound.y), id + ": on the shelf of its own, in one line");
            foreach (Label shelf in _shop.Shelves) Assert.That(Within(shelf.worldBound, window) || Within(shelf.worldBound, middle), Is.True, shelf.text);
            for (int s = 0; s < Inventory.Slots; s++) Assert.That(_shop.HeldAt(_shop.Held(s).worldBound.center), Is.EqualTo(s));
            Rect advice = _shop.Advice.Window.worldBound;
            for (int i = 0; i < RegaliaUses.Count; i++) Assert.That(Within(_shop.Uses.Chip(i).worldBound, window) && _shop.Uses.Chip(i).worldBound.width >= _shop.Uses.Chip(i).MeasureTextSize(_shop.Uses.Chip(i).text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, Is.True, _shop.Uses.Chip(i).text);
            float map = screen.yMax - MiniMapView.Margin - Content.Map.Height * MiniMapView.Scale - 30f;
            Assert.That(advice.xMin > screen.center.x + 100f && advice.xMax <= screen.xMax && advice.yMin >= 12f + ScoreView.Lines * 32f && advice.yMax <= map, Is.True, $"{advice}: under the kill feed, over the minimap at {map}");
            _shop.Show(false);
            Assert.That(_shop.PieceAt(_shop.Card(0).Root.worldBound.center), Is.EqualTo(-1), "shut, there is nothing to click");
            Assert.That(_shop.Covers(advice.center), Is.False);
        }

        /// <summary>The owner's notes of 2026-12-29 and 30: one bright piece is next; what is held is quiet, with a tick.</summary>
        [Test]
        public void What_is_yours_and_what_is_next_stand_out_on_the_shelves()
        {
            Open();
            RegaliaDefinition goal = _hud.Advice.Build[_hud.Advice.Goal], part = Content.Regalia[_hud.Advice.Next];
            ShopCard next = _shop.Card(goal.Index), now = _shop.Card(part.Index);
            Color Ground(VisualElement e) => e.style.backgroundColor.value;
            Assert.That((next.Place.text, next.Rank, Ground(next.Root)), Is.EqualTo(("next", CardRank.Next, ShopView.Bright)));
            int bright = 0;
            for (int i = 0; i < Content.Regalia.Count; i++) if (Ground(_shop.Card(i).Root) == ShopView.Bright) bright++;
            Assert.That((bright, next.Name.style.color.value, Ground(_shop.Advice.Best.Root)), Is.EqualTo((1, ShopView.Ink, ShopView.Bright)), "one alone, as on the right");
            Assert.That((now.Place.text, now.Rank, now.Root.style.borderTopColor.value), Is.EqualTo((goal == part ? "next" : "buy now", goal == part ? CardRank.Next : CardRank.Now, goal == part ? ShopView.BrightEdge : ShopView.Begins)));
            AdviceView advice = _shop.Advice;
            Assert.That(advice.Best.ProgressText.text, Is.EqualTo(_hud.Next.IsReady ? "You can pay all of it" : $"{_hud.Next.InParts + _hud.Next.InGold} of {goal.Cost}: {_hud.Next.Left} more"));
            Assert.That(advice.Best.ProgressGold.style.scale.value.value.x, Is.EqualTo(_hud.Next.Share).Within(1e-5f));
            Assert.That(Within(advice.Best.Progress.worldBound, advice.Best.Root.worldBound) && advice.Best.Progress.worldBound.xMin >= advice.Best.Step.worldBound.xMax, Is.True);
            Buy("ruby_heart");
            ShopCard heart = _shop.Card(Piece("ruby_heart"));
            Assert.That((heart.Place.text, heart.Rank, Ground(heart.Root), heart.Root.style.borderTopColor.value), Is.EqualTo(("", CardRank.Yours, OwnHudView.Slot, OwnHudView.Trim)));
            Assert.That((heart.Tick.Shown, next.Tick.Shown, Within(heart.Tick.worldBound, heart.Root.worldBound)), Is.EqualTo((true, false, true)));
            Assert.That((Ground(_shop.Held(0)), _shop.Held(0).style.borderTopColor.value), Is.EqualTo((OwnHudView.Slot, OwnHudView.Trim)), "what one has does not shine");
            Assert.That(_shop.Held(0).worldBound.yMax, Is.LessThan(_shop.Card(0).Root.worldBound.yMin), "over all the shelves");
            Enrich(9000);
            Buy("ruby_heart");
            Buy("royal_shroud");
            ShopCard shroud = _shop.Card(Piece("royal_shroud"));
            Assert.That((heart.Tick.Shown, shroud.Tick.Shown, shroud.Price.style.display.value, shroud.Root.style.opacity.value), Is.EqualTo((true, true, DisplayStyle.None, 1f)), "one of the hearts went into it; it is paid, and not faded");
            Buy("vigil_boots");
            Assert.That((_shop.Card(Piece("vigil_boots")).Price.style.display.value, _shop.Card(Piece("shrouded_boots")).Price.style.display.value), Is.EqualTo((DisplayStyle.None, DisplayStyle.Flex)), "nor have boots one wears a price, though others may take their place");
            RuntimePanels.Layout();
            for (int i = 0; i < Content.Regalia.Count; i++)
            {
                ShopCard card = _shop.Card(i);
                if (card.Place.text.Length == 0 || card.Price.style.display.value == DisplayStyle.None) continue;
                Assert.That(card.Price.worldBound.xMax, Is.LessThanOrEqualTo(card.Place.worldBound.xMin + 1f), $"{card.Name.text}: {card.Price.text} and {card.Place.text}");
            }
        }

        [Test]
        public void What_the_pointer_rests_on_is_told_whole_and_stays_until_the_next()
        {
            Open();
            AdviceView advice = _shop.Advice;
            Assert.That(advice.Title.text, Is.EqualTo(advice.Best.Name.text), "until then, of what is best now");
            Rect about = advice.Words.worldBound, tree = advice.Tree.worldBound;
            for (int i = 0; i < Content.Regalia.Count; i++)
            {
                PointAt(_shop.Card(i).Root);
                Frame();
                RuntimePanels.Layout();
                RegaliaDefinition piece = Content.Regalia[i];
                Assert.That((advice.Title.text, advice.Gives.text, advice.More.text), Is.EqualTo((HudText.Name(piece.Id), HudText.Stats(piece), ShopText.About(_hud, piece))));
                foreach (Label said in new[] { advice.Gives, advice.More })
                    Assert.That(said.worldBound.yMax <= about.yMax && said.worldBound.xMax <= about.xMax, Is.True, $"{piece.Id}: {said.text} at {said.worldBound} in {about}");
                Assert.That(advice.Gives.worldBound.xMax, Is.LessThanOrEqualTo(advice.More.worldBound.xMin), piece.Id);
                Assert.That(advice.Node(0).Name.text, Is.EqualTo(advice.Title.text), "its tree under it");
                for (int n = 0; n < advice.NodeCount; n++)
                {
                    TreeCard card = advice.Node(n);
                    Rect r = card.Root.worldBound;
                    Assert.That(Within(r, tree), Is.True, $"{piece.Id}, {card.Name.text}: {r} in {tree}");
                    Assert.That(Within(card.Name.worldBound, r) && card.Name.worldBound.yMax <= card.Left.worldBound.yMin + 2f, Is.True, $"{piece.Id}, {card.Name.text}: its name fits");
                    foreach (string word in card.Name.text.Split(' '))
                        Assert.That(card.Name.MeasureTextSize(word, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, Is.LessThanOrEqualTo(card.Name.contentRect.width), word);
                    for (int m = 0; m < n; m++) Assert.That(r.Overlaps(advice.Node(m).Root.worldBound), Is.False, piece.Id);
                }
            }
            string last = advice.Title.text;
            PointAt(_shop.Note);
            Frame();
            Assert.That(advice.Title.text, Is.EqualTo(last));

            Assert.That(_session.World.Shop!.TryBuy(_session.World, _me, Piece("pilgrim_boots")), Is.True);
            Draw();
            PointAt(_shop.Card(Piece("pilgrim_boots")).Root);
            Frame();
            Assert.That(advice.More.text, Does.EndWith("You wear boots already."));
            Assert.That((_shop.Card(Piece("pilgrim_boots")).Root.style.opacity.value, _shop.Card(Piece("skinning_knife")).Root.style.opacity.value < 1f), Is.EqualTo((1f, true)), "one's own is not faded, what one may not have is");
            PointAt(_shop.Held(0));
            Frame();
            Assert.That(advice.More.text, Is.EqualTo(ShopText.About(_hud, Content.Regalia[Piece("pilgrim_boots")], 0)));
            Assert.That(() => { _input.Frame(_driver, _controls, _hud, Width, Height); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void It_says_what_is_best_now_and_why_and_a_click_buys_it_until_all_of_it_is_held()
        {
            Open();
            AdviceView advice = _shop.Advice;
            NextCard best = advice.Best;
            for (int bought = 0; bought < 40 && _me.Regalia.Draught == null; bought++)
            {
                OwnAdvice said = _hud.Advice;
                Assert.That((best.Name.text, best.Why.text, best.Step.text), Is.EqualTo((HudText.Name(said.Build[said.Goal].Id), AdviceText.Why(_hud, said.Goal), AdviceText.Step(_hud))));
                Rect window = advice.Window.worldBound;
                foreach (Label label in new[] { best.Heading, best.Name, best.Why, best.Step }) Assert.That(Within(label.worldBound, window), Is.True, label.text);
                Assert.That(best.Why.worldBound.yMax, Is.LessThanOrEqualTo(best.Step.worldBound.yMin), best.Why.text);
                TheOtherWays(advice, best);
                if (bought == 1) Enrich(60000);
                Assert.That(Asked(best.Step), Is.EqualTo(said.Next >= 0 ? 1 : 0));
                if (said.Next >= 0) Assert.That((_controls.Command(0).Type, _controls.Command(0).Slot), Is.EqualTo((CommandType.Buy, said.Next)));
                Step();
            }
            Assert.That((_me.Regalia.Count, _me.Regalia.Draught?.Kind), Is.EqualTo((Inventory.Slots, (RegaliaKind?)RegaliaKind.Draught)));
            Assert.That(best.Step.text, Is.EqualTo("Still at work: nothing to buy"));
            Assert.That(_view.Draught.Icon.Picture, Is.SameAs(Picture.Of(_me.Regalia.Draught!.Id)));
            Assert.That(_view.Draught.Left.text, Is.EqualTo("3:00"));
            Assert.That(Within(_view.Draught.Icon.worldBound, _view.Panel.worldBound) && Within(_view.Draught.Left.worldBound, _view.Panel.worldBound), Is.True);
            Assert.That(_view.GoldText.worldBound.x + _view.GoldText.MeasureTextSize(_view.GoldText.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, Is.LessThan(_view.Draught.Left.worldBound.xMin));
            Step(60);
            Assert.That(_view.Draught.Left.text, Is.EqualTo("2:58"));
            PointAt(_view.Draught.Icon);
            Frame();
            Assert.That(_view.Hint.Title.text, Is.EqualTo(HudText.Name(_me.Regalia.Draught!.Id)));
        }

        /// <summary>Two at most, each another piece than the best, whole on the window and with what speaks for it.</summary>
        private void TheOtherWays(AdviceView advice, NextCard best)
        {
            ChoiceAdvisor choices = _hud.Advice.Choices;
            Assert.That(advice.Or.style.visibility.value, Is.EqualTo(choices.Count > 0 ? Visibility.Visible : Visibility.Hidden));
            for (int i = 0; i < ChoiceAdvisor.Most; i++)
            {
                ChoiceCard card = advice.Choice(i);
                Assert.That(card.Root.style.visibility.value, Is.EqualTo(i < choices.Count ? Visibility.Visible : Visibility.Hidden));
                if (i >= choices.Count) continue;
                Assert.That((card.Way.text, card.Name.text, card.Why.text), Is.EqualTo((AdviceText.Way(_hud, choices[i].Way), HudText.Name(choices[i].Piece.Id), AdviceText.Why(_hud, choices[i]))));
                Assert.That(card.Icon.Picture, Is.SameAs(Picture.Of(choices[i].Piece.Id)));
                Assert.That(Within(card.Root.worldBound, advice.Window.worldBound) && card.Root.worldBound.yMin >= best.Root.worldBound.yMax, Is.True);
                foreach (Label label in new[] { card.Way, card.Name, card.Why }) Assert.That(Within(label.worldBound, card.Root.worldBound), Is.True, $"{label.text}: {label.worldBound} in {card.Root.worldBound}");
                Assert.That(card.Name.worldBound.yMax, Is.LessThanOrEqualTo(card.Why.worldBound.yMin + 1f), card.Name.text);
                Assert.That(_shop.PieceAt(card.Root.worldBound.center), Is.EqualTo(choices[i].Piece.Index), "a click begins it");
            }
        }

        /// <summary>The owner's wish of 2026-12-30: "make search bars". What is typed is no order, and Escape ends the search before the shop.</summary>
        [Test]
        public void A_click_on_the_search_hears_what_is_typed_and_no_spell_is_cast_meanwhile()
        {
            Open();
            float Seen(string id) => _shop.Card(Piece(id)).Root.style.opacity.value;
            void Letters(string typed)
            {
                foreach (char c in typed) InputSystem.QueueTextEvent(_keyboard, c);
                InputSystem.Update();
            }
            void Tap(UnityEngine.InputSystem.Controls.KeyControl key)
            {
                Press(key);
                Frame();
                Release(key);
                Frame();
                Draw();
            }
            Letters("mana");
            Assert.That((_shop.Find.Line.Text, _shop.SearchText.text), Is.EqualTo(("", "Search: a name, or what it does")), "not before the click");
            Assert.That(Asked(_shop.Search), Is.Zero);
            Assert.That((_shop.Find.IsOpen, _driver.Hushed), Is.EqualTo((true, true)));
            Letters("flens");
            int before = _controls.CommandCount;
            Press(_keyboard.pKey);
            Press(_keyboard.qKey);
            Frame();
            _driver.Apply(_controls);
            Release(_keyboard.qKey);
            Release(_keyboard.pKey);
            Frame();
            _driver.Apply(_controls);
            Assert.That((_shop.Shown, _controls.CommandCount, _controls.IsAiming), Is.EqualTo((true, before, false)), "P and Q are letters now");
            Draw();
            Assert.That((_shop.SearchText.text, Seen("flensing_knife"), Seen("rusted_saw")), Is.EqualTo(("flens_", 1f, 0.12f)));
            Assert.That(_shop.Note.text, Does.StartWith("1 of "));
            Tap(_keyboard.backspaceKey);
            Assert.That(_shop.SearchText.text, Is.EqualTo("flen_"));
            Tap(_keyboard.enterKey);
            Assert.That((_shop.SearchText.text, _shop.Find.IsOpen, _driver.Hushed, Seen("rusted_saw")), Is.EqualTo(("flen", false, false, 0.12f)), "what was found stands");
            Assert.That(Asked(_shop.Search), Is.Zero);
            Letters("boots");
            Tap(_keyboard.escapeKey);
            Assert.That((_shop.Shown, _shop.Find.Line.Text, _driver.Hushed, Seen("rusted_saw")), Is.EqualTo((true, "", false, 1f)), "Escape ends the search first");
            Tap(_keyboard.escapeKey);
            Assert.That(_shop.Shown, Is.False);
        }

        [Test]
        public void The_search_stands_between_the_heading_and_the_undo_and_holds_its_words()
        {
            Open();
            Rect bar = _shop.Search.worldBound, words = _shop.SearchText.worldBound;
            Assert.That(words.xMin > bar.xMin + 20f && words.xMax < bar.xMax && words.height <= bar.height, Is.True, $"{bar} {words}");
            Assert.That(bar.Overlaps(_shop.Undo.worldBound), Is.False);
            Assert.That(bar.yMax, Is.LessThan(_shop.Held(0).worldBound.yMin));
            _shop.Find.Open();
            foreach (char c in "what steals much health ab") _shop.Find.Type(c);
            Draw();
            Assert.That(_shop.SearchText.worldBound.xMax, Is.LessThan(bar.xMax), "the longest there may be");
        }

        /// <summary>The owner's wish of 2026-12-30: categories, a piece in each it belongs to.</summary>
        [Test]
        public void A_use_pressed_leaves_only_its_pieces_bright_and_pressed_again_all()
        {
            Open();
            float Seen(string id) => _shop.Card(Piece(id)).Root.style.opacity.value;
            UsesView uses = _shop.Uses;
            Assert.That((Seen("butchers_cleaver"), Seen("rusted_saw"), uses.Only), Is.EqualTo((1f, 1f, RegaliaUse.None)));
            Label steal = null!, anti = null!;
            for (int i = 0; i < RegaliaUses.Count; i++)
            {
                if (uses.Chip(i).text == "Life steal") steal = uses.Chip(i);
                if (uses.Chip(i).text == "Anti-healing") anti = uses.Chip(i);
            }
            Assert.That(Asked(steal), Is.Zero, "it asks the server for nothing");
            Draw();
            Assert.That((Seen("butchers_cleaver"), Seen("bloodletters_basin"), Seen("rusted_saw"), uses.Only), Is.EqualTo((1f, 1f, 0.12f, RegaliaUse.LifeSteal)));
            Assert.That((steal.style.backgroundColor.value, anti.style.backgroundColor.value), Is.EqualTo((OwnHudView.Text, OwnHudView.Slot)));
            Asked(anti);
            Draw();
            Assert.That((Seen("butchers_cleaver"), Seen("briar_mail"), Seen("rusted_saw")), Is.EqualTo((0.12f, 1f, 1f)));
            Assert.That((steal.style.backgroundColor.value, anti.style.color.value), Is.EqualTo((OwnHudView.Slot, ShopView.Ink)));
            Asked(anti);
            Draw();
            Assert.That((Seen("butchers_cleaver"), Seen("rusted_saw"), uses.Only), Is.EqualTo((1f, 1f, RegaliaUse.None)));
        }

        [Test]
        public void The_tree_shows_what_is_held_and_what_is_left_and_a_click_on_a_part_buys_it()
        {
            Open();
            AdviceView advice = _shop.Advice;
            PointAt(_shop.Card(Piece("regicide")).Root);
            Frame();
            RuntimePanels.Layout();
            Assert.That((advice.NodeCount, advice.Node(0).Left.text, advice.Node(2).Name.text, advice.Node(2).Left.text), Is.EqualTo((6, "2900", "Iron Band", "400")));
            Assert.That(Asked(advice.Node(2).Root), Is.EqualTo(1));
            Assert.That(_controls.Command(0).Slot, Is.EqualTo(Piece("iron_band")));
            Step();
            Assert.That((advice.Node(0).Name.text, advice.Title.text), Is.EqualTo(("Regicide", "Iron Band")), "the tree stays while the pointer is on a part of it, and the words are the part's");
            Assert.That((advice.Node(0).Left.text, advice.Node(1).Left.text, advice.Node(2).Left.text, advice.Node(4).Left.text), Is.EqualTo(("2500", "900", "", "400")));
            Assert.That((advice.Node(2).Root.style.borderTopColor.value, advice.Node(2).Tick.Shown, advice.Node(1).Tick.Shown), Is.EqualTo((TickElement.Ink, true, false)));
            Enrich(9000);
            Buy("regicide");
            Assert.That((advice.Node(0).Left.text, advice.Node(1).Left.text, advice.Node(0).Tick.Shown, advice.Node(1).Root.style.opacity.value < 1f), Is.EqualTo(("", "", true, true)));
            PointAt(_shop.Card(Piece("iron_band")).Root);
            Frame();
            RuntimePanels.Layout();
            Assert.That(advice.NodeCount, Is.EqualTo(1));
            Assert.That(advice.Node(1).Root.style.display.value, Is.EqualTo(DisplayStyle.None));
            _shop.Show(false);
            _shop.Show(true);
            Draw();
            Assert.That(advice.Title.text, Is.EqualTo(advice.Best.Name.text), "opened anew it tells of what is best now");
        }

        [Test]
        public void With_six_held_one_click_swaps_the_cheapest_and_shows_which_goes()
        {
            Enrich(9000);
            Buy("pilgrim_boots");
            Buy("quick_gauntlet");
            for (int i = 0; i < 4; i++) Buy("ruby_heart");
            Open();
            ShopCard band = _shop.Card(Piece("iron_band"));
            Assert.That(band.Price.text, Is.EqualTo("190 swap"));
            Assert.That(band.Price.worldBound.xMax, Is.LessThanOrEqualTo(band.Place.worldBound.xMin + 1f));
            PointAt(band.Root);
            Frame();
            Assert.That(_shop.Held(1).style.borderTopColor.value, Is.EqualTo(ShopView.TooDear), "the gauntlet");
            Assert.That(_shop.Advice.More.text, Does.EndWith("Your Quick Gauntlet is handed in for 210 gold."));
            Assert.That(Asked(band.Root), Is.EqualTo(1));
            Step();
            Assert.That(_me.Regalia[1], Is.SameAs(Content.Regalia[Piece("iron_band")]));
            PointAt(_shop.Note);
            Frame();
            Assert.That(_shop.Held(1).style.borderTopColor.value, Is.EqualTo(OwnHudView.Trim), "held, as before");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void A_click_buys_a_piece_with_either_button_and_a_click_on_it_held_sells_it(bool right)
        {
            Open();
            int boots = Piece("pilgrim_boots");
            ShopCard card = _shop.Card(boots);
            Assert.That(card.Root.style.borderTopColor.value, Is.EqualTo(ShopView.Buys), "500 gold, 300 the price");
            Assert.That(_shop.Card(_hud.Advice.Next).Root.style.borderTopColor.value, Is.EqualTo(ShopView.Begins), "to buy now");
            Assert.That(_shop.Card(Piece("ward_plate")).Root.style.borderTopColor.value, Is.EqualTo(ShopView.Buys), "to be had, but nobody's advice");
            Assert.That(Asked(card.Root, right), Is.EqualTo(1));
            Assert.That((_controls.Command(0).Type, _controls.Command(0).Slot), Is.EqualTo((CommandType.Buy, boots)));
            Step();
            Assert.That(_me.Regalia[0], Is.SameAs(Content.Regalia[boots]));
            Assert.That(_shop.Held(0).text, Is.EqualTo("Pilgrim Boots\nsells for 210"));
            Assert.That(_shop.PictureHeld(0).Picture, Is.SameAs(card.Picture.Picture));
            Assert.That(_shop.Card(Piece("courier_greaves")).Price.text, Is.EqualTo("600"), "the boots count");
            Assert.That((card.Root.style.borderTopColor.value, card.Place.text), Is.EqualTo((OwnHudView.Trim, "")));
            Assert.That(card.Tick.Shown, Is.True);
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

        /// <summary>The owner (2026-12-24): press the item and buy whatever I can if I can not get all of it.</summary>
        [Test]
        public void A_press_on_a_piece_out_of_reach_buys_the_parts_that_can_be_paid()
        {
            Enrich(250);
            Open();
            int regicide = Piece("regicide");
            ShopCard card = _shop.Card(regicide);
            int parts = _hud.Shop[regicide].PartsPrice;
            Assert.That((_hud.Shop[regicide].CanBuy, parts), Is.EqualTo((false, 700)));
            Assert.That((card.Price.text, card.Root.style.borderTopColor.value, card.Price.style.color.value), Is.EqualTo(("700 of 2900", ShopView.BeginsEdge, ShopView.Begins)));
            PointAt(card.Root);
            Frame();
            Draw();
            Assert.That(_shop.Advice.More.text, Does.Contain("Press to begin it: Iron Band and Quick Gauntlet for 700."));
            Assert.That(_shop.Advice.Node(0).Root.style.borderTopColor.value, Is.EqualTo(ShopView.Begins));
            int gold = _me.Gold;
            Assert.That(Asked(card.Root), Is.EqualTo(1));
            Step();
            Assert.That(gold - _me.Gold, Is.InRange(695, 700));
            Assert.That((_hud.Regalia(0)?.Id, _hud.Regalia(1)?.Id), Is.EqualTo(("regalia.iron_band", "regalia.quick_gauntlet")));
            Assert.That((card.Price.text, card.Root.style.borderTopColor.value), Is.EqualTo(("2200", OwnHudView.Trim)), "nothing left to begin it with");
            Assert.That(Asked(card.Root), Is.Zero);
        }

        [Test]
        public void Away_from_the_fountain_it_shows_prices_and_sells_nothing()
        {
            Assert.That(_session.World.Shop!.TryBuy(_session.World, _me, Piece("ward_plate")), Is.True);
            Open();
            Assert.That(_shop.Note.text, Does.StartWith("Click a piece to buy it,"));
            _session.World.Commands.Enqueue(Command.Move(_me.Id, new Vec2(5f, 78f)));
            Step(8 * 30);
            Assert.That(_shop.Note.text, Does.StartWith("You can buy and sell at your fountain"));
            Assert.That(Asked(_shop.Held(0)), Is.Zero);
            _session.World.Combat.Deal(null, _me, DamageType.True, 1e7f);
            Step(2);
            Assert.That(_shop.Note.text, Does.StartWith("Click a piece to buy it,"), "the fallen may shop");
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
            Move(_mouse.position, new Vector2((_shop.Spells.Window.worldBound.xMax + _shop.Advice.Window.worldBound.xMin) / 2f, Height / 2f)); // between two of its windows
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
