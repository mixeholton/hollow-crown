namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Tamsin's nails: how each of her attacks springs on from whom it struck to another enemy close by. No share for everyone
    /// else. Hashed.
    /// </summary>
    public sealed class SpringState
    {
        /// <summary>What the next one gets of the damage (0: her nails do not spring), and how close it must be, in metres.</summary>
        public float Share { get; internal set; }
        public float Reach { get; internal set; }
        /// <summary>For a while they spring more often and keep more (<see cref="Abilities.NailsEffect"/>).</summary>
        public int Most { get; private set; }
        public float MoreShare { get; private set; }
        public long MoreUntil { get; private set; }

        /// <summary>How often an attack that sets out now springs on.</summary>
        internal int Springs(long tick) => Share <= 0f ? 0 : tick < MoreUntil ? Most : 1;

        internal float ShareAt(long tick) => tick < MoreUntil ? MoreShare : Share;

        internal void More(int most, float share, long until) => (Most, MoreShare, MoreUntil) = (most, share, until);

        internal void Calm() => More(0, 0f, 0);

        internal void Clear()
        {
            Share = Reach = 0f;
            Calm();
        }
    }
}
