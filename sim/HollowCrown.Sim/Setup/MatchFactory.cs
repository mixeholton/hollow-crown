using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Levies;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Terrain;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Setup
{
    /// <summary>Who plays: a seed and each team's Claimant ids (1 to 5 a side, the same count for both).</summary>
    public sealed class MatchConfig
    {
        public ulong Seed { get; set; } = 1;
        public IReadOnlyList<string> Team1 { get; set; } = Array.Empty<string>();
        public IReadOnlyList<string> Team2 { get; set; } = Array.Empty<string>();

        /// <summary>Default line-ups: 1v1 mid, 3v3 solo/mid/carry, 5v5 one of each role.</summary>
        public static MatchConfig Standard(int teamSize, ulong seed = 1)
        {
            string[] one, two;
            switch (teamSize)
            {
                case 1:
                    one = new[] { "claimant.vesper" };
                    two = new[] { "claimant.quill" };
                    break;
                case 3:
                    one = new[] { "claimant.brakka", "claimant.vesper", "claimant.ilse" };
                    two = new[] { "claimant.grael", "claimant.quill", "claimant.rook" };
                    break;
                case 5:
                    one = new[] { "claimant.brakka", "claimant.mordaunt", "claimant.vesper", "claimant.ilse", "claimant.sorrel" };
                    two = new[] { "claimant.grael", "claimant.kesh", "claimant.quill", "claimant.rook", "claimant.wren" };
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(teamSize), teamSize, "standard line-ups are 1, 3 or 5 a side");
            }
            return new MatchConfig { Seed = seed, Team1 = one, Team2 = two };
        }

        /// <summary>
        /// The default line-ups with <paramref name="picks"/> in them ("tobias" or "claimant.tobias"): whoever is not
        /// there already takes the seat of the same role, on Team 1 first and on Team 2 if another pick has that one.
        /// </summary>
        /// <exception cref="ArgumentException">Nobody has that name, or there is no seat left for them.</exception>
        public static MatchConfig WithPicks(GameContent content, int teamSize, ulong seed, IReadOnlyList<string> picks)
        {
            MatchConfig config = Standard(teamSize, seed);
            string[][] teams = { new List<string>(config.Team1).ToArray(), new List<string>(config.Team2).ToArray() };
            var wanted = new HashSet<string>();
            foreach (string pick in picks) wanted.Add(Named(content, pick).Id);
            foreach (string id in wanted)
            {
                if (Array.IndexOf(teams[0], id) >= 0 || Array.IndexOf(teams[1], id) >= 0) continue;
                Claimants.ClaimantRole role = content.Claimants.Get(id).Role;
                bool seated = false;
                for (int t = 0; t < 2 && !seated; t++)
                    for (int s = 0; s < teams[t].Length && !seated; s++)
                    {
                        if (wanted.Contains(teams[t][s]) || content.Claimants.Get(teams[t][s]).Role != role) continue;
                        teams[t][s] = id;
                        seated = true;
                    }
                if (!seated) throw new ArgumentException($"no seat for {id}: a {teamSize}v{teamSize} has none left for a {role}");
            }
            return new MatchConfig { Seed = seed, Team1 = teams[0], Team2 = teams[1] };
        }

        /// <summary>"tobias" or "claimant.tobias", in large letters or small.</summary>
        /// <exception cref="ArgumentException">Nobody has that name.</exception>
        public static Claimants.ClaimantDefinition Named(GameContent content, string name)
        {
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                string id = content.Claimants[i].Id;
                if (string.Equals(id, name, StringComparison.OrdinalIgnoreCase) || string.Equals(id, "claimant." + name, StringComparison.OrdinalIgnoreCase))
                    return content.Claimants[i];
            }
            throw new ArgumentException($"no Claimant is called '{name}'");
        }
    }

    /// <summary>A world ready to play, the match that steps it, and each team's Claimants in pick order.</summary>
    public sealed class MatchSession
    {
        public World World { get; }
        public Match Match { get; }
        public IReadOnlyList<Unit> Team1 { get; }
        public IReadOnlyList<Unit> Team2 { get; }

        internal MatchSession(World world, Match match, IReadOnlyList<Unit> team1, IReadOnlyList<Unit> team2)
        {
            World = world;
            Match = match;
            Team1 = team1;
            Team2 = team2;
        }

        public IReadOnlyList<Unit> Team(TeamId team) => team == TeamId.Team1 ? Team1 : Team2;
    }

    /// <summary>
    /// The one place a full match is put together: the Hollow Court with its grids, structures, camps, Crown and
    /// shop, both teams' Claimants in their fountains, and every system in its phase. Tests of one feature still
    /// build small worlds of their own; anything that plays a whole match (bots, harness, server, Unity) uses this.
    /// </summary>
    public static class MatchFactory
    {
        public const int UnitCapacity = 1024;
        public const int MaxTeamSize = 5;

        /// <summary>Where Claimants stand in their fountain, in metres from its centre, in pick order.</summary>
        private static readonly Vec2[] FountainSpots =
        {
            new Vec2(0f, 0f), new Vec2(0f, 1.5f), new Vec2(0f, -1.5f), new Vec2(1.5f, 0.75f), new Vec2(1.5f, -0.75f),
        };

        /// <param name="extra">Systems beside the match's own (<see cref="TeamFight"/>); such a match is no longer what a replay can play again.</param>
        public static MatchSession Create(GameContent content, MatchConfig config, params ISimSystem[] extra)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (config == null) throw new ArgumentNullException(nameof(config));
            int size = config.Team1.Count;
            if (size < 1 || size > MaxTeamSize || config.Team2.Count != size)
                throw new ArgumentException($"each team needs the same number of Claimants, 1 to {MaxTeamSize}", nameof(config));

            MapDefinition map = content.Map;
            var world = new World(UnitCapacity, config.Seed)
            {
                Navigation = NavGrid.Build(map),
                Vision = VisionGrid.Build(map),
                MapWalls = MapWalls.Build(map),
                Shop = new Shop(map, content.Regalia, content.Spells),
                Passages = map.Passages,
            };
            StructureSetup.SpawnAll(world, map, content.Structures);
            KnightSystem.Setup(world, map, content.Structures);
            CampSystem.Setup(world, map, content.Monsters);
            CrownSystem.Setup(world, map, content.Crown);

            Unit[] team1 = SpawnTeam(world, content, map, TeamId.Team1, config.Team1);
            Unit[] team2 = SpawnTeam(world, content, map, TeamId.Team2, config.Team2);
            var systems = new List<ISimSystem>(Systems(content));
            systems.AddRange(extra);
            return new MatchSession(world, new Match(world, systems), team1, team2);
        }

        /// <summary>Every system of a full match, in registration order (the match sorts them by phase).</summary>
        public static ISimSystem[] Systems(GameContent content) => new ISimSystem[]
        {
            new StatusSystem(),
            new CommandSystem(),
            new LevySystem(), new BulwarkSystem(), new KnightSystem(content.Structures), new MonsterSystem(), new Summons.SummonSystem(), new BodySystem(), new AttackMoveSystem(),
            new CastingSystem(),
            new MovementSystem(), new CrowdSystem(),
            new AttackSystem(),
            new ProjectileSystem(),
            new AreaSystem(), new DeviceSystem(),
            // Economy: abilities settle first, so this tick's oath, vow, prophecy and execution kills are paid for.
            new HideSystem(), new OathSystem(), new SentenceSystem(), new VowSystem(), new PealSystem(), new ProphecySystem(), new HourSystem(), new WoundSystem(), new TradeSystem(), new ThreadSystem(), new SwarmSystem(), new Summons.GraveSystem(), new Summons.LoafSystem(), new CaskSystem(), new ChainSystem(), new Summons.DollSystem(), new DebtSystem(), new Summons.PeltSystem(), new RollSystem(), new PostSystem(), new TideSystem(), new LoadSystem(), new EchoSystem(), new BurdenSystem(), new TaperSystem(), new Summons.SnareSystem(), new RecallSystem(content.Economy), new PassageSystem(content.Economy),
            new EconomySystem(content.Economy), new IncomeSystem(content.Economy), new FountainSystem(content.Economy, content.Map),
            new CrownSystem(),
            new VisionSystem(),
            new TerrainSystem(), new DeathSystem(), new StructureRulesSystem(), new CampSystem(),
            new LevyWaveSystem(content.Map, content.Levies),
        };

        private static Unit[] SpawnTeam(World world, GameContent content, MapDefinition map, TeamId team, IReadOnlyList<string> picks)
        {
            Vec2 fountain = Vec2.Zero;
            bool found = false;
            for (int i = 0; i < map.Spawns.Count; i++)
                if (map.Spawns[i].Team == team)
                {
                    fountain = map.Spawns[i].Position;
                    found = true;
                }
            if (!found) throw new ArgumentException($"the map has no spawn for {team}");

            // Team 2's spots are Team 1's under the map's symmetry, so each seat has its mirror image's walk out.
            var units = new Unit[picks.Count];
            for (int i = 0; i < picks.Count; i++)
            {
                Vec2 spot = team == TeamId.Team1 ? FountainSpots[i] : map.MirrorOffset(FountainSpots[i]);
                units[i] = ClaimantSetup.Spawn(world, content.Claimants.Get(picks[i]), team, fountain + spot);
                content.Devices.Equip(units[i]);
            }
            return units;
        }
    }
}
