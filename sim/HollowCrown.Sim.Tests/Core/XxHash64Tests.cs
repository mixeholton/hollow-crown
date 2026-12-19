using System;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Tests.Core;

public class XxHash64Tests
{
    [Test]
    public void Empty_input_matches_the_published_value()
    {
        Assert.That(XxHash64.Hash(ReadOnlySpan<byte>.Empty), Is.EqualTo(0xEF46DB3751D8E999UL));
    }

    [Test]
    public void Matches_reference_implementation_for_every_length_up_to_300_bytes()
    {
        var rng = new Pcg32(11, 11);
        for (int length = 0; length <= 300; length++)
        {
            var data = new byte[length];
            for (int i = 0; i < length; i++) data[i] = (byte)rng.NextUInt();

            ulong expected = System.IO.Hashing.XxHash64.HashToUInt64(data);
            Assert.That(XxHash64.Hash(data), Is.EqualTo(expected), $"length {length}");
        }
    }

    [Test]
    public void Matches_reference_implementation_with_a_seed()
    {
        byte[] data = "Hollow Crown"u8.ToArray();
        ulong expected = System.IO.Hashing.XxHash64.HashToUInt64(data, seed: 1234);
        Assert.That(XxHash64.Hash(data, seed: 1234), Is.EqualTo(expected));
    }
}
