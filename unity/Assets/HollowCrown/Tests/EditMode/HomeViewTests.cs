using System;
using System.IO;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The page private matches are opened and joined on, as it is laid out and clicked. What each button asks for is
    /// tested with the client; how it looks is for the picture (tools/unity.sh shot choose).
    /// </summary>
    public class HomeViewTests
    {
        private string _folder = "";
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private HomePage _page = null!;
        private HomeView _view = null!;

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Application.temporaryCachePath, "home-" + Guid.NewGuid().ToString("N"));
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _settings.targetTexture = _target = new RenderTexture(1920, 1080, 0);
            _page = new HomePage(Memory());
            _view = new HomeView(_document.rootVisualElement, _page);
            Draw();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private SeatMemory Memory() => SeatMemory.OfLobby(_folder, "here", 1);

        private void Remember()
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(Memory().File, "here\n1f\nWXKPT");
            _page.Back(Memory(), "");
            Draw();
        }

        private void Draw()
        {
            _view.Apply();
            RuntimePanels.Layout();
        }

        private MatchWish? Click(VisualElement on)
        {
            MatchWish? wish = _view.Click(on.worldBound.center, out bool quit);
            Assert.That(quit, Is.EqualTo(on == _view.Quit));
            Draw();
            return wish;
        }

        /// <summary>A game nobody gave a server's address to: the page says so, and what is said has its room.</summary>
        [Test]
        public void Without_a_server_for_friends_it_says_what_it_takes_and_takes_no_code()
        {
            Assert.That(_view.Asked.text, Does.StartWith("Type or paste"));
            _document.rootVisualElement.Clear();
            _page = new HomePage(Memory(), friends: false);
            _view = new HomeView(_document.rootVisualElement, _page);
            Draw();
            Assert.That((_view.Asked.text.Contains("server.txt"), _view.Said.text), Is.EqualTo((true, "With bots, on this computer: four on your side and five against you. Practice is you alone, against dummies.")));
            Assert.That(_view.Asked.worldBound.yMax, Is.LessThan(_view.LetterBox(0).worldBound.yMin));
            Assert.That((Click(_view.Join), _view.LetterBox(0).resolvedStyle.borderTopColor), Is.EqualTo(((MatchWish?)null, _view.LetterBox(1).resolvedStyle.borderTopColor)));
            Assert.That(Click(_view.Open)!.Value.Room, Is.Zero);
        }

        [Test]
        public void Everything_has_its_place_and_room()
        {
            Remember();
            _page.Report();
            Draw();
            Assert.That(_view.Message.MeasureTextSize(_view.Message.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x, Is.LessThan(_view.Message.worldBound.width), "in one line");
            _page.Open();
            _page.Tell("No match has this code. It is mistyped, or the match is over: ask your friend for it again");
            Draw();
            Rect whole = _view.Screen.worldBound;
            Assert.That((whole.width, whole.height), Is.EqualTo((1920f, 1080f)));
            var boxes = new[]
            {
                _view.Called, _view.Open, _view.Practice, _view.Learn, _view.Join, _view.Return, _view.Quit, _view.Matches, _view.Settings, _view.Credits, _view.Report, _view.Said, _view.Message, _view.Stop, _view.Bots(BotTier.Easy), _view.Bots(BotTier.Medium), _view.Bots(BotTier.Hard),
                _view.LetterBox(0), _view.LetterBox(1), _view.LetterBox(2), _view.LetterBox(3), _view.LetterBox(4),
            };
            for (int i = 0; i < boxes.Length; i++)
            {
                Assert.That(boxes[i].worldBound.width > 0f && whole.Contains(boxes[i].worldBound.min) && whole.Contains(boxes[i].worldBound.max), Is.True, i.ToString());
                for (int j = 0; j < i; j++) Assert.That(boxes[i].worldBound.Overlaps(boxes[j].worldBound), Is.False, $"{i} and {j}");
            }
            _view.Screen.Query<Label>().ForEach(label =>
            {
                Rect parent = label.parent.worldBound;
                Assert.That(label.worldBound.xMax <= parent.xMax + 0.5f && label.worldBound.yMax <= parent.yMax + 0.5f, Is.True, label.text);
            });
        }

        [Test]
        public void The_name_is_typed_after_a_click_and_said_by_a_click_elsewhere()
        {
            Assert.That(_view.CalledWords.text, Is.EqualTo("Click to type your name"));
            Click(_view.Called);
            foreach (char c in new string('W', 20)) _page.Type(c);
            Draw();
            Assert.That(_view.CalledWords.text, Is.EqualTo(new string('W', 16) + "_"));
            Assert.That(_view.Letter(0).text, Is.Empty);
            Click(_view.Message);
            Assert.That((_page.IsNaming, _view.CalledWords.text), Is.EqualTo((false, "Your name: " + new string('W', 16))));
            Rect box = _view.Called.worldBound, words = _view.CalledWords.worldBound;
            Assert.That(words.xMin >= box.xMin && words.xMax <= box.xMax, Is.True, "the widest there is");
            Click(_view.Called);
            Assert.That(Click(_view.Open), Is.Not.Null, "one click does both");
            Assert.That(_page.IsNaming, Is.False);
        }

        [Test]
        public void A_match_is_opened_with_the_bots_that_are_chosen()
        {
            Assert.That(Click(_view.Bots(BotTier.Hard)), Is.Null);
            Color chosen = _view.Bots(BotTier.Hard).resolvedStyle.borderTopColor;
            Assert.That(_view.Bots(BotTier.Medium).resolvedStyle.borderTopColor, Is.Not.EqualTo(chosen));
            MatchWish wish = Click(_view.Open)!.Value;
            Assert.That((wish.Room, wish.Bots, _view.Message.text), Is.EqualTo((0u, BotTier.Hard, "Opening a match")));
            Assert.That((Click(_view.Open), _view.Stop.resolvedStyle.display), Is.EqualTo(((MatchWish?)null, DisplayStyle.Flex)), "asked already");
            _page.Back(Memory(), "");
            Draw();
            Assert.That(_view.Stop.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void A_match_to_practise_in_is_opened_with_a_button_of_its_own()
        {
            MatchWish wish = Click(_view.Practice)!.Value;
            Assert.That((wish.Practice, wish.Room, _view.Message.text, Click(_view.Practice)), Is.EqualTo((true, 0u, "Opening a practice match", (MatchWish?)null)));
            _page.Back(Memory(), "");
            Draw();
            MatchWish open = Click(_view.Open)!.Value;
            Assert.That((open.Practice, open.Lessons, wish.Lessons), Is.EqualTo((false, false, false)));
            _page.Back(Memory(), "");
            Draw();
            MatchWish learn = Click(_view.Learn)!.Value;
            Assert.That((learn.Practice, learn.Lessons, _view.Message.text), Is.EqualTo((true, true, "Opening the tutorial")));
        }

        [Test]
        public void The_letters_stand_in_their_boxes_and_a_whole_code_joins()
        {
            foreach (char c in "bcdf") _page.Type(c);
            Draw();
            Assert.That((_view.Letter(0).text, _view.Letter(3).text, _view.Letter(4).text), Is.EqualTo(("B", "F", "")));
            Assert.That(Click(_view.Join), Is.Null);
            _page.Type('g');
            Draw();
            Assert.That(_view.Letter(4).text, Is.EqualTo("G"));
            Assert.That(RoomCode.ToText(Click(_view.Join)!.Value.Room), Is.EqualTo("BCDFG"));
        }

        [Test]
        public void The_way_back_is_there_only_when_there_is_a_match_to_go_back_to()
        {
            Assert.That(_view.Return.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(_view.Click(new Vector2(960f, 830f), out _), Is.Null);
            Remember();
            Assert.That((_view.Return.resolvedStyle.display, _view.ReturnWords.text), Is.EqualTo((DisplayStyle.Flex, "Back to your match WXKPT")));
            MatchWish wish = Click(_view.Return)!.Value;
            Assert.That((RoomCode.ToText(wish.Room), wish.Token), Is.EqualTo(("WXKPT", 0x1fUL)));
        }

        [Test]
        public void A_report_has_its_button_only_when_there_is_one()
        {
            Vector2 there = new Vector2(1400f, 1016f);
            Assert.That(_view.Report.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            _page.Report();
            Draw();
            Assert.That((_view.Report.resolvedStyle.display, _view.Report.worldBound.Contains(there), _view.Message.text.Contains("nothing was sent")), Is.EqualTo((DisplayStyle.Flex, true, true)));
            Color before = _view.Report.resolvedStyle.borderTopColor;
            _view.Point(there);
            Draw();
            Assert.That(_view.Report.resolvedStyle.borderTopColor, Is.Not.EqualTo(before));
            Assert.That((Click(_view.Report), _page.HasReport), Is.EqualTo(((MatchWish?)null, true)), "the page's owner shows it");
            _page.TakeReport();
            Draw();
            Assert.That(_view.Report.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        }

        [Test]
        public void What_the_pointer_rests_on_lights_up_and_the_last_button_leaves_the_game()
        {
            Color before = _view.Open.resolvedStyle.borderTopColor;
            _view.Point(_view.Open.worldBound.center);
            Draw();
            Assert.That(_view.Open.resolvedStyle.borderTopColor, Is.Not.EqualTo(before));
            _view.Point(null);
            Draw();
            Assert.That(_view.Open.resolvedStyle.borderTopColor, Is.EqualTo(before));
            Assert.That(Click(_view.Quit), Is.Null);
        }
    }
}
