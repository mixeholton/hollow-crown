using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Economy
{
    /// <summary>
    /// Starting gold on tick 1 for every Claimant already in the match, then passive gold on every whole second from
    /// the rules' start time, for living and dead Claimants alike. Runs in Economy.
    /// </summary>
    public sealed class IncomeSystem : ISimSystem
    {
        private readonly EconomyRules _rules;
        private readonly long _passiveFromTick;

        public IncomeSystem(EconomyRules rules)
        {
            _rules = rules;
            _passiveFromTick = SimInfo.SecondsToTicks(rules.PassiveGoldFromSeconds);
        }

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "income";

        public void Tick(World world)
        {
            long tick = world.Tick;
            int gold = 0;
            if (tick == 1) gold += _rules.StartingGold;
            if (tick >= _passiveFromTick && tick % SimInfo.TicksPerSecond == 0) gold += _rules.PassiveGoldPerSecond;
            if (gold == 0) return;
            foreach (Unit unit in world.Units)
                if (unit.Role == UnitRole.Claimant) world.Tally.Pay(unit, gold);
        }
    }
}
