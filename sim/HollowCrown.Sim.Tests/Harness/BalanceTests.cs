using System.Linq;
using HollowCrown.Harness;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Harness;

/// <summary>The balance report (docs/BLUEPRINT.md §6.3): win rates per map side, Claimant and Regalia, and what it flags.</summary>
public class BalanceTests
{
    private static MatchReport Match(MatchResult result, params Seat[] seats)
    {
        var m = new MatchReport { Result = result };
        m.Seats.AddRange(seats);
        return m;
    }

    private static Seat One(string claimant, params string[] regalia) => new Seat(claimant, TeamId.Team1, regalia);
    private static Seat Two(string claimant, params string[] regalia) => new Seat(claimant, TeamId.Team2, regalia);

    [Test]
    public void A_Claimant_wins_the_matches_its_team_wins_and_unfinished_matches_do_not_count()
    {
        Balance b = Balance.Of(new[]
        {
            Match(MatchResult.Team1Won, One("a"), Two("b")),
            Match(MatchResult.Team2Won, One("b"), Two("a")),
            Match(MatchResult.Team2Won, One("a"), Two("b")),
            Match(MatchResult.Ongoing, One("a"), Two("b")),
        });
        Assert.That(b.Matches, Is.EqualTo(3));
        Assert.That(b.Claimants.Select(c => (c.Id, c.Won, c.Played)), Is.EqualTo(new[] { ("a", 2, 3), ("b", 1, 3) }));
        Assert.That((b.Side.Won, b.Side.Played), Is.EqualTo((1, 3)), "team 1 won one of three");
    }

    [Test]
    public void A_Regalia_counts_once_for_each_Claimant_that_ended_with_it()
    {
        Balance b = Balance.Of(new[]
        {
            Match(MatchResult.Team1Won, One("a", "boots", "boots", "sword"), Two("b", "boots")),
            Match(MatchResult.Team1Won, One("b"), Two("a", "sword")),
        });
        Assert.That(b.Regalia.Select(r => (r.Id, r.Won, r.Played)), Is.EqualTo(new[] { ("boots", 1, 2), ("sword", 1, 2) }));
    }

    [TestCase(22, true, true)]
    [TestCase(21, true, false)] // 66%, but five from even is under two standard deviations of 32 coin flips
    [TestCase(18, true, false)] // 56%: just outside
    [TestCase(17, false, false)]
    [TestCase(15, false, false)]
    [TestCase(14, true, false)] // 44%: just outside
    [TestCase(11, true, false)]
    [TestCase(10, true, true)]
    public void It_flags_what_is_outside_the_band_and_beyond_the_noise(int won, bool outside, bool flagged)
    {
        WinRate r = Balance.Of(Enumerable.Range(0, 32).Select(i => Match(i < won ? MatchResult.Team1Won : MatchResult.Team2Won, One("x"))))
            .Claimants.Single();
        Assert.That((r.Won, r.Played), Is.EqualTo((won, 32)));
        Assert.That((r.OutsideBand, r.Flagged), Is.EqualTo((outside, flagged)));
    }

    [Test]
    public void The_report_lists_side_Claimants_and_Regalia_and_counts_the_flags()
    {
        var matches = Enumerable.Range(0, 32).Select(i => Match(i < 24 ? MatchResult.Team1Won : MatchResult.Team2Won,
            One("claimant.strong", "regalia.boots"), Two(i % 2 == 0 ? "claimant.weak" : "claimant.other"))).ToArray();
        string report = Balance.Of(matches).Report();
        Assert.That(report, Does.Contain("Map side"));
        Assert.That(report, Does.Match(@"team 1\s+24/32\s+75 %  FLAG"));
        Assert.That(report, Does.Match(@"strong\s+24/32\s+75 %  FLAG"), "ids lose their kind prefix");
        Assert.That(report, Does.Match(@"weak\s+4/16\s+25 %  \(outside the band, within the noise\)"), "four from even of sixteen is two standard deviations, not more");
        Assert.That(report, Does.Match(@"boots\s+24/32"));
        Assert.That(report.Split('\n').Last(), Is.EqualTo("BALANCE: 3 flagged"), "the side, strong and boots");
    }

    [Test]
    public void Balance_defaults_to_every_line_up_once_with_Hard_bots_on_both_sides()
    {
        var (o, _) = Program.Parse(new[] { "balance" });
        Assert.That((o.Command, o.Matches, o.Team1Bots, o.Team2Bots, o.TeamSize), Is.EqualTo(("balance", 32, "hard", "hard", 5)));
        var (soak, _) = Program.Parse(new[] { "soak" });
        Assert.That((soak.Command, soak.Team1Bots), Is.EqualTo(("soak", "medium")));
        var (more, _) = Program.Parse(new[] { "balance", "--matches", "64", "--bots", "medium" });
        Assert.That((more.Matches, more.Team1Bots, more.Team2Bots), Is.EqualTo((64, "medium", "hard")));
    }

    [Test]
    [Category(BotMatchTests.FullMatch)] // whole matches: Release, with the other full matches
    public void A_soak_records_who_played_and_the_Regalia_they_ended_with()
    {
        var options = new SoakOptions { Matches = 1, TeamSize = 1, Team1Bots = "dummy", Team2Bots = "dummy", Parallel = 1 };
        MatchReport m = Soak.Run(MatchFactoryTests.Content(), options).Matches.Single();
        Assert.That(m.Seats.Select(s => (s.Claimant, s.Team)), Is.EqualTo(new[] { ("claimant.vesper", TeamId.Team1), ("claimant.quill", TeamId.Team2) }));
        var catalogue = MatchFactoryTests.Content().Regalia;
        var known = Enumerable.Range(0, catalogue.Count).Select(i => catalogue[i].Id).ToHashSet();
        Assert.That(m.Seats.SelectMany(s => s.Regalia), Is.Not.Empty, "a 17-minute match buys something");
        Assert.That(m.Seats.SelectMany(s => s.Regalia), Is.All.Matches<string>(known.Contains));
        Assert.That(m.Seats.All(s => s.Regalia.Distinct().Count() == s.Regalia.Length), Is.True);
    }
}
