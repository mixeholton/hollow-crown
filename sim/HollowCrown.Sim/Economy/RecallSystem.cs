using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Economy
{
    /// <summary>
    /// Recall: a Claimant with a Recall order stands and channels; after the recall time unhurt it is sent to its
    /// respawn point (its base, where the shop is). Damage from an enemy or a monster, stun, silence, knock-up, a
    /// displacement or any other order breaks it. Runs in Economy, after this tick's damage.
    /// </summary>
    public sealed class RecallSystem : ISimSystem
    {
        private readonly long _channelTicks;

        public RecallSystem(EconomyRules rules)
        {
            _channelTicks = System.Math.Max(1, SimInfo.SecondsToTicks(rules.RecallSeconds));
        }

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "recall";

        public long ChannelTicks => _channelTicks;

        public void Tick(World world)
        {
            long tick = world.Tick;
            foreach (Unit unit in world.Units)
            {
                if (unit.Order.Type != OrderType.Recall)
                {
                    unit.RecallStartTick = 0;
                    continue;
                }
                if (unit.RecallStartTick == 0) unit.RecallStartTick = tick;
                if (unit.IsDead || !unit.CanCast(tick) || unit.Displacement.IsActive || unit.StruckAtTick >= unit.RecallStartTick)
                {
                    Stop(unit); // hurt this tick counts, as for the crown channel
                    continue;
                }
                if (tick - unit.RecallStartTick + 1 < _channelTicks) continue;

                Stop(unit);
                Vec2 from = unit.Position;
                unit.Position = unit.RespawnPoint;
                unit.Path.Clear();
                world.Journeys.Add(world, unit, JourneyWay.Home, from);
            }
        }

        private static void Stop(Unit unit)
        {
            unit.Order = UnitOrder.None;
            unit.RecallStartTick = 0;
        }
    }
}
