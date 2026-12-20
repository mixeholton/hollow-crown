using System;
using HollowCrown.Net;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>Bit packing and quantisation for the wire protocol (docs/BLUEPRINT.md §3).</summary>
public class BitPackingTests
{
    [Test]
    public void Random_fields_of_every_width_come_back_exactly()
    {
        var rng = new Pcg32(7, 1);
        var buffer = new byte[4096];
        var writer = new BitWriter(buffer);
        var widths = new int[2000];
        var values = new uint[2000];
        for (int i = 0; i < widths.Length; i++)
        {
            widths[i] = rng.NextInt(33);
            uint mask = widths[i] == 32 ? uint.MaxValue : (1u << widths[i]) - 1;
            values[i] = rng.NextUInt() & mask;
            writer.WriteBits(values[i], widths[i]);
        }
        Assert.That(writer.Overflowed, Is.False);

        var reader = new BitReader(buffer, writer.ByteCount);
        for (int i = 0; i < widths.Length; i++)
            Assert.That(reader.ReadBits(widths[i]), Is.EqualTo(values[i]), $"field {i} ({widths[i]} bits)");
        Assert.That(reader.IsBad, Is.False);
        Assert.That(reader.BitsLeft, Is.LessThan(8));
    }

    [Test]
    public void Bits_above_the_width_are_dropped_and_padding_is_zero()
    {
        var buffer = new byte[] { 0xFF, 0xFF };
        var writer = new BitWriter(buffer);
        writer.WriteBits(0xFFu, 3);
        Assert.That(writer.ByteCount, Is.EqualTo(1));
        Assert.That(buffer[0], Is.EqualTo(0b111), "the 5 bits after the field must be zero, not what the buffer held");
    }

    [TestCase(0, 0, 0)]
    [TestCase(0, 1, 1)]
    [TestCase(0, 7, 3)]
    [TestCase(0, 8, 4)]
    [TestCase(-3, 3, 3)]
    [TestCase(0, 1023, 10)]
    [TestCase(int.MinValue, int.MaxValue, 32)]
    public void A_range_takes_just_enough_bits(int min, int max, int bits) =>
        Assert.That(Bits.ForRange(min, max), Is.EqualTo(bits));

    [Test]
    public void Ranged_values_round_trip_at_both_ends()
    {
        var buffer = new byte[16];
        var writer = new BitWriter(buffer);
        writer.WriteRanged(-5, -5, 10);
        writer.WriteRanged(10, -5, 10);
        writer.WriteRanged(42, 42, 42);
        Assert.That(writer.BitCount, Is.EqualTo(8), "two 4-bit fields and a one-value range that takes none");
        var reader = new BitReader(buffer, writer.ByteCount);
        Assert.That(reader.ReadRanged(-5, 10), Is.EqualTo(-5));
        Assert.That(reader.ReadRanged(-5, 10), Is.EqualTo(10));
        Assert.That(reader.ReadRanged(42, 42), Is.EqualTo(42));
        Assert.That(reader.IsBad, Is.False);
    }

    [Test]
    public void Writing_outside_a_range_is_a_programming_error()
    {
        var writer = new BitWriter(new byte[4]);
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.WriteRanged(11, 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.WriteRanged(-1, 0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => writer.WriteBits(0, 33));
    }

    [Test]
    public void A_value_read_above_its_range_marks_the_message_bad()
    {
        var buffer = new byte[1];
        new BitWriter(buffer).WriteBits(15, 4); // 15 fits 4 bits, but the range is 0..10
        var reader = new BitReader(buffer, 1);
        Assert.That(reader.ReadRanged(0, 10), Is.EqualTo(0));
        Assert.That(reader.IsBad, Is.True);
    }

    [Test]
    public void One_above_the_range_is_already_bad()
    {
        var buffer = new byte[1];
        new BitWriter(buffer).WriteBits(11, 4);
        var reader = new BitReader(buffer, 1);
        reader.ReadRanged(0, 10);
        Assert.That(reader.IsBad, Is.True);
    }

    [Test]
    public void A_bad_reader_reads_only_zeros_from_then_on()
    {
        var reader = new BitReader(new byte[] { 0xAB }, 1);
        reader.ReadBits(9);
        Assert.That(reader.ReadBits(8), Is.Zero, "a short read must not leave the rest to be misread");
        Assert.That(reader.IsBad, Is.True);
    }

    [Test]
    public void Reading_past_the_end_marks_the_message_bad_without_throwing()
    {
        var reader = new BitReader(new byte[] { 0xAB }, 1);
        Assert.That(reader.ReadBits(8), Is.EqualTo(0xABu));
        Assert.That(reader.ReadBits(1), Is.EqualTo(0u));
        Assert.That(reader.IsBad, Is.True);
        Assert.That(reader.ReadBits(0), Is.EqualTo(0u), "once bad, it stays bad");
        Assert.That(reader.IsBad, Is.True);
    }

    [Test]
    public void A_reader_only_reads_the_bytes_it_was_given()
    {
        var reader = new BitReader(new byte[] { 1, 2, 3 }, 2);
        reader.ReadBits(16);
        reader.ReadBits(1);
        Assert.That(reader.IsBad, Is.True);
    }

    [Test]
    public void Writing_past_the_end_sets_overflowed_and_keeps_what_fit()
    {
        var buffer = new byte[2];
        var writer = new BitWriter(buffer);
        writer.WriteBits(0xABCD, 16);
        writer.WriteBits(1, 1);
        Assert.That(writer.Overflowed, Is.True);
        Assert.That(writer.BitCount, Is.EqualTo(16));
        Assert.That(buffer, Is.EqualTo(new byte[] { 0xCD, 0xAB }));
        writer.Reset();
        Assert.That(writer.Overflowed, Is.False);
        Assert.That(writer.BitCount, Is.Zero);
    }

    [TestCase(0u, 1)]
    [TestCase(127u, 1)]
    [TestCase(128u, 2)]
    [TestCase(16383u, 2)]
    [TestCase(16384u, 3)]
    [TestCase(uint.MaxValue, 5)]
    public void Var_ints_stay_small_for_small_numbers(uint value, int bytes)
    {
        var buffer = new byte[8];
        var writer = new BitWriter(buffer);
        writer.WriteVarUInt(value);
        Assert.That(writer.ByteCount, Is.EqualTo(bytes));
        var reader = new BitReader(buffer, writer.ByteCount);
        Assert.That(reader.ReadVarUInt(), Is.EqualTo(value));
        Assert.That(reader.IsBad, Is.False);
    }

    [Test]
    public void A_var_int_longer_than_32_bits_is_bad()
    {
        var reader = new BitReader(new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0x1F }, 5); // 35 bits of value
        reader.ReadVarUInt();
        Assert.That(reader.IsBad, Is.True);

        reader.Reset(new byte[] { 0x80, 0x80, 0x80, 0x80, 0x80, 0x01 }, 6); // never ends within 5 groups
        reader.ReadVarUInt();
        Assert.That(reader.IsBad, Is.True);
    }

    [Test]
    public void Coordinates_travel_within_half_a_centimetre()
    {
        var rng = new Pcg32(11, 3);
        float worst = 0f;
        for (int i = 0; i < 10000; i++)
        {
            float x = rng.Range(-90f, 290f);
            worst = Math.Max(worst, Math.Abs(Quantize.Coordinate(x) - x));
        }
        Assert.That(worst, Is.LessThanOrEqualTo(0.005f + 1e-4f));
        Assert.That(Bits.ForRange(0, Quantize.Steps(Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale)), Is.EqualTo(16));
    }

    [Test]
    public void Coordinates_off_the_wire_range_are_clamped_and_nan_does_not_travel()
    {
        Assert.That(Quantize.Coordinate(-1000f), Is.EqualTo(Quantize.CoordinateMin));
        Assert.That(Quantize.Coordinate(1e9f), Is.EqualTo(Quantize.CoordinateMax).Within(1e-3f));
        Assert.That(Quantize.Coordinate(float.PositiveInfinity), Is.EqualTo(Quantize.CoordinateMax).Within(1e-3f));
        Assert.That(float.IsFinite(Quantize.Coordinate(float.NaN)), Is.True);
    }

    [Test]
    public void Quantising_twice_changes_nothing()
    {
        var rng = new Pcg32(5, 5);
        for (int i = 0; i < 1000; i++)
        {
            float once = Quantize.Coordinate(rng.Range(0f, 160f));
            Assert.That(Quantize.Coordinate(once), Is.EqualTo(once));
        }
    }

    [Test]
    public void Facing_travels_within_one_step_of_256()
    {
        float worstDegrees = 0f;
        for (int d = 0; d < 3600; d++)
        {
            double radians = d / 10.0 * Math.PI / 180.0;
            var facing = new Vec2((float)Math.Cos(radians), (float)Math.Sin(radians));
            Vec2 back = Quantize.FromAngle(Quantize.ToAngle(facing));
            double error = Math.Abs(Math.Atan2(facing.X * back.Y - facing.Y * back.X, facing.X * back.X + facing.Y * back.Y));
            worstDegrees = Math.Max(worstDegrees, (float)(error * 180 / Math.PI));
            Assert.That(Quantize.ToAngle(facing), Is.InRange(0, 255));
        }
        Assert.That(worstDegrees, Is.LessThanOrEqualTo(360f / 256f / 2f + 1e-3f));
        Assert.That(Quantize.ToAngle(new Vec2(0, 1)), Is.EqualTo(64), "counter-clockwise from +x");
        Assert.That(Quantize.ToAngle(Vec2.Zero), Is.Zero);
    }

    [TestCase(0f, 0)]
    [TestCase(0.3f, 1)]
    [TestCase(1f, 1)]
    [TestCase(99.01f, 100)]
    [TestCase(-5f, 0)]
    [TestCase(float.NaN, 0)]
    [TestCase(1e12f, Quantize.MaxWhole)]
    public void Health_shows_as_whole_numbers_rounded_up(float amount, int shown) =>
        Assert.That(Quantize.ToWhole(amount), Is.EqualTo(shown));
}
