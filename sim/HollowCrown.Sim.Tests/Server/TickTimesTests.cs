using System;
using HollowCrown.Server;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>M8: how long the server's ticks take (docs/BLUEPRINT.md §4).</summary>
public class TickTimesTests
{
    [Test]
    public void Shares_are_to_a_bucket_and_the_worst_is_exact()
    {
        var times = new TickTimes();
        Assert.That((times.Within(0.5), times.Worst, times.Count), Is.EqualTo((0.0, 0.0, 0L)));
        for (int i = 0; i < 98; i++) times.Add(1.01);
        times.Add(41.234);
        times.Add(4.02);
        Assert.That(times.Count, Is.EqualTo(100));
        Assert.That(times.Within(0), Is.EqualTo(1.05).Within(1e-9));
        Assert.That(times.Within(0.98), Is.EqualTo(1.05).Within(1e-9));
        Assert.That(times.Within(0.985), Is.EqualTo(4.05).Within(1e-9), "98 of them are not that share");
        Assert.That(times.Within(0.99), Is.EqualTo(4.05).Within(1e-9));
        Assert.That((times.Within(1), times.Worst, times.WorstAt), Is.EqualTo((41.234, 41.234, 99L)));
    }

    [Test]
    public void A_tick_past_all_buckets_counts_and_adding_takes_no_memory()
    {
        var times = new TickTimes();
        times.Add(0);
        long before = GC.GetAllocatedBytesForCurrentThread();
        times.Add(5000);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        Assert.That((times.Within(0.5), times.Within(1)), Is.EqualTo((TickTimes.Resolution, 5000.0)), "rounded up");
    }
}
