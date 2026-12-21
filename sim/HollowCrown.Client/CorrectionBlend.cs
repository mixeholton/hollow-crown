using HollowCrown.Sim.Core;

namespace HollowCrown.Client
{
    /// <summary>
    /// Hides corrections (docs/BLUEPRINT.md §3): when the place to draw jumps, the jump is added here and the drawing
    /// carries it off over <see cref="Seconds"/>, each jump its own straight ramp. Ramps add up, so even jumps at an
    /// even pace (a unit held on 30 Hz snapshots, three ticks to a ramp) draw as an even speed. A jump longer than
    /// <see cref="SnapMetres"/> is no correction (a recall, a respawn): it shows at once, and what was still being
    /// carried off goes with it. Fixed arrays: nothing allocates.
    /// </summary>
    public sealed class CorrectionBlend
    {
        public const double Seconds = 0.1;
        public const float SnapMetres = 1.5f;
        /// <summary>More jumps at once than frames make in <see cref="Seconds"/>: past it the oldest is dropped.</summary>
        public const int MaxRamps = 32;

        private readonly Vec2[] _jumps = new Vec2[MaxRamps];
        private readonly double[] _since = new double[MaxRamps];
        private int _first, _count;

        /// <summary>
        /// The place to draw jumped at <paramref name="now"/>; <paramref name="jump"/> is from the new place back to
        /// the old one. True if it is too long to blend.
        /// </summary>
        public bool Add(Vec2 jump, double now)
        {
            if (jump.LengthSquared > SnapMetres * SnapMetres)
            {
                Clear();
                return true;
            }
            if (_count == MaxRamps)
            {
                _first = (_first + 1) % MaxRamps;
                _count--;
            }
            int slot = (_first + _count++) % MaxRamps;
            _jumps[slot] = jump;
            _since[slot] = now;
            return false;
        }

        /// <summary>What to add to the place at <paramref name="now"/> to draw it; times only go forward.</summary>
        public Vec2 Offset(double now)
        {
            Vec2 sum = Vec2.Zero;
            while (_count > 0 && now - _since[_first] >= Seconds)
            {
                _first = (_first + 1) % MaxRamps;
                _count--;
            }
            for (int i = 0; i < _count; i++)
            {
                int slot = (_first + i) % MaxRamps;
                sum += _jumps[slot] * (float)(1 - (now - _since[slot]) / Seconds);
            }
            return sum;
        }

        public void Clear() => _count = 0;
    }
}
