namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// What Ysolt has foretold for this unit (docs/BLUEPRINT.md §13): that it will lose <see cref="Owed"/> health
    /// before <see cref="ExpiresAt"/>, whoever deals it. One at a time, a new one replaces the old. Hashed.
    /// </summary>
    public sealed class ProphecyState
    {
        public bool IsActive { get; private set; }
        public UnitId Seer { get; private set; }
        public Abilities.ForetellEffect? Effect { get; private set; }
        public int Rank { get; private set; }
        public long ExpiresAt { get; private set; }
        public float Owed { get; private set; }
        public float Lost { get; internal set; }

        internal void Speak(UnitId seer, Abilities.ForetellEffect effect, int rank, long expiresAt, float owed)
        {
            IsActive = true;
            Seer = seer;
            Effect = effect;
            Rank = rank;
            ExpiresAt = expiresAt;
            Owed = owed;
            Lost = 0f;
        }

        internal void Clear()
        {
            IsActive = false;
            Seer = UnitId.None;
            Effect = null;
            Rank = 0;
            ExpiresAt = 0;
            Owed = 0f;
            Lost = 0f;
        }
    }
}
