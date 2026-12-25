using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>Keeps Ambrose's ledger (<see cref="DebtState"/>): interest, what lapses, and what the worst of his debtors owes him.</summary>
    public sealed class DebtSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "debts";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units) unit.LentOut = 0f;
            foreach (Unit unit in world.Units)
            {
                DebtState debt = unit.Debt;
                if (!debt.IsOwed) continue;
                if (unit.IsDead || world.Tick >= debt.LapsesAt || !world.Units.TryGet(debt.Lender, out Unit? lender) || lender.IsDead)
                {
                    debt.Clear();
                    continue;
                }
                debt.Grow(lender, world.Tick);
                if (unit.Role == UnitRole.Claimant) lender.LentOut = Math.Max(lender.LentOut, debt.Owed);
            }
        }
    }
}
