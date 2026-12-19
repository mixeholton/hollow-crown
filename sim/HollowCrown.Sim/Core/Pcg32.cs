using System;

namespace HollowCrown.Sim.Core
{
    /// <summary>
    /// The match's only source of randomness: PCG32 (XSH-RR, 64-bit state), as published at pcg-random.org.
    /// The same seed and stream always give the same numbers on every runtime, which keeps replays exact.
    /// System.Random and UnityEngine.Random do not guarantee that, so the sim never uses them.
    /// </summary>
    public sealed class Pcg32
    {
        private const ulong Multiplier = 6364136223846793005UL;

        /// <summary>Internal state; saved in snapshots and replays.</summary>
        public ulong State { get; private set; }

        /// <summary>Stream selector (always odd); saved alongside <see cref="State"/>.</summary>
        public ulong Increment { get; }

        /// <summary>Seeds a generator the same way as the reference pcg32_srandom_r.</summary>
        public Pcg32(ulong seed, ulong stream)
        {
            State = 0;
            Increment = (stream << 1) | 1UL;
            NextUInt();
            State = unchecked(State + seed);
            NextUInt();
        }

        private Pcg32(ulong state, ulong increment, bool _)
        {
            State = state;
            Increment = increment;
        }

        /// <summary>Recreates a generator from saved <see cref="State"/> and <see cref="Increment"/>.</summary>
        public static Pcg32 FromState(ulong state, ulong increment)
        {
            if ((increment & 1UL) == 0)
                throw new ArgumentException("Increment must be odd.", nameof(increment));
            return new Pcg32(state, increment, true);
        }

        /// <summary>Next 32 random bits.</summary>
        public uint NextUInt()
        {
            ulong old = State;
            State = unchecked(old * Multiplier + Increment);
            uint xorShifted = (uint)(((old >> 18) ^ old) >> 27);
            int rotation = (int)(old >> 59);
            return (xorShifted >> rotation) | (xorShifted << ((-rotation) & 31));
        }

        /// <summary>Uniform integer in [0, bound), without modulo bias.</summary>
        public int NextInt(int bound)
        {
            if (bound <= 0)
                throw new ArgumentOutOfRangeException(nameof(bound), bound, "Bound must be positive.");

            uint b = (uint)bound;
            uint threshold = unchecked((uint)-b) % b;
            while (true)
            {
                uint r = NextUInt();
                if (r >= threshold)
                    return (int)(r % b);
            }
        }

        /// <summary>Uniform float in [0, 1), using the top 24 bits so every value is exactly representable.</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>Uniform float in [min, max).</summary>
        public float Range(float min, float max) => min + (max - min) * NextFloat();
    }
}
