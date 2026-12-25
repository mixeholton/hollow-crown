using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// What some keep at hand and must see to: Hob fires a plate, Rafe grinds his blade, Joan's tub goes cold.
    /// </summary>
    public sealed class TradeSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "trades";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                if (unit.IsDead) continue;
                if (unit.Plates.Most > 0) unit.Plates.Fire(world.Tick);
                if (unit.Blade.Edge.IsAny) unit.Blade.Rest(world.Tick);
                if (unit.Tub.Count > 0 && world.Tick >= unit.Tub.ColdAt) unit.Tub.Clear();
            }
        }
    }
}
