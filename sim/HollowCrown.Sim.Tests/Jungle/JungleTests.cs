using System;
using System.IO;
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
        Assert.That(_world.Camps, Has.Count.EqualTo(8));
        RunTo(Ticks(90) - 1);
        Assert.That(_world.Units.Count, Is.EqualTo(0));

        _match.Step();
        Assert.That(_world.Units.Count, Is.EqualTo(2 * (3 + 1 + 4 + 1)), "every camp, all members");

        MapDefinition map = Map();
        CampState west = Camp("west_wolves"), east = Camp("east_wolves");
        for (int m = 0; m < 3; m++)
        {
            Vec2 mirrored = map.Mirror(Member(west, m).Position);
            Assert.That(Vec2.Distance(Member(east, m).Position, mirrored), Is.LessThan(1e-3f), "point-symmetric jungle");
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

        Assert.That(Member(golem, 0).Stats.Get(StatId.MaxHealth), Is.EqualTo(1900f + 55f * 4), "respawned at 4:01");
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
            Assert.That(allocated, Is.EqualTo(0));
            return new StateHasher().Hash(_world);
        }

        ulong first = Run();
        ulong second = Run();
        Assert.That(second, Is.EqualTo(first));
    }
}
