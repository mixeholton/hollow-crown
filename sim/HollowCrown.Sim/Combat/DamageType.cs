namespace HollowCrown.Sim.Combat
{
    /// <summary>Which defence reduces the damage.</summary>
    public enum DamageType : byte
    {
        /// <summary>Reduced by armor.</summary>
        Physical,
        /// <summary>Reduced by resist.</summary>
        Magic,
        /// <summary>Never reduced (shields still absorb it).</summary>
        True,
    }
}
