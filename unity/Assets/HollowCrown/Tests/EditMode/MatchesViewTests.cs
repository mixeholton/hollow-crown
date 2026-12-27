using System;
using System.IO;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Sim;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The list of the matches one has played and the buttons under one that is looked at, as they are laid out and
    /// clicked. What they do is tested with the client; how they look is for the pictures (tools/unity.sh shot choose, tools/play.sh --film --check).
    /// </summary>
    public class MatchesViewTests
    {
        private string _folder = "";
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private Tape? _tape;

        [SetUp]
        public void SetUp()
        {
            Directory.CreateDirectory(_folder = Path.Combine(Application.temporaryCachePath, "matches-" + Guid.NewGuid().ToString("N")));
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _settings.targetTexture = _target = new RenderTexture(1920, 1080, 0);
        }

        [TearDown]
        public void TearDown()
        {
            _tape?.Dispose();
            _tape = null;
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            Directory.Delete(_folder, true);
        }

        private static Sim.Setup.GameContent? _content;
        private static Sim.Setup.GameContent Content => _content ??= ContentSource.Load();

        private static Replay Match(int seconds, bool old = false) => new Replay
        {
            ContentFingerprint = Content.Fingerprint + (old ? 1UL : 0UL), Seed = 3, Team1 = new[] { "claimant.vesper", "claimant.brakka", "claimant.rook" },
            Team2 = new[] { "claimant.quill", "claimant.grael", "claimant.nell" }, EndTick = seconds * SimInfo.TicksPerSecond, Result = MatchResult.Team1Won,
        };

        private void Put(int day, string seat, bool old = false)
        {
            using FileStream file = File.Create(Path.Combine(_folder, $"2026-12-{day:00}_180509_{seat}.hcr"));
            Match(10 * day, old).Write(file);
        }

        private static void Apart(VisualElement within, params VisualElement[] boxes)
        {
            Rect whole = within.worldBound;
            for (int i = 0; i < boxes.Length; i++)
            {
                Assert.That(boxes[i].worldBound.width > 0f && whole.Contains(boxes[i].worldBound.min) && whole.Contains(boxes[i].worldBound.max), Is.True, i.ToString());
                for (int j = 0; j < i; j++) Assert.That(boxes[i].worldBound.Overlaps(boxes[j].worldBound), Is.False, $"{i} and {j}");
            }
        }

        [Test]
        public void The_matches_stand_there_and_a_click_opens_one()
        {
            for (int day = 1; day <= 11; day++) Put(day, day == 11 ? "2-2" : "1-1", old: day == 10);
            var page = new MatchesPage(new MatchShelf(_folder), Content);
            var view = new MatchesView(_document.rootVisualElement, page);
            void Draw()
            {
                view.Apply();
                RuntimePanels.Layout();
            }
            Draw();
            var boxes = new VisualElement[MatchesPage.Rows + 5];
            for (int i = 0; i < MatchesPage.Rows; i++) boxes[i] = view.Row(i);
            (boxes[8], boxes[9], boxes[10], boxes[11], boxes[12]) = (view.Summary, view.Message, view.Back, view.Newer, view.Older);
            Assert.That(view.Click(view.Row(1).worldBound.center, out bool back), Is.Null);
            Draw();
            Assert.That((back, view.Message.text), Is.EqualTo((false, "This match cannot be shown. It was played with another version of the game")));
            Apart(view.Screen, boxes);
            view.Screen.Query<Label>().ForEach(label => Assert.That(label.worldBound.xMax <= label.parent.worldBound.xMax + 0.5f && label.worldBound.yMax <= label.parent.worldBound.yMax + 0.5f, Is.True, label.text));
            Assert.That((view.Row(0).resolvedStyle.opacity, view.Row(1).resolvedStyle.opacity), Is.EqualTo((1f, 0.5f)));
            Assert.That(view.Summary.text, Is.EqualTo("11 matches, 10 won, 1 lost"));

            Film film = view.Click(view.Row(0).worldBound.center, out _)!;
            _tape = film.Tape;
            Assert.That((film.Session.Team, film.Session.Pick), Is.EqualTo((TeamId.Team2, 1)));

            view.Click(view.Older.worldBound.center, out _);
            Draw();
            Assert.That((page.First, view.Row(2).resolvedStyle.display, view.Row(3).resolvedStyle.display), Is.EqualTo((8, DisplayStyle.Flex, DisplayStyle.None)));
            Assert.That(view.Click(new Vector2(view.Row(0).worldBound.center.x, 270f + 5 * 68f + 20f), out _), Is.Null, "nothing stands there now");
            view.Click(view.Newer.worldBound.center, out _);
            Assert.That(page.First, Is.Zero);
            view.Click(view.Back.worldBound.center, out back);
            Assert.That(back, Is.True);
            Color plain = view.Back.style.borderTopColor.value;
            view.Point(view.Back.worldBound.center);
            Draw();
            Assert.That(view.Back.style.borderTopColor.value, Is.Not.EqualTo(plain));
        }

        [Test]
        public void The_bar_of_a_film_does_what_its_buttons_say()
        {
            _tape = new Tape(Content, Match(40));
            while (_tape.Ready < 900) _tape.Take();
            var deck = new FilmDeck(Content, new Film(_tape));
            var view = new FilmView(_document.rootVisualElement, deck);
            void Click(Vector2 at)
            {
                view.Click(at);
                view.Apply();
                RuntimePanels.Layout();
            }
            view.Apply();
            RuntimePanels.Layout();
            var boxes = new VisualElement[7 + 6];
            for (int i = 0; i < 7; i++) boxes[i] = view.Button((FilmKey)i);
            (boxes[7], boxes[8], boxes[9], boxes[10], boxes[11]) = (view.Who, view.Rate, view.Track, view.Time, view.Hint);
            boxes[12] = view.Settings;
            Apart(view.Bar, boxes);
            Assert.That((view.Who.text, view.Rate.text, view.Time.text, view.Note.text), Is.EqualTo(("Lady Vesper", "1 x", "0:00 of 0:40", "")));

            Click(view.Button(FilmKey.Forward).worldBound.center);
            Assert.That((deck.Film.Tick, view.Time.text), Is.EqualTo((300L, "0:10 of 0:40")));
            Rect track = view.Track.worldBound;
            Click(new Vector2(track.xMin + track.width / 2f, track.center.y));
            Assert.That((double)deck.Film.Tick, Is.EqualTo(600.0).Within(2.0));
            Assert.That((double)view.Track[1].worldBound.width, Is.EqualTo(track.width / 2.0).Within(1.0));
            Assert.That((double)view.Track[0].worldBound.width, Is.EqualTo(track.width * 0.75).Within(1.0));
            Click(view.Button(FilmKey.Next).worldBound.center);
            Assert.That(view.Who.text, Is.EqualTo(deck.Who).And.Not.EqualTo("Lady Vesper"));
            Click(view.Button(FilmKey.Pause).worldBound.center);
            Assert.That((view.Rate.text, view.Button(FilmKey.Pause).Q<Label>().text), Is.EqualTo(("Stopped", "Go on")));
            Click(new Vector2(track.xMax - 2f, track.center.y));
            Assert.That(view.Note.text, Does.StartWith("One moment"));
            Click(view.Bar.worldBound.min + new Vector2(3f, 3f));
            Assert.That((deck.Film.IsWaiting, view.AsksSettings), Is.EqualTo((true, false)), "no button there");
            Click(view.Settings.worldBound.center);
            Assert.That(view.AsksSettings, Is.True);

            Rect before = view.Bar.worldBound, note = view.Note.worldBound;
            view.StandOver(before.yMax + FilmView.Gap + 5f);
            RuntimePanels.Layout();
            Assert.That(view.Bar.worldBound, Is.EqualTo(before), "there is room");
            view.StandOver(before.yMax - 20f);
            RuntimePanels.Layout();
            Assert.That((view.Bar.worldBound.yMax, view.Note.worldBound.yMin - view.Bar.worldBound.yMin), Is.EqualTo((before.yMax - 20f - FilmView.Gap, note.yMin - before.yMin)));
        }

        [Test]
        public void A_film_is_drawn_as_a_match_and_a_match_that_is_over_is_kept()
        {
            _tape = new Tape(Content, Match(20));
            while (_tape.Take()) { }
            var film = new Film(_tape, TeamId.Team2, 1);
            using (var connection = new ClientConnection(Content, film))
            {
                Assert.That(connection.Frame(film.Now), Is.False);
                Assert.That(connection.Notice.IsNone, Is.True, "nobody is waited for");
                bool drawn = false;
                for (int i = 0; i < 60; i++)
                {
                    film.Advance(1.0 / 60.0);
                    drawn = connection.Frame(film.Now);
                }
                Assert.That((drawn, connection.Link.InputsSent, connection.Scene.Find(film.Session.Claimant) >= 0, connection.Link.View.Team), Is.EqualTo((true, 0, true, TeamId.Team2)));
            }

            string shelf = Path.Combine(_folder, "shelf");
            using var over = new ClientConnection(Content, "127.0.0.1", 47999, TeamId.Team1, 0, null, null, shelf);
            var bytes = new byte[HollowCrown.Net.Welcome.MaxBytes];
            var writer = new HollowCrown.Net.BitWriter(bytes);
            new HollowCrown.Net.Welcome { Team = TeamId.Team1, Claimant = new UnitId(3, 1), Token = 9 }.Write(writer);
            over.Session.OnConnected();
            over.Session.OnReceived(bytes, writer.ByteCount);
            byte[] message = HollowCrown.Net.Recording.Pack(Match(5))!;
            over.Session.OnReceived(message, message.Length);
            over.Frame(0);
            over.Frame(0.1);
            Assert.That(new MatchShelf(shelf).Look(9).Count, Is.EqualTo(1));
        }
    }
}
