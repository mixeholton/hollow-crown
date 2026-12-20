namespace HollowCrown.Sim.Statuses
{
    /// <summary>
    /// Crowd control and timed conditions. What each one blocks (docs/BLUEPRINT.md §2.2):
    /// Stun and KnockUp block moving, attacking and casting; Root blocks moving (and dashing); Silence blocks
    /// casting; Slow lowers move speed (only the strongest slow counts); DamageOverTime deals damage on a beat;
    /// StatModifier is a timed buff or debuff whose stat modifiers (same source) are removed when it ends;
    /// Nearsight lowers sight range (only the strongest counts).
    /// </summary>
    public enum StatusKind : byte
    {
        Stun,
        Root,
        Slow,
        Silence,
        KnockUp,
        DamageOverTime,
        StatModifier,
        /// <summary>Lady Vesper's darkness: sight range lowered by the strongest magnitude (0–1), like Slow for speed.</summary>
        Nearsight,
    }
}
