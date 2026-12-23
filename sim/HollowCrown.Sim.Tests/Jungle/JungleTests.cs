using System;
using System.IO;
using HollowCrown.Net;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Jungle;

public class JungleTests
{
    private static string ContentPath(string relative)
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null);
        return Path.Combine(dir!.FullName, "content", relative);
    }

    private static MapDefinition Map() => MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
    private static MonsterCatalogue Catalogue() => MonsterCatalogue.Load(File.ReadAllText(ContentPath("monsters/camps.json")));
    private static Vec2 V(float x, float y) => new Vec2(x, y);
    private static long Ticks(float s) => SimInfo.SecondsToTicks(s);

    private World _world = null!;
    private Match _match = null!;

    [SetUp]
    public void SetUp()
    {
        MapDefinition map = Map();
        _world = new World(400, seed: 2) { Navigation = NavGrid.Build(map) };
        CampSystem.Setup(_world, map, Catalogue());
        _match = new Match(_world, new ISimSystem[]
        {
            new CommandSystem(), new MonsterSystem(), new MovementSystem(), new AttackSystem(), new ProjectileSystem(),
            new EconomySystem(), new DeathSystem(), new CampSystem(),
        });
    }

    private void RunTo(long tick)
    {
        while (_world.Tick < tick) _match.Step();
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private CampState Camp(string id) => _world.Camps.Find(c => c.Id == id)!;

    private Unit Member(CampState camp, int m)
    {
        Assert.That(_world.Units.TryGet(camp.Members[m], out Unit? u), Is.True, "member not alive");
        return u!;
    }

    private Unit Hero(Vec2 at, float damage = 40f)
    {
        Unit u = _world.Units.Spawn(TeamId.Team1, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 5000);
        u.Stats.SetBase(StatId.MoveSpeed, 6);
        u.Stats.SetBase(StatId.AttackDamage, damage);
        u.Stats.SetBase(StatId.AttackSpeed, 1);
        u.Stats.SetBase(StatId.AttackRange, 1.5f);
        u.RestoreFullHealth();
        u.RespawnPoint = at;
        return u;
    }

    // ---------------- Content ----------------

    [Test]
    public void Bad_camp_content_reports_every_error()
    {
        const string json = """
        { "schema": 1,
          "monsters": [ { "id": "m", "radius": 1, "health": -5, "damage": 1, "attackSpeed": 1, "attackRange": 1, "moveSpeed": 1, "teeth": 3 } ],
          "camps": [ { "id": "c", "members": [ { "monster": "ghost", "offset": [0, 0] }, { "monster": "m", "offset": [1] } ] }, { "id": "e", "members": [] } ] }
        """;
        string all = string.Join("\n", Assert.Throws<ContentException>(() => MonsterCatalogue.Load(json))!.Errors);

        Assert.That(all, Does.Contain("must be positive"));
        Assert.That(all, Does.Contain("teeth"));
        Assert.That(all, Does.Contain("unknown monster 'ghost'"));
        Assert.That(all, Does.Contain("offset must be [x, y]"));
        Assert.That(all, Does.Contain("at least one member"));
    }

    [Test]
    public void A_map_camp_of_an_unknown_kind_is_an_error()
    {
        MonsterCatalogue empty = MonsterCatalogue.Load("""{ "schema": 1, "monsters": [], "camps": [] }""");
        var world = new World(16, seed: 1);
        Assert.Throws<ContentException>(() => CampSystem.Setup(world, Map(), empty));
    }

    // ---------------- Spawning ----------------

    [Test]
    public void Camps_spawn_at_their_first_time_with_mirrored_layouts_on_the_east_half()
    {
        Assert.That(_world.Camps, Has.Count.EqualTo(8 + 2), "eight camps and two Gaoler pits");
        RunTo(Ticks(90) - 1);
        Assert.That(_world.Units.Count, Is.EqualTo(0));

        _match.Step();
        Assert.That(_world.Units.Count, Is.EqualTo(2 * (3 + 1 + 4 + 1)), "every camp, all members");

        MapDefinition map = Map();
        CampState west = Camp("west_wolves"), east = Camp("east_wolves");
        for (int m = 0; m < 3; m++)
        {
            Vec2 mirrored = map.Mirror(Member(west, m).Position);
            Assert.That(Vec2.Distance(Member(east, m).Position, mirrored), Is.LessThan(1e-3f), "the east camp is the west one's mirror image");
            Assert.That(Member(west, m).Team, Is.EqualTo(TeamId.Neutral));
        }
    }

    [Test]
    public void A_cleared_camp_respawns_after_its_respawn_time_and_a_damaged_one_does_not()
    {
        RunTo(Ticks(90));
        CampState golem = Camp("west_golems"), wolves = Camp("west_wolves");
        _world.Combat.Deal(null, Member(golem, 0), DamageType.True, 1e6f);
        _world.Combat.Deal(null, Member(wolves, 0), DamageType.True, 1e6f); // one wolf of three
        _match.Step();
        long cleared = _world.Tick;

        Assert.That(CampSystem.AnyAlive(_world, golem), Is.False);
        Assert.That(golem.NextSpawnTick, Is.EqualTo(cleared + Ticks(150)));
        Assert.That(wolves.NextSpawnTick, Is.EqualTo(0), "two wolves still stand");

        RunTo(cleared + Ticks(150) - 1);
        Assert.That(CampSystem.AnyAlive(_world, golem), Is.False);
        _match.Step();
        Assert.That(CampSystem.AnyAlive(_world, golem), Is.True);
    }

    [Test]
    public void Monsters_grow_with_match_time()
    {
        RunTo(Ticks(90));
        CampState golem = Camp("west_golems");
        _world.Combat.Deal(null, Member(golem, 0), DamageType.True, 1e6f);
        RunTo(Ticks(90) + Ticks(151));

        Assert.That(Member(golem, 0).Stats.Get(StatId.MaxHealth), Is.EqualTo(1425f + 41f * 4), "respawned at 4:01");
    }

    // ---------------- Behaviour ----------------

    [Test]
    public void A_camp_is_peaceful_until_hurt_then_every_member_fights_the_attacker()
    {
        RunTo(Ticks(90));
        CampState wolves = Camp("west_wolves");
        Unit hero = Hero(wolves.Position + V(-2.5f, 0));
        Run(30);
        for (int m = 0; m < 3; m++) Assert.That(Member(wolves, m).Order.Type, Is.EqualTo(OrderType.None), "standing next to a camp is fine");

        _world.Commands.Enqueue(Command.Attack(hero.Id, Member(wolves, 1).Id));
        Run(45);

        for (int m = 0; m < 3; m++)
        {
            Assert.That(Member(wolves, m).Order.Type, Is.EqualTo(OrderType.Attack), $"wolf {m}");
            Assert.That(Member(wolves, m).Order.Target, Is.EqualTo(hero.Id));
        }
        Assert.That(hero.Health, Is.LessThan(5000f), "and they bite");
    }

    [Test]
    public void Pulling_a_camp_too_far_resets_it_home_at_full_health_and_calm()
    {
        RunTo(Ticks(90));
        CampState golemCamp = Camp("west_golems");
        Unit golem = Member(golemCamp, 0);
        Unit hero = Hero(golemCamp.Position + V(-2.5f, 0), damage: 200f);
        _world.Commands.Enqueue(Command.Attack(hero.Id, golem.Id));
        Run(60);
        Assert.That(golem.Health, Is.LessThan(golem.Stats.Get(StatId.MaxHealth)));
        Assert.That(golem.Brain.Mode, Is.EqualTo(BrainMode.Fighting));

        _world.Commands.Enqueue(Command.Move(hero.Id, golemCamp.Position + V(-25f, 0)));
        bool sawReturning = false, hitWhileReturning = false;
        for (int i = 0; i < 300 && golem.Brain.Mode != BrainMode.Idle; i++)
        {
            _match.Step();
            if (golem.Brain.Mode == BrainMode.Returning)
            {
                sawReturning = true;
                hitWhileReturning |= _world.Combat.Deal(hero, golem, DamageType.True, 10).HealthLost > 0f;
            }
        }

        Assert.That(sawReturning, Is.True);
        Assert.That(hitWhileReturning, Is.False, "no damage on the way home");
        Assert.That(golem.Brain.Mode, Is.EqualTo(BrainMode.Idle));
        Assert.That(Vec2.Distance(golem.Position, golemCamp.Position), Is.LessThanOrEqualTo(MonsterSystem.HomeReach));
        Assert.That(golem.Health, Is.EqualTo(golem.Stats.Get(StatId.MaxHealth)), "healed in full");
        Run(30);
        Assert.That(golem.Order.Type, Is.EqualTo(OrderType.None), "the old attack is forgotten");
    }

    [Test]
    public void A_target_walking_out_of_the_leash_hands_the_monster_to_whoever_else_is_hitting_it()
    {
        // Found by bots at the Gaoler: the one it was hitting walked off to heal, and the whole group lost the fight
        // to a reset while four of them still stood in the pit hitting it.
        RunTo(Ticks(90));
        CampState boarCamp = Camp("west_boars");
        Unit boar = Member(boarCamp, 0);
        Unit first = Hero(boarCamp.Position + V(-2f, 0));
        Unit second = Hero(boarCamp.Position + V(2f, 0));
        _world.Commands.Enqueue(Command.Attack(first.Id, boar.Id));
        Run(40);
        _world.Commands.Enqueue(Command.Attack(second.Id, boar.Id));
        Run(40);
        Assert.That(boar.Order.Target, Is.EqualTo(first.Id));

        _world.Commands.Enqueue(Command.Move(first.Id, boarCamp.Position + V(-30f, 0)));
        for (int i = 0; i < 120; i++)
        {
            _match.Step();
            Assert.That(boar.Brain.Mode, Is.EqualTo(BrainMode.Fighting), $"tick {i}: no reset while someone in reach hits it");
        }
        Assert.That(boar.Order.Target, Is.EqualTo(second.Id));
        Assert.That(boar.Health, Is.LessThan(boar.Stats.Get(StatId.MaxHealth)));

        _world.Commands.Enqueue(Command.Move(second.Id, boarCamp.Position + V(30f, 0)));
        Run(150);
        Assert.That(boar.Brain.Mode, Is.Not.EqualTo(BrainMode.Fighting), "both gone: it resets");
    }

    [Test]
    public void A_monster_never_follows_past_its_own_leash_and_never_turns_on_someone_out_of_reach()
    {
        RunTo(Ticks(90));
        CampState boarCamp = Camp("west_boars");
        Unit boar = Member(boarCamp, 0);
        Vec2 home = boar.Brain.Home;
        Unit near = Hero(home + V(-2f, 0));
        _world.Commands.Enqueue(Command.Attack(near.Id, boar.Id));
        Run(40);
        // Within the target's reach (12 m) but past the monster's own (8 m): it gives up rather than follow.
        _world.Commands.Enqueue(Command.Move(near.Id, home + V(-11f, 0)));
        Run(150);
        Assert.That(Vec2.Distance(boar.Position, home), Is.LessThanOrEqualTo(MonsterSystem.LeashRange + 0.5f));
        Assert.That(boar.Brain.Mode, Is.Not.EqualTo(BrainMode.Fighting));

        RunTo(_world.Tick + Ticks(5));
        Unit far = Hero(home + V(14f, 0)); // hits from out of reach
        far.Stats.SetBase(StatId.AttackRange, 40f); // never needs to step closer
        near.Position = home + V(-2f, 0);
        _world.Commands.Enqueue(Command.Attack(near.Id, boar.Id));
        Run(40);
        _world.Commands.Enqueue(Command.Attack(far.Id, boar.Id));
        _world.Commands.Enqueue(Command.Move(near.Id, home + V(-30f, 0)));
        for (int i = 0; i < 120; i++)
        {
            _match.Step();
            Assert.That(boar.Position.X, Is.LessThan(home.X + 2f), $"tick {i}: it does not go after the one out of reach (it would follow it 8 m)");
        }
        Assert.That(Vec2.Distance(far.Position, home), Is.GreaterThan(MonsterSystem.LeashRange + 4f), "it stayed out of reach");
        Assert.That(boar.Brain.Mode, Is.Not.EqualTo(BrainMode.Fighting));
    }

    [Test]
    public void A_monster_sticks_to_its_target_then_turns_on_the_next_attacker_or_goes_home()
    {
        RunTo(Ticks(90));
        CampState boarCamp = Camp("west_boars");
        Unit boar = Member(boarCamp, 0);
        Unit first = Hero(boarCamp.Position + V(-2f, 0));
        Unit second = Hero(boarCamp.Position + V(2f, 0));
        second.Role = UnitRole.Expendable; // removed at once when it dies
        _world.Commands.Enqueue(Command.Attack(first.Id, boar.Id));
        Run(40);
        _world.Commands.Enqueue(Command.Attack(second.Id, boar.Id));
        Run(40);
        Assert.That(boar.Order.Target, Is.EqualTo(first.Id), "keeps the first attacker while it is valid");

        _world.Combat.Deal(null, first, DamageType.True, 1e6f);
        Run(2);
        Assert.That(boar.Order.Target, Is.EqualTo(second.Id), "then the other one still hitting it");

        _world.Commands.Enqueue(Command.Stop(second.Id));
        _world.Combat.Deal(null, second, DamageType.True, 1e6f);
        Run(90);
        Assert.That(boar.Brain.Mode, Is.Not.EqualTo(BrainMode.Fighting), "nobody left: it goes home");
    }

    [Test]
    public void Killing_a_monster_pays_the_Claimant_gold_and_experience()
    {
        RunTo(Ticks(90));
        CampState golemCamp = Camp("west_golems");
        Unit hero = Hero(golemCamp.Position + V(-2.5f, 0), damage: 400f);
        _world.Commands.Enqueue(Command.Attack(hero.Id, Member(golemCamp, 0).Id));

        for (int i = 0; i < 600 && CampSystem.AnyAlive(_world, golemCamp); i++) _match.Step();
        _match.Step();

        Assert.That(CampSystem.AnyAlive(_world, golemCamp), Is.False);
        Assert.That(hero.Gold, Is.EqualTo(95));
        Assert.That(hero.Experience, Is.EqualTo(170f));
    }

    [Test]
    public void Jungle_fights_are_deterministic_and_allocation_free()
    {
        long least = long.MaxValue; // the runtime itself may allocate during one of the two, as it compiles; a fight of ours would in both
        ulong Run()
        {
            SetUp();
            RunTo(Ticks(90));
            CampState wolves = Camp("west_wolves");
            Unit hero = Hero(wolves.Position + V(-2.5f, 0));
            _world.Commands.Enqueue(Command.Attack(hero.Id, Member(wolves, 0).Id));
            long allocated = 0;
            for (int i = 0; i < 600; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                _match.Step();
                if (i > 30) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            least = System.Math.Min(least, allocated);
            return new StateHasher().Hash(_world);
        }

        ulong first = Run();
        ulong second = Run();
        Assert.That(second, Is.EqualTo(first));
        Assert.That(least, Is.EqualTo(0));
    }

    // ---------------- The Gaoler ----------------

    private CampState Pit(int i) => Camp($"gaoler.{i}");

    private Unit Levy(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.4f);
        u.Role = UnitRole.Expendable;
        u.Stats.SetBase(StatId.MaxHealth, 500);
        u.RestoreFullHealth();
        u.Brain.AssignLevy(new Lane("l", new[] { at, at + V(1, 0) }), team);
        return u;
    }

    private Unit Structure(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 1.2f);
        u.Role = UnitRole.Structure;
        u.Stats.SetBase(StatId.MaxHealth, 100000);
        u.RestoreFullHealth();
        return u;
    }

    [Test]
    public void Gaoler_content_errors_are_reported()
    {
        const string json = """
        { "schema": 1,
          "monsters": [ { "id": "m", "radius": 1, "health": 5, "damage": 1, "attackSpeed": 1, "attackRange": 1, "moveSpeed": 1, "siegeSeconds": -1 } ],
          "camps": [ { "id": "c", "members": [ { "monster": "m", "offset": [0, 0] } ] } ],
          "gaoler": { "camp": "nowhere", "firstSpawn": 480, "respawn": 0 } }
        """;
        string all = string.Join("\n", Assert.Throws<ContentException>(() => MonsterCatalogue.Load(json))!.Errors);

        Assert.That(all, Does.Contain("siegeSeconds must not be negative"));
        Assert.That(all, Does.Contain("unknown camp 'nowhere'"));
        Assert.That(all, Does.Contain("respawn must be positive"));
    }

    [Test]
    public void The_Gaoler_spawns_in_both_pits_at_eight_minutes_and_returns_five_minutes_after_dying()
    {
        MapDefinition map = Map();
        RunTo(Ticks(480) - 1);
        Assert.That(CampSystem.AnyAlive(_world, Pit(0)) || CampSystem.AnyAlive(_world, Pit(1)), Is.False);
        _match.Step();

        int pits = 0;
        for (int i = 0; i < map.Objectives.Count; i++)
        {
            if (map.Objectives[i].Kind != ObjectiveKind.Gaoler) continue;
            Unit gaoler = Member(Pit(pits++), 0);
            Assert.That(gaoler.Position, Is.EqualTo(map.Objectives[i].Position));
            Assert.That(gaoler.Team, Is.EqualTo(TeamId.Neutral));
            Assert.That(gaoler.Stats.Get(StatId.MaxHealth), Is.EqualTo(5500f + 140f * 8));
            Assert.That(_world.Navigation!.IsOpen(gaoler.Position), Is.True, "the pit is walkable");
        }
        Assert.That(pits, Is.EqualTo(2));

        _world.Combat.Deal(null, Member(Pit(0), 0), DamageType.True, 1e6f);
        _match.Step();
        long died = _world.Tick;
        RunTo(died + Ticks(300) - 1);
        Assert.That(CampSystem.AnyAlive(_world, Pit(0)), Is.False);
        Assert.That(CampSystem.AnyAlive(_world, Pit(1)), Is.True, "the other pit is untouched");
        _match.Step();
        Assert.That(CampSystem.AnyAlive(_world, Pit(0)), Is.True);
    }

    [Test]
    public void Killing_the_Gaoler_gives_the_killers_team_three_minutes_of_siege()
    {
        RunTo(Ticks(480));
        Unit gaoler = Member(Pit(0), 0);
        Unit hero = Hero(gaoler.Position + V(-3f, 0));
        Assert.That(_world.IsSieging(TeamId.Team1) || _world.IsSieging(TeamId.Team2), Is.False);

        _world.Combat.Deal(hero, gaoler, DamageType.True, 1e6f);
        _match.Step();
        long killed = _world.Tick;

        Assert.That(_world.SiegeUntilTick(TeamId.Team1), Is.EqualTo(killed + Ticks(180)));
        Assert.That(_world.IsSieging(TeamId.Team1), Is.True);
        Assert.That(_world.IsSieging(TeamId.Team2), Is.False);
        Assert.That(hero.Gold, Is.EqualTo(300));
        PublicNews told = Net.SnapshotNewsTests.Told(_world, TeamId.Team2); // public news: the enemy is told too
        Assert.That((told.SiegeUntilTick(TeamId.Team1), told.SiegeUntilTick(TeamId.Team2)), Is.EqualTo((killed + Ticks(180), 0L)));
        Assert.That((told.Pit(0).Up, told.Pit(0).Gaoler, told.Pit(1).Up, told.Pit(1).Gaoler), Is.EqualTo((false, UnitId.None, true, Member(Pit(1), 0).Id)));

        _world.Combat.Deal(null, Member(Pit(1), 0), DamageType.True, 1e6f); // no killer: no siege for anyone
        _match.Step();
        Assert.That(_world.SiegeUntilTick(TeamId.Team2), Is.EqualTo(0));
        Assert.That(_world.SiegeUntilTick(TeamId.Team1), Is.EqualTo(killed + Ticks(180)), "and Team1's is not changed");

        RunTo(killed + Ticks(180));
        Assert.That(_world.IsSieging(TeamId.Team1), Is.True, "lasts through its last tick");
        _match.Step();
        Assert.That(_world.IsSieging(TeamId.Team1), Is.False);
    }

    [Test]
    public void A_besieging_teams_Levies_deal_double_damage_to_structures_and_nothing_else_changes()
    {
        RunTo(Ticks(480));
        Unit ownLevy = Levy(TeamId.Team1, V(20, 20));
        Unit enemyLevy = Levy(TeamId.Team2, V(22, 20));
        Unit hero = Hero(V(20, 22));
        Unit enemyTower = Structure(TeamId.Team2, V(24, 24));
        Unit ownTower = Structure(TeamId.Team1, V(18, 24));

        float Hit(Unit source, Unit target) => _world.Combat.Deal(source, target, DamageType.True, 100f).HealthLost;

        Assert.That(Hit(ownLevy, enemyTower), Is.EqualTo(100f).Within(1e-3f), "before the Gaoler falls");
        _world.Combat.Deal(hero, Member(Pit(0), 0), DamageType.True, 1e6f);
        _match.Step();

        Assert.That(Hit(ownLevy, enemyTower), Is.EqualTo(100f * CombatService.SiegeStructureMultiplier).Within(1e-3f));
        Assert.That(Hit(hero, enemyTower), Is.EqualTo(100f).Within(1e-3f), "Claimants get no battering ram");
        Assert.That(Hit(ownLevy, enemyLevy), Is.EqualTo(100f).Within(1e-3f), "only structures");
        Assert.That(Hit(enemyLevy, ownTower), Is.EqualTo(100f).Within(1e-3f), "the other team is not besieging");

        RunTo(_world.SiegeUntilTick(TeamId.Team1) + 1);
        Assert.That(Hit(ownLevy, enemyTower), Is.EqualTo(100f).Within(1e-3f), "over after three minutes");
    }
}
