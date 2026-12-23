using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Lets a bell nobody has struck for <see cref="FadeDelaySeconds"/> die away, by <see cref="FadePerSecond"/> of what
    /// it can hold each second (Tobias, docs/BLUEPRINT.md §13). Runs in Economy, after this tick's blows.
    /// </summary>
    public sealed class PealSystem : ISimSystem
    {
        public const float FadeDelaySeconds = 5f;
        public const float FadePerSecond = 0.25f;

        private static readonly long FadeDelayTicks = SimInfo.SecondsToTicks(FadeDelaySeconds);

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "peal";

        public void Tick(World world)
        {
            float perTick = FadePerSecond * (float)SimInfo.SecondsPerTick;
            foreach (Unit unit in world.Units)
            {
                PealState peal = unit.Peal;
                if (!(peal.Stored > 0f) || world.Tick - peal.RungAtTick < FadeDelayTicks) continue;
                peal.Stored -= perTick * peal.Cap * unit.Stats.Get(StatId.MaxHealth);
                if (!(peal.Stored > 0f)) peal.Silence();
            }
        }
    }
}
