using System;

namespace HollowCrown.Server
{
    /// <summary>What kept a server from its ticks.</summary>
    public enum StallCause
    {
        /// <summary>There was no means to tell.</summary>
        Unknown,
        /// <summary>It was at work the whole time: too much to do for this computer.</summary>
        OwnWork,
        /// <summary>The runtime was clearing memory, and nothing else runs meanwhile.</summary>
        Memory,
        /// <summary>It would have gone on, and was not let: the processor was given to others, or something it waited for did not come.</summary>
        Computer,
    }

    /// <summary>A time in which a server fell so far behind that it left ticks out (<see cref="Pacer"/>): the match stood still for its players.</summary>
    public readonly struct Stall
    {
        /// <summary>From the last time it was seen to go on.</summary>
        public readonly double Seconds;
        /// <summary>Left out for good; what it caught up with again is not among them.</summary>
        public readonly long Ticks;
        public readonly StallCause Cause;
        /// <summary>Seconds of it: the processor's work for the server, clearing memory, and between a tick's beginning and its end.</summary>
        public readonly double Processor, Clearing, InTicks;

        public Stall(double seconds, long ticks, StallCause cause, double processor, double clearing, double inTicks)
        {
            Seconds = seconds;
            Ticks = ticks;
            Cause = cause;
            Processor = processor;
            Clearing = clearing;
            InTicks = inTicks;
        }

        public override string ToString()
        {
            string still = FormattableString.Invariant($"stood still for {Seconds:F2} s, {Ticks} tick{(Ticks == 1 ? "" : "s")} left out: ");
            if (Cause == StallCause.Unknown) return still + FormattableString.Invariant($"{InTicks:F2} s of it in its ticks");
            string why = Cause switch
            {
                StallCause.OwnWork => "its own work took so long",
                StallCause.Memory => "it was clearing its memory",
                _ when 2 * InTicks >= Seconds => "held up within a tick, by the computer, its disk or a window that takes no more text",
                _ => "the computer did not let it run",
            };
            return still + why + FormattableString.Invariant($" (processor {Processor:F2} s, clearing memory {Clearing:F2} s, in its ticks {InTicks:F2} s)");
        }
    }

    /// <summary>Tells of stalls in a server's log: the first at once, those that follow within ten seconds of a line together in the next.</summary>
    public sealed class StallLines
    {
        private const double Apart = 10;

        private readonly Action<string> _log;
        private double _toldAt = double.NegativeInfinity, _heldSeconds;
        private int _held;

        public StallLines(Action<string> log) => _log = log ?? throw new ArgumentNullException(nameof(log));

        public void Tell(in Stall stall, double nowSeconds)
        {
            if (nowSeconds - _toldAt < Apart)
            {
                _held++;
                _heldSeconds += stall.Seconds;
                return;
            }
            string more = _held == 0 ? "" : FormattableString.Invariant($"; and {(_held == 1 ? "once" : _held + " times")} more since the last line, {_heldSeconds:F2} s in all");
            _log("server: " + stall + more);
            (_toldAt, _held, _heldSeconds) = (nowSeconds, 0, 0);
        }
    }
}
