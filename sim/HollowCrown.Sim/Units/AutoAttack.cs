namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Auto-attack settings and timing for one unit. An attack cycle lasts 1 / AttackSpeed seconds; the hit lands after the
    /// wind-up (a fraction of the cycle). Moving away during the wind-up cancels the hit but not the cycle's
    /// cooldown, which is why attack timing is a skill (docs/BLUEPRINT.md §5).
    /// </summary>
    public sealed class AutoAttack
    {
        public const float DefaultWindupFraction = 0.25f;

        /// <summary>Share of the attack cycle spent winding up before the hit, 0–1. Set from unit data.</summary>
        public float WindupFraction { get; set; } = DefaultWindupFraction;

        /// <summary>Speed of the attack's projectile in metres per second; 0 for melee (the hit is instant).</summary>
        public float ProjectileSpeed { get; set; }

        /// <summary>Seconds until the current wind-up lands; 0 when not winding up.</summary>
        public float WindupLeft { get; internal set; }

        /// <summary>Seconds until a new attack may start.</summary>
        public float CooldownLeft { get; internal set; }

        public bool IsWindingUp => WindupLeft > 0f;

        public void CancelWindup() => WindupLeft = 0f;

        internal void Reset()
        {
            WindupFraction = DefaultWindupFraction;
            ProjectileSpeed = 0f;
            WindupLeft = 0f;
            CooldownLeft = 0f;
        }
    }
}
