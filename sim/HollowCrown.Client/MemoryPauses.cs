using System;
using System.Collections.Generic;

namespace HollowCrown.Client
{
    /// <summary>
    /// How long the game stands still while all its memory is collected at once, tried several times, each beside a plain
    /// read of a piece of memory. The collection walks all over the memory, so it is slow when another program is at the
    /// memory too, or when Windows has just taken pages away; the plain read is slow then as well, and tells the
    /// computer's doing from the game's (docs/PERFORMANCE.md).
    /// </summary>
    public sealed class MemoryPauses
    {
        /// <summary>A computer left alone reads far more: some 27 GB in a second where this was made, and under 1.5 beside programs that stream memory.</summary>
        public const double BusyBelow = 8;

        private readonly List<double> _collected = new List<double>(), _speeds = new List<double>();

        /// <param name="collectMs">Of one collection.</param>
        /// <param name="readMs">Of reading the piece once, just before it.</param>
        /// <param name="readMegabytes">The piece's size.</param>
        public void Add(double collectMs, double readMs, double readMegabytes)
        {
            _collected.Add(collectMs);
            _speeds.Add(readMegabytes / 1024 / (readMs / 1000));
        }

        /// <summary>The middle one, in ms: one that something came between does not decide. No number if none was tried.</summary>
        public double Middle => MiddleOf(_collected);
        /// <summary>The middle speed of the plain reads, in GB a second.</summary>
        public double Speed => MiddleOf(_speeds);
        public bool Busy => Speed < BusyBelow;

        private static double MiddleOf(List<double> values)
        {
            if (values.Count == 0) return double.NaN;
            var sorted = new List<double>(values);
            sorted.Sort();
            return sorted[sorted.Count / 2];
        }

        public override string ToString()
        {
            if (_collected.Count == 0) return "no collection was tried";
            var sorted = new List<double>(_collected);
            sorted.Sort();
            return FormattableString.Invariant($"collected {sorted.Count} times: {sorted[0]:0.0} to {sorted[sorted.Count - 1]:0.0} ms; memory read at {Speed:0.0} GB a second")
                + (Busy ? ": THE COMPUTER WAS BUSY with other programs, measure again" : "");
        }
    }
}
