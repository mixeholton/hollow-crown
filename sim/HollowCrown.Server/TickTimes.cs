using System;

namespace HollowCrown.Server
{
    /// <summary>How long a server's ticks took: a histogram of fixed size, so a long match costs no more memory; the worst is exact.</summary>
    public sealed class TickTimes
    {
        /// <summary>Milliseconds a bucket is wide; a tick past the last counts as in it.</summary>
        public const double Resolution = 0.05;
        private const int Buckets = 2000; // to 100 ms

        private readonly long[] _ticks = new long[Buckets];

        public long Count { get; private set; }
        public double Worst { get; private set; }
        /// <summary>Which one that was, from 1.</summary>
        public long WorstAt { get; private set; }

        public void Add(double milliseconds)
        {
            Count++;
            if (milliseconds > Worst) (Worst, WorstAt) = (milliseconds, Count);
            _ticks[Math.Clamp((int)(milliseconds / Resolution), 0, Buckets - 1)]++;
        }

        /// <summary>What this share of the ticks (0 to 1) took at most, to <see cref="Resolution"/> and rounded up, never above the worst; 0 before there are any.</summary>
        public double Within(double share)
        {
            if (Count == 0) return 0;
            long wanted = Math.Clamp((long)Math.Ceiling(share * Count), 1, Count), seen = 0;
            int bucket = -1;
            while (seen < wanted) seen += _ticks[++bucket];
            return bucket == Buckets - 1 ? Worst : Math.Min(Worst, (bucket + 1) * Resolution);
        }
    }
}
