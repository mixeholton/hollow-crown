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

        private void Click(VisualElement on)
        {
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
                VisualElement tile = _view.Tile(i);
                Label name = tile.Q<Label>();
                Assert.That(name.text, Is.EqualTo(_page[i].Name));
                Assert.That(name.MeasureTextSize(name.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x, Is.LessThan(tile.contentRect.width), name.text);
                Assert.That(name.worldBound.yMax, Is.LessThanOrEqualTo(tile.worldBound.yMax), name.text);
                Assert.That(tile.Q<Image>().image, Is.SameAs(_portraits.Small(_page[i].Definition.Id)).And.Not.Null);
                Assert.That(whole.Contains(tile.worldBound.min) && whole.Contains(tile.worldBound.max), Is.True, name.text);
                Assert.That(_view.TileAt(tile.worldBound.center), Is.EqualTo(i));
                Assert.That(tile.worldBound.Overlaps(_view.Portrait.worldBound), Is.False);
                for (int j = 0; j < i; j++) Assert.That(tile.worldBound.Overlaps(_view.Tile(j).worldBound), Is.False, $"{name.text} and {_page[j].Name}");
            }
            Assert.That(_view.TileAt(_view.Button.worldBound.center), Is.EqualTo(-1));
        }

        [Test]
        public void What_is_said_of_each_of_them_has_room()
        {
            for (int i = 0; i < _page.Count; i++)
            {
                _page.Look(i, _session);
                Draw();
                string who = _page[i].Name;
                Assert.That((_view.Name.text, _view.Title.text, _view.Strengths.text), Is.EqualTo((who, _page[i].Title, _page[i].Strengths)));
                Assert.That(_view.Against.worldBound.yMax, Is.LessThanOrEqualTo(_view.Portrait.worldBound.yMax), who);
                Assert.That(_view.Craft.text, Is.Not.Empty, who);
                for (int s = 0; s < 4; s++)
                {
                    Label words = _view.AbilityWords(s), name = _view.AbilityName(s);
                    Assert.That((name.text, words.text), Is.Not.EqualTo(("", "")), $"{who} {s}");
                    Assert.That(words.worldBound.yMax, Is.LessThanOrEqualTo(words.parent.worldBound.yMax), $"{who}: {words.text}");
                    Assert.That(name.worldBound.xMax, Is.LessThanOrEqualTo(words.parent.worldBound.xMax), $"{who}: {name.text}");
                    Assert.That(words.parent.worldBound.yMax, Is.LessThanOrEqualTo(_view.Note.worldBound.yMin));
                }
            }
        }

        [Test]
        public void A_click_on_a_tile_leans_to_them_and_the_button_is_the_last_word()
        {
            Click(_view.Tile(At("nell")));
            Assert.That((_view.Name.text, _view.ButtonText.text), Is.EqualTo(("Nell", "Play as Nell")));
            Click(_view.Button);
            Assert.That(_ear.Choices, Is.EqualTo(new[] { ("claimant.nell", false), ("claimant.nell", true) }));
        }

        [Test]
        public void Who_is_taken_can_be_read_about_and_not_chosen()
        {
            int rook = At("rook"), wren = At("wren");
            Assert.That((_view.Tile(rook).resolvedStyle.opacity, _view.Tile(wren).resolvedStyle.opacity, _view.Tile(At("nell")).resolvedStyle.opacity), Is.EqualTo((0.45f, 0.45f, 1f)));
            Color foe = _view.Tile(rook).resolvedStyle.borderTopColor, friend = _view.Tile(wren).resolvedStyle.borderTopColor;
            Assert.That((foe.r > foe.b, friend.b > friend.r), Is.EqualTo((true, true)));
            Click(_view.Tile(rook));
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
            _view.Screen.RemoveFromHierarchy();
            _view = new ChooseView(_document.rootVisualElement, _page, _portraits, new UnitLooks(Content, Wire), _keys, _copied.Add);
            _page.Update(_session);
            for (int n = 0; n < 30 && !_view.IsWhole; n++) Draw();
            Draw();
            SeatsStrip strip = _view.Strip;
            Assert.That((strip.CodeText.text, strip.Words(0).text, strip.Words(1).text, strip.Words(3).text, strip.Words(6).text), Is.EqualTo((RoomCode.ToText(1234567), "you", "bot", "", "...")));
            Assert.That(strip.Picture(3).image, Is.SameAs(_portraits.Small("claimant.wren")).And.Not.Null);
            Rect whole = _view.Screen.worldBound;
            var parts = new List<VisualElement> { _view.Head, strip.Code, strip.Hint, _view.Portrait };
            for (int i = 0; i < 10; i++) parts.Add(strip.Seat(i));
            for (int i = 0; i < _page.Count; i++) parts.Add(_view.Tile(i));
            for (int i = 0; i < parts.Count; i++)
            {
                Assert.That(whole.Contains(parts[i].worldBound.min) && whole.Contains(parts[i].worldBound.max), Is.True, i.ToString());
                for (int j = 0; j < i && i < 14 + _page.Count; j++) Assert.That(parts[i].worldBound.Overlaps(parts[j].worldBound), Is.False, $"{i} and {j}");
            }
            foreach (Label label in new[] { strip.Over, strip.CodeText }) Assert.That(label.worldBound.xMax, Is.LessThanOrEqualTo(strip.Seat(0).worldBound.xMin), label.text);

            Click(strip.Seat(3));
            Click(strip.Seat(0));
            Assert.That(_ear.Wishes, Is.Empty, "taken");
            Click(strip.Seat(7));
            Click(strip.Seat(4));
            Assert.That(_ear.Wishes, Is.EqualTo(new[] { (TeamId.Team2, 2), (TeamId.Team1, 4) }));
            Click(strip.Code);
            Assert.That((_copied.Single(), strip.Over.text), Is.EqualTo((RoomCode.ToText(1234567), "Copied")));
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
