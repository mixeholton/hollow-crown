using System;
using HollowCrown.Harness;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The network's worst day: relay or snapshot bots over UDP through a slow, lossy link (docs/BLUEPRINT.md §3, M5, M6 c3b).</summary>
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
        Assert.That((report.FromSnapshots, report.Issued), Is.EqualTo((false, report.Relayed)), "relay bots, none offline");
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
        Assert.That(report.Summary(), Does.Contain("29 connections dropped, 29 tried to come back (0 away at the end"));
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
            "--loss", "7", "--speed", "4", "--ticks", "60", "--drop-every", "45", "--return-until", "600", "--play", "snapshots", "--content", "x" });
        Assert.That((o.TeamSize, o.Seed, o.Bots, o.LatencyMs, o.JitterMs, o.LossPercent, o.Speed, o.Ticks, o.DropEveryTicks, content),
            Is.EqualTo((3, 9UL, "hard", 100, 20, 7, 4, 60L, 45, "x")));
        Assert.That(o.ReturnUntilTick, Is.EqualTo(600L));
        Assert.That((o.FromSnapshots, Chaos.Parse(new[] { "chaos", "--play", "relay" }).Item1.FromSnapshots), Is.EqualTo((true, false)));
        var (d, none) = Chaos.Parse(new[] { "chaos" });
        Assert.That((d.TeamSize, d.LatencyMs, d.JitterMs, d.LossPercent, d.Speed, d.Ticks, d.DropEveryTicks, none),
            Is.EqualTo((5, 75, 15, 5, 1, 0L, 0, (string?)null)));
        Assert.That(d.FromSnapshots, Is.False, "relay bots unless asked");
        Assert.That(d.ReturnUntilTick, Is.EqualTo(0L), "every hang-up comes back unless asked");
        foreach (string[] bad in new[]
                 {
                     new[] { "chaos", "--size", "2" }, new[] { "chaos", "--loss", "101" }, new[] { "chaos", "--speed", "0" },
                     new[] { "chaos", "--bots", "genius" }, new[] { "chaos", "--what", "1" }, new[] { "chaos", "--ticks" },
                     new[] { "chaos", "--drop-every", "0" }, new[] { "chaos", "--play", "world" }, new[] { "chaos", "--return-until", "0" },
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

    /// <summary>
    /// Snapshot bots (M6 c3b) play as clients from their own snapshots alone, through the same slow, lossy link with
    /// a client dropped every 1.5 s: nothing is lost and the replay plays back. (A bot cut off thinks on the frozen view
    /// it last had, which rarely calls for a new command; relay bots, seeing the live world, keep ordering.)
    /// </summary>
    [Test]
    public void Snapshot_bots_through_loss_and_drops_lose_nothing_and_the_replay_plays_back()
    {
        ChaosReport report = Chaos.Run(Content, new ChaosOptions { TeamSize = 3, Speed = 10, Ticks = 900, DropEveryTicks = 45, FromSnapshots = true });
        TestContext.Out.WriteLine(report.Summary());
        Assert.That(report.Passed, Is.True, report.Summary());
        Assert.That(report.FromSnapshots, Is.True);
        Assert.That(report.Relayed, Is.GreaterThan(40), "they shop, learn and walk out from what they are shown");
        Assert.That(report.Drops, Is.InRange(15, 19), "one every 45 ticks, unless the client due is still coming back");
        Assert.That(report.Reconnects, Is.EqualTo(report.Drops));
        Assert.That(report.Issued, Is.EqualTo(report.Relayed + report.Offline), "every command relayed, or issued while cut off");
        Assert.That(report.ReplaySummary, Does.StartWith("matches"));
    }

    /// <summary>
    /// The whole of M6 c3b: a 5v5 of snapshot bots over UDP at 10 times real time, through 75 ± 15 ms and 5% loss each
    /// way and a client dropped every 30 s, plays to a winner and the server's replay plays back to the same hashes.
    /// Clients that hang up after 25 min stay away, so a match that runs past that ends with some away (once it failed
    /// by chance: a client hung up 4 ticks before the end, and the harness wanted it back in a match the server had
    /// closed). Over UDP a match's length varies; one that ends before then has nobody told to stay away (a 30 min
    /// cutoff once missed a 29.6 min match), and the test says which it was. Either way the client that hung up last
    /// may still be on its way back when the match ends (once one hung up 42 ticks before a 25.0 min end: a rejoin
    /// takes a round trip, some 45 ticks at 10 times real time); no other can be, a drop being 900 ticks apart.
    /// </summary>
    [Test, Category("FullMatch")]
    public void A_whole_5v5_of_snapshot_bots_over_UDP_reaches_a_winner_and_replays_exactly()
    {
        var options = new ChaosOptions { Speed = 10, DropEveryTicks = 900, ReturnUntilTick = 45_000, FromSnapshots = true };
        ChaosReport report = Chaos.Run(Content, options);
        TestContext.Out.WriteLine(report.Summary());
        Assert.That(report.Passed, Is.True, report.Summary());
        Assert.That(report.Result, Is.Not.EqualTo(MatchResult.Ongoing));
        Assert.That(report.EndTick, Is.GreaterThan(20 * options.DropEveryTicks), "ten minutes at the least");
        long due = Math.Min(report.EndTick, options.ReturnUntilTick) / options.DropEveryTicks; // after it some are away for good
        Assert.That(report.Drops, Is.GreaterThanOrEqualTo(due - 2), "one every 30 s, however long the match, unless the client due was still coming back");
        bool pastTheCutoff = report.EndTick > options.ReturnUntilTick + options.DropEveryTicks;
        TestContext.Out.WriteLine(pastTheCutoff ? $"past the cutoff: {report.EndedAway} away at the end" : "ended before the cutoff: nobody stays away");
        if (pastTheCutoff) Assert.That(report.EndedAway, Is.GreaterThan(0), "hang-ups after 25 min stay away, and the match ends without them");
        else Assert.That(report.EndedAway - report.EndedReturning, Is.Zero, "before the cutoff every hang-up comes back");
        Assert.That(report.EndedReturning, Is.LessThanOrEqualTo(1), "only the last hang-up can be on its way back at the end");
    }
}
