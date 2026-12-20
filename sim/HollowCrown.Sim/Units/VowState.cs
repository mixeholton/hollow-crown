namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Mother Wren's vow (docs/BLUEPRINT.md §13): this unit is bound to <see cref="Partner"/> until
    /// <see cref="ExpiresAt"/>, and both carry a VowState naming the other. While it holds,
    /// <see cref="Share"/> of the damage either takes (after mitigation) lands on the other instead. One vow at a
    /// time; a new one replaces the old for both. Hashed.
    /// </summary>
    public sealed class VowState
    {
        public bool IsActive { get; private set; }
        public UnitId Partner { get; private set; }
        /// <summary>The partner itself, for the damage path; trusted only while its id still matches <see cref="Partner"/>.</summary>
        internal Unit? PartnerUnit { get; private set; }
        /// <summary>Who spoke the vow: the caster of the reward if it is kept.</summary>
        public UnitId Abbess { get; private set; }
        public Abilities.VowEffect? Effect { get; private set; }
        public int Rank { get; private set; }
        public long ExpiresAt { get; private set; }
        public float Share { get; private set; }

        /// <summary>The living partner, or null if the vow is off or the partner has died or left the match.</summary>
        internal Unit? LivingPartner =>
            IsActive && PartnerUnit != null && PartnerUnit.Id == Partner && PartnerUnit.IsAlive && !PartnerUnit.IsDead && PartnerUnit.Health > 0f
                ? PartnerUnit
                : null;

        internal void Bind(Unit partner, UnitId abbess, Abilities.VowEffect effect, int rank, long expiresAt, float share)
        {
            IsActive = true;
            Partner = partner.Id;
            PartnerUnit = partner;
            Abbess = abbess;
            Effect = effect;
            Rank = rank;
            ExpiresAt = expiresAt;
            Share = share;
        }

        internal void Clear()
        {
            IsActive = false;
            Partner = UnitId.None;
            PartnerUnit = null;
            Abbess = UnitId.None;
            Effect = null;
            Rank = 0;
            ExpiresAt = 0;
            Share = 0f;
        }
    }
}
