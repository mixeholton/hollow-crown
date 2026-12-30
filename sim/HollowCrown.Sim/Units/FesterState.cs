namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Its wounds fester (docs/BLUEPRINT.md, Regalia; <see cref="Items.Festering"/>): until then all healing gives it that
    /// share less, whoever or whatever heals it. Of two that do it the worse one counts, until the later one ends. One for
    /// all the bodies of a Claimant.
    /// </summary>
    public sealed class FesterState
    {
        public float Share { get; private set; }
        /// <summary>The tick from which it heals as ever; 0 if it does.</summary>
        public long Until { get; private set; }

        public bool IsActive => Share > 0f;
        /// <summary>What is left of any healing.</summary>
        public float Left => 1f - Share;

        internal void Catch(float share, long until)
        {
            if (share > Share) Share = share;
            if (until > Until) Until = until;
        }

        internal void Pass(long tick)
        {
            if (Until > 0 && tick >= Until) Clear();
        }

        internal void Clear() => (Share, Until) = (0f, 0);
    }
}
