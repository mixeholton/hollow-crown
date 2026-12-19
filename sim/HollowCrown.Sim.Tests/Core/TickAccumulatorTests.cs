using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Tests.Core;

public class TickAccumulatorTests
{
    [Test]
    public void One_tick_of_time_gives_one_tick()
    {
        var acc = new TickAccumulator(maxTicksPerAdvance: 8);
        Assert.That(acc.Advance(SimInfo.SecondsPerTick), Is.EqualTo(1));
    }

    [Test]
    public void Small_frames_accumulate_until_a_tick_is_due()
    {
        var acc = new TickAccumulator(maxTicksPerAdvance: 8);
        Assert.That(acc.Advance(0.010), Is.EqualTo(0));
        Assert.That(acc.Advance(0.010), Is.EqualTo(0));
        Assert.That(acc.Advance(0.010), Is.EqualTo(0));
        Assert.That(acc.Advance(0.010), Is.EqualTo(1)); // 40 ms total
    }

    [Test]
    public void One_second_in_thirty_frames_gives_exactly_thirty_ticks()
    {
        var acc = new TickAccumulator(maxTicksPerAdvance: 8);
        int ticks = 0;
        for (int i = 0; i < 30; i++) ticks += acc.Advance(1.0 / 30.0);
        Assert.That(ticks, Is.EqualTo(30));
    }

    [Test]
    public void Long_hitch_is_capped_and_the_rest_is_dropped()
    {
        var acc = new TickAccumulator(maxTicksPerAdvance: 8);

        Assert.That(acc.Advance(1.0), Is.EqualTo(8));
        Assert.That(acc.DroppedTicks, Is.EqualTo(22));
        Assert.That(acc.Advance(0.0), Is.EqualTo(0), "no backlog after a capped hitch");
    }

    [Test]
    public void Negative_time_is_ignored()
    {
        var acc = new TickAccumulator(maxTicksPerAdvance: 8);
        Assert.That(acc.Advance(-5.0), Is.EqualTo(0));
        Assert.That(acc.Advance(SimInfo.SecondsPerTick), Is.EqualTo(1));
    }
}
