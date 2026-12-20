using System;
using HollowCrown.Net;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>Commands on the wire and the client's input message (docs/BLUEPRINT.md §3).</summary>
public class ClientInputTests
{
    private static readonly UnitId Me = new UnitId(3, 1);
    private static readonly UnitId Foe = new UnitId(517, 12345);

    private static Command[] EveryKind() => new[]
    {
        Command.Move(Me, new Vec2(12.34f, 56.78f)),
        Command.FromParts(CommandType.AttackMove, Me, new Vec2(80f, 55f), UnitId.None, 0),
        Command.FromParts(CommandType.Ping, Me, new Vec2(-3.5f, 200.25f), UnitId.None, 0),
        Command.Attack(Me, Foe),
        Command.Cast(Me, 2, new Vec2(40.01f, 40.02f)),
        Command.Cast(Me, AbilitySlots.Count - 1, new Vec2(1f, 2f), Foe),
        Command.Buy(Me, 23),
        Command.Sell(Me, 5),
        Command.LevelUp(Me, AbilitySlots.Ultimate),
        Command.Stop(Me),
        Command.Recall(Me),
        Command.Claim(Me),
    };

    private static (byte[] buffer, int bytes) Encode(ClientInput input)
    {
        var buffer = new byte[ClientInput.MaxBytes];
        var writer = new BitWriter(buffer);
        Assert.That(input.Write(writer), Is.True);
        return (buffer, writer.ByteCount);
    }

    private static void AssertSame(in Command got, in Command sent, UnitId unit)
    {
        Assert.That(got.Type, Is.EqualTo(sent.Type));
        Assert.That(got.Unit, Is.EqualTo(unit));
        Assert.That(got.Target, Is.EqualTo(sent.Target), sent.Type.ToString());
        Assert.That(got.Slot, Is.EqualTo(sent.Slot), sent.Type.ToString());
        Assert.That(got.Point, Is.EqualTo(Quantize.Point(sent.Point)), sent.Type.ToString());
    }

    [Test]
    public void Every_kind_of_command_round_trips()
    {
        var input = new ClientInput { Sequence = 65535, AckedSnapshotTick = 72_000 };
        foreach (Command command in EveryKind()) Assert.That(input.TryAdd(command), Is.True);
        (byte[] buffer, int bytes) = Encode(input);

        var back = new ClientInput();
        Assert.That(back.TryRead(new BitReader(buffer, bytes), Me), Is.True);
        Assert.That(back.Sequence, Is.EqualTo(65535));
        Assert.That(back.AckedSnapshotTick, Is.EqualTo(72_000u));
        Assert.That(back.Count, Is.EqualTo(input.Count));
        for (int i = 0; i < input.Count; i++) AssertSame(in back[i], in input[i], Me);
    }

    [Test]
    public void Points_arrive_within_half_a_centimetre()
    {
        var input = new ClientInput();
        input.TryAdd(Command.Move(Me, new Vec2(12.344f, 56.786f)));
        (byte[] buffer, int bytes) = Encode(input);
        var back = new ClientInput();
        back.TryRead(new BitReader(buffer, bytes), Me);
        Assert.That(back[0].Point.X, Is.EqualTo(12.34f).Within(1e-4f));
        Assert.That(back[0].Point.Y, Is.EqualTo(56.79f).Within(1e-4f));
    }

    [Test]
    public void Commands_are_orders_for_the_senders_own_unit_whatever_they_named()
    {
        var input = new ClientInput();
        input.TryAdd(Command.Move(Foe, new Vec2(1, 1))); // a client naming someone else's unit
        input.TryAdd(Command.Attack(Foe, Me));
        (byte[] buffer, int bytes) = Encode(input);

        var back = new ClientInput();
        back.TryRead(new BitReader(buffer, bytes), Me);
        Assert.That(back[0].Unit, Is.EqualTo(Me));
        Assert.That(back[1].Unit, Is.EqualTo(Me));
        Assert.That(back[1].Target, Is.EqualTo(Me), "the target is sent as named; the world refuses attacking yourself");
    }

    [Test]
    public void Messages_are_small()
    {
        var input = new ClientInput { Sequence = 1234, AckedSnapshotTick = 30_000 };
        Assert.That(Encode(input).bytes, Is.EqualTo(7), "an empty message: type, sequence, 3-byte tick, count");
        input.TryAdd(Command.Move(Me, new Vec2(80, 55)));
        Assert.That(Encode(input).bytes, Is.EqualTo(12), "one move: 4 + 32 bits more");
        input.Clear();
        input.TryAdd(Command.Cast(Me, 1, new Vec2(80, 55), Foe));
        Assert.That(Encode(input).bytes, Is.LessThanOrEqualTo(15));
    }

    [Test]
    public void A_full_message_of_the_largest_commands_fits_max_bytes()
    {
        var input = new ClientInput { Sequence = ushort.MaxValue, AckedSnapshotTick = uint.MaxValue };
        var big = Command.Cast(Me, CommandCodec.MaxCastSlot, new Vec2(1, 1), new UnitId(1023, int.MaxValue));
        while (input.TryAdd(big)) { }
        Assert.That(input.Count, Is.EqualTo(ClientInput.MaxCommands));
        var writer = new BitWriter(new byte[ClientInput.MaxBytes]);
        Assert.That(input.Write(writer), Is.True);
        Assert.That(writer.Overflowed, Is.False);
    }

    [Test]
    public void A_message_that_does_not_fit_says_so()
    {
        var input = new ClientInput();
        input.TryAdd(Command.Move(Me, new Vec2(1, 1)));
        Assert.That(input.Write(new BitWriter(new byte[4])), Is.False);
    }

    [Test]
    public void A_full_message_refuses_more_commands()
    {
        var input = new ClientInput();
        for (int i = 0; i < ClientInput.MaxCommands; i++) Assert.That(input.TryAdd(Command.Stop(Me)), Is.True);
        Assert.That(input.TryAdd(Command.Stop(Me)), Is.False);
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = input[ClientInput.MaxCommands].Type);
    }

    [Test]
    public void Commands_with_no_wire_form_are_programming_errors()
    {
        var writer = new BitWriter(new byte[64]);
        Assert.Throws<ArgumentException>(() => CommandCodec.Write(writer, default));
        Assert.Throws<ArgumentException>(() => CommandCodec.Write(writer, Command.Move(Me, new Vec2(float.NaN, 0))));
        Assert.Throws<ArgumentException>(() => CommandCodec.Write(writer, Command.Buy(Me, -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => CommandCodec.Write(writer, Command.Attack(Me, new UnitId(1024, 1))));
        Assert.Throws<ArgumentOutOfRangeException>(() => CommandCodec.Write(writer, Command.Cast(Me, 8, Vec2.Zero)));
    }

    [Test]
    public void A_message_cut_short_anywhere_is_refused()
    {
        var input = new ClientInput { Sequence = 9, AckedSnapshotTick = 400 };
        foreach (Command command in EveryKind()) input.TryAdd(command);
        (byte[] buffer, int bytes) = Encode(input);
        var back = new ClientInput();
        for (int cut = 0; cut < bytes; cut++)
        {
            Assert.That(back.TryRead(new BitReader(buffer, cut), Me), Is.False, $"cut to {cut} of {bytes} bytes");
            Assert.That(back.Count, Is.Zero);
        }
    }

    [Test]
    public void Trailing_bytes_or_non_zero_padding_are_refused()
    {
        var input = new ClientInput();
        input.TryAdd(Command.Stop(Me)); // 69 bits: 3 bits of padding
        var buffer = new byte[ClientInput.MaxBytes];
        var writer = new BitWriter(buffer);
        input.Write(writer);
        int bytes = writer.ByteCount;
        var back = new ClientInput();
        Assert.That(back.TryRead(new BitReader(buffer, bytes), Me), Is.True);
        Assert.That(back.TryRead(new BitReader(buffer, bytes + 1), Me), Is.False, "a byte too many");
        buffer[bytes - 1] |= 0x80;
        Assert.That(back.TryRead(new BitReader(buffer, bytes), Me), Is.False, "a padding bit set");
    }

    [Test]
    public void Wrong_message_types_and_unknown_commands_are_refused()
    {
        var back = new ClientInput();
        Assert.That(back.TryRead(new BitReader(new byte[] { 2, 0, 0, 0, 0 }, 5), Me), Is.False);
        Assert.That(back.TryRead(new BitReader(Array.Empty<byte>(), 0), Me), Is.False);

        foreach (uint type in new uint[] { 0, 12, 15 })
        {
            var buffer = new byte[16];
            var writer = new BitWriter(buffer);
            writer.WriteBits((uint)MessageType.ClientInput, 8);
            writer.WriteBits(0, 16);
            writer.WriteVarUInt(0);
            writer.WriteRanged(1, 0, ClientInput.MaxCommands);
            writer.WriteBits(type, CommandCodec.TypeBits);
            Assert.That(back.TryRead(new BitReader(buffer, writer.ByteCount), Me), Is.False, $"command type {type}");
        }
    }

    [Test]
    public void Each_command_cut_short_at_any_bit_is_refused_by_the_codec()
    {
        foreach (Command command in EveryKind())
        {
            var buffer = new byte[32];
            var writer = new BitWriter(buffer);
            CommandCodec.Write(writer, in command);
            for (int bits = 0; bits < writer.BitCount; bits++)
            {
                // The reader must run out after exactly `bits` bits, so pad at the front, not the back.
                int lead = (8 - bits % 8) % 8;
                var cut = new BitWriter(new byte[32]);
                cut.WriteBits(0, lead);
                var source = new BitReader(buffer, writer.ByteCount);
                for (int i = 0; i < bits; i++) cut.WriteBool(source.ReadBool());
                var reader = new BitReader(cut.Buffer, cut.ByteCount);
                reader.ReadBits(lead);
                Assert.That(CommandCodec.TryRead(reader, Me, out _), Is.False, $"{command.Type} cut to {bits} of {writer.BitCount} bits");
            }
        }
    }

    [Test]
    public void Numbers_too_big_for_the_world_are_refused_or_made_harmless()
    {
        var buffer = new byte[16];
        var writer = new BitWriter(buffer);
        writer.WriteBits((uint)CommandType.Buy, CommandCodec.TypeBits);
        writer.WriteVarUInt(uint.MaxValue);
        Assert.That(CommandCodec.TryRead(new BitReader(buffer, writer.ByteCount), Me, out _), Is.False, "a slot above int.MaxValue");

        writer.Reset();
        writer.WriteBits((uint)CommandType.Attack, CommandCodec.TypeBits);
        writer.WriteRanged(7, 0, CommandCodec.UnitIndexLimit - 1);
        writer.WriteVarUInt(uint.MaxValue);
        Assert.That(CommandCodec.TryRead(new BitReader(buffer, writer.ByteCount), Me, out Command attack), Is.True);
        Assert.That(attack.Target.Generation, Is.Zero, "a generation above int.MaxValue becomes a handle nobody holds");
    }

    [Test]
    public void A_count_above_the_limit_is_refused()
    {
        var buffer = new byte[16];
        var writer = new BitWriter(buffer);
        writer.WriteBits((uint)MessageType.ClientInput, 8);
        writer.WriteBits(0, 16);
        writer.WriteVarUInt(0);
        writer.WriteBits(31, Bits.ForRange(0, ClientInput.MaxCommands)); // 31 in a 0..16 field
        Assert.That(new ClientInput().TryRead(new BitReader(buffer, writer.ByteCount), Me), Is.False);
    }

    [Test]
    public void A_refused_message_leaves_no_commands_and_keeps_the_last_good_header()
    {
        var input = new ClientInput { Sequence = 5, AckedSnapshotTick = 90 };
        input.TryAdd(Command.Stop(Me));
        (byte[] buffer, int bytes) = Encode(input);
        var back = new ClientInput();
        Assert.That(back.TryRead(new BitReader(buffer, bytes), Me), Is.True);
        Assert.That(back.TryRead(new BitReader(buffer, bytes - 1), Me), Is.False);
        Assert.That(back.Count, Is.Zero);
        Assert.That(back.Sequence, Is.EqualTo(5));
        Assert.That(back.AckedSnapshotTick, Is.EqualTo(90u));
    }

    [Test]
    public void Random_bytes_never_throw_and_whatever_decodes_is_well_formed()
    {
        var rng = new Pcg32(99, 7);
        var buffer = new byte[ClientInput.MaxBytes];
        var back = new ClientInput();
        int decoded = 0;
        for (int round = 0; round < 50_000; round++)
        {
            int length = rng.NextInt(buffer.Length + 1);
            for (int i = 0; i < length; i++) buffer[i] = (byte)rng.NextUInt();
            if (length > 0 && rng.NextInt(2) == 0) buffer[0] = (byte)MessageType.ClientInput; // get past the first gate
            if (!back.TryRead(new BitReader(buffer, length), Me)) continue;
            decoded++;
            for (int i = 0; i < back.Count; i++)
            {
                Command c = back[i];
                Assert.That(c.Unit, Is.EqualTo(Me));
                Assert.That(c.Type, Is.InRange(CommandType.Move, CommandType.Claim));
                Assert.That(c.Point.IsFinite, Is.True);
                Assert.That(c.Slot, Is.GreaterThanOrEqualTo(0));
                Assert.That(c.Target.Generation, Is.GreaterThanOrEqualTo(0));
            }
        }
        Assert.That(decoded, Is.GreaterThan(0), "some short random messages should decode, or the fuzz reaches nothing");
    }

    [Test]
    public void Bit_flips_in_a_real_message_never_throw()
    {
        var input = new ClientInput { Sequence = 77, AckedSnapshotTick = 1234 };
        foreach (Command command in EveryKind()) input.TryAdd(command);
        (byte[] buffer, int bytes) = Encode(input);
        var back = new ClientInput();
        for (int bit = 0; bit < bytes * 8; bit++)
        {
            buffer[bit >> 3] ^= (byte)(1 << (bit & 7));
            back.TryRead(new BitReader(buffer, bytes), Me);
            buffer[bit >> 3] ^= (byte)(1 << (bit & 7));
        }
        Assert.That(back.TryRead(new BitReader(buffer, bytes), Me), Is.True);
    }

    [Test]
    public void Encoding_and_decoding_allocate_nothing()
    {
        var input = new ClientInput { Sequence = 1, AckedSnapshotTick = 2 };
        foreach (Command command in EveryKind()) input.TryAdd(command);
        var buffer = new byte[ClientInput.MaxBytes];
        var writer = new BitWriter(buffer);
        var reader = new BitReader(buffer, 0);
        var back = new ClientInput();
        for (int warm = 0; warm < 2; warm++)
        {
            writer.Reset();
            input.Write(writer);
            reader.Reset(buffer, writer.ByteCount);
            back.TryRead(reader, Me);
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            input.Sequence = (ushort)i;
            writer.Reset();
            input.Write(writer);
            reader.Reset(buffer, writer.ByteCount);
            back.TryRead(reader, Me);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.That(allocated, Is.Zero);
        Assert.That(back.Sequence, Is.EqualTo(999));
    }

    [Test]
    public void Points_on_the_centimetre_grid_arrive_exactly()
    {
        for (int cents = -10_000; cents <= 30_000; cents++)
        {
            float value = cents / 100f;
            Assert.That(Quantize.Coordinate(value), Is.EqualTo(value), $"{cents} cm");
        }
        Assert.That(BitConverter.SingleToInt32Bits(Quantize.Coordinate(0f)), Is.Zero, "0, not -0 or 2 µm off");
    }
}
