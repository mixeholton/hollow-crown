using System;
using System.Diagnostics;

namespace HollowCrown.Server
{
    /// <summary>
    /// Notices when a server stood still, and tells why: it compares the time that went by with what the processor did for
    /// the server in it, and with what went to clearing memory. Whichever has half of the time or more is the cause; if none
    /// has, the server was not let. The clocks are handed in, so tests need none.
    /// </summary>
    public sealed class StallWatch
    {
        private readonly double _unit;
        private readonly Func<double>? _processor, _clearing;
        private readonly Action<Stall>? _told;
        private long _at, _left, _worked;
        private double _processorAt, _clearingAt;

        /// <param name="frequency">Units of <see cref="Look"/>'s clock in a second.</param>
        /// <param name="processor">Seconds the processor has worked for this process; null where that says nothing (in the game, which draws beside it).</param>
        /// <param name="clearing">Seconds everything stood still to clear memory.</param>
        public StallWatch(long frequency, Func<double>? processor, Func<double>? clearing, Action<Stall>? told)
        {
            if (frequency < 1) throw new ArgumentOutOfRangeException(nameof(frequency));
            _unit = 1.0 / frequency;
            (_processor, _clearing, _told) = (processor, clearing, told);
        }

        /// <summary>One for a host, on <see cref="Stopwatch"/>'s clock, that writes to its log.</summary>
        internal static StallWatch ForHost(Action<string>? log)
        {
            Action<Stall>? told = null;
            if (log != null)
            {
                var lines = new StallLines(log);
                told = s => lines.Tell(in s, (double)Stopwatch.GetTimestamp() / Stopwatch.Frequency);
            }
#if NET
            return new StallWatch(Stopwatch.Frequency, () => Environment.CpuUsage.TotalTime.TotalSeconds, () => GC.GetTotalPauseDuration().TotalSeconds, told);
#else
            return new StallWatch(Stopwatch.Frequency, null, null, told);
#endif
        }

        public int Count { get; private set; }
        /// <summary>All of them together.</summary>
        public double Seconds { get; private set; }
        public Stall Longest { get; private set; }

        /// <summary>So long, in the clock's units, from a tick's beginning to its end.</summary>
        public void Worked(long units) => _worked += units;

        /// <summary>Whenever ticks are due, before they run.</summary>
        /// <param name="left">Ticks left out so far (<see cref="Pacer.Dropped"/>).</param>
        public void Look(long now, long left)
        {
            double processor = _processor?.Invoke() ?? 0, clearing = _clearing?.Invoke() ?? 0;
            if (left > _left) Note(new Stall((now - _at) * _unit, left - _left, Cause((now - _at) * _unit, processor - _processorAt, clearing - _clearingAt),
                processor - _processorAt, clearing - _clearingAt, _worked * _unit));
            (_at, _left, _worked, _processorAt, _clearingAt) = (now, left, 0, processor, clearing);
        }

        private StallCause Cause(double seconds, double processor, double clearing) =>
            _processor == null || _clearing == null ? StallCause.Unknown
            : 2 * clearing >= seconds ? StallCause.Memory
            : 2 * processor >= seconds ? StallCause.OwnWork
            : StallCause.Computer;

        private void Note(in Stall stall)
        {
            Count++;
            Seconds += stall.Seconds;
            if (stall.Seconds > Longest.Seconds) Longest = stall;
            _told?.Invoke(stall);
        }

        public override string ToString() => Count == 0 ? "never stood still"
            : FormattableString.Invariant($"stood still {(Count == 1 ? "once" : Count + " times")}, {Seconds:F2} s in all, {Longest.Seconds:F2} at the longest");
    }
}
