using System;
using System.Linq;
using HollowCrown.Client;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M8: what a frame costs, part by part (docs/BLUEPRINT.md §4).</summary>
public class FrameCostsTests
{
    private long _now;
    private FrameCosts New(int capacity = 100) => new FrameCosts(capacity, () => _now, ticksPerSecond: 10_000); // ten a millisecond

    private void Frame(FrameCosts costs, long input, long units, long rest)
    {
        costs.Begin();
        _now += input;
        costs.Lap(FramePart.Input);
        _now += units;
        costs.Lap(FramePart.Units);
        _now += rest;
    }

    [Test]
    public void Each_part_gets_its_time_and_what_is_left_is_the_rest()
    {
        FrameCosts costs = New();
        costs.Lap(FramePart.Draw); // before any frame: nobody's
        Frame(costs, 10, 20, 30);
        Assert.That(costs.Count, Is.Zero, "not over yet");
        costs.Begin();
        Assert.That(costs.Count, Is.EqualTo(1));
        Assert.That((costs.Whole(0.5), costs.Part(FramePart.Input, 0.5), costs.Part(FramePart.Units, 0.5), costs.Part(FramePart.Rest, 0.5), costs.Part(FramePart.Draw, 0.5)), Is.EqualTo((6f, 1f, 2f, 3f, 0f)));
    }

    [Test]
    public void A_part_that_comes_twice_is_counted_together()
    {
        FrameCosts costs = New();
        Frame(costs, 10, 20, 0);
        _now += 5;
        costs.Lap(FramePart.Input);
        costs.Begin();
        Assert.That((costs.Part(FramePart.Input, 1), costs.Part(FramePart.Rest, 1), costs.Whole(1)), Is.EqualTo((1.5f, 0f, 3.5f)));
    }

    [Test]
    public void Parts_together_are_added_in_each_frame_and_not_their_worst()
    {
        FrameCosts costs = New();
        Assert.That(costs.Together(1, FramePart.Input), Is.Zero);
        Frame(costs, 100, 10, 5);
        Frame(costs, 20, 50, 5);
        costs.Begin();
        Assert.That((costs.Together(1, FramePart.Input, FramePart.Units), costs.Together(0, FramePart.Input, FramePart.Units)), Is.EqualTo((11f, 7f)));
        Assert.That((costs.Together(1, FramePart.Units), costs.Together(1)), Is.EqualTo((5f, 0f)));
    }

    [Test]
    public void Shares_of_the_frames_whatever_order_they_came_in()
    {
        FrameCosts costs = New();
        for (int i = 0; i < 100; i++) Frame(costs, 10 * (i * 37 % 100 + 1), 0, 0); // 1 to 100 ms
        costs.Begin();
        Assert.That(costs.Last, Is.EqualTo(64f), "99 * 37 % 100 + 1");
        Assert.That((costs.Whole(0), costs.Whole(0.5), costs.Whole(0.95), costs.Whole(0.99), costs.Whole(1)), Is.EqualTo((1f, 50f, 95f, 99f, 100f)));
        Assert.That((costs.Over(90f), costs.Over(100f), costs.Over(0f)), Is.EqualTo((10, 0, 100)));
    }

    [Test]
    public void Full_it_counts_no_more_and_takes_no_memory()
    {
        FrameCosts costs = New(3);
        Frame(costs, 1, 1, 1);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10; i++) Frame(costs, 10, 10, 10);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        Assert.That((costs.Count, costs.IsFull, costs.Whole(1)), Is.EqualTo((3, true, 3f)));
    }

    [Test]
    public void The_report_says_all_of_it_the_same_in_every_country()
    {
        FrameCosts costs = New();
        Assert.That(costs.Whole(0.5), Is.Zero, "no frame yet");
        Frame(costs, 15, 0, 0);
        costs.Begin();
        string[] lines = costs.Report().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.That(lines, Has.Length.EqualTo(2 + FrameCosts.Parts));
        Assert.That(lines[0], Does.StartWith("1 frames"));
        Assert.That(lines[1].Split(' ', StringSplitOptions.RemoveEmptyEntries), Is.EqualTo(new[] { "whole", "1.500", "1.500", "1.500", "1.500", "0" }));
        Assert.That(lines.Skip(2).Select(l => l.Trim().Split(' ')[0]), Is.EqualTo(Enum.GetNames(typeof(FramePart)).Select(n => n.ToLowerInvariant())));
    }

    [Test]
    public void Memory_is_whoevers_part_took_it_and_a_collection_takes_nothing()
    {
        long held = 1000;
        var costs = new FrameCosts(2, () => _now, 1000, () => held);
        for (int i = 0; i < 3; i++) // the third has no room
        {
            costs.Begin();
            held += 40;
            costs.Lap(FramePart.Input);
            held -= 500; // collected
            costs.Lap(FramePart.Units);
            held += 10;
        }
        costs.Begin();
        Assert.That((costs.Bytes(FramePart.Input), costs.Bytes(FramePart.Units), costs.Bytes(FramePart.Rest)), Is.EqualTo((40.0, 0.0, 10.0)));
        Assert.That(costs.Report().Split('\n')[1], Does.EndWith(" 50"));
        Assert.That((New().Bytes(FramePart.Input), New().Last), Is.EqualTo((0.0, 0f)));
    }

    [Test]
    public void The_slowest_are_named_with_when_and_what_worst_first()
    {
        FrameCosts costs = New();
        Assert.That(costs.Slowest(0f, 5), Is.Empty);
        Frame(costs, 50, 50, 0);     // 10 ms
        Frame(costs, 0, 10, 190);    // 20 ms, most of it the rest
        Frame(costs, 0, 400, 10);    // 41 ms, most of it the units
        Frame(costs, 0, 0, 100);
        costs.Begin();
        Assert.That(costs.Slowest(10f, 5), Is.EqualTo("  after 0.03 s: 41.0 ms, of it units 40.0\n  after 0.01 s: 20.0 ms, of it rest 19.0\n"));
        Assert.That(costs.Slowest(10f, 1), Is.EqualTo("  after 0.03 s: 41.0 ms, of it units 40.0\n"));
    }

    [Test]
    public void It_needs_room_and_a_clock()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameCosts(0, () => 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FrameCosts(1, () => 0, 0));
        Assert.Throws<ArgumentNullException>(() => new FrameCosts(1, null!, 1));
    }
}
