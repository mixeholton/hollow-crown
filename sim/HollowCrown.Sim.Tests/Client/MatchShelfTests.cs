using System;
using System.IO;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The matches a player has played, kept as files.</summary>
public class MatchShelfTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly DateTime When = new DateTime(2026, 12, 26, 18, 5, 9);
    private string _folder = null!;

    private sealed class Nowhere : IClientTransport
    {
        public void Send(byte[] data, int count, bool reliable) { }
    }

    [SetUp]
    public void Folder() => _folder = Path.Combine(Path.GetTempPath(), "hc-shelf-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void Away()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private static Replay Match(MatchResult result = MatchResult.Team1Won, long end = 1830) => new Replay
    {
        ContentFingerprint = 5, Seed = 1, Team1 = ["claimant.vesper", "claimant.rook"], Team2 = ["claimant.kesh", "claimant.hugh"], EndTick = end, Result = result,
    };

    /// <summary>A client in a seat, to whom a server has sent this match's recording.</summary>
    private static ClientSession Given(TeamId team, int pick, Replay? replay)
    {
        var session = new ClientSession(Wire, new Nowhere(), team, pick);
        session.OnConnected();
        var bytes = new byte[Welcome.MaxBytes];
        var w = new BitWriter(bytes);
        new Welcome { Team = team, Pick = pick, Claimant = new UnitId(3, 1), Token = 9 }.Write(w);
        session.OnReceived(bytes, w.ByteCount);
        if (replay == null) return session;
        byte[] message = Recording.Pack(replay)!;
        session.OnReceived(message, message.Length);
        return session;
    }

    [Test]
    public void A_match_is_kept_once_and_found_again_with_ones_seat_and_how_it_went()
    {
        var shelf = new MatchShelf(_folder);
        Assert.That(shelf.Look(10), Is.Empty, "no folder yet");
        Assert.That((shelf.Keep(Given(TeamId.Team2, 1, null), When), Directory.Exists(_folder)), Is.EqualTo(((string?)null, false)), "nothing sent, nothing kept");
        ClientSession mine = Given(TeamId.Team2, 1, Match());
        string file = shelf.Keep(mine, When)!;
        Assert.That(Path.GetFileName(file), Is.EqualTo("2026-12-26_180509_2-2.hcr"));
        Assert.That(shelf.Keep(mine, When.AddSeconds(1)), Is.Null);
        ShelvedMatch match = shelf.Look(10).Single();
        Assert.That((match.File, match.When, match.Team, match.Pick), Is.EqualTo((file, When, TeamId.Team2, 1)));
        Assert.That((match.Claimant, match.Won, match.IsDraw, match.Seconds), Is.EqualTo(("claimant.hugh", false, false, 61)));
        Assert.That(MatchShelf.Open(file).EndTick, Is.EqualTo(1830));
    }

    [TestCase(TeamId.Team1, MatchResult.Team1Won, true, false)]
    [TestCase(TeamId.Team1, MatchResult.Team2Won, false, false)]
    [TestCase(TeamId.Team2, MatchResult.Team2Won, true, false)]
    [TestCase(TeamId.Team1, MatchResult.Draw, false, true)]
    [TestCase(TeamId.Team1, MatchResult.Ongoing, false, false)]
    public void Who_won_is_told_from_ones_own_side(TeamId team, MatchResult result, bool won, bool draw)
    {
        var shelf = new MatchShelf(_folder);
        shelf.Keep(Given(team, 0, Match(result)), When);
        ShelvedMatch match = shelf.Look(1).Single();
        Assert.That((match.Won, match.IsDraw, match.Claimant), Is.EqualTo((won, draw, team == TeamId.Team1 ? "claimant.vesper" : "claimant.kesh")));
    }

    [Test]
    public void Only_the_first_recording_counts()
    {
        ClientSession session = Given(TeamId.Team1, 0, Match());
        byte[] first = session.Recording!, again = Recording.Pack(Match(end: 60))!;
        session.OnReceived(again, again.Length);
        Assert.That(session.Recording, Is.SameAs(first));
    }

    [Test]
    public void The_newest_come_first_and_no_more_than_asked_for()
    {
        var shelf = new MatchShelf(_folder);
        foreach (int days in new[] { 3, 40, 0, 12 }) shelf.Keep(Given(TeamId.Team1, 0, Match(end: 30 * (days + 1))), When.AddDays(days));
        Assert.That(shelf.Look(10).Select(m => m.Seconds), Is.EqualTo(new[] { 41, 13, 4, 1 }));
        Assert.That(shelf.Look(2).Select(m => m.Seconds), Is.EqualTo(new[] { 41, 13 }));
    }

    [Test]
    public void What_is_no_match_is_passed_over()
    {
        var shelf = new MatchShelf(_folder);
        string good = shelf.Keep(Given(TeamId.Team1, 1, Match()), When)!;
        byte[] bytes = File.ReadAllBytes(good);
        foreach (string name in new[] { "holiday", "2026-12-26_180509_3-1", "2026-12-26_180509_0-1", "2026-12-26_180509_1-0", "2026-12-26_180509_1-3", "2026-13-26_180509_1-1", "2026-12-26_180509x1-1", "2026-12-26_180509_1x1" })
            File.WriteAllBytes(Path.Combine(_folder, name + ".hcr"), bytes);
        File.WriteAllBytes(Path.Combine(_folder, "2026-12-27_180509_1-1.hcr"), []);
        File.WriteAllBytes(Path.Combine(_folder, "2026-12-28_180509_1-1.hcr"), bytes.Take(30).ToArray());
        File.WriteAllText(Path.Combine(_folder, "2026-12-29_180509_1-1.hcr"), "not a match");
        Assert.That(shelf.Look(99).Select(m => m.File), Is.EqualTo(new[] { good }));
        foreach (string bad in new[] { "2026-12-27_180509_1-1.hcr", "2026-12-28_180509_1-1.hcr", "2026-12-29_180509_1-1.hcr", "gone.hcr" })
            Assert.That(Assert.Throws<InvalidDataException>(() => MatchShelf.Open(Path.Combine(_folder, bad)), bad)!.Message, Is.EqualTo(bad == "gone.hcr" ? "It cannot be read" : "It is damaged, or from another version of the game"));
    }

    [Test]
    public void A_folder_that_cannot_be_written_costs_nothing()
    {
        File.WriteAllText(_folder, "a file where the folder should be");
        try
        {
            var shelf = new MatchShelf(_folder);
            Assert.That(shelf.Failed, Is.False);
            Assert.That(shelf.Keep(Given(TeamId.Team1, 0, Match()), When), Is.Null);
            Assert.That((shelf.Failed, shelf.Look(5).Count), Is.EqualTo((true, 0)));
            File.Delete(_folder);
            Assert.That((shelf.Keep(Given(TeamId.Team1, 0, Match()), When) != null, shelf.Failed), Is.EqualTo((true, false)));
        }
        finally
        {
            if (File.Exists(_folder)) File.Delete(_folder);
        }
    }
}
