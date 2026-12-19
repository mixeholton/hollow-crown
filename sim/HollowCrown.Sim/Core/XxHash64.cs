using System;
using System.Buffers.Binary;

namespace HollowCrown.Sim.Core
{
    /// <summary>
    /// xxHash64 (one-shot), following the published specification. Our own copy so the sim has no package
    /// dependencies inside Unity; tests check it byte-for-byte against System.IO.Hashing.
    /// </summary>
    public static class XxHash64
    {
        private const ulong P1 = 11400714785074694791UL;
        private const ulong P2 = 14029467366897019727UL;
        private const ulong P3 = 1609587929392839161UL;
        private const ulong P4 = 9650029242287828579UL;
        private const ulong P5 = 2870177450012600261UL;

        public static ulong Hash(ReadOnlySpan<byte> data, ulong seed = 0)
        {
            unchecked
            {
                int length = data.Length;
                int offset = 0;
                ulong hash;

                if (length >= 32)
                {
                    ulong v1 = seed + P1 + P2;
                    ulong v2 = seed + P2;
                    ulong v3 = seed;
                    ulong v4 = seed - P1;

                    int limit = length - 32;
                    while (offset <= limit)
                    {
                        v1 = Round(v1, Read64(data, offset));
                        v2 = Round(v2, Read64(data, offset + 8));
                        v3 = Round(v3, Read64(data, offset + 16));
                        v4 = Round(v4, Read64(data, offset + 24));
                        offset += 32;
                    }

                    hash = RotateLeft(v1, 1) + RotateLeft(v2, 7) + RotateLeft(v3, 12) + RotateLeft(v4, 18);
                    hash = Merge(hash, v1);
                    hash = Merge(hash, v2);
                    hash = Merge(hash, v3);
                    hash = Merge(hash, v4);
                }
                else
                {
                    hash = seed + P5;
                }

                hash += (ulong)length;

                while (offset + 8 <= length)
                {
                    hash ^= Round(0, Read64(data, offset));
                    hash = RotateLeft(hash, 27) * P1 + P4;
                    offset += 8;
                }

                if (offset + 4 <= length)
                {
                    hash ^= BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset)) * P1;
                    hash = RotateLeft(hash, 23) * P2 + P3;
                    offset += 4;
                }

                while (offset < length)
                {
                    hash ^= data[offset] * P5;
                    hash = RotateLeft(hash, 11) * P1;
                    offset++;
                }

                hash ^= hash >> 33;
                hash *= P2;
                hash ^= hash >> 29;
                hash *= P3;
                hash ^= hash >> 32;
                return hash;
            }
        }

        private static ulong Read64(ReadOnlySpan<byte> data, int offset) =>
            BinaryPrimitives.ReadUInt64LittleEndian(data.Slice(offset));

        private static ulong Round(ulong accumulator, ulong input)
        {
            unchecked
            {
                accumulator += input * P2;
                accumulator = RotateLeft(accumulator, 31);
                return accumulator * P1;
            }
        }

        private static ulong Merge(ulong hash, ulong value)
        {
            unchecked
            {
                hash ^= Round(0, value);
                return hash * P1 + P4;
            }
        }

        private static ulong RotateLeft(ulong value, int bits) => (value << bits) | (value >> (64 - bits));
    }
}
