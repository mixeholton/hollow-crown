using System;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Server.MatchServerTests;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>Bandwidth measured per client and logged (docs/BLUEPRINT.md §3: under 12 kB/s down at 5v5).</summary>
public class BandwidthTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    [Test]
    public void The_meter_keeps_totals_and_the_worst_second_exact_and_the_95th_percentile_to_its_resolution()
    {
        var meter = new Bandwidth();
        BandwidthStats none = meter.Stats;
        Assert.That((none.Seconds, none.MeanDown, none.P95Down, none.WorstDown, none.MeanUp), Is.EqualTo((0, 0.0, 0, 0, 0.0)));
        for (int i = 1; i <= 20; i++) meter.Add(i * 100, i * 10);
        BandwidthStats s = meter.Stats;
        Assert.That((s.Seconds, s.BytesDown, s.BytesUp, s.MeanDown, s.MeanUp), Is.EqualTo((20, 21_000L, 2_100L, 1050.0, 105.0)));
        Assert.That((s.WorstDown, s.WorstUp), Is.EqualTo((2000, 200)));
        Assert.That(s.P95Down, Is.EqualTo(1920), "the 19th of 20 seconds (1,900 bytes), up to its 64-byte bucket");
        Assert.That(s.P95Up, Is.EqualTo(192), "190 bytes, up to 192");

        var quiet = new Bandwidth();
        for (int i = 0; i < 19; i++) quiet.Add(0, 0);
        quiet.Add(100_000, 7);
        Assert.That((quiet.Stats.P95Down, quiet.Stats.WorstDown, quiet.Stats.P95Up), Is.EqualTo((0, 100_000, 0)), "19 silent seconds");
        var huge = new Bandwidth();
        huge.Add(100_000, 0);
        huge.Add(90_000, 0);
        Assert.That(huge.Stats.P95Down, Is.EqualTo(Bandwidth.Resolution * (Bandwidth.Buckets - 1)), "past the top bucket: the top, not more");
        var peak = new Bandwidth();
        peak.Add(500, 50);
        peak.Add(100, 10);
        Assert.That((peak.Stats.WorstDown, peak.Stats.WorstUp), Is.EqualTo((500, 50)), "the worst, not the last");
        var one = new Bandwidth();
        one.Add(130, 1);
        Assert.That(one.Stats.P95Down, Is.EqualTo(130), "never above the worst second itself");
        Assert.Throws<ArgumentOutOfRangeException>(() => meter.Add(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => meter.Add(0, -1));
    }

    [Test]
    public void A_seat_is_measured_each_second_a_client_holds_it_every_byte_counted_across_reconnects()
    {
        var transport = new MemoryTransport();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), transport, new ServerOptions { Bots = null });
        var client = new TestClient(server, transport, 1);
        Assert.That(server.JoinedAt(TeamId.Team1, 0), Is.EqualTo(-1));
        server.Tick();
        client.Hello(TeamId.Team1, 0);
        Assert.That(server.JoinedAt(TeamId.Team1, 0), Is.EqualTo(1));
        UnitId me = server.Session.Team1[0].Id;
        for (int t = 1; t < 90; t++)
        {
            server.Tick();
            client.Pump();
            client.Send(t % 10 == 0 ? new[] { Command.Stop(me) } : Array.Empty<Command>());
        }
        Assert.That(server.World.Tick, Is.EqualTo(90));
        BandwidthStats b = server.SeatBandwidth(TeamId.Team1, 0);
        server.TryGetStats(1, out PeerStats stats);
        Assert.That(b.Seconds, Is.EqualTo(3));
        Assert.That(b.BytesDown, Is.EqualTo(stats.BytesSent), "the welcome and every snapshot");
        Assert.That(b.BytesDown, Is.EqualTo(transport.Sent.Where(m => m.Peer == 1).Sum(m => (long)m.Data.Length)));
        Assert.That(stats.BytesReceived - b.BytesUp, Is.InRange(1, Hello.MaxBytes), "every input; the hello came before the seat");
        Assert.That(b.WorstDown, Is.GreaterThanOrEqualTo(b.P95Down).And.GreaterThan(0));
        Assert.That(server.SeatBandwidth(TeamId.Team2, 0).Seconds, Is.Zero, "nobody held it");

        for (int t = 0; t < 5; t++) server.Tick(); // into the fourth second
        server.OnDisconnected(1);
        for (int t = 0; t < 60; t++) server.Tick();
        Assert.That(server.SeatBandwidth(TeamId.Team1, 0).Seconds, Is.EqualTo(4), "part of a second counts; empty seconds do not");
        var back = new TestClient(server, transport, 2);
        back.Hello(TeamId.Team1, 0, token: client.Welcome!.Token);
        for (int t = 0; t < 30; t++) server.Tick();
        BandwidthStats after = server.SeatBandwidth(TeamId.Team1, 0);
        server.TryGetStats(2, out PeerStats now);
        Assert.That((after.Seconds, after.BytesDown), Is.EqualTo((5, server.SeatStats(TeamId.Team1, 0).BytesSent)), "both connections");
        Assert.That(after.BytesDown - b.BytesDown, Is.GreaterThan(now.BytesSent), "the first connection's last ticks are in too");
    }

    [Test]
    public void Every_message_a_connection_sends_counts_as_received_even_one_refused()
    {
        var transport = new MemoryTransport();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), transport, new ServerOptions { Bots = null });
        server.OnConnected(1);
        server.OnReceived(1, new byte[] { (byte)MessageType.ClientInput, 1, 2 }, 3); // before any hello: refused
        Assert.That(server.TryGetStats(1, out PeerStats stats) && stats.BytesReceived == 3, Is.True);
        Assert.That((stats + stats).BytesReceived, Is.EqualTo(6));
    }

    [Test]
    public void The_log_reports_each_held_seat_for_the_interval_and_sums_up_the_match()
    {
        var transport = new MemoryTransport();
        var server = new MatchServer(Content, MatchConfig.Standard(3, 3), transport, new ServerOptions { Bots = null });
        var log = new BandwidthLog(server);
        Assert.That(log.Final(), Is.EqualTo(new[] { "bandwidth: no client held a seat" }));
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team2, 1);
        for (int t = 0; t < 60; t++)
        {
            server.Tick();
            client.Pump();
            client.Send();
        }
        BandwidthStats b = server.SeatBandwidth(TeamId.Team2, 1);
        var lines = log.Report();
        Assert.That(lines, Has.Count.EqualTo(1));
        Assert.That(lines[0], Does.StartWith(FormattableString.Invariant($"  Team2 pick 1: down {b.BytesDown / 2.0 / 1000:F1} kB/s (match {b.MeanDown / 1000:F1}, p95 ")));
        Assert.That(lines[0], Does.Not.Contain("wire"), "no transport given");
        Assert.That(log.Report(), Is.Empty, "no time passed");
        for (int t = 0; t < 30; t++)
        {
            server.Tick();
            client.Pump();
            client.Send();
        }
        Assert.That(log.Report()[0], Does.StartWith(FormattableString.Invariant($"  Team2 pick 1: down {(server.SeatBandwidth(TeamId.Team2, 1).BytesDown - b.BytesDown) / 1000.0:F1} kB/s")),
            "only the last second's");
        server.OnDisconnected(1);
        for (int t = 0; t < 30; t++) server.Tick();
        Assert.That(log.Report(), Is.Empty, "nobody held a seat, and nothing was sent");

        var final = log.Final();
        Assert.That(final, Has.Count.EqualTo(2));
        Assert.That(final[0], Does.StartWith("bandwidth: 1 clients; down mean "));
        Assert.That(final[0], Does.Contain("0 of 1 over the 12 kB/s target"));
        Assert.That(final[1], Does.StartWith("  Team2 pick 1: 3 s held; down mean "));

        double mean = server.SeatBandwidth(TeamId.Team2, 1).MeanDown;
        Assert.That(new BandwidthLog(server, targetDown: mean - 1).Final()[0], Does.Contain("1 of 1 over the "));
        Assert.That(new BandwidthLog(server, targetDown: mean).Final()[0], Does.Contain("0 of 1 over the "), "at the target is not over");
    }

    [Test]
    public void The_short_last_second_of_a_match_counts()
    {
        var transport = new MemoryTransport();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), transport, new ServerOptions { Bots = null });
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        for (int t = 0; t < 45; t++)
        {
            server.Tick();
            client.Pump();
            client.Send();
        }
        Assert.That(server.SeatBandwidth(TeamId.Team1, 0).Seconds, Is.EqualTo(1));
        Unit? throne = null;
        for (int tier = 1; tier <= 4; tier++) // the Throne takes damage only once a lane's Bulwarks and its guards fell
            foreach (Unit u in server.World.Units)
                if (tier == 4 && u.Brain.Kind == BrainKind.Knight && u.Team == TeamId.Team2 || u.Brain.Kind == BrainKind.Bulwark && u.Team == TeamId.Team2 && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier)
                {
                    server.World.Combat.Deal(null, u, DamageType.True, 1e7f);
                    server.Tick();
                }
        foreach (Unit u in server.World.Units)
            if (u.Brain.Kind == BrainKind.Throne && u.Team == TeamId.Team2) throne = u;
        server.World.Combat.Deal(null, throne!, DamageType.True, 1e7f);
        Assert.That(server.Tick(), Is.False, "over");
        Assert.That(server.World.Tick % 30, Is.Not.Zero);
        BandwidthStats b = server.SeatBandwidth(TeamId.Team1, 0);
        server.TryGetStats(1, out PeerStats stats);
        Assert.That((b.Seconds, b.BytesDown), Is.EqualTo((2, stats.BytesSent)), "the last 19 ticks too, the final snapshot in them");
    }
}
