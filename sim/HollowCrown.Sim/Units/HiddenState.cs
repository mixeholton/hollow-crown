namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Kesh inside an allied Levy (docs/BLUEPRINT.md §13): carried by <see cref="Host"/> until
    /// <see cref="ExpiresAt"/>. Which hiding it is lives in <see cref="Effect"/> (an
    /// <see cref="Abilities.HideInLevyEffect"/>). Hashed.
    /// </summary>
    public sealed class HiddenState
    {
        public bool IsActive { get; private set; }
        public UnitId Host { get; private set; }
        public Abilities.HideInLevyEffect? Effect { get; private set; }
        public int Rank { get; private set; }
        public long ExpiresAt { get; private set; }

        internal void Enter(UnitId host, Abilities.HideInLevyEffect effect, int rank, long expiresAt)
        {
            IsActive = true;
            Host = host;
            Effect = effect;
            Rank = rank;
            ExpiresAt = expiresAt;
        }

        internal void Clear()
        {
            IsActive = false;
            Host = UnitId.None;
            Effect = null;
            Rank = 0;
            ExpiresAt = 0;
        }
    }
}
