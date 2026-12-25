using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Levies;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Setup
{
    /// <summary>
    /// A fight that never ends, for measuring what the most there is to see costs a client (docs/BLUEPRINT.md §11.1 9):
    /// everybody gets level 18 and the gold for a full bag, shops for a while, then stands face to face in the middle of
    /// the map with waves of Levies around them. Whoever falls, flees or is nearly dead is put back whole, and every few
    /// seconds all abilities are ready again. A system beside a match's own (<see cref="MatchFactory.Create"/>); it plays
    /// no game anybody should play.
    /// </summary>
    public sealed class TeamFight : ISimSystem
    {
        public const int StartsAt = 10 * SimInfo.TicksPerSecond;
        public const int ReadyEvery = 8 * SimInfo.TicksPerSecond, WaveEvery = 5 * SimInfo.TicksPerSecond;
        public const int Gold = 20_000, LeviesASide = 24;
        /// <summary>Metres from the middle: where they stand to begin, where Levies come from, and as far as anybody gets.</summary>
        public const float Apart = 5f, LeviesApart = 10f, Farthest = 14f;
        private const float Whole = 0.3f;

        private readonly LevyDefinition[] _wave;
        private readonly Lane _lane;

        public TeamFight(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            _wave = content.Levies.Waves.SiegeWave;
            _lane = content.Map.Lanes[0];
            Middle = _lane.Waypoints[_lane.Waypoints.Length / 2];
        }

        public Vec2 Middle { get; }
        public string Name => "team fight";
        public SimPhase Phase => SimPhase.Statuses;

        public void Tick(World world)
        {
            if (world.Tick == 1) Equip(world);
            if (world.Tick < StartsAt) return;
            bool begins = world.Tick == StartsAt, ready = (world.Tick - StartsAt) % ReadyEvery == 0;
            foreach (Unit unit in world.Units)
            {
                if (unit.Role != UnitRole.Claimant) continue;
                if (unit.IsDead)
                {
                    if (unit.DeathProcessed) unit.RespawnAtTick = world.Tick;
                    continue;
                }
                if (begins || Vec2.Distance(unit.Position, Middle) > Farthest) PutBack(unit);
                if (unit.Health < Whole * unit.Stats.Get(Stats.StatId.MaxHealth)) unit.RestoreFullHealth();
                if (ready) MakeReady(unit, world.Tick);
            }
            if ((world.Tick - StartsAt) % WaveEvery == 0) SendLevies(world);
        }

        private static void Equip(World world)
        {
            foreach (Unit unit in world.Units)
            {
                if (unit.Role != UnitRole.Claimant) continue;
                EconomySystem.GrantExperience(unit, Progression.TotalExperienceFor(Progression.MaxLevel));
                unit.Gold += Gold;
            }
        }

        /// <summary>Its place in its side's line, by its seat.</summary>
        private Vec2 Spot(Unit unit)
        {
            int place = unit.Seat % MatchFactory.MaxTeamSize;
            return Middle + new Vec2(Side(unit.Team) * (Apart + place % 2), 2f * (place - 2));
        }

        private static float Side(TeamId team) => team == TeamId.Team1 ? -1f : 1f;

        private void PutBack(Unit unit)
        {
            unit.Order = UnitOrder.None;
            unit.Path.Clear();
            unit.RecallStartTick = 0;
            unit.Position = Spot(unit);
        }

        private static void MakeReady(Unit unit, long tick)
        {
            unit.RestoreFullResource();
            for (int slot = 0; slot < AbilitySlots.Count; slot++) unit.Abilities[slot].ReadyAtTick = tick;
        }

        private void SendLevies(World world)
        {
            int one = 0, two = 0;
            foreach (Unit unit in world.Units)
            {
                if (unit.Role != UnitRole.Expendable || unit.IsDead || Vec2.Distance(unit.Position, Middle) > Farthest) continue;
                if (unit.Team == TeamId.Team1) one++;
                else if (unit.Team == TeamId.Team2) two++;
            }
            for (int i = 0; i < _wave.Length; i++)
            {
                if (one++ < LeviesASide) Send(world, TeamId.Team1, i);
                if (two++ < LeviesASide) Send(world, TeamId.Team2, i);
            }
        }

        private void Send(World world, TeamId team, int i)
        {
            if (world.Units.Count >= world.Units.Capacity) return;
            Vec2 at = Middle + new Vec2(Side(team) * (LeviesApart + i / 3), 1.5f * (i % 3 - 1));
            LevyWaveSystem.SpawnAt(world, _wave[i], _lane, team, minutes: 25, at);
        }
    }
}
