using System;
using System.IO;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using HollowCrown.Net;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Objectives;

public class CrownTests
{
    private static string ContentPath(string relative)
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null);
        return Path.Combine(dir!.FullName, "content", relative);
    }

    private static MapDefinition Map() => MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
    private static CrownRules ContentRules() => CrownRules.Load(File.ReadAllText(ContentPath("objectives/crown.json")));

    /// <summary>The content numbers, but the crown appears after one second so tests stay quick.</summary>
    private static CrownRules QuickRules() => CrownRules.Load("""
        { "schema": 1, "spawnSeconds": 1, "channelSeconds": 3, "claimRange": 2.5, "carrierMoveSpeed": -0.1,
          "auraClaimantPower": 0.1, "auraLevyMoveSpeed": 0.15 }
        """);

    private static Vec2 V(float x, float y) => new Vec2(x, y);
    private static long Ticks(float s) => SimInfo.SecondsToTicks(s);

    private World _world = null!;
    private Match _match = null!;
    private CrownState Crown => _world.Crown!;

    [SetUp]
    public void SetUp() => Build(QuickRules());

    private void Build(CrownRules rules)
    {
        MapDefinition map = Map();
        _world = new World(64, seed: 3) { Navigation = NavGrid.Build(map), Vision = VisionGrid.Build(map) };
        CrownSystem.Setup(_world, map, rules);
        _match = new Match(_world, new ISimSystem[]
        {
            new CommandSystem(), new MovementSystem(), new AttackSystem(), new EconomySystem(), new CrownSystem(),
            new VisionSystem(), new DeathSystem(),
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

    private Unit Claimant(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, 5);
        u.Stats.SetBase(StatId.AttackDamage, 10);
        u.Stats.SetBase(StatId.AttackSpeed, 1);
        u.Stats.SetBase(StatId.AttackRange, 1.5f);
        u.SightRange = 10f;
        u.RestoreFullHealth();
        u.RespawnPoint = at;
        return u;
    }

    /// <summary>Claims from where the unit stands and steps until the channel would be done (or not).</summary>
    private void ClaimFromHere(Unit u)
    {
        _world.Commands.Enqueue(Command.Claim(u.Id));
        _match.Step();
    }

    // ---------------- Content and setup ----------------

    [Test]
    public void Bad_crown_content_reports_every_error()
    {
        string all = string.Join("\n", Assert.Throws<ContentException>(() => CrownRules.Load("""
            { "schema": 1, "spawnSeconds": -1, "channelSeconds": 0, "claimRange": 2, "carrierMoveSpeed": 0.5, "auraLevyMoveSpeed": -1, "glitter": 1 }
            """))!.Errors);
        Assert.That(all, Does.Contain("spawnSeconds must not be negative"));
        Assert.That(all, Does.Contain("must be positive"));
        Assert.That(all, Does.Contain("carrierMoveSpeed"));
        Assert.That(all, Does.Contain("aura values must not be negative"));
        Assert.That(all, Does.Contain("glitter"));
    }

    [Test]
    public void The_crown_appears_on_the_dais_at_twenty_minutes_and_not_before()
    {
        Build(ContentRules());
        MapDefinition map = Map();
        Unit hero = Claimant(TeamId.Team1, Crown.Dais + V(-1, 0));

        RunTo(Ticks(1200) - 1);
        Assert.That(Crown.Status, Is.EqualTo(CrownStatus.Absent));
        _world.Commands.Enqueue(Command.Claim(hero.Id));
        _match.Step();
        Assert.That(hero.Order.Type, Is.EqualTo(OrderType.None), "nothing to claim yet: the command is refused");

        Assert.That(Crown.Status, Is.EqualTo(CrownStatus.OnGround), "appears on the tick of its spawn time");
        Assert.That(Crown.Position, Is.EqualTo(map.Objectives[0].Kind == ObjectiveKind.Crown ? map.Objectives[0].Position : Crown.Dais));
        Assert.That(_world.Navigation!.IsOpen(Crown.Dais), Is.True, "the dais is walkable");
    }

    [Test]
    public void Only_Claimants_may_claim_and_a_map_without_a_crown_is_an_error()
    {
        RunTo(Ticks(1));
        Unit levy = Claimant(TeamId.Team1, Crown.Dais);
        levy.Role = UnitRole.Expendable;
        ClaimFromHere(levy);
        Assert.That(levy.Order.Type, Is.EqualTo(OrderType.None));

        MapDefinition small = MapLoader.Load("""
            {
              "schema": 1, "id": "no_crown", "size": [40, 20], "symmetry": "Point",
              "boundary": [[0, 0], [40, 0], [40, 20], [0, 20]], "walls": [], "brush": [],
              "lanes": [ { "id": "mid", "waypoints": [[3, 10], [37, 10]] } ],
              "spawns": [ { "team": "Team1", "position": [1, 10], "radius": 1 }, { "team": "Team2", "position": [39, 10], "radius": 1 } ],
              "structures": [ { "kind": "Throne", "team": "Team1", "position": [2, 10] }, { "kind": "Throne", "team": "Team2", "position": [38, 10] } ],
              "camps": [], "objectives": []
            }
            """);
        Assert.Throws<ContentException>(() => CrownSystem.Setup(new World(4, seed: 1), small, QuickRules()));
    }

    // ---------------- Claiming ----------------

    [Test]
    public void A_Claimant_walks_to_the_crown_channels_three_seconds_and_becomes_Crowned()
    {
        RunTo(Ticks(1));
        Unit hero = Claimant(TeamId.Team1, Crown.Dais + V(-10, 0));
        _world.Commands.Enqueue(Command.Claim(hero.Id));

        long arrived = 0;
        for (int i = 0; i < 300 && Crown.Status != CrownStatus.Carried; i++)
        {
            _match.Step();
            if (arrived == 0 && hero.ClaimStartTick != 0) arrived = hero.ClaimStartTick;
        }

        Assert.That(arrived, Is.GreaterThan(0), "it got there");
        Assert.That(Vec2.Distance(hero.Position, Crown.Dais), Is.LessThanOrEqualTo(Crown.Rules.ClaimRange));
        Assert.That(_world.Tick - arrived + 1, Is.EqualTo(Crown.ChannelTicks), "exactly three seconds of channel");
        Assert.That(Crown.Status, Is.EqualTo(CrownStatus.Carried));
        Assert.That(Crown.Carrier, Is.EqualTo(hero.Id));
        Assert.That(Crown.Holder, Is.EqualTo(TeamId.Team1));
        Assert.That(hero.Order.Type, Is.EqualTo(OrderType.None));
        Assert.That(hero.Stats.Get(StatId.MoveSpeed), Is.EqualTo(4.5f).Within(1e-4f), "10% slower");

        // Public news: both teams are told who holds it and when it appeared, through the wire.
        PublicNews told = Net.SnapshotNewsTests.Told(_world, TeamId.Team2);
        Assert.That((told.HasCrown, told.CrownSpawnTick, told.CrownHolder), Is.EqualTo((true, Crown.SpawnTick, TeamId.Team1)));
    }

    [Test]
    public void A_blow_on_another_body_breaks_the_channel()
    {
        RunTo(Ticks(1));
        Unit odo = global::HollowCrown.Sim.Claimants.ClaimantSetup.Spawn(_world, Claimants.ClaimantCatalogueTests.Roster().Get("claimant.odo"), TeamId.Team1, Crown.Dais + V(-1, 0));
        ClaimFromHere(odo);
        Run(45);
        Assert.That(odo.Order.Type, Is.EqualTo(OrderType.Claim));
        _world.Combat.Deal(Claimant(TeamId.Team2, Crown.Dais + V(8, 8)), odo.BodyAt(1)!, DamageType.Physical, 5f);
        _match.Step();
        Assert.That(odo.Order.Type, Is.EqualTo(OrderType.None));
    }

    [Test]
    public void Damage_a_stun_or_a_new_order_breaks_the_channel()
    {
        RunTo(Ticks(1));
        Unit hero = Claimant(TeamId.Team1, Crown.Dais + V(-1, 0));
        Unit enemy = Claimant(TeamId.Team2, Crown.Dais + V(8, 8));

        ClaimFromHere(hero);
        Run(45);
        _world.Combat.Deal(enemy, hero, DamageType.Physical, 5f);
        _match.Step();
        Assert.That(hero.Order.Type, Is.EqualTo(OrderType.None), "hurt: interrupted");
        Run(120);
        Assert.That(Crown.Status, Is.EqualTo(CrownStatus.OnGround));

        ClaimFromHere(hero);
        Run(45);
        hero.ApplyStatus(StatusKind.Stun, _world.NewModifierSource(), enemy.Id, _world.Tick, 10, 0f, DamageType.True, 0);
        _match.Step();
        Assert.That(hero.Order.Type, Is.EqualTo(OrderType.None), "stunned: interrupted");

        Run(15);
        ClaimFromHere(hero);
        Run(45);
        _world.Commands.Enqueue(Command.Move(hero.Id, hero.Position + V(-3, 0)));
        Run(120);
        Assert.That(hero.ClaimStartTick, Is.EqualTo(0));
        Assert.That(Crown.Status, Is.EqualTo(CrownStatus.OnGround), "walked away: no crown");

        ClaimFromHere(hero);
        Run((int)Crown.ChannelTicks + 30);
        Assert.That(Crown.Carrier, Is.EqualTo(hero.Id), "and an unbroken channel still works");
    }

    [Test]
    public void The_Crowned_one_is_seen_by_the_enemy_through_fog_and_drops_the_crown_where_they_fall()
    {
        RunTo(Ticks(1));
        Unit hero = Claimant(TeamId.Team1, Crown.Dais + V(-1, 0));
        Unit enemy = Claimant(TeamId.Team2, Crown.Dais + V(40, 0)); // far out of sight
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team2, hero), Is.False, "plain Claimants hide in the fog");

        ClaimFromHere(hero);
        Run((int)Crown.ChannelTicks + VisionSystem.UpdateTicks);
        Assert.That(Crown.Carrier, Is.EqualTo(hero.Id));
        Assert.That(_world.CanSee(TeamId.Team2, hero), Is.True, "the Crowned one never hides");

        _world.Commands.Enqueue(Command.Move(hero.Id, hero.Position + V(-6, 3)));
        Run(60);
        Vec2 fell = hero.Position;
        _world.Combat.Deal(enemy, hero, DamageType.True, 1e6f);
        _match.Step();

        Assert.That(Crown.Status, Is.EqualTo(CrownStatus.OnGround));
        Assert.That(Crown.Position, Is.EqualTo(fell));
        Assert.That(Crown.Holder, Is.EqualTo(TeamId.Neutral));
        Assert.That(hero.Stats.Get(StatId.MoveSpeed), Is.EqualTo(5f), "the crown's slow goes with it");

        _world.Commands.Enqueue(Command.Claim(enemy.Id));
        for (int i = 0; i < 600 && Crown.Status != CrownStatus.Carried; i++) _match.Step();
        Assert.That(Crown.Carrier, Is.EqualTo(enemy.Id), "anyone can pick it up");
        Assert.That(Crown.Holder, Is.EqualTo(TeamId.Team2));
    }

    [Test]
    public void Crown_fights_are_deterministic_and_allocation_free()
    {
        (ulong, long) Play()
        {
            SetUp();
            RunTo(Ticks(1));
            Unit a = Claimant(TeamId.Team1, Crown.Dais + V(-8, 0));
            Unit b = Claimant(TeamId.Team2, Crown.Dais + V(8, 0));
            _world.Commands.Enqueue(Command.Claim(a.Id));
            _world.Commands.Enqueue(Command.Claim(b.Id));
            long allocated = 0;
            for (int i = 0; i < 400; i++)
            {
                if (i == 200 && Crown.Status == CrownStatus.Carried)
                    _world.Commands.Enqueue(Command.Attack(Crown.Carrier == a.Id ? b.Id : a.Id, Crown.Carrier));
                long before = GC.GetAllocatedBytesForCurrentThread();
                _match.Step();
                if (i > 30) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            return (new StateHasher().Hash(_world), allocated);
        }

        // Three plays: the same state each time, and none allocating in at least one (see Allocations.Fewest: an
        // allocation of ours happens every play, a one-off of the runtime's does not).
        (ulong first, long a1) = Play();
        (ulong second, long a2) = Play();
        (ulong third, long a3) = Play();
        Assert.That((second, third), Is.EqualTo((first, first)));
        Assert.That(Math.Min(a1, Math.Min(a2, a3)), Is.EqualTo(0));
    }

    // ---------------- The aura ----------------

    private Unit Levy(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.4f);
        u.Role = UnitRole.Expendable;
        u.Stats.SetBase(StatId.MaxHealth, 500);
        u.Stats.SetBase(StatId.MoveSpeed, 4);
        u.RestoreFullHealth();
        u.Brain.AssignLevy(new Lane("l", new[] { at, at + V(1, 0) }), team);
        return u;
    }

    [Test]
    public void The_Crowned_team_hits_harder_and_its_Levies_walk_faster_while_the_crown_is_worn()
    {
        RunTo(Ticks(1));
        Unit wearer = Claimant(TeamId.Team1, Crown.Dais + V(-1, 0));
        Unit ally = Claimant(TeamId.Team1, V(20, 55));
        ally.Stats.SetBase(StatId.AbilityPower, 20);
        Unit levy = Levy(TeamId.Team1, V(30, 20));
        Unit monsterLike = Claimant(TeamId.Team1, V(25, 55));
        monsterLike.Role = UnitRole.Expendable; // neither Claimant nor Levy
        Unit enemy = Claimant(TeamId.Team2, V(140, 55));
        Unit enemyLevy = Levy(TeamId.Team2, V(130, 90));

        ClaimFromHere(wearer);
        Run((int)Crown.ChannelTicks);
        Assert.That(Crown.Carrier, Is.EqualTo(wearer.Id));

        Assert.That(wearer.Stats.Get(StatId.AttackDamage), Is.EqualTo(11f).Within(1e-4f), "the wearer too");
        Assert.That(ally.Stats.Get(StatId.AttackDamage), Is.EqualTo(11f).Within(1e-4f), "map wide");
        Assert.That(ally.Stats.Get(StatId.AbilityPower), Is.EqualTo(22f).Within(1e-4f));
        Assert.That(levy.Stats.Get(StatId.MoveSpeed), Is.EqualTo(4.6f).Within(1e-4f));
        Assert.That(monsterLike.Stats.Get(StatId.AttackDamage), Is.EqualTo(10f));
        Assert.That(enemy.Stats.Get(StatId.AttackDamage), Is.EqualTo(10f), "not the enemy");
        Assert.That(enemyLevy.Stats.Get(StatId.MoveSpeed), Is.EqualTo(4f));

        _world.Combat.Deal(enemy, ally, DamageType.True, 1e6f);
        Run(2);
        Assert.That(ally.Stats.Get(StatId.AttackDamage), Is.EqualTo(10f), "the dead lose it");
        RunTo(ally.RespawnAtTick + 2);
        Assert.That(ally.IsDead, Is.False);
        Assert.That(ally.Stats.Get(StatId.AttackDamage), Is.EqualTo(11f).Within(1e-4f), "back once, not twice");

        _world.Combat.Deal(enemy, wearer, DamageType.True, 1e6f);
        _match.Step();
        Assert.That(ally.Stats.Get(StatId.AttackDamage), Is.EqualTo(10f), "the crown falls: the aura ends");
        Assert.That(levy.Stats.Get(StatId.MoveSpeed), Is.EqualTo(4f));
        Assert.That(wearer.Stats.Get(StatId.MoveSpeed), Is.EqualTo(5f));
    }
}
