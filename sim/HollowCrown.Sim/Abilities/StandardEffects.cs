namespace HollowCrown.Sim.Abilities
{
    /// <summary>Registers every built-in effect type under the name used in ability JSON.</summary>
    public static class StandardEffects
    {
        public static void Register(EffectRegistry registry)
        {
            registry.Register("Damage", DamageEffect.Read);
            registry.Register("Heal", HealEffect.Read);
            registry.Register("Shield", ShieldEffect.Read);
            registry.Register("Dash", DashEffect.Read);
            registry.Register("Knockback", KnockbackEffect.Read);
        }
    }
}
