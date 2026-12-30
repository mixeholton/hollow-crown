using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Structures;

public class StructureTests
{
    private static string ContentPath(string relative)
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null, "could not find the repository's content folder");
        return Path.Combine(dir!.FullName, "content", relative);
    }

    private static MapDefinition Map() => MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
    private static StructureCatalogue Catalogue() => StructureCatalogue.Load(File.ReadAllText(ContentPath("structures/structures.json")));
    private static LevyRoster Roster() => LevyRoster.Load(File.ReadAllText(ContentPath("levies/levies.json")));
    private static Vec2 V(float x, float y) => new Vec2(x, y);

    private static World CourtWithStructures()
    {
        MapDefinition map = Map();
        var world = new World(700, seed: 5) { Navigation = NavGrid.Build(map) };
        StructureSetup.SpawnAll(world, map, Catalogue());
        return world;
    }

    private static Unit Find(World world, TeamId team, string lane, int tier)
    {
        foreach (Unit u in world.Units)
            if (u.Brain.Kind == BrainKind.Bulwark && u.Team == team && u.Brain.Lane?.Id == lane && u.Brain.Tier == tier) return u;
        throw new InvalidOperationException("no such Bulwark");
    }

    private static Unit[] Guards(World world, TeamId team)
    {
        var guards = new List<Unit>();
        foreach (Unit u in world.Units)
            if (u.Brain.Kind == BrainKind.Bulwark && u.Team == team && u.Brain.Lane == null) guards.Add(u);
        return guards.ToArray();
    }

    private static Unit Throne(World world, TeamId team)
    {
        foreach (Unit u in world.Units)
            if (u.Brain.Kind == BrainKind.Throne && u.Team == team) return u;
        throw new InvalidOperationException("no Throne");
    }

    private static void Kill(World world, Unit u)
    {
        Assert.That(u.IsInvulnerable, Is.False, $"{u} is still protected");
        world.Combat.Deal(null, u, DamageType.True, 1e7f);
        Assert.That(u.IsDead, Is.True, $"{u} did not die");
    }

    // ---------------- Content and setup ----------------

    [Test]
    public void Bad_catalogues_report_every_error()
    {
        const string json = """
        { "schema": 1, "structures": [ { "id": "bulwark.tier1", "radius": 1, "health": 10, "damage": 5 }, { "id": "x", "radius": 0, "health": 1, "size": 3 } ] }
        """;
        string all = string.Join("\n", Assert.Throws<ContentException>(() => StructureCatalogue.Load(json))!.Errors);

        Assert.That(all, Does.Contain("needs a positive attackSpeed and attackRange"));
        Assert.That(all, Does.Contain("radius must be positive"));
        Assert.That(all, Does.Contain("size"));
        Assert.That(all, Does.Contain("'throne' structure is required"));
    }

    [Test]
    public void The_Hollow_Court_gets_every_Bulwark_and_Throne_with_tier_stats_and_shut_footprints()
    {
        World world = CourtWithStructures();
        int bulwarks = 0, thrones = 0;
        foreach (Unit u in world.Units)
        {
            Assert.That(u.Role, Is.EqualTo(UnitRole.Structure));
            if (u.Brain.Kind == BrainKind.Bulwark) bulwarks++;
            if (u.Brain.Kind == BrainKind.Throne) thrones++;
            Assert.That(world.Navigation!.IsOpen(u.Position), Is.False, "units walk around structures");
            Assert.That(u.Brain.FootprintBlocked, Is.True);
        }
        Assert.That(bulwarks, Is.EqualTo(22), "three a lane and two that guard the Throne, for each team");
        Assert.That(thrones, Is.EqualTo(2));
        Assert.That(Find(world, TeamId.Team1, "moat", 1).Health, Is.EqualTo(3450f));
        Assert.That(Find(world, TeamId.Team1, "moat", 3).Health, Is.EqualTo(4150f));
        Assert.That(Throne(world, TeamId.Team2).Health, Is.EqualTo(5000f));
    }

    [Test]
    public void A_Levy_can_still_walk_its_whole_lane_past_the_shut_footprints()
    {
        World world = CourtWithStructures();
        var path = new List<Vec2>();
        foreach (Lane lane in Map().Lanes)
            Assert.That(world.Navigation!.TryFindPath(lane.Waypoints[0], lane.Waypoints[^1], path), Is.True, lane.Id);
    }

    // ---------------- Protection ----------------

    [Test]
    public void Bulwarks_fall_outermost_first_and_the_Throne_only_after_a_whole_lane()
    {
        World world = CourtWithStructures();
        var rules = new StructureRulesSystem();
        Unit t1 = Find(world, TeamId.Team2, "orchard", 1), t2 = Find(world, TeamId.Team2, "orchard", 2), t3 = Find(world, TeamId.Team2, "orchard", 3);
        Unit throne = Throne(world, TeamId.Team2);

        Assert.That(t1.IsInvulnerable, Is.False);
        Assert.That(t2.IsInvulnerable, Is.True);
        Assert.That(t3.IsInvulnerable, Is.True);
        Assert.That(throne.IsInvulnerable, Is.True);
        Assert.That(world.Combat.Deal(null, t2, DamageType.True, 100).HealthLost, Is.EqualTo(0f), "protected Bulwarks take nothing");
        Assert.That(Find(world, TeamId.Team2, "moat", 2).IsInvulnerable, Is.True, "other lanes are unaffected");

        Kill(world, t1);
        rules.Tick(world);
        Assert.That(t2.IsInvulnerable, Is.False);
        Assert.That(t3.IsInvulnerable, Is.True);
        Assert.That(world.Navigation!.IsOpen(t1.Position), Is.True, "the fallen Bulwark's ground opens");

        Kill(world, t2);
        rules.Tick(world);
        Assert.That(throne.IsInvulnerable, Is.True, "one Bulwark still stands on the lane");
        Unit[] guards = Guards(world, TeamId.Team2);
        Assert.That(guards.Select(g => (g.IsInvulnerable, g.Health)), Is.EqualTo(new[] { (true, 2200f), (true, 2200f) }), "nor can its guards be hurt");
        Kill(world, t3);
        rules.Tick(world);
        Assert.That(guards.Select(g => g.IsInvulnerable), Is.EqualTo(new[] { false, false }), "a broken lane opens the way to the guards");
        Assert.That(throne.IsInvulnerable, Is.True, "both guard the Throne");
        Kill(world, guards[1]);
        rules.Tick(world);
        Assert.That(throne.IsInvulnerable, Is.True, "one still does");
        Assert.That(guards[0].IsInvulnerable, Is.False);
        Kill(world, guards[0]);
        rules.Tick(world);
        Assert.That(throne.IsInvulnerable, Is.False);
        Assert.That(Throne(world, TeamId.Team1).IsInvulnerable, Is.True);
        Assert.That(Guards(world, TeamId.Team1).All(g => g.IsInvulnerable), Is.True, "the other side's are its own");
    }

    [Test]
    public void On_a_map_without_guards_a_broken_lane_opens_the_Throne()
    {
        string json = string.Join("\n", File.ReadAllLines(ContentPath("maps/hollow_court.json")).Where(l => !l.Contains("\"tier\": 4", StringComparison.Ordinal)));
        MapDefinition map = MapLoader.Load(json);
        var world = new World(700, seed: 5) { Navigation = NavGrid.Build(map) };
        StructureSetup.SpawnAll(world, map, Catalogue());
        var rules = new StructureRulesSystem();
        var news = new global::HollowCrown.Sim.Bots.MatchNews();
        Unit throne = Throne(world, TeamId.Team2);
        Assert.That(Guards(world, TeamId.Team2), Is.Empty);
        for (int tier = 1; tier <= 3; tier++)
        {
            rules.Tick(world);
            news.Update(world);
            Assert.That((throne.IsInvulnerable, news.ThroneProtected(TeamId.Team2)), Is.EqualTo((true, true)), $"tier {tier} stands");
            Kill(world, Find(world, TeamId.Team2, "moat", tier));
        }
        rules.Tick(world);
        news.Update(world);
        Assert.That((throne.IsInvulnerable, news.ThroneProtected(TeamId.Team2)), Is.EqualTo((false, false)));
    }

    [Test]
    public void The_guards_stand_before_the_Throne_and_shoot_whoever_strikes_it()
    {
        World world = CourtWithStructures();
        foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
        {
            Unit throne = Throne(world, team);
            foreach (Unit g in Guards(world, team))
            {
                Assert.That(Math.Abs(g.Position.X - 80f), Is.LessThan(Math.Abs(throne.Position.X - 80f)), "between it and the enemy");
                float reach = g.Stats.Get(StatId.AttackRange) + g.Radius;
                Vec2 before = throne.Position + V(team == TeamId.Team1 ? 4f : -4f, 0f);
                Assert.That(Vec2.Distance(g.Position, before), Is.LessThan(reach), "both reach the ground before the Throne");
            }
        }
    }

    [Test]
    public void Brains_do_not_waste_attacks_on_protected_structures()
    {
        World world = CourtWithStructures();
        Unit tier2 = Find(world, TeamId.Team2, "kings_road", 2);
        Unit levy = world.Units.Spawn(TeamId.Team1, tier2.Position + V(-3f, 0), 0.45f);
        levy.Stats.SetBase(StatId.MaxHealth, 100);
        levy.RestoreFullHealth();
        levy.Brain.AssignLevy(Map().FindLane("kings_road")!, TeamId.Team1);
        var match = new Match(world, new ISimSystem[] { new LevySystem() });

        match.Step();

        Assert.That(levy.Order.Type, Is.EqualTo(OrderType.Move), "walks on instead of hitting an invulnerable Bulwark");
    }

    // ---------------- Bulwark targeting ----------------

    private sealed class Arena
    {
        public readonly World World = new World(64, seed: 2);
        public readonly Match Match;
        public readonly Unit Bulwark;

        public Arena()
        {
            Match = new Match(World, new ISimSystem[] { new CommandSystem(), new BulwarkSystem(), new MovementSystem(), new AttackSystem(), new ProjectileSystem(), new DeathSystem() });
            Bulwark = World.Units.Spawn(TeamId.Team1, V(0, 0), 1.2f);
            Bulwark.Role = UnitRole.Structure;
            Bulwark.Stats.SetBase(StatId.MaxHealth, 3000);
            Bulwark.Stats.SetBase(StatId.AttackDamage, 150);
            Bulwark.Stats.SetBase(StatId.AttackSpeed, 0.8f);
            Bulwark.Stats.SetBase(StatId.AttackRange, 8);
            Bulwark.AutoAttack.ProjectileSpeed = 25;
            Bulwark.RestoreFullHealth();
            Bulwark.Brain.AssignStructure(BrainKind.Bulwark, null, 1, 150, 4);
        }

        public Unit Add(TeamId team, Vec2 at, UnitRole role = UnitRole.Expendable, float health = 5000)
        {
            Unit u = World.Units.Spawn(team, at, 0.5f);
            u.Role = role;
            u.Stats.SetBase(StatId.MaxHealth, health);
            u.Stats.SetBase(StatId.MoveSpeed, 3);
            u.Stats.SetBase(StatId.AttackDamage, 10);
            u.Stats.SetBase(StatId.AttackSpeed, 1);
            u.Stats.SetBase(StatId.AttackRange, 1.5f);
            u.RestoreFullHealth();
            return u;
        }

        public UnitId Target => Bulwark.Order.Type == OrderType.Attack ? Bulwark.Order.Target : UnitId.None;
    }

    [Test]
    public void A_Bulwark_shoots_Levies_before_Claimants_and_ignores_structures_neutrals_and_the_out_of_range()
    {
        var a = new Arena();
        a.Add(TeamId.Team2, V(3, 0), UnitRole.Structure);
        a.Add(TeamId.Neutral, V(0, 3));
        a.Add(TeamId.Team2, V(0, -10)); // body 8.3 m from the Bulwark's body
        Unit claimant = a.Add(TeamId.Team2, V(-3, 0), UnitRole.Claimant);
        Unit levy = a.Add(TeamId.Team2, V(0, 7));

        a.Match.Step();
        Assert.That(a.Target, Is.EqualTo(levy.Id));

        a.World.Units.Despawn(levy.Id);
        a.Match.Step();
        Assert.That(a.Target, Is.EqualTo(claimant.Id), "at once when the target is gone");
    }

    [Test]
    public void A_Bulwark_turns_on_a_Claimant_who_attacks_an_ally_under_it()
    {
        var a = new Arena();
        Unit levy = a.Add(TeamId.Team2, V(0, 5));
        Unit ally = a.Add(TeamId.Team1, V(4, 0), UnitRole.Claimant);
        Unit diver = a.Add(TeamId.Team2, V(5.5f, 0), UnitRole.Claimant);
        a.Match.Step();
        Assert.That(a.Target, Is.EqualTo(levy.Id));

        a.World.Commands.Enqueue(Command.Attack(diver.Id, ally.Id));
        int switched = -1;
        for (int i = 1; i <= 45 && switched < 0; i++)
        {
            a.Match.Step();
            if (a.Target == diver.Id) switched = i;
        }
        Assert.That(switched, Is.InRange(1, 30 + BulwarkSystem.ScanTicks));
    }

    [Test]
    public void A_Bulwark_keeps_its_target_until_it_leaves_range()
    {
        var a = new Arena();
        Unit claimant = a.Add(TeamId.Team2, V(0, 6), UnitRole.Claimant);
        a.Match.Step();
        Assert.That(a.Target, Is.EqualTo(claimant.Id));

        a.Add(TeamId.Team2, V(0, -3)); // a Levy walks up: no switch
        for (int i = 0; i < 20; i++) a.Match.Step();
        Assert.That(a.Target, Is.EqualTo(claimant.Id));

        a.World.Commands.Enqueue(Command.Move(claimant.Id, V(0, 20)));
        for (int i = 0; i < 40; i++) a.Match.Step();
        Assert.That(a.Target, Is.Not.EqualTo(claimant.Id), "dropped once out of range");
    }

    [Test]
    public void Bulwark_damage_grows_each_minute()
    {
        var a = new Arena();
        while (a.World.Tick < 1800 * 3) a.Match.Step();
        a.Add(TeamId.Team2, V(0, 5));
        a.Match.Step();
        Assert.That(a.Bulwark.Stats.Get(StatId.AttackDamage), Is.EqualTo(150f + 4f * 3));
    }

    /// <summary>The owner (2026-12-24): they could hit harder, and harder still while one stays in their zone.</summary>
    [Test]
    public void A_Bulwark_hits_a_Claimant_harder_the_longer_he_stays_and_starts_over_when_he_has_left()
    {
        var a = new Arena();
        float Hits() => a.Bulwark.Stats.Get(StatId.AttackDamage) / 150f;
        Unit claimant = a.Add(TeamId.Team2, V(0, 5), UnitRole.Claimant, health: 50_000);
        a.Match.Step();
        Assert.That(Hits(), Is.EqualTo(BulwarkSystem.ClaimantDamage).Within(1e-4f), "at once");
        for (int i = 0; i < 60; i++) a.Match.Step();
        Assert.That(Hits(), Is.EqualTo(BulwarkSystem.ClaimantDamage + 2f * BulwarkSystem.HeatPerSecond).Within(0.04f), "two seconds on");
        for (int i = 0; i < 200; i++) a.Match.Step();
        Assert.That(Hits(), Is.EqualTo(BulwarkSystem.MostHeat).Within(1e-4f), "and no more than that");

        Vec2 stood = claimant.Position;
        claimant.Position = V(0, 30);
        for (int i = 0; i < 6; i++) a.Match.Step();
        claimant.Position = stood;
        for (int i = 0; i < 6; i++) a.Match.Step();
        Assert.That(a.Target, Is.EqualTo(claimant.Id));
        Assert.That(Hits(), Is.LessThan(BulwarkSystem.ClaimantDamage + 0.1f), "he was gone: from the beginning");

        claimant.Position = V(0, 30);
        for (int i = 0; i < 6; i++) a.Match.Step();
        a.Add(TeamId.Team2, V(0, 5), health: 50_000);
        for (int i = 0; i < 120; i++) a.Match.Step();
        Assert.That(Hits(), Is.EqualTo(1f).Within(1e-4f), "a Levy takes the same all along");
    }

    [Test]
    public void Levies_deal_their_structure_multiplier_to_structures_only()
    {
        var a = new Arena();
        Unit footman = a.Add(TeamId.Team2, V(2, 0));
        footman.StructureDamageMultiplier = 0.5f;
        Unit other = a.Add(TeamId.Team1, V(0, 5));

        float toStructure = a.World.Combat.Deal(footman, a.Bulwark, DamageType.True, 100).HealthLost;
        float toUnit = a.World.Combat.Deal(footman, other, DamageType.True, 100).HealthLost;

        Assert.That(toStructure, Is.EqualTo(50f));
        Assert.That(toUnit, Is.EqualTo(100f));
        Assert.That(Roster().Get("levy.mangonel").StructureDamage, Is.GreaterThan(1f), "siege Levies are the exception");
    }

    // ---------------- Acceptance: Levy-only lanes stay contained ----------------

    [Test]
    public void With_Bulwarks_Levy_only_lanes_stay_contained_for_15_minutes()
    {
        MapDefinition map = Map();
        World world = CourtWithStructures();
        var match = new Match(world, new ISimSystem[]
        {
            new CommandSystem(), new BulwarkSystem(), new LevySystem(), new MovementSystem(), new AttackSystem(), new ProjectileSystem(),
            new EconomySystem(), new DeathSystem(), new StructureRulesSystem(), new LevyWaveSystem(map, Roster()),
        });

        int maxGap = 0;
        long firstFall = -1;
        long allocated = 0;
        for (int minute = 1; minute <= 15; minute++)
        {
            while (world.Tick < minute * 1800L)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                match.Step();
                if (world.Tick > 2400) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                if (firstFall < 0)
                    foreach (Unit u in world.Units)
                        if (u.Role == UnitRole.Structure && u.IsDead) { firstFall = world.Tick; break; }
            }
            int red = 0, blue = 0;
            foreach (Unit u in world.Units)
                if (u.Brain.Kind == BrainKind.Levy) { if (u.Team == TeamId.Team1) red++; else blue++; }
            maxGap = Math.Max(maxGap, Math.Abs(red - blue));
        }

        int standing1 = 0, standing2 = 0;
        foreach (Unit u in world.Units)
            if (u.Role == UnitRole.Structure && !u.IsDead) { if (u.Team == TeamId.Team1) standing1++; else standing2++; }
        TestContext.Progress.WriteLine($"15:00: structures standing {standing1} v {standing2}; first fall at {firstFall / 30.0:F0} s; largest Levy gap {maxGap}");

        Assert.That(firstFall < 0 || firstFall >= 8 * 1800, Is.True, "no structure falls to Levies alone before 8:00");
        Assert.That(Throne(world, TeamId.Team1).IsDead || Throne(world, TeamId.Team2).IsDead, Is.False, "no Throne falls");
        Assert.That(Math.Min(standing1, standing2), Is.GreaterThanOrEqualTo(6), "each team keeps most of its structures");
        Assert.That(maxGap, Is.LessThanOrEqualTo(70), "Levy numbers swing but never run away (57 with the keep, 32 before it; 231 without Bulwarks)");
        Assert.That(allocated, Is.EqualTo(0));
    }
}
