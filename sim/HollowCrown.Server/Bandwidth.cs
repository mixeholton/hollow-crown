using System;

namespace HollowCrown.Server
{
    /// <summary>What one seat's traffic came to, per second of match time, in payload bytes (no transport headers).</summary>
    public readonly struct BandwidthStats
    {
        public BandwidthStats(int seconds, long down, long up, int p95Down, int worstDown, int p95Up, int worstUp)
        {
            Seconds = seconds;
            BytesDown = down;
            BytesUp = up;
            P95Down = p95Down;
            WorstDown = worstDown;
            P95Up = p95Up;
            WorstUp = worstUp;
        }

        /// <summary>Seconds a client held the seat (any part of it).</summary>
        public int Seconds { get; }
        public long BytesDown { get; }
        public long BytesUp { get; }
        /// <summary>95 % of seconds sent at most this much (bytes; to <see cref="Bandwidth.Resolution"/>, rounded up).</summary>
        public int P95Down { get; }
        public int WorstDown { get; }
        public int P95Up { get; }
        public int WorstUp { get; }
        public double MeanDown => Seconds > 0 ? BytesDown / (double)Seconds : 0;
        public double MeanUp => Seconds > 0 ? BytesUp / (double)Seconds : 0;
    }

    /// <summary>
    /// Bytes per second for one seat, kept as a histogram of fixed size so a long match costs no more memory and a
    /// tick allocates nothing: totals and the worst second are exact, the 95th percentile is to
    /// <see cref="Resolution"/> bytes (any second past the top bucket counts as the top, the worst still exact).
    /// </summary>
    public sealed class Bandwidth
    {
        public const int Resolution = 64;
        public const int Buckets = 1024; // to 64 kB/s, five times the 12 kB/s target

        private readonly int[] _down = new int[Buckets];
        private readonly int[] _up = new int[Buckets];
        private int _seconds, _worstDown, _worstUp;
        private long _bytesDown, _bytesUp;

        /// <summary>One second's bytes each way.</summary>
        public void Add(int down, int up)
        {
            if (down < 0) throw new ArgumentOutOfRangeException(nameof(down));
            if (up < 0) throw new ArgumentOutOfRangeException(nameof(up));
            _seconds++;
            _bytesDown += down;
            _bytesUp += up;
            _worstDown = Math.Max(_worstDown, down);
            _worstUp = Math.Max(_worstUp, up);
            _down[Bucket(down)]++;
            _up[Bucket(up)]++;
        }

        public BandwidthStats Stats =>
            new BandwidthStats(_seconds, _bytesDown, _bytesUp, Percentile(_down, _worstDown), _worstDown, Percentile(_up, _worstUp), _worstUp);

        /// <summary>Bucket b holds seconds of (b − 1)·Resolution + 1 to b·Resolution bytes; bucket 0 holds silent ones.</summary>
        private static int Bucket(int bytes) => Math.Min((bytes + Resolution - 1) / Resolution, Buckets - 1);

        private int Percentile(int[] buckets, int worst)
        {
            int need = (int)Math.Ceiling(0.95 * _seconds), seen = 0;
            for (int b = 0; b < Buckets; b++)
            {
                seen += buckets[b];
                if (seen >= need) return Math.Min(b * Resolution, worst); // never above the worst second itself
            }
            return worst;
        }
    }
}
