using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>
/// M7: an order leaves in the frame it is given, not on the client's next tick. Someone clicks at any moment of a tick,
/// at any frame rate; the server (30 Hz) and the client's frames run on one clock, and their ticks fall anywhere in it.
/// </summary>
public class ClickTimingTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private const double Tick = 1.0 / 30;

    private sealed class Rig
    {
        public readonly Loopback Loop;
        public readonly MatchServer Server;
        public readonly ClientSession Session;
        public readonly ClientLink Link;
        public readonly double Step;
        public double Time;
        /// <summary>By frame number: the tick it was applied on, and when that tick ran.</summary>
        public readonly Dictionary<int, (long Tick, double At)> Applied = new Dictionary<int, (long, double)>();
        private double _nextTick = 0.0113; // the server's clock is not the client's
        private int _applied;

        public Rig(double fps, int delayMs = 0, int jitterMs = 0, int lossPercent = 0)
        {
            Step = 1 / fps;
            Loop = new Loopback { DelaySeconds = delayMs / 1000.0, JitterSeconds = jitterMs / 1000.0, LossPercent = lossPercent };
            Server = new MatchServer(Content, MatchConfig.Standard(1, 3), Loop, new ServerOptions());
            Loop.Server = Server;
            Session = Loop.Join(TeamId.Team1, 0);
            Link = new ClientLink(Content, Session);
            while (Time < 2) Frame();
        }

        public void Stop() => Assert.That(Session.Queue(Command.Stop(Session.Claimant)), Is.True);

        /// <summary>One frame of the client, then the server's ticks up to the next.</summary>
        public void Frame()
        {
            Loop.Now = Time;
            Loop.Pump();
            Link.Frame(Time);
            Time += Step;
            while (_nextTick < Time)
            {
                Loop.Now = _nextTick;
                Loop.Pump();
                int applied = Server.SeatStats(TeamId.Team1, 0).FramesApplied;
                while (_applied < applied) Applied[++_applied] = (Server.World.Tick + 1, _nextTick);
                Server.Tick();
                _nextTick += Tick;
            }
        }
    }

    /// <summary>
    /// Two minutes of clicks at random moments: on average each waits half a tick for the server's next one, and what
    /// the line takes, and nothing for the client's own. The clock still says which tick each is applied on.
    /// </summary>
    [TestCase(60, 0, 0, 0)]
    [TestCase(144, 25, 0, 0)]
    [TestCase(240, 25, 0, 0)]
    [TestCase(144, 40, 10, 0)]
    [TestCase(144, 75, 20, 2)]
    public void The_clock_knows_the_tick_of_an_order_given_at_any_moment(double fps, int delayMs, int jitterMs, int lossPercent)
    {
        var rig = new Rig(fps, delayMs, jitterMs, lossPercent);
        var random = new Random(9);
        var said = new Dictionary<int, (long Tick, double At)>();
        double next = rig.Time, given = 0;
        double end = rig.Time + 120;
        int sent = 0;
        while (rig.Time < end)
        {
            if (rig.Time >= next && rig.Session.Queued == 0)
            {
                rig.Stop();
                given = rig.Time;
                next = rig.Time + 0.12 + random.NextDouble() * 0.4;
            }
            double at = rig.Time;
            ushort made = rig.Session.Sequence;
            rig.Frame();
            if (rig.Session.Sequence != made) said[++sent] = (rig.Link.Prediction.ApplyTick(at), given);
        }
        int early = 0, exact = 0, late = 0, near = 0, n = 0;
        double wait = 0;
        for (int f = 12; f <= sent; f++)
        {
            if (!rig.Applied.TryGetValue(f, out var a)) continue;
            n++;
            wait += a.At - said[f].At;
            long e = said[f].Tick - a.Tick;
            if (Math.Abs(e) <= 1) near++;
            if (e < 0) early++;
            else if (e == 0) exact++;
            else late++;
        }
        TestContext.Progress.WriteLine($"CLICK {fps} fps {delayMs}+{jitterMs} ms {lossPercent} %: {n} orders, {wait / n * 1000:0.0} ms from click to tick; said early {early * 100.0 / n:0} %, exact {exact * 100.0 / n:0} %, late {late * 100.0 / n:0} %; lead {rig.Link.Prediction.Lead:0.00}");
        Assert.That(n, Is.GreaterThan(300));
        double line = delayMs + jitterMs / 2.0;
        Assert.That(wait / n * 1000, Is.LessThan(Tick * 1000 / 2 + line + 5), "half a tick for the server's next one, and the line");
        if (jitterMs == 0) Assert.That(exact, Is.GreaterThanOrEqualTo(n * 90 / 100), "on the tick");
        if (lossPercent == 0) Assert.That(near, Is.EqualTo(n), "within one");
        Assert.That(near, Is.GreaterThanOrEqualTo(n * 97 / 100));
    }

    [Test]
    public void An_order_leaves_in_the_frame_it_is_given_and_the_next_ones_a_tick_apart()
    {
        var rig = new Rig(240);
        var random = new Random(3);
        for (int i = 0; i < 50; i++)
        {
            int quiet = 16 + random.Next(20); // two ticks at least
            for (int f = 0; f < quiet; f++) rig.Frame();
            ushort made = rig.Session.Sequence;
            rig.Stop();
            rig.Frame();
            Assert.That((rig.Session.Queued, rig.Session.Sequence), Is.EqualTo((0, (ushort)(made + 1))), "gone at once");
            // Another right behind it waits for its tick, eight frames after the first.
            rig.Stop();
            int waited = 0;
            while (rig.Session.Queued > 0 && waited < 20)
            {
                rig.Frame();
                waited++;
            }
            Assert.That(waited, Is.InRange(8, 9));
        }
    }

    [Test]
    public void Orders_in_every_frame_make_one_message_a_tick_and_all_arrive()
    {
        var rig = new Rig(240, delayMs: 20);
        int inputs = rig.Link.InputsSent, made = rig.Session.Stats.Frames;
        double from = rig.Time;
        while (rig.Time < from + 4)
        {
            rig.Stop();
            rig.Frame();
        }
        Assert.That(rig.Link.InputsSent - inputs, Is.InRange(118, 121), "30 a second");
        Assert.That(rig.Session.Stats.Frames - made, Is.InRange(118, 121));
        while (rig.Time < from + 5) rig.Frame();
        Assert.That((rig.Session.Queued, rig.Session.Unacknowledged), Is.EqualTo((0, 0)));
        Assert.That(rig.Applied, Has.Count.EqualTo(rig.Session.Stats.Frames), "every order applied");
        Assert.That(rig.Server.Refused, Is.Zero);
    }

    /// <summary>What it has of the server goes back at least once a tick, clicks or not, and never more than twice.</summary>
    [Test]
    public void Clicks_neither_hold_up_nor_multiply_the_acknowledgements()
    {
        var rig = new Rig(240);
        var random = new Random(4);
        double from = rig.Time, last = rig.Time, next = 0, longest = 0;
        int inputs = rig.Link.InputsSent, before = inputs, clicks = 0;
        while (rig.Time < from + 30)
        {
            if (rig.Time >= next)
            {
                rig.Stop();
                clicks++;
                next = rig.Time + 0.07 + random.NextDouble() * 0.3;
            }
            double at = rig.Time;
            rig.Frame();
            if (rig.Link.InputsSent == before) continue;
            before = rig.Link.InputsSent;
            longest = Math.Max(longest, at - last);
            last = at;
        }
        Assert.That(longest, Is.LessThan(Tick + rig.Step * 1.01), "never longer than a tick and a frame between two");
        Assert.That(rig.Link.InputsSent - inputs, Is.InRange(30 * 30 - 2, 30 * 30 + clicks), "one more a click at most");
    }

    /// <summary>With the server silent, and no room for another order waiting on its answer, one message a tick still.</summary>
    [Test]
    public void Clicks_at_a_silent_server_do_not_multiply_the_messages()
    {
        var rig = new Rig(240);
        rig.Loop.DelaySeconds = 60;
        double from = rig.Time;
        int full = 0;
        while (rig.Time < from + 4)
        {
            if (rig.Session.Queued < ClientInput.MaxCommandsPerFrame) rig.Stop();
            if (rig.Session.Unacknowledged == ClientSession.MaxPendingFrames && full == 0) full = rig.Link.InputsSent;
            rig.Frame();
        }
        Assert.That(full, Is.GreaterThan(0), "it filled up");
        int before = rig.Link.InputsSent;
        for (int f = 0; f < 240; f++) rig.Frame();
        Assert.That(rig.Session.Queued, Is.GreaterThan(0), "orders wait");
        Assert.That(rig.Link.InputsSent - before, Is.InRange(29, 31));
    }

    // ---------------------------------------------------------------- over UDP

    /// <summary>The network library sends what it is given every 15 ms if nobody tells it to: 7 ms late at the median here, 15 on Windows.</summary>
    [Test]
    public void Over_udp_an_order_goes_out_at_once()
    {
        using var transport = new LiteNetTransport(maxConnections: 4);
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), transport, new ServerOptions { Bots = null });
        transport.Start(server, port: 0);
        using var link = new LiteNetClientTransport();
        var session = new ClientSession(server.Wire, link, TeamId.Team1, 0);
        link.Connect(session, "127.0.0.1", transport.Port);
        var clock = Stopwatch.StartNew();
        while (session.State != ClientState.Joined && clock.ElapsedMilliseconds < 5000)
        {
            transport.Poll();
            link.Poll();
            Thread.Sleep(1);
        }
        Assert.That(session.State, Is.EqualTo(ClientState.Joined));
        int peer = server.PeerAt(TeamId.Team1, 0);
        int Accepted() => server.TryGetStats(peer, out PeerStats s) ? s.InputsAccepted : -1;
        var random = new Random(6);
        AssertQuick(() =>
        {
            Thread.Sleep(5 + random.Next(15));
            transport.Poll();
            int before = Accepted();
            var w = Stopwatch.StartNew();
            session.SendInput();
            while (Accepted() == before && w.ElapsedMilliseconds < 200) transport.Poll();
            return w.Elapsed.TotalMilliseconds;
        });
    }

    /// <summary>The real host: its ticks come evenly, 33 ms apart (Windows sleeps to a 15.6 ms beat unless asked not to), and each one's snapshot goes out at once.</summary>
    [Test]
    public void The_host_ticks_evenly_and_sends_each_snapshot_at_once()
    {
        using var transport = new LiteNetTransport(maxConnections: 4);
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), transport, new ServerOptions { Bots = null });
        transport.Start(server, port: 0);
        using var link = new LiteNetClientTransport();
        var session = new ClientSession(server.Wire, link, TeamId.Team1, 0);
        link.Connect(session, "127.0.0.1", transport.Port);
        using var cancel = new CancellationTokenSource();
        var ticked = new long[2000];
        var host = new Thread(() => new ServerHost(server, transport).Run(ticked.Length, paced: true, cancel.Token, TimeSpan.Zero,
            s => Volatile.Write(ref ticked[s.World.Tick - 1], Stopwatch.GetTimestamp())));
        host.Start();
        try
        {
            var all = Stopwatch.StartNew();
            while (session.LatestTick < 5 && all.ElapsedMilliseconds < 5000) link.Poll();
            AssertQuick(() =>
            {
                uint before = session.LatestTick;
                session.SendInput();
                while (session.LatestTick == before && all.ElapsedMilliseconds < 60000) link.Poll();
                long now = Stopwatch.GetTimestamp();
                // It can be here before the host's thread has noted the time.
                long sent;
                while ((sent = Volatile.Read(ref ticked[session.LatestTick - 1])) == 0) Thread.Yield();
                return Math.Max(0, now - sent) * 1000.0 / Stopwatch.Frequency;
            });
        }
        finally
        {
            cancel.Cancel();
            host.Join();
        }
        var gaps = new List<double>();
        for (int t = 1; t < server.World.Tick; t++) gaps.Add((ticked[t] - ticked[t - 1]) * 1000.0 / Stopwatch.Frequency);
        gaps.Sort();
        TestContext.Progress.WriteLine($"CLICK ticks {gaps[gaps.Count / 10]:0.0} to {gaps[gaps.Count * 9 / 10]:0.0} ms apart");
        Assert.That(gaps[gaps.Count * 9 / 10] - gaps[gaps.Count / 10], Is.LessThan(8), "nine in ten of them even");
    }

    /// <summary>The median of 40 is under 4 ms; up to three goes, for a computer busy with something else.</summary>
    private static void AssertQuick(Func<double> milliseconds)
    {
        double median = 0;
        for (int go = 0; go < 3; go++)
        {
            var took = new List<double>();
            for (int i = 0; i < 40; i++) took.Add(milliseconds());
            took.Sort();
            median = took[took.Count / 2];
            TestContext.Progress.WriteLine($"CLICK on its way {median:0.00} ms at the median, {took[^1]:0.0} at worst");
            if (median < 4) return;
        }
        Assert.Fail($"{median:0.0} ms on its way");
    }

    [Test]
    public void A_fine_timer_can_be_held_twice_and_let_go_twice()
    {
        using var one = new FineTimer();
        var two = new FineTimer();
        two.Dispose();
        Assert.DoesNotThrow(two.Dispose);
    }
}
