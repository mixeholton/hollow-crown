using System;

namespace HollowCrown.Client
{
    /// <summary>
    /// When a frame sent now reaches the server (docs/BLUEPRINT.md §3, prediction): the server applies a frame on the
    /// tick after it arrives, a round trip ahead of where <see cref="InterpolationClock.ServerTick"/> puts the server
    /// (that clock runs a one-way trip behind, being set by snapshots as they arrive). The lead is learned from the
    /// frames themselves: each is sent at a known clock reading, and the first snapshot that acknowledges it carries
    /// the tick it was applied on (a later one if snapshots were lost in between). A frame that arrives during a tick
    /// is applied on the next, so a sample, from the send to the tick it applied on, is never less than the true lead
    /// and at most a tick more, by where in a tick the frame arrived; jitter and loss only add to it. The least of the
    /// recent samples is taken: the one that arrived closest before a tick, least held up. Orders leave at any moment of a
    /// tick, so among a few of them one arrives close before one; ordered on a steady beat they all arrive at the same
    /// moment of it, and the lead is up to a tick long but right for that beat. Before the
    /// first sample, a snapshot that does not acknowledge a waiting frame says something too: that frame applies later
    /// than it, so the lead is at least that long. Without that, a first order over a slow line would be walked for a
    /// hundred milliseconds and then stand until the server answered. Fixed arrays: nothing allocates.
    /// </summary>
    public sealed class PredictionClock
    {
        /// <summary>The lead before any frame has been acknowledged, in ticks: a 100 ms round trip.</summary>
        public const double DefaultLeadTicks = 3.0;
        /// <summary>How many recent frames the lead is the least of.</summary>
        public const int Samples = 8;
        /// <summary>A sample longer than this (2 s) is a stall, not a round trip: dropped.</summary>
        public const double MaxLeadTicks = 60.0;
        /// <summary>
        /// The lead is the least a frame took, so a frame sent at the same point of a tick arrives just before the
        /// tick the lead names: this much of a tick (under 2 ms) keeps the clock's own wobble from rounding it up.
        /// </summary>
        public const double Margin = 0.05;

        private readonly InterpolationClock _clock;
        private readonly ushort[] _sentFrame = new ushort[ClientSession.MaxPendingFrames];
        private readonly double[] _sentAt = new double[ClientSession.MaxPendingFrames];
        private int _sentFirst, _sentCount;
        private readonly double[] _samples = new double[Samples];
        private int _sampleNext, _sampleCount;
        private int _snaps;
        /// <summary>The least of the samples, and before there are any, what the oldest waiting frame says it is at least.</summary>
        private double _least = DefaultLeadTicks, _waiting;

        public PredictionClock(InterpolationClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _snaps = clock.Snaps;
        }

        /// <summary>Ticks from the clock's server time to the server time a frame sent now arrives at.</summary>
        public double Lead => Math.Max(_least, _waiting);
        /// <summary>Samples behind <see cref="Lead"/> (none: the default).</summary>
        public int SampleCount => _sampleCount;

        /// <summary>The server tick a frame sent at <paramref name="now"/> is applied on.</summary>
        public long ApplyTick(double now) => (long)Math.Ceiling(_clock.ServerTick(now) + Lead - Margin);

        /// <summary>
        /// The server time, in ticks, that a frame sent at <paramref name="now"/> arrives at: where to draw the own
        /// Claimant, so that what is sent now shows at once.
        /// </summary>
        public double PredictTick(double now) => _clock.ServerTick(now) + Lead;

        /// <summary>Frame <paramref name="sequence"/> went out at <paramref name="now"/> for the first time.</summary>
        public void OnSent(ushort sequence, double now)
        {
            if (!_clock.Started) return; // no server time to measure from yet
            if (_sentCount == _sentFrame.Length)
            {
                _sentFirst = (_sentFirst + 1) % _sentFrame.Length;
                _sentCount--;
            }
            int slot = (_sentFirst + _sentCount++) % _sentFrame.Length;
            _sentFrame[slot] = sequence;
            _sentAt[slot] = _clock.ServerTick(now);
        }

        /// <summary>
        /// A newer snapshot, of server tick <paramref name="tick"/>, says the server has applied every frame up to
        /// <paramref name="ack"/>: each frame sent and now acknowledged gives a sample.
        /// </summary>
        public void OnSnapshot(uint tick, ushort ack)
        {
            if (_clock.Snaps != _snaps)
            {
                // The clock jumped: what was measured against it no longer holds.
                _snaps = _clock.Snaps;
                Forget();
                return;
            }
            bool sampled = false;
            while (_sentCount > 0)
            {
                int ahead = (ushort)(ack - _sentFrame[_sentFirst]);
                if (ahead >= 0x8000) break; // not yet acknowledged
                double lead = tick - _sentAt[_sentFirst];
                _sentFirst = (_sentFirst + 1) % _sentFrame.Length;
                _sentCount--;
                if (lead < 0 || lead > MaxLeadTicks) continue;
                _samples[_sampleNext] = lead;
                _sampleNext = (_sampleNext + 1) % Samples;
                if (_sampleCount < Samples) _sampleCount++;
                sampled = true;
            }
            _waiting = _sentCount > 0 && _sampleCount == 0 ? Math.Min(tick + 1 - _sentAt[_sentFirst], MaxLeadTicks) : 0;
            if (!sampled) return;
            _least = double.MaxValue;
            for (int i = 0; i < _sampleCount; i++) _least = Math.Min(_least, _samples[i]);
        }

        /// <summary>Forgets every frame and sample: a session joined again.</summary>
        public void Reset()
        {
            _snaps = _clock.Snaps;
            Forget();
        }

        private void Forget()
        {
            _sentCount = 0;
            _sampleCount = _sampleNext = 0;
            _least = DefaultLeadTicks;
            _waiting = 0;
        }
    }
}
