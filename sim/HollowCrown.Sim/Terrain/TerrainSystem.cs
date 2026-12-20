namespace HollowCrown.Sim.Terrain
{
    /// <summary>Takes down raised walls when their time is up. Runs in Cleanup, so a wall stands through its last tick.</summary>
    public sealed class TerrainSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Cleanup;
        public string Name => "terrain";

        public void Tick(World world) => world.Terrain.Expire(world.Navigation, world.Tick + 1);
    }
}
