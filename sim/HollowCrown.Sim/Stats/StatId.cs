namespace HollowCrown.Sim.Stats
{
    /// <summary>Every numeric stat a unit can have. Adding one here makes it work everywhere automatically.</summary>
    public enum StatId : byte
    {
        MaxHealth,
        HealthRegen,
        /// <summary>Mana, energy or whatever the Claimant spends on abilities.</summary>
        MaxResource,
        ResourceRegen,
        AttackDamage,
        AbilityPower,
        Armor,
        /// <summary>Magic resist.</summary>
        Resist,
        /// <summary>Attacks per second.</summary>
        AttackSpeed,
        /// <summary>Metres, measured edge to edge.</summary>
        AttackRange,
        /// <summary>Metres per second.</summary>
        MoveSpeed,
        /// <summary>Cooldown reduction as "haste": cooldown × 100 / (100 + haste).</summary>
        AbilityHaste,
        /// <summary>The percent of a target's armor its physical damage ignores.</summary>
        ArmorPierce,
        /// <summary>The percent of a target's resist its magic damage ignores.</summary>
        ResistPierce,
        /// <summary>The percent more damage it does to monsters, however it is dealt.</summary>
        MonsterDamage,
        /// <summary>The percent of what it takes from a monster that comes back to it as health.</summary>
        MonsterMending,
        /// <summary>The percent of what its attacks take from an enemy that comes back to it as health; nothing from what is built.</summary>
        AttackSteal,
        /// <summary>The same of what its abilities take.</summary>
        AbilitySteal,
    }
}
