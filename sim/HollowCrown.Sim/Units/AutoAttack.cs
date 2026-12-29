namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Auto-attack settings and timing for one unit. An attack cycle lasts 1 / AttackSpeed seconds; the hit lands after the
    /// wind-up (a fraction of the cycle). Moving away during the wind-up cancels the hit but not the cycle's
    /// cooldown, which is why attack timing is a skill (docs/BLUEPRINT.md §5). A Claimant follows whom it strikes at while
    /// it winds up, and a target that only runs does not get out from under a blow once begun.
    /// </summary>
    public sealed class AutoAttack
    {
        public const float DefaultWindupFraction = 0.25f;
        public const float ClaimantWindupFraction = 0.2f;

        /// <summary>The share of its speed at which a Claimant goes after its target during a wind-up: with a weapon in hand, and shooting.</summary>
        public const float MeleePace = 0.8f, RangedPace = 0.5f;
        /// <summary>
        /// Metres past its reach at which a Claimant still begins a blow: more than anybody runs in a tick, for whoever
        /// chases is always that far behind.
        /// </summary>
        public const float Lunge = 0.15f;
        /// <summary>Metres past its reach at which a Claimant's blow, once begun, still lands. A dash is further.</summary>
        public const float Leash = 1f;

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
