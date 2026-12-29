using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Economy
{
    /// <summary>
    /// A living Claimant whose body centre stands inside its own team's fountain (the map's spawn circle) regains a
    /// share of its max health and resource every tick (<see cref="EconomyRules.FountainRestorePerSecond"/>).
    /// Enemies get nothing there. Runs in Economy, after this tick's damage.
    /// </summary>
    public sealed class FountainSystem : ISimSystem
    {
        private readonly float _perTick;
        private readonly Vec2[] _centre = new Vec2[3];
        private readonly float[] _radius = new float[3];

        public FountainSystem(EconomyRules rules, MapDefinition map)
        {
            _perTick = rules.FountainRestorePerSecond * (float)SimInfo.SecondsPerTick;
            for (int i = 0; i < map.Spawns.Count; i++)
            {
                int team = (int)map.Spawns[i].Team;
                _centre[team] = map.Spawns[i].Position;
                _radius[team] = map.Spawns[i].Radius;
            }
        }

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "fountain";

        public void Tick(World world)
        {
            foreach (Unit unit in world.Units)
            {
                if (!unit.IsPerson && !(unit.IsOther && unit.HasOwnHealth && !unit.IsAway)) continue; // the dead cannot be healed, and respawn refills them anyway
                int team = (int)unit.Team;
                if (team >= _radius.Length || !(_radius[team] > 0f)) continue;
                if (Vec2.DistanceSquared(unit.Position, _centre[team]) > _radius[team] * _radius[team]) continue;
                world.Combat.Heal(null, unit, unit.MaxHealth * _perTick);
                if (unit.IsPerson) unit.AddResource(unit.Stats.Get(StatId.MaxResource) * _perTick);
            }
        }
    }
}
