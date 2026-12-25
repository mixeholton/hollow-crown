using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Summons
{
    /// <summary>Hedda skins what she kills: the last beast of the Hollows to fall to her is the pelt she carries (<see cref="PeltState"/>).</summary>
    public sealed class PeltSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "pelts";

        public void Tick(World world)
        {
            foreach (Unit beast in world.Units)
            {
                if (!beast.IsDead || beast.DeathProcessed || beast.Brain.Kind != BrainKind.Monster) continue;
                if (!world.Units.TryGet(beast.Killer, out Unit? killer) || killer.Pelts.Rule == null) continue;
                Pelt pelt = PeltRule.Of(beast.Archetype);
                if (pelt != Pelt.Homespun) killer.Pelts.Carried = pelt;
            }
        }
    }
}
