namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// What Aldous's acid has eaten of a unit's armor and resist (docs/BLUEPRINT.md §13): each splash eats a share more,
    /// up to a number of them, and all of it heals once none has fallen for a while. A defence below 0 is left as it is.
    /// Hashed.
    /// </summary>
    public sealed class CorrosionState
    {
        public int Splashes { get; private set; }
        /// <summary>As many as there can be.</summary>
        public int Most { get; private set; }
        /// <summary>Share of armor and resist gone for each splash.</summary>
        public float PerSplash { get; private set; }
        public long HealsAtTick { get; private set; }

        /// <summary>The share of armor and resist that is left.</summary>
        public float Left => 1f - Splashes * PerSplash;

        internal void Splash(float share, int most, long healsAtTick)
        {
            Splashes = System.Math.Min(most, Splashes + 1);
            Most = most;
            PerSplash = share;
            HealsAtTick = healsAtTick;
        }

        internal void Clear()
        {
            Splashes = 0;
            Most = 0;
            PerSplash = 0f;
            HealsAtTick = 0;
        }
    }
}
