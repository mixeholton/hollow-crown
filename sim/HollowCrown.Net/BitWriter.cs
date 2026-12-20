using System;

namespace HollowCrown.Net
{
    /// <summary>
    /// Packs values into a caller-owned byte buffer, low bits first, so encoding a message never allocates. Writing
    /// past the end sets <see cref="Overflowed"/> and drops the bits instead of throwing: a message that does not fit
    /// is the caller's to split or refuse, and a server must not crash on one.
    /// </summary>
    public sealed class BitWriter
    {
        private byte[] _buffer;
        private int _bitPosition;

        public BitWriter(byte[] buffer)
        {
            _buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
        }

        /// <summary>Starts again at the front of <paramref name="buffer"/> (or the current one).</summary>
        public void Reset(byte[]? buffer = null)
        {
            if (buffer != null) _buffer = buffer;
            _bitPosition = 0;
            Overflowed = false;
        }

        public byte[] Buffer => _buffer;
        public int BitCount => _bitPosition;
        /// <summary>Whole bytes used, the last one padded with zeros.</summary>
        public int ByteCount => (_bitPosition + 7) >> 3;
        public bool Overflowed { get; private set; }

        /// <summary>The low <paramref name="bits"/> (0 to 32) of <paramref name="value"/>.</summary>
        public void WriteBits(uint value, int bits)
        {
            if (bits < 0 || bits > 32) throw new ArgumentOutOfRangeException(nameof(bits));
            if (_bitPosition + bits > _buffer.Length * 8)
            {
                Overflowed = true;
                return;
            }
            for (int i = 0; i < bits; i++)
            {
                int index = _bitPosition >> 3, shift = _bitPosition & 7;
                if (shift == 0) _buffer[index] = 0;
                if (((value >> i) & 1u) != 0) _buffer[index] |= (byte)(1 << shift);
                _bitPosition++;
            }
        }

        public void WriteBool(bool value) => WriteBits(value ? 1u : 0u, 1);

        /// <summary>An integer known to lie in [<paramref name="min"/>, <paramref name="max"/>], in just enough bits.</summary>
        public void WriteRanged(int value, int min, int max)
        {
            if (max < min) throw new ArgumentOutOfRangeException(nameof(max));
            if (value < min || value > max) throw new ArgumentOutOfRangeException(nameof(value), value, $"outside [{min}, {max}]");
            WriteBits((uint)(value - min), Bits.ForRange(min, max));
        }

        /// <summary>An unsigned number in groups of 7 bits, each with a "more follows" bit: small numbers stay small.</summary>
        public void WriteVarUInt(uint value)
        {
            while (value >= 0x80)
            {
                WriteBits((value & 0x7F) | 0x80, 8);
                value >>= 7;
            }
            WriteBits(value, 8);
        }

        /// <summary>
        /// An unsigned number in groups of <paramref name="group"/> bits, each followed by a "more follows" bit: a
        /// tighter var int for numbers that are usually tiny (gaps between slots, per-tick changes).
        /// </summary>
        public void WriteVarBits(uint value, int group)
        {
            if (group < 1 || group > 16) throw new ArgumentOutOfRangeException(nameof(group));
            uint mask = (1u << group) - 1;
            while (value > mask)
            {
                WriteBits(value & mask, group);
                WriteBool(true);
                value >>= group;
            }
            WriteBits(value, group);
            WriteBool(false);
        }

        /// <summary>A signed change, zig-zagged (0, −1, 1, −2, …) into <see cref="WriteVarBits"/>.</summary>
        public void WriteSigned(int value, int group) => WriteVarBits((uint)((value << 1) ^ (value >> 31)), group);

        /// <summary>A float as the nearest step of 1/<paramref name="scale"/> in [<paramref name="min"/>, <paramref name="max"/>], clamped.</summary>
        public void WriteQuantized(float value, float min, float max, int scale)
        {
            int steps = Quantize.Steps(min, max, scale);
            WriteRanged(Quantize.ToSteps(value, min, scale, steps), 0, steps);
        }
    }

    /// <summary>Bit-width helpers shared by the writer and the reader.</summary>
    public static class Bits
    {
        /// <summary>Bits needed for every integer in [min, max] (0 when there is only one).</summary>
        public static int ForRange(int min, int max)
        {
            uint span = (uint)((long)max - min);
            int bits = 0;
            while (span > 0)
            {
                bits++;
                span >>= 1;
            }
            return bits;
        }
    }
}
