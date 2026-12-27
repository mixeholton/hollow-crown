using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Levies
{
    /// <summary>
    /// Sends Levy waves down every lane from both bases (docs/BLUEPRINT.md §13). The schedule is a pure function of
    /// the tick: wave k leaves at firstWave + k·interval and its j-th Levy at j·spacing after that, so the spawner
    /// keeps no state of its own and replays and resyncs need nothing extra. Each Levy starts at its team's end of the
    /// lane with stats grown by whole minutes of match time and the kill bounties set; the Levy brain does the rest.
    /// Within a tick, lanes spawn in map order and the team that spawns first alternates by wave, so neither side
    /// always gets the lower slots (same-tick hits still resolve in slot order). Spawns that do not fit in the unit
    /// pool are skipped and counted. Runs in Cleanup, so new Levies act from the next tick.
    /// </summary>
    public sealed class LevyWaveSystem : ISimSystem
    {
        private readonly MapDefinition _map;
        private readonly WaveSchedule _waves;
        private readonly long _firstTick;
        private readonly long _intervalTicks;
        private readonly long _spacingTicks;
        private readonly long _siegeAlwaysTick;

        public LevyWaveSystem(MapDefinition map, LevyRoster roster)
        {
            _map = map;
            _waves = roster.Waves;
            _firstTick = SimInfo.SecondsToTicks(_waves.FirstWaveSeconds);
            _intervalTicks = SimInfo.SecondsToTicks(_waves.IntervalSeconds);
            _spacingTicks = System.Math.Max(1, SimInfo.SecondsToTicks(_waves.SpacingSeconds));
            _siegeAlwaysTick = _waves.SiegeEveryWaveFromSeconds >= 1e9f ? long.MaxValue : SimInfo.SecondsToTicks(_waves.SiegeEveryWaveFromSeconds);
        }

        public SimPhase Phase => SimPhase.Cleanup;
        public string Name => "levy waves";

        /// <summary>Levies that could not be spawned because the unit pool was full.</summary>
        public int SkippedSpawns { get; private set; }

        /// <summary>The Levies of wave <paramref name="wave"/> (0-based) in spawn order.</summary>
        public LevyDefinition[] Composition(long wave)
        {
            long waveTick = _firstTick + wave * _intervalTicks;
            bool siege = (_waves.SiegeEvery > 0 && (wave + 1) % _waves.SiegeEvery == 0) || waveTick >= _siegeAlwaysTick;
            return siege ? _waves.SiegeWave : _waves.Wave;
        }

        public void Tick(World world)
        {
            if (world.Practice is { HasLevies: false }) return;
            long elapsed = world.Tick - _firstTick;
            if (elapsed < 0) return;
            long wave = elapsed / _intervalTicks;
            long intoWave = elapsed % _intervalTicks;
            if (intoWave % _spacingTicks != 0) return;
            long index = intoWave / _spacingTicks;
            LevyDefinition[] composition = Composition(wave);
            if (index >= composition.Length) return;

            LevyDefinition kind = composition[index];
            int minutes = (int)(world.Tick / (SimInfo.TicksPerSecond * 60));
            bool team1First = wave % 2 == 0;
            for (int l = 0; l < _map.Lanes.Count; l++)
            {
                Lane lane = _map.Lanes[l];
                Spawn(world, kind, lane, team1First ? TeamId.Team1 : TeamId.Team2, minutes);
                Spawn(world, kind, lane, team1First ? TeamId.Team2 : TeamId.Team1, minutes);
            }
        }

        private void Spawn(World world, LevyDefinition d, Lane lane, TeamId team, int minutes)
        {
            if (world.Units.Count >= world.Units.Capacity)
            {
                SkippedSpawns++;
                return;
            }

            SpawnAt(world, d, lane, team, minutes, team == TeamId.Team1 ? lane.Waypoints[0] : lane.Waypoints[lane.Waypoints.Length - 1]);
        }

        internal static void SpawnAt(World world, LevyDefinition d, Lane lane, TeamId team, int minutes, Core.Vec2 at)
        {
            Unit u = world.Units.Spawn(team, at, d.Radius);
            u.Role = UnitRole.Expendable;
            u.Archetype = d.Id;
            u.Stats.SetBase(StatId.MaxHealth, d.MaxHealth + d.HealthPerMinute * minutes);
            u.Stats.SetBase(StatId.Armor, d.Armor);
            u.Stats.SetBase(StatId.Resist, d.Resist);
            u.Stats.SetBase(StatId.AttackDamage, d.AttackDamage + d.DamagePerMinute * minutes);
            u.Stats.SetBase(StatId.AttackSpeed, d.AttackSpeed);
            u.Stats.SetBase(StatId.AttackRange, d.AttackRange);
            u.Stats.SetBase(StatId.MoveSpeed, d.MoveSpeed);
            u.AutoAttack.WindupFraction = d.WindupFraction;
            u.AutoAttack.ProjectileSpeed = d.ProjectileSpeed;
            u.RestoreFullHealth();
            u.GoldBounty = (int)System.Math.Round(d.Gold + d.GoldPerMinute * minutes);
            u.ExperienceBounty = d.Experience;
            u.StructureDamageMultiplier = d.StructureDamage;
            u.ClaimantAttackBonus = d.ClaimantAttackBonus;
            u.SightRange = d.Sight;
            u.Brain.AssignLevy(lane, team, world.Tick + 1);
        }
    }
}
