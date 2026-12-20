namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Sir Grael's sworn oath (docs/BLUEPRINT.md §13): bound to one unit until <see cref="ExpiresAt"/>. Which
    /// oath it is lives in <see cref="Effect"/> (an <see cref="Abilities.OathEffect"/>). One at a time; hashed.
    /// </summary>
    public sealed class OathState
    {
        public bool IsActive { get; private set; }
        public UnitId SwornTo { get; private set; }
        public Abilities.OathEffect? Effect { get; private set; }
        public int Rank { get; private set; }
        public long ExpiresAt { get; private set; }

        internal void Swear(UnitId swornTo, Abilities.OathEffect effect, int rank, long expiresAt)
        {
            IsActive = true;
            SwornTo = swornTo;
            Effect = effect;
            Rank = rank;
            ExpiresAt = expiresAt;
        }

        internal void Clear()
        {
            IsActive = false;
            SwornTo = UnitId.None;
            Effect = null;
            Rank = 0;
            ExpiresAt = 0;
        }
    }
}
