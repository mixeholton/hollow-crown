using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Economy
{
    /// <summary>
    /// A living Claimant whose body centre stands inside its own team's fountain (the map's spawn circle) regains a
    /// share of its max health and resource every tick (<see cref="EconomyRules.FountainRestorePerSecond"/>).
    /// An enemy there loses a share of its own instead (<see cref="EconomyRules.FountainBurnPerSecond"/>), twice a second, whatever its
    /// armor. Runs in Economy, after this tick's damage.
    /// </summary>
    public sealed class FountainSystem : ISimSystem
    {
        /// <summary>How often it burns.</summary>
        public const int BurnTicks = SimInfo.TicksPerSecond / 2;

        private readonly float _perTick, _burn;
        private readonly Vec2[] _centre = new Vec2[3];
        private readonly float[] _radius = new float[3];

        public FountainSystem(EconomyRules rules, MapDefinition map)
        {
            _perTick = rules.FountainRestorePerSecond * (float)SimInfo.SecondsPerTick;
            _burn = rules.FountainBurnPerSecond * BurnTicks * (float)SimInfo.SecondsPerTick;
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
                if (!IsIn(unit, team)) continue;
                world.Combat.Heal(null, unit, unit.MaxHealth * _perTick);
                if (unit.IsPerson) unit.AddResource(unit.Stats.Get(StatId.MaxResource) * _perTick);
            }
            if (_burn > 0f && world.Tick % BurnTicks == 0) Burn(world);
        }

        private bool IsIn(Unit unit, int team) =>
            _radius[team] > 0f && Vec2.DistanceSquared(unit.Position, _centre[team]) <= _radius[team] * _radius[team];

        private void Burn(World world)
        {
            foreach (Unit unit in world.Units)
                if ((unit.Role == UnitRole.Claimant || unit.Role == UnitRole.Expendable) && Intrudes(unit) && !IsCounted(unit))
                    world.Combat.Deal(null, unit, DamageType.True, unit.MaxHealth * _burn);
        }

        private bool Intrudes(Unit unit) => !unit.IsDead &&
            ((unit.Team != TeamId.Team1 && IsIn(unit, (int)TeamId.Team1)) || (unit.Team != TeamId.Team2 && IsIn(unit, (int)TeamId.Team2)));

        /// <summary>Whether another body burns already for the health that this one shares with it.</summary>
        private bool IsCounted(Unit unit)
        {
            if (unit.HasOwnHealth) return false;
            for (int b = 0; b < unit.Body; b++) if (Intrudes(unit.BodyAt(b)!)) return true;
            return false;
        }
    }
}
