using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// Agnes's bees (<see cref="SwarmEffect"/>): whoever last hurt the one they go with is stung, unless it is stone, out of
    /// their reach or gone. An attack while they are away is answered when they are back.
    /// </summary>
    public sealed class SwarmSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Economy;
        public string Name => "swarms";

        public void Tick(World world)
        {
            long tick = world.Tick;
            foreach (Unit unit in world.Units)
            {
                SwarmState swarm = unit.Swarm;
                if (!swarm.IsActive) continue;
                if (unit.IsDead || tick >= swarm.Until)
                {
                    swarm.Clear();
                    continue;
                }
                if (unit.LastAttackedAtTick <= swarm.Answered || tick < swarm.NextAt) continue;
                SwarmEffect effect = swarm.Effect!;
                if (!world.Units.TryGet(unit.LastAttacker, out Unit? attacker) || attacker.Role == UnitRole.Structure || !EffectTargets.Matches(unit.Team, attacker, Affects.Enemies)
                    || Vec2.Distance(attacker.Position, unit.Position) > effect.Reach) continue;
                swarm.Stung(unit.LastAttackedAtTick, tick + SimInfo.SecondsToTicks(effect.Every));
                Unit by = world.Units.TryGet(swarm.Beekeeper, out Unit? beekeeper) ? beekeeper : unit;
                var ctx = new EffectContext(world, by, swarm.Rank, attacker.Position, attacker);
                for (int i = 0; i < effect.OnSting.Length; i++) effect.OnSting[i].Apply(ctx);
            }
        }
    }
}
