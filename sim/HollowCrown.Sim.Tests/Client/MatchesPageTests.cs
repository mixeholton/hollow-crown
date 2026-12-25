using System;
using System.IO;
using System.Linq;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Harness;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The list of the matches one has played, and the buttons under one that is looked at.</summary>
public class MatchesPageTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static Replay _short = null!;
    private string _folder = null!;

    [OneTimeSetUp]
    public void RecordOnce() => _short = ReplayCommands.Record(Content, new SoakOptions { TeamSize = 3, MaxMinutes = 1 }, "");

    [SetUp]
    public void Folder() => Directory.CreateDirectory(_folder = Path.Combine(Path.GetTempPath(), "hc-matches-" + Guid.NewGuid().ToString("N")));

    [TearDown]
    public void Away() => Directory.Delete(_folder, true);

    private void Put(int day, string seat, MatchResult result, long end = 60, ulong? fingerprint = null, string who = "claimant.vesper")
    {
        var replay = new Replay { ContentFingerprint = fingerprint ?? Content.Fingerprint, Team1 = [who, "claimant.rook"], Team2 = ["claimant.kesh", "claimant.nell"], EndTick = end, Result = result };
        using FileStream file = File.Create(Path.Combine(_folder, $"2026-12-{day:00}_180509_{seat}.hcr"));
        replay.Write(file);
    }

    private MatchesPage Page() => new MatchesPage(new MatchShelf(_folder), Content);

    [Test]
    public void A_match_stands_there_with_how_it_went_whom_one_played_how_long_and_when()
    {
        Put(3, "1-1", MatchResult.Team1Won, 30 * 754);
        Put(26, "2-2", MatchResult.Team1Won);
        Put(5, "2-1", MatchResult.Draw);
        Put(4, "1-1", MatchResult.Team1Won, who: "claimant.gone");
        MatchesPage page = Page();
        Assert.That((page.Count, page.Shown, page.First, page.MayOlder, page.MayNewer), Is.EqualTo((4, 4, 0, false, false)));
        Assert.That(page.Summary, Is.EqualTo("4 matches, 2 won, 1 lost"));
        Assert.That(Enumerable.Range(0, 4).Select(i => (page[i].Result, page[i].Who)), Is.EqualTo(new[] { ("Defeat", "Nell"), ("Draw", "Kesh"), ("Victory", "claimant.gone"), ("Victory", "Lady Vesper") }));
        Assert.That((page[3].Length, page[3].When, page[3].Plays), Is.EqualTo(("12:34", "3 Dec 2026, 18:05", true)));
    }

    [Test]
    public void Without_any_it_says_how_they_come_there()
    {
        MatchesPage page = Page();
        Assert.That((page.Count, page.Shown, page.Summary, page.Open(0)), Is.EqualTo((0, 0, "None yet: every match you play to its end is kept here", (Film?)null)));
        int version = page.Version;
        Put(1, "1-1", MatchResult.Team1Won);
        page.Refresh();
        Assert.That((page.Count, page.Summary, page.Version != version), Is.EqualTo((1, "1 match, 1 won, 0 lost", true)));
    }

    [Test]
    public void Eight_stand_there_at_a_time_the_newest_first()
    {
        for (int day = 1; day <= 8; day++) Put(day, "1-1", MatchResult.Team1Won);
        Assert.That(Page().MayOlder, Is.False, "all of them stand there");
        for (int day = 9; day <= 17; day++) Put(day, "1-1", MatchResult.Team1Won);
        MatchesPage page = Page();
        Assert.That((page.Shown, page[0].When, page[7].When), Is.EqualTo((8, "17 Dec 2026, 18:05", "10 Dec 2026, 18:05")));
        int version = page.Version;
        page.Newer();
        Assert.That((page.First, page.Version), Is.EqualTo((0, version)));
        page.Older();
        Assert.That((page.First, page.MayNewer, page.MayOlder, page.Version != version), Is.EqualTo((8, true, true, true)));
        page.Older();
        Assert.That((page.First, page.Shown, page[0].When, page.MayOlder), Is.EqualTo((16, 1, "1 Dec 2026, 18:05", false)));
        page.Older();
        Assert.That(page.First, Is.EqualTo(16));
        page.Newer();
        Assert.That(page.First, Is.EqualTo(8));
        page.Refresh();
        Assert.That(page.First, Is.EqualTo(0));
    }

    [Test]
    public void A_match_is_opened_from_ones_own_seat_and_one_of_another_version_is_not()
    {
        Put(2, "1-1", MatchResult.Team1Won, fingerprint: 7);
        using (FileStream file = File.Create(Path.Combine(_folder, "2026-12-01_180509_2-3.hcr"))) _short.Write(file);
        MatchesPage page = Page();
        Assert.That((page[0].Plays, page[1].Plays, page.Open(0)), Is.EqualTo((false, true, (Film?)null)));
        Assert.That(page.Message, Is.EqualTo("This match cannot be shown. It was played with another version of the game"));
        Film film = page.Open(1)!;
        using Tape tape = film.Tape;
        Assert.That((film.Session.Team, film.Session.Pick, page.Message), Is.EqualTo((TeamId.Team2, 2, "")));
        Assert.That(SpinWait.SpinUntil(() => tape.Ready > 30, 20_000), Is.True, "it runs already");
        Assert.That((page.Open(-1), page.Open(2)), Is.EqualTo(((Film?)null, (Film?)null)));
        File.Delete(page[1].Match.File);
        Assert.That((page.Open(1), page.Message), Is.EqualTo(((Film?)null, "This match cannot be shown. It cannot be read")));
    }

    // ---------------- The buttons ----------------

    private static FilmDeck Deck(int ticks = 1800)
    {
        var tape = new Tape(Content, _short);
        while (tape.Ready < ticks) tape.Take();
        return new FilmDeck(Content, new Film(tape, TeamId.Team1, 1));
    }

    [Test]
    public void The_keys_stop_it_change_its_pace_and_go_ten_seconds()
    {
        FilmDeck deck = Deck();
        Assert.That((deck.Time, deck.Rate, deck.Share, deck.Ready, deck.Note), Is.EqualTo(("0:00 of 1:00", "1 x", 0f, 1f, "")));
        deck.Press(FilmKey.Forward);
        deck.Press(FilmKey.Forward);
        Assert.That((deck.Film.Tick, deck.Time, deck.Share), Is.EqualTo((600L, "0:20 of 1:00", 1f / 3f)));
        deck.Press(FilmKey.Back);
        Assert.That(deck.Film.Tick, Is.EqualTo(300));
        deck.Press(FilmKey.Faster);
        Assert.That(deck.Rate, Is.EqualTo("2 x"));
        deck.Press(FilmKey.Slower);
        deck.Press(FilmKey.Slower);
        Assert.That(deck.Rate, Is.EqualTo("0.5 x"));
        deck.Press(FilmKey.Pause);
        Assert.That((deck.Rate, deck.Film.IsPaused), Is.EqualTo(("Stopped", true)));
        deck.Press(FilmKey.Pause);
        Assert.That(deck.Film.IsPaused, Is.False);
        Assert.Throws<ArgumentOutOfRangeException>(() => deck.Press((FilmKey)99));
        deck.Go(0.5f);
        Assert.That(deck.Film.Tick, Is.EqualTo(900));
        deck.Go(7f);
        Assert.That(deck.Film.Tick, Is.EqualTo(1800));
        deck.Go(-1f);
        Assert.That(deck.Film.Tick, Is.EqualTo(1));
    }

    [Test]
    public void The_keys_go_round_all_who_played()
    {
        FilmDeck deck = Deck(5);
        string Name(string id) => HudText.ShortName(Content.Claimants.Get(id).Name);
        Assert.That((deck.Seat, deck.Who), Is.EqualTo((1, Name(_short.Team1[1]))));
        deck.Press(FilmKey.Next);
        deck.Press(FilmKey.Next);
        Assert.That((deck.Seat, deck.Film.Session.Team, deck.Film.Session.Pick, deck.Who), Is.EqualTo((3, TeamId.Team2, 0, Name(_short.Team2[0]))));
        deck.Sit(5);
        deck.Press(FilmKey.Next);
        Assert.That(deck.Seat, Is.EqualTo(0));
        deck.Press(FilmKey.Before);
        Assert.That((deck.Seat, deck.Who), Is.EqualTo((5, Name(_short.Team2[2]))));
        global::HollowCrown.Client.ClientSession there = deck.Film.Session;
        deck.Sit(5);
        Assert.That(deck.Film.Session, Is.SameAs(there), "it is there already");
    }

    [Test]
    public void It_says_when_it_waits_and_when_it_is_no_longer_the_match_that_was_played()
    {
        FilmDeck deck = Deck(10);
        Assert.That(deck.Ready, Is.EqualTo(10f / 1800f));
        deck.Press(FilmKey.Forward);
        Assert.That((deck.Film.Tick, deck.Time, deck.Note), Is.EqualTo((0L, "0:10 of 1:00", "One moment: it is not played that far yet")));

        var other = new Replay { ContentFingerprint = _short.ContentFingerprint, Seed = _short.Seed, Team1 = _short.Team1, Team2 = _short.Team2, EndTick = _short.EndTick, Result = _short.Result, FinalHash = _short.FinalHash };
        other.Checkpoints.AddRange(_short.Checkpoints); // and nobody gives an order
        var tape = new Tape(Content, other);
        while (tape.Take()) { }
        deck = new FilmDeck(Content, new Film(tape));
        long from = tape.StraysAt;
        Assert.That(from, Is.GreaterThan(0));
        deck.Film.Go(from - 1);
        Assert.That(deck.Note, Is.Empty);
        deck.Film.Go(from);
        Assert.That(deck.Note, Is.EqualTo($"The game has changed since: from about {HudText.Clock(from / 30.0)} on it did not go like this"));
        string note = deck.Note;
        Assert.That(deck.Note, Is.SameAs(note), "not made anew each frame");
    }
}
