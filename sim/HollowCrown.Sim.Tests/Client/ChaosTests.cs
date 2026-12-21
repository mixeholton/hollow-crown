using HollowCrown.Harness;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The network's worst day: relay bots over UDP through a slow, lossy link (docs/BLUEPRINT.md §3, M5).</summary>
public class ChaosTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    [Test]
    public void Ten_clients_through_150_ms_and_5_percent_loss_lose_nothing_and_the_replay_plays_back()
    {
        ChaosReport report = Chaos.Run(Content, new ChaosOptions { Ticks = 300 });
        TestContext.Out.WriteLine(report.Summary());
        Assert.That(report.Passed, Is.True, report.Summary());
        Assert.That(report.Link.ToServerDropped, Is.GreaterThan(0), "the link lost datagrams on the way up");
        Assert.That(report.Link.ToClientsDropped, Is.GreaterThan(0), "and on the way down");
        Assert.That(report.InputsSent, Is.EqualTo(10 * 300));
        Assert.That(report.MeanLagTicks, Is.GreaterThan(2), "and was slow: 75 ms each way is over two ticks");
        Assert.That(report.MaxLagAfterJoinTicks, Is.LessThan(30));
        Assert.That(report.ReplaySummary, Does.StartWith("matches"));
        Assert.That(report.Bandwidth, Has.Count.EqualTo(11), "a line for all, one per client");
        Assert.That(report.Bandwidth[0], Does.StartWith("bandwidth: 10 clients; down mean "));
        Assert.That(report.Summary(), Does.Contain(report.Bandwidth[0]));
        Assert.That(report.MeanDownBytes, Is.InRange(300, 12_000), "early in a match: little moves, and far under the target");
        Assert.That(report.WorstDownBytes, Is.GreaterThanOrEqualTo(report.P95DownBytes).And.GreaterThan(0));
    }

    [Test]
    public void A_link_nobody_gets_through_fails_the_run_and_says_why()
    {
        ChaosReport report = Chaos.Run(Content, new ChaosOptions { TeamSize = 1, LossPercent = 100, Ticks = 30, JoinTimeoutMs = 500 });
        Assert.That(report.Passed, Is.False);
        Assert.That(report.Failures, Has.Some.Contains("joined"));
        Assert.That(report.Summary(), Does.Contain("CHAOS: FAIL"));
    }

    [Test]
    public void Connections_dropping_every_half_second_all_come_back_and_nothing_is_lost()
    {
        ChaosReport report = Chaos.Run(Content, new ChaosOptions { TeamSize = 3, Ticks = 450, DropEveryTicks = 15 });
        TestContext.Out.WriteLine(report.Summary());
        Assert.That(report.Passed, Is.True, report.Summary());
        Assert.That((report.Drops, report.Reconnects, report.FramesLost), Is.EqualTo((29L, 29L, 0L)), "each of 6 clients about 5 times");
        Assert.That(report.ServerCommands, Is.InRange(1, 15), "a stop for each hang-up the server saw (a lost farewell is a replacement instead)");
        Assert.That(report.FullSnapshots, Is.GreaterThanOrEqualTo(6 + 29), "a full snapshot on every join");
        Assert.That(report.Summary(), Does.Contain("29 connections dropped, 29 came back"));
    }

    [Test]
    public void At_ten_times_speed_a_short_3v3_passes_too()
    {
        ChaosReport report = Chaos.Run(Content, new ChaosOptions { TeamSize = 3, Speed = 10, Ticks = 900 });
        Assert.That(report.Passed, Is.True, report.Summary());
        Assert.That(report.Wall.TotalSeconds, Is.LessThan(15), "900 ticks at 300 a second");
    }

    [Test]
    public void The_command_line_reads_every_option_and_refuses_bad_ones()
    {
        var (o, content) = Chaos.Parse(new[] { "chaos", "--size", "3", "--seed", "9", "--bots", "hard", "--latency", "100", "--jitter", "20",
            "--loss", "7", "--speed", "4", "--ticks", "60", "--drop-every", "45", "--content", "x" });
        Assert.That((o.TeamSize, o.Seed, o.Bots, o.LatencyMs, o.JitterMs, o.LossPercent, o.Speed, o.Ticks, o.DropEveryTicks, content),
            Is.EqualTo((3, 9UL, "hard", 100, 20, 7, 4, 60L, 45, "x")));
        var (d, none) = Chaos.Parse(new[] { "chaos" });
        Assert.That((d.TeamSize, d.LatencyMs, d.JitterMs, d.LossPercent, d.Speed, d.Ticks, d.DropEveryTicks, none),
            Is.EqualTo((5, 75, 15, 5, 1, 0L, 0, (string?)null)));
        foreach (string[] bad in new[]
                 {
                     new[] { "chaos", "--size", "2" }, new[] { "chaos", "--loss", "101" }, new[] { "chaos", "--speed", "0" },
                     new[] { "chaos", "--bots", "genius" }, new[] { "chaos", "--what", "1" }, new[] { "chaos", "--ticks" },
                     new[] { "chaos", "--drop-every", "0" },
                 })
            Assert.Throws<System.ArgumentException>(() => Chaos.Parse(bad), string.Join(" ", bad));
        Assert.That(Chaos.Command(new[] { "chaos", "--size", "2" }, _ => Content), Is.EqualTo(2));
    }

    [Test, Explicit("a whole 5v5 in real time: about half an hour of wall time; `harness chaos` runs the same")]
    public void A_whole_5v5_through_150_ms_and_5_percent_loss_reaches_a_winner_and_replays_exactly()
    {
        ChaosReport report = Chaos.Run(Content, new ChaosOptions());
        TestContext.Out.WriteLine(report.Summary());
        Assert.That(report.Passed, Is.True, report.Summary());
        Assert.That(report.Result, Is.Not.EqualTo(MatchResult.Ongoing));
    }
}
