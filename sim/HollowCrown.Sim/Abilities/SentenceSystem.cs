using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Fades Sentences (Mordaunt, docs/BLUEPRINT.md §13): once a victim has gone <see cref="FadeDelaySeconds"/>
    /// without Mordaunt hurting it, its Sentence drops by <see cref="FadePerSecond"/> of its max health each second,
    /// so escaping resets it. Runs in Economy.
    /// </summary>
    public sealed class SentenceSystem : ISimSystem
    {
        public const float FadeDelaySeconds = 4f;
        public const float FadePerSecond = 0.15f;

        private static readonly long FadeDelayTicks = SimInfo.SecondsToTicks(FadeDelaySeconds);

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "sentence";

        public void Tick(World world)
        {
            long tick = world.Tick;
            float perTick = FadePerSecond * (float)SimInfo.SecondsPerTick;
            foreach (Unit unit in world.Units)
            {
                if (unit.Sentence <= 0f || tick - unit.SentencedAtTick < FadeDelayTicks) continue;
                unit.Sentence -= perTick * unit.Stats.Get(StatId.MaxHealth);
                if (unit.Sentence <= 0f) unit.ClearSentence();
            }
        }
    }
}
