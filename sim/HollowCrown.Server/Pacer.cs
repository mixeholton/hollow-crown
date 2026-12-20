using System;

namespace HollowCrown.Server
{
    /// <summary>
    /// Turns elapsed wall time into ticks to run at a fixed rate. If the host falls behind by more than
    /// <see cref="MaxCatchUp"/> ticks (a stall, a debugger), it drops the backlog instead of racing through it, so the
    /// match slows for a moment rather than clients seeing a burst. Pure arithmetic, so tests need no clock.
    /// </summary>
    public sealed class Pacer
    {
        private readonly long _ticksPerSecond;
        private readonly long _frequency;

        /// <param name="frequency">Clock units per second (Stopwatch.Frequency in the host).</param>
        public Pacer(int ticksPerSecond, long frequency, int maxCatchUp = 5)
        {
            if (ticksPerSecond < 1) throw new ArgumentOutOfRangeException(nameof(ticksPerSecond));
            if (frequency < 1) throw new ArgumentOutOfRangeException(nameof(frequency));
            if (maxCatchUp < 1) throw new ArgumentOutOfRangeException(nameof(maxCatchUp));
            _ticksPerSecond = ticksPerSecond;
            _frequency = frequency;
            MaxCatchUp = maxCatchUp;
        }

        public int MaxCatchUp { get; }
        /// <summary>Ticks given out so far.</summary>
        public long Ticks { get; private set; }
        /// <summary>Ticks dropped because the host was too far behind.</summary>
        public long Dropped { get; private set; }

        /// <summary>The ticks to run now, <paramref name="now"/> being clock units since the match started.</summary>
        public int Due(long now)
        {
            if (now < 0) throw new ArgumentOutOfRangeException(nameof(now));
            // Ticks that should have started by now, counting the dropped ones as if they had run.
            long target = (long)((decimal)now * _ticksPerSecond / _frequency) + 1;
            long behind = target - (Ticks + Dropped);
            if (behind <= 0) return 0;
            if (behind > MaxCatchUp)
            {
                Dropped += behind - MaxCatchUp;
                behind = MaxCatchUp;
            }
            Ticks += behind;
            return (int)behind;
        }

        /// <summary>Clock units from <paramref name="now"/> until the next tick is due (0 if it is due already).</summary>
        public long UntilNext(long now)
        {
            long next = Ticks + Dropped; // the next tick's number, counting from 0
            long at = (long)Math.Ceiling((decimal)next * _frequency / _ticksPerSecond);
            return Math.Max(0, at - now);
        }
    }
}
