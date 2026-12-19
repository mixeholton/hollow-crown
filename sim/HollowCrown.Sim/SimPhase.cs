namespace HollowCrown.Sim
{
    /// <summary>
    /// The fixed order systems run in each tick (docs/BLUEPRINT.md §2.1). The enum order IS the run order;
    /// a test locks it, so changing it is a deliberate gameplay change.
    /// </summary>
    public enum SimPhase
    {
        /// <summary>Apply player, bot and replay commands.</summary>
        Commands,
        /// <summary>Levy, Bulwark and monster brains decide what to do.</summary>
        Ai,
        /// <summary>Ability wind-ups start, finish or get interrupted.</summary>
        Casting,
        /// <summary>Units move along their paths.</summary>
        Movement,
        /// <summary>Auto-attacks and ability effects deal damage.</summary>
        Combat,
        /// <summary>Projectiles fly and hit.</summary>
        Projectiles,
        /// <summary>Ground areas tick and expire.</summary>
        Areas,
        /// <summary>Crowd control and buffs tick and expire.</summary>
        Statuses,
        /// <summary>Gold, experience and levels.</summary>
        Economy,
        /// <summary>Fog of war per team.</summary>
        Vision,
        /// <summary>Deaths, respawn timers and despawning.</summary>
        Cleanup,
    }
}
