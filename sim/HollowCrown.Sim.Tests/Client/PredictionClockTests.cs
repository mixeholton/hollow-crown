using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Server;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M6 prediction (b2): when a frame sent now is applied on the server.</summary>
public class PredictionClockTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private const double Tick = InterpolationClock.TickSeconds;

    // ---------------------------------------------------------------- the clock alone

    [Test]
    public void Before_any_frame_is_acknowledged_the_lead_is_a_hundred_milliseconds()
    {
        var clock = new InterpolationClock();
        var p = new PredictionClock(clock);
        Assert.That(p.Lead, Is.EqualTo(PredictionClock.DefaultLeadTicks));
        p.OnSent(1, 100 * Tick); // no server time yet: nothing to measure from (it would read as tick 100, a sample of 10)
        clock.OnSnapshot(100, 0.0);
        p.OnSnapshot(110, 1);
        Assert.That(p.SampleCount, Is.Zero);
        Assert.That(p.ApplyTick(0.0), Is.EqualTo(100 + 3), "the tick a frame sent now arrives by");
        Assert.That(p.PredictTick(0.0), Is.EqualTo(103.0).Within(1e-9));
    }

    [Test]
    public void A_frame_acknowledged_gives_the_ticks_from_its_send_to_the_tick_it_applied_on_and_the_least_counts()
    {
        var clock = new InterpolationClock();
        clock.OnSnapshot(100, 0.0); // the server is at 100 at local time 0, as the clock reckons it
        var p = new PredictionClock(clock);
        p.OnSent(1, 0.0);
        p.OnSent(2, Tick);
        p.OnSnapshot(100, 0);
        Assert.That(p.SampleCount, Is.Zero, "nothing acknowledged");
        p.OnSnapshot(105, 1); // applied on 105, sent at 100: it arrived during tick 104
        Assert.That(p.SampleCount, Is.EqualTo(1));
        Assert.That(p.Lead, Is.EqualTo(5.0).Within(1e-6));
        Assert.That(p.ApplyTick(0.0), Is.EqualTo(105));
        Assert.That(p.ApplyTick(0.5 * Tick), Is.EqualTo(106), "half a tick later: the next");
        Assert.That(p.ApplyTick(0.04 * Tick), Is.EqualTo(105), "a hair later: the clock's wobble, not a tick");
        p.OnSnapshot(108, 2); // sent at 101, acknowledged first by 108 (a snapshot or two lost): 7
        Assert.That(p.SampleCount, Is.EqualTo(2));
        Assert.That(p.Lead, Is.EqualTo(5.0).Within(1e-6), "the least of the samples: the one least held up");
        p.OnSent(3, 2 * Tick);
        p.OnSnapshot(106, 3); // an older-looking tick is still a sample: 106 - 102 = 4
        Assert.That(p.Lead, Is.EqualTo(4.0).Within(1e-6));
    }

    [Test]
    public void Old_samples_age_out_stalls_are_ignored_and_a_jump_of_the_clock_starts_over()
    {
        var clock = new InterpolationClock();
        clock.OnSnapshot(100, 0.0);
        var p = new PredictionClock(clock);
        p.OnSent(1, 0.0);
        p.OnSnapshot(103, 1); // 3
        for (int f = 2; f < 2 + PredictionClock.Samples; f++)
        {
            p.OnSent((ushort)f, 0.0);
            p.OnSnapshot((uint)(104 + f), (ushort)f); // 6 or more
        }
        Assert.That(p.SampleCount, Is.EqualTo(PredictionClock.Samples));
        Assert.That(p.Lead, Is.EqualTo(6.0).Within(1e-6), "the 3 is older than the last eight");

        p.OnSent(20, 0.0);
        p.OnSnapshot(100 + (uint)PredictionClock.MaxLeadTicks + 5, 20);
        Assert.That(p.Lead, Is.EqualTo(6.0).Within(1e-6), "over two seconds is a stall, not a round trip");

        p.OnSent(21, 0.0);
        clock.OnSnapshot(400, 0.1); // the clock jumps forward: a reconnect, a stalled client
        Assert.That(clock.Snaps, Is.EqualTo(1));
        p.OnSnapshot(400, 21);
        Assert.That(p.SampleCount, Is.Zero);
        Assert.That(p.Lead, Is.EqualTo(PredictionClock.DefaultLeadTicks));
        p.OnSent(22, 0.1);
        p.OnSnapshot(406, 22);
        Assert.That(p.Lead, Is.EqualTo(406 - clock.ServerTick(0.1)).Within(1e-6), "measured afresh");

        p.Reset();
        Assert.That(p.SampleCount, Is.Zero);
        Assert.That(p.Lead, Is.EqualTo(PredictionClock.DefaultLeadTicks));
    }

    /// <summary>
    /// Until a frame has been acknowledged, a snapshot that does not acknowledge one still says the lead is longer than
    /// the time since; once there is a measure, a late frame is jitter and changes nothing.
    /// </summary>
    [Test]
    public void Before_the_first_measure_a_frame_still_waiting_lengthens_the_lead()
    {
        var clock = new InterpolationClock();
        clock.OnSnapshot(100, 0.0);
        var p = new PredictionClock(clock);
        p.OnSnapshot(101, 0);
        Assert.That(p.Lead, Is.EqualTo(3.0), "nothing waits");
        p.OnSent(1, 0.0); // at 100
        p.OnSnapshot(101, 0);
        Assert.That(p.Lead, Is.EqualTo(3.0), "two ticks at least: shorter than the guess");
        p.OnSnapshot(106, 0);
        Assert.That(p.Lead, Is.EqualTo(7.0).Within(1e-6), "not applied by 106, so on 107 at the earliest");
        p.OnSnapshot(500, 0);
        Assert.That(p.Lead, Is.EqualTo(PredictionClock.MaxLeadTicks), "never past a stall");
        p.OnSnapshot(108, 1);
        Assert.That(p.Lead, Is.EqualTo(8.0).Within(1e-6), "measured");
        p.OnSent(2, 0.0);
        p.OnSnapshot(120, 1);
        Assert.That(p.Lead, Is.EqualTo(8.0).Within(1e-6), "late: jitter");
        p.Reset();
        p.OnSent(3, 0.0);
        p.OnSnapshot(106, 2);
        p.Reset();
        Assert.That(p.Lead, Is.EqualTo(PredictionClock.DefaultLeadTicks));
    }

    [Test]
    public void Frame_numbers_wrap()
    {
        var clock = new InterpolationClock();
        clock.OnSnapshot(100, 0.0);
        var p = new PredictionClock(clock);
        p.OnSent(65535, 0.0);
        p.OnSent(0, 0.0);
        p.OnSent(1, 0.0);
        p.OnSnapshot(104, 0);
        Assert.That(p.SampleCount, Is.EqualTo(2), "65535 and 0, not 1");
        p.OnSnapshot(105, 1);
        Assert.That(p.SampleCount, Is.EqualTo(3));
    }

    [Test]
    public void Sending_and_measuring_allocate_nothing()
    {
        var clock = new InterpolationClock();
        clock.OnSnapshot(100, 0.0);
        var p = new PredictionClock(clock);
        void Run(int from, int count)
        {
            for (int f = from; f < from + count; f++)
            {
                double now = f * Tick;
                p.OnSent((ushort)f, now);
                clock.OnSnapshot((uint)(100 + f), now);
                p.OnSnapshot((uint)(100 + f), (ushort)(f - 3));
                p.ApplyTick(now);
            }
        }
        Run(1, 200);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Run(201, 2000);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    // ---------------------------------------------------------------- over the loopback

    /// <summary>
    /// A 60 fps client against the 30 Hz server, the loopback holding every message <paramref name="delayMs"/> each
    /// way and an unreliable one up to <paramref name="jitterMs"/> more, some lost. The client sends an order every
    /// tick; for each frame, the tick the clock said it would apply on is compared with the tick the server applied it.
    /// </summary>
    [TestCase(0, 0, 0)]
    [TestCase(50, 0, 0)]
    [TestCase(75, 20, 0)]
    [TestCase(120, 40, 5)]
    public void Over_the_loopback_a_frame_applies_on_the_tick_the_clock_said(int delayMs, int jitterMs, int lossPercent)
    {
        var loop = new Loopback { DelaySeconds = delayMs / 1000.0, JitterSeconds = jitterMs / 1000.0, LossPercent = lossPercent };
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, new ServerOptions());
        loop.Server = server;
        var session = loop.Join(TeamId.Team1, 0);
        var link = new ClientLink(Content, session);
        var said = new Dictionary<ushort, long>();
        var errors = new List<long>();
        double time = 0;
        int appliedBefore = 0;
        const int Seconds = 30, Warm = 3;
        while (server.World.Tick < Seconds * 30)
        {
            for (int f = 0; f < 2; f++)
            {
                loop.Now = time;
                loop.Pump();
                if (f == 0 && session.State == ClientState.Joined) session.Queue(Command.Stop(session.Claimant));
                ushort made = session.Sequence;
                link.Frame(time);
                if (session.Sequence != made) said[session.Sequence] = link.Prediction.ApplyTick(time);
                time += 1.0 / 60;
            }
            loop.Now = time;
            loop.Pump();
            // Every frame the server has taken by now is applied on its next tick.
            int applied = server.SeatStats(TeamId.Team1, 0).FramesApplied;
            long tick = server.World.Tick + 1;
            for (int frame = appliedBefore + 1; frame <= applied; frame++)
                if (tick > Warm * 30 && said.TryGetValue((ushort)frame, out long expected)) errors.Add(expected - tick);
            appliedBefore = applied;
            server.Tick();
        }
        double mean = 0;
        int exact = 0, within1 = 0;
        long worst = 0;
        foreach (long e in errors)
        {
            mean += e;
            if (e == 0) exact++;
            if (Math.Abs(e) <= 1) within1++;
            worst = Math.Max(worst, Math.Abs(e));
        }
        mean /= errors.Count;
        TestContext.Progress.WriteLine($"{delayMs} ms each way, {jitterMs} ms jitter, {lossPercent} % lost: lead {link.Prediction.Lead:0.00} ticks, {errors.Count} frames, {exact} on the tick, {within1} within one, worst {worst}, mean {mean:0.00}");
        Assert.That(errors.Count, Is.GreaterThan((Seconds - Warm) * 30 * 9 / 10), "nearly every frame applied and compared");
        if (jitterMs == 0) Assert.That(exact, Is.GreaterThanOrEqualTo(errors.Count * 95 / 100), "on the tick");
        Assert.That(within1, Is.GreaterThanOrEqualTo(errors.Count * 96 / 100), "within a tick, jitter or not");
        Assert.That(worst, Is.LessThanOrEqualTo(2));
        // The least sample is the luckiest trip, so with jitter a frame is predicted early more than late: the move
        // shows at once and the snapshot pulls it back a step, rather than the click lagging.
        Assert.That(mean, Is.InRange(-0.5, 0.1), "early, if anything");
        double roundTrip = (2 * delayMs) / 1000.0 / Tick;
        // Ordered on a beat, every frame arrives at the same moment of a tick, up to one before the next; and a snapshot
        // waits up to a frame (half a tick) for the client to take it in.
        Assert.That(link.Prediction.Lead, Is.InRange(roundTrip - 1, roundTrip + 1.5 + jitterMs / 1000.0 / Tick), "about a round trip");
    }
}
