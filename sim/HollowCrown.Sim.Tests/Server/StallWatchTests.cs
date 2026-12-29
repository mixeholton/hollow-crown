using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using HollowCrown.Server;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>That a server which stood still says so, for how long, and what it was.</summary>
public class StallWatchTests
{
    private double _processor, _clearing;
    private readonly List<Stall> _told = new List<Stall>();
    private StallWatch _watch = null!;

    [SetUp]
    public void SetUp()
    {
        (_processor, _clearing) = (0, 0);
        _told.Clear();
        _watch = new StallWatch(1000, () => _processor, () => _clearing, s => _told.Add(s));
        _watch.Look(0, 0);
        _watch.Look(33, 0);
    }

    [TestCase(0.35, 0.0, 380, StallCause.OwnWork)]
    [TestCase(0.35, 0.3, 380, StallCause.Memory, TestName = "Clearing memory takes the processor too, and is named first")]
    [TestCase(0.02, 0.0, 5, StallCause.Computer)]
    [TestCase(0.02, 0.0, 390, StallCause.Computer, TestName = "In the middle of a tick, without the processor")]
    public void What_took_the_time_is_the_cause(double processor, double clearing, long inTicks, StallCause cause)
    {
        _watch.Worked(inTicks);
        (_processor, _clearing) = (processor, clearing);
        _watch.Look(433, 7);
        Assert.That(_told, Has.Count.EqualTo(1));
        Stall s = _told[0];
        Assert.That((s.Cause, s.Ticks), Is.EqualTo((cause, 7L)));
        Assert.That(new[] { s.Seconds, s.Processor, s.Clearing, s.InTicks }, Is.EqualTo(new[] { 0.4, processor, clearing, inTicks / 1000.0 }).Within(1e-9));
    }

    [Test]
    public void Late_is_not_still_and_each_is_counted_from_the_last_look()
    {
        _watch.Look(180, 0);
        Assert.That((_told.Count, _watch.Count), Is.EqualTo((0, 0)), "what is caught up with again is nobody's concern");
        _watch.Worked(140);
        _processor = 5;
        _watch.Look(213, 0);
        _watch.Look(513, 3);
        _watch.Look(546, 3);
        _processor = 5.5;
        _watch.Look(1146, 15);
        Assert.That(_told.Select(s => (s.Ticks, s.Cause)), Is.EqualTo(new[] { (3L, StallCause.Computer), (12L, StallCause.OwnWork) }));
        Assert.That(_told.Select(s => s.InTicks), Is.All.Zero, "the work of before is not this one's");
        Assert.That((_watch.Count, Math.Round(_watch.Seconds, 3), Math.Round(_watch.Longest.Seconds, 3)), Is.EqualTo((2, 0.9, 0.6)));
        _watch.Look(1446, 18);
        Assert.That(Math.Round(_watch.Longest.Seconds, 3), Is.EqualTo(0.6), "the longest stays");
        Assert.That(_watch.ToString(), Is.EqualTo("stood still 3 times, 1.20 s in all, 0.60 at the longest"));
    }

    /// <summary>In the game there is no telling: the processor's time would be the pictures' too.</summary>
    [Test]
    public void Without_the_means_to_tell_it_does_not_say()
    {
        var watch = new StallWatch(1000, null, null, s => _told.Add(s));
        watch.Look(0, 0);
        watch.Worked(300);
        watch.Look(400, 6);
        Assert.That((_told[0].Cause, _told[0].Seconds), Is.EqualTo((StallCause.Unknown, 0.4)));
        Assert.That(_told[0].ToString(), Is.EqualTo("stood still for 0.40 s, 6 ticks left out: 0.30 s of it in its ticks"));
        Assert.That(new StallWatch(1000, null, null, null).ToString(), Is.EqualTo("never stood still"));
    }

    [Test]
    public void It_is_said_in_words()
    {
        const string numbers = " (processor 0.02 s, clearing memory 0.01 s, in its ticks 0.03 s)";
        static string Say(StallCause cause, double inTicks = 0.03) => new Stall(0.4, 7, cause, 0.02, 0.01, inTicks).ToString();
        Assert.That(Say(StallCause.OwnWork), Is.EqualTo("stood still for 0.40 s, 7 ticks left out: its own work took so long" + numbers));
        Assert.That(Say(StallCause.Memory), Is.EqualTo("stood still for 0.40 s, 7 ticks left out: it was clearing its memory" + numbers));
        Assert.That(Say(StallCause.Computer), Is.EqualTo("stood still for 0.40 s, 7 ticks left out: the computer did not let it run" + numbers));
        Assert.That(Say(StallCause.Computer, 0.35), Is.EqualTo("stood still for 0.40 s, 7 ticks left out: held up within a tick, by the computer, its disk or a window that takes no more text (processor 0.02 s, clearing memory 0.01 s, in its ticks 0.35 s)"));
    }

    /// <summary>A server too slow for its matches stands still at every step: a line for each would be all there is to read.</summary>
    [Test]
    public void Many_in_a_row_are_one_line_every_ten_seconds()
    {
        var lines = new List<string>();
        var log = new StallLines(lines.Add);
        var stall = new Stall(0.5, 10, StallCause.OwnWork, 0.5, 0, 0.5);
        log.Tell(in stall, 100);
        for (int i = 1; i <= 19; i++) log.Tell(in stall, 100 + i * 0.5);
        Assert.That(lines, Has.Count.EqualTo(1));
        Assert.That(lines[0], Is.EqualTo("server: " + stall));
        log.Tell(in stall, 110);
        log.Tell(in stall, 110.5);
        log.Tell(in stall, 200);
        Assert.That(lines.Skip(1), Is.EqualTo(new[] { $"server: {stall}; and 19 times more since the last line, 9.50 s in all", $"server: {stall}; and once more since the last line, 0.50 s in all" }));
        log.Tell(in stall, 300);
        Assert.That(lines[3], Is.EqualTo(lines[0]));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void A_true_server_tells_its_own_work_from_being_held_up(bool works)
    {
        var (server, transport) = LiteNetServerTests.Listen();
        using (transport)
        {
            var lines = new List<string>();
            var host = new ServerHost(server, transport, lines.Add);
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            host.Run(maxTicks: 20, paced: true, stop.Token, TimeSpan.Zero, s =>
            {
                if (s.World.Tick == 15) Thread.Sleep(300);
                if (s.World.Tick != 10) return;
                var clock = Stopwatch.StartNew();
                if (!works) Thread.Sleep(600);
                else while (clock.ElapsedMilliseconds < 600) { }
            });
            Assert.That(host.DroppedTicks, Is.GreaterThanOrEqualTo(10));
            Assert.That(host.Stalls.Longest.Seconds, Is.GreaterThan(0.55));
            Assert.That(host.Stalls.Longest.Cause, Is.EqualTo(works ? StallCause.OwnWork : StallCause.Computer), string.Join("\n", lines));
            Assert.That(host.Stalls.Longest.InTicks, Is.GreaterThan(0.55));
            Assert.That(host.Stalls.Count, Is.GreaterThan(1));
            Assert.That(lines, Has.Count.EqualTo(1), "one line for ten seconds");
            Assert.That(lines[0], Does.StartWith("server: stood still for "));
            Assert.That(host.Stalls.Longest.ToString(), Does.Contain(works ? "its own work" : "held up within a tick"));
            Assert.That(Program.Summary(server, host), Does.Contain("stood still"));
        }
    }

    [Test]
    public void And_so_does_one_of_private_matches()
    {
        using var transport = new LiteNetTransport(4);
        var lobby = new Lobby(Setup.MatchFactoryTests.Content(), transport, new LobbyOptions { TeamSize = 1 });
        transport.Start(lobby, 0);
        var lines = new List<string>();
        var host = new LobbyHost(lobby, transport, lines.Add);
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        int ticks = 0;
        host.Run(stop.Token, () =>
        {
            if (++ticks == 10) Thread.Sleep(600);
            if (ticks == 20) stop.Cancel();
        });
        Assert.That((host.Stalls.Longest.Cause, host.Stalls.Longest.Seconds > 0.55, host.Stalls.Longest.InTicks > 0.55), Is.EqualTo((StallCause.Computer, true, true)));
        Assert.That(host.Stalls.Longest.Ticks, Is.InRange(1, host.DroppedTicks));
        Assert.That(lines, Has.Some.StartsWith("server: stood still for "));
    }
}
