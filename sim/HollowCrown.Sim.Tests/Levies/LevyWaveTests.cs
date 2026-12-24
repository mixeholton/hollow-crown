using System;
using System.Collections.Generic;
using System.IO;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Levies;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Levies;

public class LevyWaveTests
{
    private static string ContentPath(string relative)
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null, "could not find the repository's content folder");
        return Path.Combine(dir!.FullName, "content", relative);
    }

    private static LevyRoster RealRoster() => LevyRoster.Load(File.ReadAllText(ContentPath("levies/levies.json")));
    private static MapDefinition RealMap() => MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));

    private static long Ticks(float seconds) => SimInfo.SecondsToTicks(seconds);

    /// <summary>A world with only the spawner, so Levies stand where they spawn.</summary>
    private static (World World, Match Match, LevyWaveSystem Waves) SpawnerOnly(int capacity = 512)
    {
        var world = new World(capacity, seed: 1);
        var waves = new LevyWaveSystem(RealMap(), RealRoster());
        return (world, new Match(world, new ISimSystem[] { waves }), waves);
    }

    private static int CountLevies(World world, TeamId team, string? lane = null)
    {
        int n = 0;
        foreach (Unit u in world.Units)
            if (u.Brain.Kind == BrainKind.Levy && u.Team == team && (lane == null || u.Brain.Lane!.Id == lane)) n++;
        return n;
    }

    // ---------------- Content ----------------

    [Test]
    public void The_real_roster_loads_with_three_kinds_and_a_sane_schedule()
    {
        LevyRoster roster = RealRoster();

        Assert.That(roster.Get("levy.footman").ProjectileSpeed, Is.EqualTo(0f), "melee");
        Assert.That(roster.Get("levy.bowman").ProjectileSpeed, Is.GreaterThan(0f), "ranged");
        Assert.That(roster.Waves.Wave, Has.Length.EqualTo(6));
        Assert.That(roster.Waves.SiegeWave, Has.Length.EqualTo(7));
        Assert.That(roster.Waves.SiegeWave[3].Id, Is.EqualTo("levy.mangonel"), "behind the front line, ahead of the bows");
    }

    [Test]
    public void Bad_rosters_report_every_error_at_once()
    {
        const string json = """
        {
          "schema": 1,
          "claimantAttackBonus": -1,
          "levies": [ { "id": "a", "radius": 0, "health": 10, "healthPerMinute": 0, "damage": 1, "damagePerMinute": 0,
                        "attackSpeed": 1, "attackRange": 1, "moveSpeed": 1, "gold": 1, "goldPerMinute": 0, "experience": 1, "colour": "red" } ],
          "waves": { "firstWave": 10, "interval": 2, "spacing": 1, "front": ["a", "a", "a"], "back": ["ghost"], "siege": "a" }
        }
        """;

        var errors = Assert.Throws<ContentException>(() => LevyRoster.Load(json))!.Errors;
        string all = string.Join("\n", errors);

        Assert.That(all, Does.Contain("radius must be positive"));
        Assert.That(all, Does.Contain("claimantAttackBonus must not be negative"));
        Assert.That(all, Does.Contain("colour"), "unknown properties are errors");
        Assert.That(all, Does.Contain("unknown Levy 'ghost'"));
        Assert.That(all, Does.Contain("siegeEvery"));
        Assert.That(all, Does.Contain("longer than the 2 s interval"));
    }

    // ---------------- Schedule ----------------

    [Test]
    public void Nothing_spawns_before_the_first_wave_then_one_Levy_per_lane_and_team_every_spacing()
    {
        var (world, match, _) = SpawnerOnly();
        long first = Ticks(60), spacing = Ticks(0.5f);

        while (world.Tick < first - 1) match.Step();
        Assert.That(world.Units.Count, Is.EqualTo(0));

        match.Step();
        Assert.That(world.Units.Count, Is.EqualTo(6), "one per lane per team");
        for (int i = 1; i < spacing; i++) match.Step();
        Assert.That(world.Units.Count, Is.EqualTo(6));
        match.Step();
        Assert.That(world.Units.Count, Is.EqualTo(12));

        while (world.Tick < first + Ticks(29)) match.Step();
        Assert.That(CountLevies(world, TeamId.Team1, "moat"), Is.EqualTo(6), "a full ordinary wave");
        Assert.That(CountLevies(world, TeamId.Team2, "moat"), Is.EqualTo(6));
    }

    [Test]
    public void Every_third_wave_and_every_wave_after_25_minutes_brings_the_siege_Levy()
    {
        var (_, _, waves) = SpawnerOnly();

        Assert.That(waves.Composition(0), Has.Length.EqualTo(6));
        Assert.That(waves.Composition(1), Has.Length.EqualTo(6));
        Assert.That(waves.Composition(2), Has.Length.EqualTo(7));
        Assert.That(waves.Composition(5), Has.Length.EqualTo(7));
        long lateWave = (Ticks(1500) - Ticks(60)) / Ticks(30);
        Assert.That(waves.Composition(lateWave + 1), Has.Length.EqualTo(7));
        Assert.That(waves.Composition(lateWave + 2), Has.Length.EqualTo(7));
    }

    [Test]
    public void A_Levy_starts_at_its_teams_end_of_the_lane_with_its_stats_brain_and_bounty()
    {
        var (world, match, _) = SpawnerOnly();
        while (world.Units.Count == 0) match.Step();
        MapDefinition map = RealMap();
        Lane kings = map.FindLane("kings_road")!;

        Unit? red = null, blue = null;
        foreach (Unit u in world.Units)
            if (u.Brain.Lane!.Id == "kings_road") { if (u.Team == TeamId.Team1) red = u; else blue = u; }

        Assert.That(red!.Position, Is.EqualTo(kings.Waypoints[0]));
        Assert.That(blue!.Position, Is.EqualTo(kings.Waypoints[^1]));
        Assert.That(blue.Brain.Reverse, Is.True);
        Assert.That(red.Health, Is.EqualTo(450f + 22f), "minute 1 growth already applies at 1:00");
        Assert.That(red.Stats.Get(StatId.AttackRange), Is.EqualTo(0.6f));
        Assert.That(red.GoldBounty, Is.EqualTo(21));
        Assert.That(red.ExperienceBounty, Is.EqualTo(60f));
        Assert.That(red.Role, Is.EqualTo(UnitRole.Expendable));
    }

    [Test]
    public void Later_Levies_are_tougher()
    {
        var (world, match, _) = SpawnerOnly(2048);
        while (world.Tick < Ticks(600)) match.Step(); // the 10:00 wave spawns on this tick's last step

        float newest = 0f;
        foreach (Unit u in world.Units)
            if (u.Stats.Get(StatId.MaxHealth) > newest) newest = u.Stats.Get(StatId.MaxHealth);
        Assert.That(newest, Is.EqualTo(900f + 45f * 9).Or.EqualTo(900f + 45f * 10), "a minute-9 or minute-10 mangonel");
    }

    [Test]
    public void The_team_that_spawns_first_alternates_by_wave()
    {
        var (world, match, _) = SpawnerOnly();
        while (world.Units.Count == 0) match.Step();
        TeamId firstOfWave0 = LowestSlotTeam(world);

        while (world.Tick < Ticks(90)) match.Step();
        int before = world.Units.Count;
        Unit? firstOfWave1 = null;
        int seen = 0;
        foreach (Unit u in world.Units)
            if (++seen > before - 6 && firstOfWave1 == null) firstOfWave1 = u; // the six newest are the last slots

        Assert.That(firstOfWave0, Is.EqualTo(TeamId.Team1));
        Assert.That(firstOfWave1!.Team, Is.EqualTo(TeamId.Team2));
    }

    private static TeamId LowestSlotTeam(World world)
    {
        foreach (Unit u in world.Units) return u.Team;
        return TeamId.Neutral;
    }

    [Test]
    public void A_full_pool_skips_spawns_and_counts_them()
    {
        var (world, match, waves) = SpawnerOnly(capacity: 4);
        while (world.Tick < Ticks(60)) match.Step();

        Assert.That(world.Units.Count, Is.EqualTo(4));
        Assert.That(waves.SkippedSpawns, Is.EqualTo(2));
    }

    // ---------------- Whole lanes ----------------

    private static (World World, Match Match) FullLanes(ulong seed = 5)
    {
        MapDefinition map = RealMap();
        var world = new World(600, seed) { Navigation = NavGrid.Build(map) };
        var match = new Match(world, new ISimSystem[]
        {
            new CommandSystem(), new LevySystem(), new MovementSystem(), new CrowdSystem(), new AttackSystem(), new ProjectileSystem(),
            new EconomySystem(), new DeathSystem(), new LevyWaveSystem(map, RealRoster()),
        });
        return (world, match);
    }

    [Test]
    public void On_the_Hollow_Court_waves_meet_near_the_middle_of_every_lane_fight_and_stay_fair()
    {
        var (world, match) = FullLanes();
        MapDefinition map = RealMap();

        // Where do the first two waves meet? Watch for the first Levy fight on each lane.
        var firstFight = new Dictionary<string, Vec2>();
        long allocated = 0;
        int red = 0, blue = 0;
        for (long t = 0; t < Ticks(300); t++)
        {
            if (t == Ticks(160)) (red, blue) = (CountLevies(world, TeamId.Team1), CountLevies(world, TeamId.Team2));
            long before = GC.GetAllocatedBytesForCurrentThread();
            match.Step();
            if (world.Tick > Ticks(70)) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            if (firstFight.Count == 3) continue;
            foreach (Unit u in world.Units)
                if (u.Brain.Kind == BrainKind.Levy && u.Order.Type == OrderType.Attack && !firstFight.ContainsKey(u.Brain.Lane!.Id))
                    firstFight[u.Brain.Lane.Id] = u.Position;
        }

        foreach (Lane lane in map.Lanes)
        {
            Assert.That(firstFight.ContainsKey(lane.Id), Is.True, $"{lane.Id}: the waves never met");
            // Both teams walk the same route at the same speed from the same moment: they should meet halfway along it.
            float fromMiddle = Vec2.Distance(firstFight[lane.Id], HalfwayAlong(lane.Waypoints));
            TestContext.Progress.WriteLine($"{lane.Id}: first fight at {firstFight[lane.Id]}, {fromMiddle:F1} m from halfway along the lane");
            Assert.That(fromMiddle, Is.LessThan(12f), $"{lane.Id}: the waves should meet near the middle");
        }

        // Without Bulwarks a lane snowballs by chance. Over 60 matches whose Levies spawn a centimetre off, neither team
        // leads on average at 2:40 (-0.2 +- 0.5 Levies, spread 3) or at 5:00 (0.8 +- 4.7, spread 37): one match tells only early.
        Assert.That(Math.Abs(red - blue), Is.LessThanOrEqualTo(8), "a mirrored map with mirrored waves should stay close to even");
        (red, blue) = (CountLevies(world, TeamId.Team1), CountLevies(world, TeamId.Team2));
        int spawnedPerTeam = 0;
        for (long w = 0; w * Ticks(30) + Ticks(60) <= Ticks(300); w++) spawnedPerTeam += (w + 1) % 3 == 0 ? 7 * 3 : 6 * 3;
        TestContext.Progress.WriteLine($"after 5:00: Team1 {red} Levies alive, Team2 {blue}; about {spawnedPerTeam} spawned each");
        Assert.That(red + blue, Is.LessThan(spawnedPerTeam * 2 - 40), "Levies are dying in lane fights");
        Assert.That(allocated, Is.EqualTo(0), "waves, brains, paths and fights must not allocate");
    }

    private static Vec2 HalfwayAlong(Vec2[] route)
    {
        float total = 0f;
        for (int i = 1; i < route.Length; i++) total += Vec2.Distance(route[i - 1], route[i]);
        float left = total * 0.5f;
        for (int i = 1; i < route.Length; i++)
        {
            float leg = Vec2.Distance(route[i - 1], route[i]);
            if (left <= leg) return route[i - 1] + (route[i] - route[i - 1]) * (left / leg);
            left -= leg;
        }
        return route[^1];
    }

    [Test]
    public void Full_lanes_are_deterministic()
    {
        ulong Run()
        {
            var (world, match) = FullLanes(seed: 11);
            for (long t = 0; t < Ticks(150); t++) match.Step();
            return new StateHasher().Hash(world);
        }

        ulong first = Run();
        ulong second = Run();
        Assert.That(second, Is.EqualTo(first));
    }
}
