namespace HollowCrown.Sim
{
    /// <summary>
    /// One job in the tick, one file per system (docs/BLUEPRINT.md §2.4). Systems never call each other;
    /// they share state only through the <see cref="World"/>.
    /// </summary>
    public interface ISimSystem
    {
        /// <summary>When in the tick this system runs.</summary>
        SimPhase Phase { get; }

        /// <summary>Short name for logs and profiling.</summary>
        string Name { get; }

        /// <summary>Runs once per tick. Must not allocate.</summary>
        void Tick(World world);
    }
}
