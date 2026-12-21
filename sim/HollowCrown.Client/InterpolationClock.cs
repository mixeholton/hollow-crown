using System;

namespace HollowCrown.Client
{
    /// <summary>
    /// The render time for <see cref="SnapshotInterpolator"/> (docs/BLUEPRINT.md §2 View: render time = server time −
    /// 100 ms). It learns how the server's ticks line up with the local clock from when snapshots arrive, smoothing
    /// network jitter away so the render time runs at an even pace, and jumps only when the two drift far apart
    /// (a stall, a reconnect). The render time never runs backwards. The local time is given by the caller, in
    /// seconds from any start: the client's frame time, or a test's.
    /// </summary>
    public sealed class InterpolationClock
    {
        public const double TickSeconds = 1.0 / 30.0;
        /// <summary>How far behind the server's time the view draws: three ticks, so one lost snapshot is bridged.</summary>
        public const double DefaultDelaySeconds = 0.1;
        /// <summary>
        /// A snapshot this much earlier than the clock expects means the clock fell behind (the client stalled, or
        /// skipped ahead on a reconnect): it jumps forward. Late ones (a latency spike) only ease it back, as any
        /// difference does, so one slow packet cannot pull the view back.
        /// </summary>
        public const double SnapSeconds = 0.25;
        /// <summary>A snapshot this much older than expected is a new match (ticks start again): the clock starts over.</summary>
        public const double ResetSeconds = 5.0;
        /// <summary>How much of each arrival's difference is taken: small, so jitter averages out over ~20 snapshots.</summary>
        public const double Smoothing = 0.05;
        /// <summary>No one arrival counts for more than this much difference, so a single spike barely moves the clock.</summary>
        public const double MaxPullSeconds = 0.05;

        private double _offset;
        private double _lastRender = double.NegativeInfinity;

        public InterpolationClock(double delaySeconds = DefaultDelaySeconds)
        {
            if (delaySeconds < 0 || double.IsNaN(delaySeconds)) throw new ArgumentOutOfRangeException(nameof(delaySeconds));
            DelaySeconds = delaySeconds;
        }

        public double DelaySeconds { get; }
        /// <summary>A snapshot has arrived: the clock knows where the server is.</summary>
        public bool Started { get; private set; }
        /// <summary>How many times the clock jumped or started over instead of easing (the first snapshot not counted).</summary>
        public int Snaps { get; private set; }

        /// <summary>A snapshot of <paramref name="tick"/> arrived at local time <paramref name="now"/>.</summary>
        public void OnSnapshot(uint tick, double now)
        {
            double offset = tick * TickSeconds - now;
            if (!Started)
            {
                _offset = offset;
                Started = true;
                return;
            }
            double error = offset - _offset;
            if (error > SnapSeconds)
            {
                _offset = offset;
                Snaps++;
            }
            else if (error < -ResetSeconds)
            {
                _offset = offset;
                _lastRender = double.NegativeInfinity;
                Snaps++;
            }
            else _offset += Math.Max(-MaxPullSeconds, Math.Min(MaxPullSeconds, error)) * Smoothing;
        }

        /// <summary>The server's time now as the clock reckons it, in ticks.</summary>
        public double ServerTick(double now) => (now + _offset) / TickSeconds;

        /// <summary>The tick to draw at <paramref name="now"/>: the server's time less the delay, never earlier than the last.</summary>
        public double RenderTick(double now)
        {
            if (!Started) return 0;
            double tick = (now + _offset - DelaySeconds) / TickSeconds;
            if (tick < _lastRender) tick = _lastRender;
            _lastRender = tick;
            return tick;
        }
    }
}
