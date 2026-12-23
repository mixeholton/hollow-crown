using System;
using System.Collections.Generic;
using System.IO;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Levies;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Structures;

public class WinConditionTests
{
    private static string ContentPath(string relative)
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null, "could not find the repository's content folder");
        return Path.Combine(dir!.FullName, "content", relative);
    }

    private static MapDefinition Map() => MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));

    private static World Court()
    {
        MapDefinition map = Map();
        var world = new World(700, seed: 5) { Navigation = NavGrid.Build(map) };
        StructureSetup.SpawnAll(world, map, StructureCatalogue.Load(File.ReadAllText(ContentPath("structures/structures.json"))));
        return world;
    }

    private static Match RulesOnly(World world) => new Match(world, new ISimSystem[] { new DeathSystem(), new StructureRulesSystem() });

    /// <summary>Destroys a team's Orchard Bulwarks (outermost first) and the Throne's guards, so its Throne can be hurt.</summary>
    private static void BreakOrchard(World world, Match match, TeamId team)
    {
        for (int tier = 1; tier <= 4; tier++)
            foreach (Unit u in world.Units)
                if (u.Brain.Kind == BrainKind.Bulwark && u.Team == team && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier)
                {
                    world.Combat.Deal(null, u, DamageType.True, 1e7f);
                    Assert.That(u.IsDead, Is.True);
                    match.Step();
                }
    }

    private static Unit Throne(World world, TeamId team)
    {
        foreach (Unit u in world.Units)
            if (u.Brain.Kind == BrainKind.Throne && u.Team == team) return u;
        throw new InvalidOperationException();
    }

    [Test]
    public void When_a_Throne_falls_the_other_team_wins_and_the_match_stops()
    {
        World world = Court();
        Match match = RulesOnly(world);
        BreakOrchard(world, match, TeamId.Team2);
        Assert.That(world.IsOver, Is.False, "Bulwarks are not the goal");

        world.Combat.Deal(null, Throne(world, TeamId.Team2), DamageType.True, 1e7f);
        match.Step();

        Assert.That(world.Result, Is.EqualTo(MatchResult.Team1Won));
        Assert.That(world.EndTick, Is.EqualTo(world.Tick));
        ulong hash = new StateHasher().Hash(world);
        long tick = world.Tick;
        for (int i = 0; i < 10; i++) match.Step();
        Assert.That(world.Tick, Is.EqualTo(tick), "no ticks after the end");
        Assert.That(new StateHasher().Hash(world), Is.EqualTo(hash));
    }

    [Test]
    public void Both_Thrones_on_one_tick_is_a_draw_and_the_first_result_stands()
    {
        World world = Court();
        Match match = RulesOnly(world);
        BreakOrchard(world, match, TeamId.Team1);
        BreakOrchard(world, match, TeamId.Team2);

        world.Combat.Deal(null, Throne(world, TeamId.Team1), DamageType.True, 1e7f);
        world.Combat.Deal(null, Throne(world, TeamId.Team2), DamageType.True, 1e7f);
        match.Step();

        Assert.That(world.Result, Is.EqualTo(MatchResult.Draw));
    }

    [Test]
    public void A_protected_Throne_cannot_be_destroyed()
    {
        World world = Court();
        Match match = RulesOnly(world);

        world.Combat.Deal(null, Throne(world, TeamId.Team2), DamageType.True, 1e7f);
        match.Step();

        Assert.That(Throne(world, TeamId.Team2).IsDead, Is.False);
        Assert.That(world.IsOver, Is.False);
    }

    [Test]
    public void The_result_is_part_of_the_state_hash()
    {
        World a = Court(), b = Court();
        Match ma = RulesOnly(a), mb = RulesOnly(b);
        BreakOrchard(a, ma, TeamId.Team2);
        BreakOrchard(b, mb, TeamId.Team2);
        Assert.That(new StateHasher().Hash(b), Is.EqualTo(new StateHasher().Hash(a)));

        a.Combat.Deal(null, Throne(a, TeamId.Team2), DamageType.True, 1e7f);
        ma.Step();
        mb.Step();

        Assert.That(new StateHasher().Hash(b), Is.Not.EqualTo(new StateHasher().Hash(a)));
    }

    /// <summary>Makes Team1's Levies far stronger, so its waves can win alone.</summary>
    private sealed class Team1Favour : ISimSystem
    {
        public SimPhase Phase => SimPhase.Statuses;
        public string Name => "favour team 1";

        public void Tick(World world)
        {
            foreach (Unit u in world.Units)
                if (u.Brain.Kind == BrainKind.Levy && u.Team == TeamId.Team1 && u.StructureDamageMultiplier < 4f)
                {
                    u.StructureDamageMultiplier = 4f;
                    u.Stats.SetBase(StatId.AttackDamage, u.Stats.Get(StatId.AttackDamage) * 3f);
                    u.Stats.SetBase(StatId.MaxHealth, u.Stats.Get(StatId.MaxHealth) * 2f);
                    u.RestoreFullHealth();
                }
        }
    }

    [Test]
    public void End_to_end_the_stronger_waves_take_Bulwarks_in_order_break_a_lane_destroy_the_Throne_and_win()
    {
        MapDefinition map = Map();
        World world = Court();
        var match = new Match(world, new ISimSystem[]
        {
            new Team1Favour(), new CommandSystem(), new BulwarkSystem(), new LevySystem(), new MovementSystem(), new AttackSystem(),
            new ProjectileSystem(), new EconomySystem(), new DeathSystem(), new StructureRulesSystem(),
            new LevyWaveSystem(map, LevyRoster.Load(File.ReadAllText(ContentPath("levies/levies.json")))),
        });

        // Record the order Team2's Bulwarks fall in, per lane.
        var fallen = new Dictionary<string, List<int>>();
        var seen = new HashSet<int>();
        while (!world.IsOver && world.Tick < 30 * 60 * 30)
        {
            match.Step();
            foreach (Unit u in world.Units)
                if (u.Brain.Kind == BrainKind.Bulwark && u.Team == TeamId.Team2 && u.IsDead && seen.Add(u.Id.Index))
                {
                    string lane = u.Brain.Lane?.Id ?? "guards";
                    if (!fallen.TryGetValue(lane, out List<int>? order)) fallen[lane] = order = new List<int>();
                    order.Add(u.Brain.Tier);
                }
        }

        TestContext.Progress.WriteLine($"result {world.Result} at {world.EndTick / 30 / 60}:{world.EndTick / 30 % 60:00}; Team2 Bulwarks fallen: " +
                                       string.Join(", ", new List<string>(Describe(fallen))));
        Assert.That(world.Result, Is.EqualTo(MatchResult.Team1Won));
        bool aLaneBroken = false;
        Assert.That(fallen.Remove("guards", out List<int>? guards) && guards.Count == 2, Is.True, "both guards fell before it");
        foreach (var (lane, order) in fallen)
        {
            for (int i = 0; i < order.Count; i++) Assert.That(order[i], Is.EqualTo(i + 1), $"{lane}: Bulwarks must fall outermost first");
            aLaneBroken |= order.Count == 3;
        }
        Assert.That(aLaneBroken, Is.True, "the Throne fell only after a whole lane");
    }

    private static IEnumerable<string> Describe(Dictionary<string, List<int>> fallen)
    {
        foreach (var (lane, order) in fallen) yield return $"{lane} [{string.Join(" ", order)}]";
    }
}
