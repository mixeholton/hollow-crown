using System;

namespace HollowCrown.Net
{
    /// <summary>
    /// Reads what <see cref="BitWriter"/> wrote. Network input is never trusted: reading past the end, or a ranged
    /// value outside its range, sets <see cref="IsBad"/> and returns 0 rather than throwing, so a decoder reads on and
    /// checks once at the end (docs/BLUEPRINT.md §3, security).
    /// </summary>
    public sealed class BitReader
    {
        private byte[] _buffer;
        private int _bitLength;
        private int _bitPosition;

        public BitReader(byte[] buffer, int byteCount)
        {
            _buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
            Reset(buffer, byteCount);
        }

        public void Reset(byte[] buffer, int byteCount)
        {
            if (byteCount < 0 || byteCount > buffer.Length) throw new ArgumentOutOfRangeException(nameof(byteCount));
            _buffer = buffer;
            _bitLength = byteCount * 8;
            _bitPosition = 0;
            IsBad = false;
        }

        public bool IsBad { get; private set; }
        public int BitsLeft => _bitLength - _bitPosition;

        public uint ReadBits(int bits)
        {
            if (bits < 0 || bits > 32) throw new ArgumentOutOfRangeException(nameof(bits));
            if (IsBad || bits > BitsLeft)
            {
                IsBad = true;
                return 0;
            }
            uint value = 0;
            for (int i = 0; i < bits; i++)
            {
                if ((_buffer[_bitPosition >> 3] & (1 << (_bitPosition & 7))) != 0) value |= 1u << i;
                _bitPosition++;
            }
            return value;
        }

        public bool ReadBool() => ReadBits(1) != 0;

        public int ReadRanged(int min, int max)
        {
            uint raw = ReadBits(Bits.ForRange(min, max));
            if (raw > (uint)((long)max - min))
            {
                IsBad = true;
                return min;
            }
            return (int)(min + (long)raw);
        }

        public uint ReadVarUInt()
        {
            uint value = 0;
            for (int shift = 0; shift < 35; shift += 7)
            {
                uint group = ReadBits(8);
                if (shift == 28 && group > 0x0F)
                {
                    IsBad = true; // more than 32 bits
                    return 0;
                }
                value |= (group & 0x7F) << shift;
                if (group < 0x80) return value;
            }
            IsBad = true;
            return 0;
        }

        public uint ReadVarBits(int group)
        {
            if (group < 1 || group > 16) throw new ArgumentOutOfRangeException(nameof(group));
            uint value = 0;
            for (int shift = 0; shift < 32; shift += group)
            {
                uint part = ReadBits(group);
                if (shift + group > 32 && (part >> (32 - shift)) != 0)
                {
                    IsBad = true; // more than 32 bits
                    return 0;
                }
                value |= part << shift;
                if (!ReadBool()) return IsBad ? 0 : value;
            }
            IsBad = true;
            return 0;
        }

        public int ReadSigned(int group)
        {
            uint z = ReadVarBits(group);
            return (int)(z >> 1) ^ -(int)(z & 1);
        }

        public float ReadQuantized(float min, float max, int scale)
        {
            int steps = Quantize.Steps(min, max, scale);
            return Quantize.FromSteps(ReadRanged(0, steps), min, scale);
        }
    }
}
