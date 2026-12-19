using System;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Tests.Core;

public class Pcg32Tests
{
    [Test]
    public void Matches_reference_sequence_for_seed_42_stream_54()
    {
        // First outputs of the reference pcg32-demo (pcg-c) for pcg32_srandom_r(42, 54).
        uint[] expected = { 0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e };
        var rng = new Pcg32(42, 54);

        foreach (uint value in expected)
            Assert.That(rng.NextUInt(), Is.EqualTo(value));
    }

    [Test]
    public void Same_seed_and_stream_give_same_sequence()
    {
        var a = new Pcg32(1234, 7);
        var b = new Pcg32(1234, 7);
        for (int i = 0; i < 1000; i++)
            Assert.That(a.NextUInt(), Is.EqualTo(b.NextUInt()));
    }

    [Test]
    public void Different_streams_give_different_sequences()
    {
        var a = new Pcg32(1234, 1);
        var b = new Pcg32(1234, 2);
        int same = 0;
        for (int i = 0; i < 100; i++)
            if (a.NextUInt() == b.NextUInt()) same++;
        Assert.That(same, Is.LessThan(3));
    }

    [Test]
    public void Restored_state_continues_identically()
    {
        var original = new Pcg32(99, 3);
        for (int i = 0; i < 10; i++) original.NextUInt();

        var restored = Pcg32.FromState(original.State, original.Increment);
        for (int i = 0; i < 100; i++)
            Assert.That(restored.NextUInt(), Is.EqualTo(original.NextUInt()));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(7)]
    [TestCase(1000)]
    public void NextInt_stays_in_range(int bound)
    {
        var rng = new Pcg32(5, 5);
        for (int i = 0; i < 10_000; i++)
            Assert.That(rng.NextInt(bound), Is.InRange(0, bound - 1));
    }

    [Test]
    public void NextInt_hits_every_value_roughly_evenly()
    {
        var rng = new Pcg32(8, 8);
        var counts = new int[6];
        const int draws = 60_000;
        for (int i = 0; i < draws; i++) counts[rng.NextInt(6)]++;

        foreach (int c in counts)
            Assert.That(c, Is.InRange(draws / 6 * 0.95, draws / 6 * 1.05));
    }

    [TestCase(0)]
    [TestCase(-3)]
    public void NextInt_rejects_non_positive_bound(int bound)
    {
        var rng = new Pcg32(1, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => rng.NextInt(bound));
    }

    [Test]
    public void NextFloat_is_in_zero_to_one_exclusive()
    {
        var rng = new Pcg32(3, 3);
        for (int i = 0; i < 100_000; i++)
            Assert.That(rng.NextFloat(), Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
    }

    [Test]
    public void Range_stays_inside_min_and_max()
    {
        var rng = new Pcg32(4, 4);
        for (int i = 0; i < 10_000; i++)
            Assert.That(rng.Range(-2.5f, 7.5f), Is.GreaterThanOrEqualTo(-2.5f).And.LessThan(7.5f));
    }
}
