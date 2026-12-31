using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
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
    /// <summary>
    /// The page a Claimant is chosen on, as it is laid out and clicked. Who may choose whom, and what the button says, is
    /// tested with the client; how it looks is for the picture (tools/unity.sh shot choose).
    /// </summary>
    public class ChooseViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static WireContent? _wire;
        private static WireContent Wire => _wire ??= new WireContent(Content);

        private sealed class Ear : IClientTransport
        {
            public readonly List<(string, bool)> Choices = new List<(string, bool)>();
            public readonly List<(TeamId, int)> Wishes = new List<(TeamId, int)>();

            public void Send(byte[] data, int count, bool reliable)
            {
                var choice = new Choice();
                if (choice.TryRead(new BitReader(data, count), Wire)) Choices.Add((Wire.Archetype(choice.Claimant), choice.Ready));
                var wish = new SeatWish();
                if (wish.TryRead(new BitReader(data, count))) Wishes.Add((wish.Team, wish.Pick));
            }
        }

        private GameObject _root = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private InputActionMap _keys = null!;
        private UnitViews _views = null!;
        private ClaimantPortraits _portraits = null!;
        private ChoosePage _page = null!;
        private ChooseView _view = null!;
        private Ear _ear = null!;
        private double _now;
        private readonly List<string> _copied = new List<string>();
        private ClientSession _session = null!;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Choosing");
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _settings.targetTexture = _target = new RenderTexture(1920, 1080, 0);
            _keys = ControlBindings.CreateDefault();
            GreyboxMaterials materials = GreyboxMaterials.CreateDefault();
            _views = new UnitViews(_root.transform, materials);
            _portraits = new ClaimantPortraits(_root.transform, _views, materials.ForTeam(TeamId.Team1)!, TeamId.Team1);
            _page = new ChoosePage(Content, Wire);
            _view = new ChooseView(_document.rootVisualElement, _page, _portraits, new UnitLooks(Content, Wire), _keys, _copied.Add);
            _copied.Clear();
            _ear = new Ear();
            _session = ChooseShot.Session(Content, (said, wire) =>
            {
                said[TeamId.Team1, 3] = new ChoosingSeat { Held = true, Claimant = wire.ArchetypeIndex("claimant.wren"), Ready = true };
                said[TeamId.Team2, 1] = new ChoosingSeat { Held = true, Claimant = wire.ArchetypeIndex("claimant.rook") };
            }, _ear);
            _page.Update(_session);
            Draw();
        }

        [TearDown]
        public void TearDown()
        {
            _view.Dispose();
            _portraits.Dispose();
            _views.Dispose();
            _keys.Dispose();
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            Object.DestroyImmediate(_root);
        }

        private void Draw()
        {
            _view.Apply(0);
            RuntimePanels.Layout();
        }

        private int At(string name) => Enumerable.Range(0, _page.Count).Single(i => _page[i].Definition.Id == "claimant." + name);

        /// <summary>Rolls to where this one is seen whole, with the head over it: more of them than the window shows.</summary>
        private void Bring(int entry)
        {
            Rect window = _view.Tiles.Window.worldBound, tile = _view.Tiles[entry].worldBound;
            float past = tile.yMax > window.yMax ? tile.yMax - window.yMax : Mathf.Min(0f, tile.yMin - 22f - window.yMin);
            if (past == 0f) return;
            _view.Tiles.Roll(-past / 145f);
            for (int n = 0; n < 30; n++) _view.Apply(_now += 0.1);
            RuntimePanels.Layout();
        }

        private void Click(VisualElement on)
        {
            for (int i = 0; i < _page.Count; i++) if (_view.Tiles[i] == on) Bring(i);
            _view.Click(on.worldBound.center, _session, 77_000);
            Draw();
        }

        [Test]
        public void Everybody_has_a_tile_with_name_and_portrait_and_none_lies_over_another()
        {
            Rect whole = _view.Screen.worldBound;
            Assert.That((whole.width, whole.height), Is.EqualTo((1920f, 1080f)));
            for (int n = 0; n < 30 && !_view.IsWhole; n++) Draw();
            Assert.That((_view.IsWhole, _portraits.Taken, RenderTexture.active == null), Is.EqualTo((true, _page.Count, true)), "whole, and no picture left as the one drawn into");
            for (int i = 0; i < _page.Count; i++)
            {
                Bring(i);
                VisualElement tile = _view.Tiles[i];
                Label name = tile.Q<Label>();
                Assert.That(name.text, Is.EqualTo(_page[i].Name));
                Assert.That(name.MeasureTextSize(name.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, Is.LessThan(tile.contentRect.width), name.text);
                Assert.That(name.worldBound.yMax, Is.LessThanOrEqualTo(tile.worldBound.yMax), name.text);
                Assert.That(tile.Q<Image>().image, Is.SameAs(_portraits.Small(_page[i].Definition.Id)).And.Not.Null);
                Assert.That(whole.Contains(tile.worldBound.min) && whole.Contains(tile.worldBound.max), Is.True, name.text);
                Assert.That(tile.Query("hard").ToList(), Has.Count.EqualTo((int)_page[i].Definition.Difficulty + 1), name.text);
                Assert.That(tile.worldBound.Overlaps(_view.Asks.Clear.parent.worldBound), Is.False, name.text);
                Assert.That(_view.Tiles.TileAt(tile.worldBound.center), Is.EqualTo(i));
                Assert.That(tile.worldBound.Overlaps(_view.Portrait.worldBound), Is.False);
                for (int j = 0; j < i; j++) Assert.That(tile.worldBound.Overlaps(_view.Tiles[j].worldBound), Is.False, $"{name.text} and {_page[j].Name}");
            }
            Assert.That(_view.Tiles.TileAt(_view.Button.worldBound.center), Is.EqualTo(-1));
        }

        /// <summary>Of an old screen or a very wide one: nobody's picture lies under the words about them, and what is clicked is what is seen.</summary>
        [TestCase(1440)]
        [TestCase(1728)]
        [TestCase(2560)]
        public void On_a_screen_of_another_shape_all_of_it_is_there(int width)
        {
            var target = new RenderTexture(width, 1080, 0);
            _settings.targetTexture = target;
            RuntimePanels.Layout();
            Draw();
            Draw();
            Rect whole = _view.Screen.worldBound;
            Assert.That(whole.width, Is.EqualTo((float)width).Within(1f));
            var right = new[] { _view.Portrait, _view.Button, _view.Surprise, _view.Settings };
            foreach (VisualElement part in right.Append(_view.Asks.Search.parent).Append(_view.Strip.Seat(9)))
                Assert.That(part.worldBound.xMin >= whole.xMin && part.worldBound.xMax <= whole.xMax && part.worldBound.yMin >= 0f && part.worldBound.yMax <= whole.yMax, Is.True, part.worldBound.ToString());
            for (int i = 0; i < _page.Count; i++)
            {
                Bring(i);
                Rect tile = _view.Tiles[i].worldBound;
                foreach (VisualElement part in right) Assert.That(tile.Overlaps(part.worldBound), Is.False, _page[i].Name);
                Assert.That(_view.Tiles.TileAt(tile.center), Is.EqualTo(i));
            }
            Click(_view.Settings);
            Assert.That((_view.AsksSettings, _ear.Choices.Count), Is.EqualTo((true, 0)));
            Click(_view.Tiles[At("sorrel")]);
            Assert.That(_view.Name.text, Is.EqualTo("Sorrel"));
            _settings.targetTexture = _target;
            target.Release();
            Object.DestroyImmediate(target);
        }

        [Test]
        public void What_is_said_of_each_of_them_has_room()
        {
            for (int i = 0; i < _page.Count; i++)
            {
                _page.Look(i, _session);
                Draw();
                string who = _page[i].Name;
                Assert.That((_view.Name.text, _view.Title.text, _view.Strengths.text, _view.About.text), Is.EqualTo((who, _page[i].Title, _page[i].Strengths, _page[i].About)));
                Assert.That(_view.About.worldBound.xMax, Is.LessThanOrEqualTo(_view.Screen.worldBound.xMax - 44f), who);
                Assert.That(_view.Against.worldBound.yMax, Is.LessThanOrEqualTo(_view.Portrait.worldBound.yMax), who);
                Assert.That(_view.Craft.text, Is.Not.Empty, who);
                Assert.That(_view.Craft.text.EndsWith("Needs no mana."), Is.EqualTo(ClaimantText.NeedsNoMana(_page[i].Definition)), who);
                for (int s = 0; s < _page[i].Definition.KitCount; s++)
                {
                    Label words = _view.AbilityWords(s), name = _view.AbilityName(s);
                    Assert.That((name.text, words.text), Is.Not.EqualTo(("", "")), $"{who} {s}");
                    Assert.That(words.worldBound.yMax, Is.LessThanOrEqualTo(words.parent.worldBound.yMax), $"{who}: {words.text}");
                    Assert.That(name.worldBound.xMax, Is.LessThanOrEqualTo(words.parent.worldBound.xMax), $"{who}: {name.text}");
                    Assert.That(words.parent.worldBound.yMax, Is.LessThanOrEqualTo(_view.Note.worldBound.yMin));
                }
            }
            _page.Look(At("ursel"), _session);
            Draw();
            string[] keys = { "Q Q", "W W", "E E", "R", "Q W", "Q E", "W E" };
            var boxes = new List<Rect>();
            for (int s = 0; s < keys.Length; s++)
            {
                Assert.That(_view.AbilityName(s).text, Does.StartWith(keys[s] + "  "), "two keys for each but the great one");
                Rect box = _view.AbilityWords(s).parent.worldBound;
                foreach (Rect other in boxes) Assert.That(box.Overlaps(other), Is.False, keys[s]);
                boxes.Add(box);
            }
            _page.Look(At("nell"), _session);
            Draw();
            Assert.That(_view.AbilityName(0).text, Does.StartWith("Q  "));
            Assert.That(_view.AbilityName(4).parent.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void A_click_on_a_tile_leans_to_them_and_the_button_is_the_last_word()
        {
            Click(_view.Tiles[At("nell")]);
            Assert.That((_view.Name.text, _view.ButtonText.text), Is.EqualTo(("Nell", "Play as Nell")));
            Click(_view.Button);
            Assert.That(_ear.Choices, Is.EqualTo(new[] { ("claimant.nell", false), ("claimant.nell", true) }));
        }

        [Test]
        public void Who_is_taken_can_be_read_about_and_not_chosen()
        {
            int rook = At("rook"), wren = At("wren");
            Assert.That((_view.Tiles[rook].resolvedStyle.opacity, _view.Tiles[wren].resolvedStyle.opacity, _view.Tiles[At("nell")].resolvedStyle.opacity), Is.EqualTo((0.45f, 0.45f, 1f)));
            Color foe = _view.Tiles[rook].resolvedStyle.borderTopColor, friend = _view.Tiles[wren].resolvedStyle.borderTopColor;
            Assert.That((foe.r > foe.b, friend.b > friend.r), Is.EqualTo((true, true)));
            Click(_view.Tiles[rook]);
            Assert.That((_view.Name.text, _view.ButtonText.text), Is.EqualTo(("Rook", "The enemy has chosen Rook")));
            Click(_view.Button);
            Assert.That(_ear.Choices, Is.Empty);
        }

        [Test]
        public void Without_a_private_match_no_code_and_no_seats_are_shown()
        {
            Assert.That(_view.Strip.Root.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_view.Strip.SeatAt(new Vector2(660f, 45f), _page), Is.EqualTo(-1));
        }

        [Test]
        public void A_private_match_shows_its_code_and_who_sits_where()
        {
            _session = ChooseShot.Session(Content, (said, wire) =>
            {
                said.Room = 1234567;
                said[TeamId.Team1, 3] = new ChoosingSeat { Held = true, Claimant = wire.ArchetypeIndex("claimant.wren"), Ready = true };
                said[TeamId.Team2, 1] = new ChoosingSeat { Held = true };
            }, _ear);
            _page = new ChoosePage(Content, Wire);
            _view.Dispose();
            _view = new ChooseView(_document.rootVisualElement, _page, _portraits, new UnitLooks(Content, Wire), _keys, _copied.Add);
            _page.Update(_session);
            for (int n = 0; n < 30 && !_view.IsWhole; n++) Draw();
            Draw();
            SeatsStrip strip = _view.Strip;
            Assert.That((strip.CodeText.text, strip.Words(0).text, strip.Words(1).text, strip.Words(3).text, strip.Words(6).text), Is.EqualTo((RoomCode.ToText(1234567), "you", "bot", "", "...")));
            Assert.That(strip.Picture(3).image, Is.SameAs(_portraits.Small("claimant.wren")).And.Not.Null);
            Rect whole = _view.Screen.worldBound;
            var parts = new List<VisualElement> { _view.Head, strip.Code, strip.Hint, _view.Portrait, _view.Asks.Search.parent };
            for (int i = 0; i < 10; i++) parts.Add(strip.Seat(i));
            for (int i = 0; i < _page.Count; i++) parts.Add(_view.Tiles[i]);
            for (int i = 0; i < parts.Count; i++)
            {
                if (i >= parts.Count - _page.Count) Bring(i - (parts.Count - _page.Count));
                Assert.That(whole.Contains(parts[i].worldBound.min) && whole.Contains(parts[i].worldBound.max), Is.True, i.ToString());
                for (int j = 0; j < i && i < 15 + _page.Count; j++) Assert.That(parts[i].worldBound.Overlaps(parts[j].worldBound), Is.False, $"{i} and {j}");
            }
            foreach (Label label in new[] { strip.Over, strip.CodeText }) Assert.That(label.worldBound.xMax, Is.LessThanOrEqualTo(strip.Seat(0).worldBound.xMin), label.text);

            Click(strip.Seat(3));
            Click(strip.Seat(0));
            Assert.That(_ear.Wishes, Is.Empty, "taken");
            Click(strip.Seat(7));
            Click(strip.Seat(4));
            Assert.That(_ear.Wishes, Is.EqualTo(new[] { (TeamId.Team2, 2), (TeamId.Team1, 4) }));
            Assert.That(strip.Hint.text, Does.Contain("Friends can still join"));
            Click(strip.Code);
            Assert.That((_copied.Single(), strip.Over.text), Is.EqualTo((RoomCode.ToText(1234567), "Copied")));
            _page.Invites = false;
            Click(_view.Tiles[At("nell")]);
            Assert.That(strip.Hint.text, Does.Not.Contain("Friends").And.Contain("Click a free seat"), "nobody else can come, and it does not say so");
        }

        [Test]
        public void The_settings_have_their_button_beside_the_others()
        {
            VisualElement[] buttons = { _view.Surprise, _view.Settings, _view.Button };
            for (int i = 0; i < buttons.Length; i++)
            {
                Rect box = buttons[i].worldBound, words = buttons[i].Q<Label>().worldBound;
                Assert.That(words.xMin > box.xMin + 3f && words.xMax < box.xMax - 3f, Is.True, buttons[i].Q<Label>().text);
                if (i > 0) Assert.That(box.xMin, Is.GreaterThan(buttons[i - 1].worldBound.xMax + 3f));
            }
            Click(_view.Surprise);
            Assert.That(_view.AsksSettings, Is.False);
            int wishes = _ear.Choices.Count;
            Click(_view.Settings);
            Assert.That((_view.AsksSettings, _ear.Choices.Count), Is.EqualTo((true, wishes)));
        }

        private void Type(string text)
        {
            foreach (char c in text) _page.List.Type(c);
            Draw();
        }

        private VisualElement Filter(string name) => _view.Asks.Filter(Enumerable.Range(0, _page.List.Filters.Count).Single(i => _page.List.Filters[i].Name == name));
        private bool Shown(string name) => _view.Tiles[At(name)].resolvedStyle.display != DisplayStyle.None;

        /// <summary>Runs until the window stands still.</summary>
        private void Settle()
        {
            for (int n = 1; n <= 60; n++) _view.Apply(_clock += 1 / 60.0);
            RuntimePanels.Layout();
        }

        private double _clock;

        [Test]
        public void All_that_can_be_asked_for_stands_over_the_tiles_and_a_click_asks()
        {
            ChooseAsk asks = _view.Asks;
            _page.List.Toggle(0); // so that the way back is there too
            Draw();
            var chips = new List<VisualElement> { asks.Search, asks.Clear };
            for (int s = 0; s < ChooseList.Sorts; s++) chips.Add(asks.SortBy((ChooseSort)s));
            for (int f = 0; f < _page.List.Filters.Count; f++) chips.Add(asks.Filter(f));
            for (int i = 0; i < chips.Count; i++)
            {
                Rect box = chips[i].worldBound, words = chips[i].Q<Label>().worldBound;
                string what = chips[i].Q<Label>().text;
                Assert.That(words.xMin > box.xMin + 3f && words.xMax < box.xMax - 3f && words.height <= box.height, Is.True, what);
                Assert.That(box.xMax <= _view.Tiles.Window.worldBound.xMax && box.yMax < _view.Tiles.Window.worldBound.yMin, Is.True, what);
                for (int j = 0; j < i; j++) Assert.That(box.Overlaps(chips[j].worldBound), Is.False, what);
                Assert.That(box.Overlaps(asks.Says.worldBound), Is.False, what);
            }
            Click(asks.Clear);
            Assert.That(asks.Clear.resolvedStyle.visibility, Is.EqualTo(Visibility.Hidden));
            Click(Filter("Support"));
            Click(Filter("Easy"));
            Assert.That((Shown("sorrel"), Shown("wren"), Shown("bram"), asks.Says.text), Is.EqualTo((true, false, false, $"4 of {_page.Count}")));
            Assert.That(Filter("Easy").resolvedStyle.borderTopColor, Is.EqualTo(OwnHudView.Gold));
            Click(asks.Clear);
            Assert.That((Shown("wren"), _page.List.IsNarrowed), Is.EqualTo((true, false)));
            Assert.That(_ear.Choices, Is.Empty, "to look for somebody is to choose nobody");
        }

        [Test]
        public void What_is_typed_finds_them_and_the_surprise_is_one_of_those()
        {
            Assert.That(_view.Asks.SearchText.text, Does.StartWith("Type to search"));
            Type("giant");
            Assert.That((_view.Asks.SearchText.text, Shown("tobias"), Shown("nell")), Is.EqualTo(("giant_", true, false)));
            Assert.That(_view.Tiles[At("brakka")].worldBound.y, Is.LessThan(_view.Tiles.Window.worldBound.y + 30f), "from the top on");
            Click(_view.Surprise);
            Assert.That(_page[_page.Looked].Definition.Races, Does.Contain(HollowCrown.Sim.Claimants.ClaimantRace.Giant));
            string looked = _view.Name.text;
            Type(" xx");
            Assert.That((_page.List.Count, _view.Name.text, _view.Asks.Says.text), Is.EqualTo((0, looked, "Nobody is like that")), "whoever is looked at stays");
            for (int i = 0; i < _page.Count; i++) Assert.That(_view.Tiles.TileAt(_view.Tiles[i].worldBound.center), Is.EqualTo(-1));
        }

        [Test]
        public void With_more_than_the_window_shows_the_wheel_and_the_bar_move_them()
        {
            ChooseTiles tiles = _view.Tiles;
            Type("giant");
            Assert.That((tiles.Most, tiles.Bar.resolvedStyle.display), Is.EqualTo((0f, DisplayStyle.None)), "these have room");
            Click(_view.Asks.Clear);
            Click(_view.Asks.SortBy(ChooseSort.Race));
            Assert.That((tiles.Most > 100f, tiles.Offset, tiles.Bar.resolvedStyle.display), Is.EqualTo((true, 0f, DisplayStyle.Flex)));
            Assert.That((tiles.Head(0).text, tiles.Head(3).text), Is.EqualTo(("Human", "Made")));
            Rect window = tiles.Window.worldBound;
            int last = _page.List[_page.List.Count - 1];
            Assert.That(tiles[last].worldBound.yMin, Is.GreaterThan(window.yMax));
            Assert.That(tiles.TileAt(tiles[last].worldBound.center), Is.EqualTo(-1), "out of the window it is not clicked on");

            tiles.Roll(-1f);
            Settle();
            Assert.That(tiles.Offset, Is.InRange(100f, 200f));
            tiles.Roll(-50f);
            Settle();
            Assert.That((tiles.Offset, tiles.TileAt(tiles[last].worldBound.center)), Is.EqualTo((tiles.Most, last)));
            Assert.That(tiles[last].worldBound.yMax, Is.EqualTo(window.yMax).Within(2f));
            Assert.That(tiles.Thumb.worldBound.yMax, Is.EqualTo(tiles.Bar.worldBound.yMax).Within(3f));

            Vector2 grip = tiles.Thumb.worldBound.center;
            tiles.Drag(grip, pressed: true, held: true);
            tiles.Drag(grip + new Vector2(300f, -2000f), pressed: false, held: true);
            Settle();
            Assert.That(tiles.Offset, Is.Zero, "held, it follows beside the bar too");
            tiles.Drag(grip, pressed: false, held: false);
            tiles.Drag(grip, pressed: false, held: true);
            Settle();
            Assert.That(tiles.Offset, Is.Zero, "let go");
            tiles.Drag(new Vector2(tiles.Bar.worldBound.center.x, tiles.Bar.worldBound.yMax - 3f), pressed: true, held: true);
            Settle();
            Assert.That(tiles.Offset, Is.EqualTo(tiles.Most));
            Click(_view.Asks.SortBy(ChooseSort.Name));
            Settle();
            Assert.That((tiles.Offset, tiles.Head(0).parent.resolvedStyle.display), Is.EqualTo((0f, DisplayStyle.None)), "another order begins at its top, and names have no heads");
        }

        [Test]
        public void A_surprise_out_of_sight_is_moved_to()
        {
            Click(_view.Asks.SortBy(ChooseSort.Race));
            Rect window = _view.Tiles.Window.worldBound;
            int hidden = 0;
            for (uint n = 0; n < 30; n++)
            {
                _view.Click(_view.Surprise.worldBound.center, _session, n * 2654435761u);
                Rect before = _view.Tiles[_page.Looked].worldBound;
                if (before.yMin < window.yMin || before.yMax > window.yMax) hidden++;
                Settle();
                Rect tile = _view.Tiles[_page.Looked].worldBound;
                Assert.That(tile.yMin >= window.yMin && tile.yMax <= window.yMax + 1f, Is.True, _view.Name.text);
            }
            Assert.That(hidden, Is.GreaterThan(0));
        }

        [Test]
        public void A_surprise_looks_at_somebody_free()
        {
            Click(_view.Surprise);
            Assert.That(_ear.Choices, Has.Count.EqualTo(1));
            Assert.That(_ear.Choices[0], Is.EqualTo((_page[_page.Looked].Definition.Id, false)));
            Assert.That(_page.By(_page.Looked), Is.EqualTo(Chooser.Nobody));
        }
    }
}
