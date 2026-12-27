using System;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>Hello, Welcome and Refusal: the reliable messages around a seat (docs/BLUEPRINT.md §3).</summary>
public class HandshakeTests
{
    private static byte[] Bytes(Func<BitWriter, bool> write, out int count)
    {
        var buffer = new byte[64];
        var w = new BitWriter(buffer);
        Assert.That(write(w), Is.True);
        count = w.ByteCount;
        return buffer;
    }

    [Test]
    public void A_hello_comes_back_exactly_with_all_64_bits_of_the_fingerprint()
    {
        var hello = new Hello { Version = 9, Fingerprint = 0xF00D_0000_0000_BEEFUL, Team = TeamId.Team2, Pick = 4 };
        byte[] b = Bytes(hello.Write, out int n);
        Assert.That(n, Is.LessThanOrEqualTo(Hello.MaxBytes));
        var back = new Hello { Token = 5, Session = 9 };
        Assert.That(back.TryRead(new BitReader(b, n)), Is.True);
        Assert.That((back.Version, back.Fingerprint, back.Team, back.Pick, back.Token), Is.EqualTo((9u, 0xF00D_0000_0000_BEEFUL, TeamId.Team2, 4, 0UL)));

        Assert.That(back.Session, Is.Zero);
        hello.Token = 0x8000_0000_0000_0001UL; // coming back to a seat: all 64 bits
        hello.Session = 0xDEAD_BEEF;
        b = Bytes(hello.Write, out int withToken);
        Assert.That(withToken - n, Is.EqualTo(8), "a token costs 8 bytes (64 bits; the flag bit fits the padding)");
        Assert.That(withToken, Is.LessThanOrEqualTo(Hello.MaxBytes));
        Assert.That(back.TryRead(new BitReader(b, withToken)), Is.True);
        Assert.That((back.Token, back.Session), Is.EqualTo((0x8000_0000_0000_0001UL, 0xDEAD_BEEFu)));
        Assert.That((back.Room, back.Bots, back.Practice), Is.EqualTo((0u, BotTier.Medium, false)));
        (hello.Room, hello.Bots, hello.Practice) = (RoomCode.Last, BotTier.Hard, true);
        b = Bytes(hello.Write, out n);
        Assert.That(n, Is.LessThanOrEqualTo(Hello.MaxBytes));
        Assert.That(back.TryRead(new BitReader(b, n)), Is.True);
        Assert.That((back.Room, back.Bots, back.Practice, back.Session), Is.EqualTo((RoomCode.Last, BotTier.Hard, true, 0xDEAD_BEEFu)));
    }

    [Test]
    public void A_welcome_and_a_refusal_come_back_exactly()
    {
        var welcome = new Welcome
        {
            Team = TeamId.Team2, Pick = 3, Claimant = new UnitId(517, 9), Tick = 123_456, Token = 0xFFFF_0000_1234_0001UL, LastFrame = 65_535,
            Resumes = true,
        };
        byte[] b = Bytes(welcome.Write, out int n);
        Assert.That(n, Is.LessThanOrEqualTo(Welcome.MaxBytes));
        var back = new Welcome();
        Assert.That(back.TryRead(new BitReader(b, n)), Is.True);
        Assert.That((back.Team, back.Pick, back.Claimant, back.Tick, back.Token, back.LastFrame, back.Resumes),
            Is.EqualTo((TeamId.Team2, 3, new UnitId(517, 9), 123_456u, 0xFFFF_0000_1234_0001UL, (ushort)65_535, true)));
        welcome.Resumes = false;
        b = Bytes(welcome.Write, out n);
        Assert.That(back.TryRead(new BitReader(b, n)) && !back.Resumes, Is.True);
        Assert.Throws<InvalidOperationException>(() => new Welcome { Claimant = new UnitId(1, 1) }.Write(new BitWriter(new byte[64])), "a welcome gives a token");

        foreach (RefusalReason reason in Enum.GetValues<RefusalReason>().Where(r => r != RefusalReason.None))
        {
            b = Bytes(new Refusal { Reason = reason }.Write, out n);
            Assert.That(n, Is.LessThanOrEqualTo(Refusal.MaxBytes));
            var r = new Refusal();
            Assert.That(r.TryRead(new BitReader(b, n)) && r.Reason == reason, Is.True);
        }
    }

    [Test]
    public void A_message_cut_short_with_bytes_left_over_or_of_another_type_is_refused()
    {
        var hello = new Hello { Fingerprint = 77, Team = TeamId.Team1, Pick = 2 };
        byte[] b = Bytes(hello.Write, out int n);
        for (int cut = 0; cut < n; cut++) Assert.That(new Hello().TryRead(new BitReader(b, cut)), Is.False, $"cut to {cut}");
        Assert.That(new Hello().TryRead(new BitReader(b, n + 1)), Is.False, "a byte left over");
        Assert.That(new Welcome().TryRead(new BitReader(b, n)), Is.False, "a hello is not a welcome");

        hello.Token = 99;
        b = Bytes(hello.Write, out n);
        for (int cut = 0; cut < n; cut++) Assert.That(new Hello().TryRead(new BitReader(b, cut)), Is.False, $"with a token, cut to {cut}");
        b = Bytes(new Welcome { Claimant = new UnitId(1, 1), Token = 1 }.Write, out n);
        for (int cut = 0; cut < n; cut++) Assert.That(new Welcome().TryRead(new BitReader(b, cut)), Is.False);
        b = Bytes(new Refusal { Reason = RefusalReason.Version }.Write, out n);
        for (int cut = 0; cut < n; cut++) Assert.That(new Refusal().TryRead(new BitReader(b, cut)), Is.False);
        Assert.That(new Refusal().TryRead(new BitReader(b, n + 1)), Is.False);
    }

    [Test]
    public void A_set_padding_bit_is_refused()
    {
        void Check(Func<BitWriter, bool> write, Func<BitReader, bool> read)
        {
            var buffer = new byte[64];
            var w = new BitWriter(buffer);
            write(w);
            Assert.That(w.BitCount % 8, Is.Not.Zero, "the message must end mid-byte for this test");
            Assert.That(read(new BitReader(buffer, w.ByteCount)), Is.True);
            buffer[w.BitCount >> 3] |= (byte)(1 << (w.BitCount & 7));
            Assert.That(read(new BitReader(buffer, w.ByteCount)), Is.False);
        }
        Check(new Hello { Fingerprint = 5 }.Write, new Hello().TryRead);
        Check(new Welcome { Claimant = new UnitId(3, 1), Token = 2 }.Write, new Welcome().TryRead);
        Check(new Refusal { Reason = RefusalReason.SeatTaken }.Write, new Refusal().TryRead);
    }

    [Test]
    public void A_welcome_to_no_unit_or_with_no_token_and_a_refusal_with_no_reason_are_refused()
    {
        bool Forged(uint generation, ulong token)
        {
            var w = new BitWriter(new byte[64]);
            w.WriteBits((uint)MessageType.Welcome, 8);
            w.WriteRanged(1, 1, 2);
            w.WriteRanged(0, 0, 4);
            w.WriteRanged(5, 0, 1023);
            w.WriteVarUInt(generation); // 0: no unit
            w.WriteVarUInt(10);
            w.WriteBits((uint)token, 32);
            w.WriteBits((uint)(token >> 32), 32);
            w.WriteBits(0, 16);
            w.WriteBool(false);
            return new Welcome().TryRead(new BitReader(w.Buffer, w.ByteCount));
        }
        Assert.That(Forged(1, 7), Is.True, "the forgery is well made");
        Assert.That(Forged(0, 7), Is.False, "no unit");
        Assert.That(Forged(1, 0), Is.False, "no token");
        Assert.Throws<ArgumentOutOfRangeException>(() => new Refusal().Write(new BitWriter(new byte[8])), "a refusal needs a reason");
    }

    [Test]
    public void Random_bytes_never_throw()
    {
        var rng = new Pcg32(9, 9);
        var buffer = new byte[40];
        for (int round = 0; round < 20_000; round++)
        {
            int length = rng.NextInt(buffer.Length + 1);
            for (int i = 0; i < length; i++) buffer[i] = (byte)rng.NextUInt();
            buffer[0] = (byte)(4 + rng.NextInt(3));
            new Hello().TryRead(new BitReader(buffer, length));
            new Welcome().TryRead(new BitReader(buffer, length));
            new Refusal().TryRead(new BitReader(buffer, length));
        }
    }
}
