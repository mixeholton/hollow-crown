using System;

namespace HollowCrown.Sim.Core
{
    /// <summary>
    /// Turns real elapsed time (frame or loop time) into a number of fixed ticks to run. After a long hitch it
    /// runs at most <c>maxTicksPerAdvance</c> ticks and drops the rest, so a slow machine never falls into a
    /// catch-up spiral. Used by the server loop and the Unity client.
    /// </summary>
    public sealed class TickAccumulator
    {
        // Absorbs floating-point error so 30 frames of 1/30 s give exactly 30 ticks.
        private const double Epsilon = 1e-6;

        private readonly int _maxTicksPerAdvance;
        private double _pendingSeconds;

        public TickAccumulator(int maxTicksPerAdvance)
        {
            if (maxTicksPerAdvance <= 0)
                throw new ArgumentOutOfRangeException(nameof(maxTicksPerAdvance), maxTicksPerAdvance, "Must be positive.");
            _maxTicksPerAdvance = maxTicksPerAdvance;
        }

        /// <summary>Ticks skipped by the hitch cap since creation; worth logging.</summary>
        public long DroppedTicks { get; private set; }

        /// <summary>Adds elapsed time and returns how many ticks are due now.</summary>
        public int Advance(double elapsedSeconds)
        {
            if (elapsedSeconds > 0) _pendingSeconds += elapsedSeconds;

            int due = (int)Math.Floor(_pendingSeconds / SimInfo.SecondsPerTick + Epsilon);
            if (due > _maxTicksPerAdvance)
            {
                DroppedTicks += due - _maxTicksPerAdvance;
                _pendingSeconds = 0;
                return _maxTicksPerAdvance;
            }

            _pendingSeconds = Math.Max(0, _pendingSeconds - due * SimInfo.SecondsPerTick);
            return due;
        }
    }
}
