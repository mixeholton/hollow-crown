using System;
using System.Diagnostics;
using System.IO;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Vision;

public class VisionTests
{
    /// <summary>40 × 20: walls at x 10–14, y 12–16 and x 26–30, y 4–8; brush at x 16–18, y 2–4 and x 22–24, y 16–18.</summary>
    internal const string Small = """
    {
      "schema": 1, "id": "test_small", "size": [40, 20], "symmetry": "Point",
      "boundary": [[0, 0], [40, 0], [40, 20], [0, 20]],
      "walls": [ [[10, 12], [14, 12], [14, 16], [10, 16]], [[30, 8], [26, 8], [26, 4], [30, 4]] ],
      "brush": [ [[16, 2], [18, 2], [18, 4], [16, 4]], [[24, 18], [22, 18], [22, 16], [24, 16]] ],
      "lanes": [ { "id": "mid", "waypoints": [[3, 10], [37, 10]] } ],
      "spawns": [ { "team": "Team1", "position": [1, 10], "radius": 1 }, { "team": "Team2", "position": [39, 10], "radius": 1 } ],
      "structures": [
        { "kind": "Throne", "team": "Team1", "position": [2, 10] },
        { "kind": "Throne", "team": "Team2", "position": [38, 10] },
        { "kind": "Bulwark", "team": "Team1", "lane": "mid", "tier": 1, "position": [12, 10] },
        { "kind": "Bulwark", "team": "Team2", "lane": "mid", "tier": 1, "position": [28, 10] }
      ],
      "camps": [], "objectives": []
    }
    """;

    private World _world = null!;
    private Match _match = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(64, seed: 1) { Vision = VisionGrid.Build(MapLoader.Load(Small)) };
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new LevySystem(), new MovementSystem(), new AttackSystem(), new VisionSystem() });
    }

    private Unit Add(TeamId team, Vec2 at, float sight = 0f)
    {
        Unit u = _world.Units.Spawn(team, at, 0.4f);
        u.SightRange = sight;
        u.Stats.SetBase(StatId.MaxHealth, 500);
        u.Stats.SetBase(StatId.MoveSpeed, 3);
        u.Stats.SetBase(StatId.AttackDamage, 10);
        u.Stats.SetBase(StatId.AttackSpeed, 1);
        u.Stats.SetBase(StatId.AttackRange, 1);
        u.RestoreFullHealth();
        return u;
    }

    private bool Team1Sees(Unit u) => _world.CanSee(TeamId.Team1, u);

    // ---------------- Range, walls, brush ----------------

    [Test]
    public void A_unit_sees_within_its_sight_range_and_not_beyond()
    {
        Add(TeamId.Team1, V(5.5f, 5.5f), sight: 6);
        Unit near = Add(TeamId.Team2, V(9.5f, 5.5f));
        Unit far = Add(TeamId.Team2, V(5.5f, 12.5f));

        _match.Step();

        Assert.That(Team1Sees(near), Is.True);
        Assert.That(Team1Sees(far), Is.False);
        Assert.That(_world.CanSee(TeamId.Team2, far), Is.True, "a team always sees its own units");
    }

    [Test]
    public void Walls_block_sight()
    {
        Add(TeamId.Team1, V(8.5f, 14.5f), sight: 12);
        Unit behindWall = Add(TeamId.Team2, V(16.5f, 14.5f));
        Unit inTheOpen = Add(TeamId.Team2, V(8.5f, 18.5f));

        _match.Step();

        Assert.That(Team1Sees(behindWall), Is.False);
        Assert.That(Team1Sees(inTheOpen), Is.True);
    }

    [Test]
    public void Brush_hides_who_is_inside_from_outsiders_and_blocks_sight_through_it()
    {
        Unit watcher = Add(TeamId.Team1, V(14.5f, 3.5f), sight: 10);
        Unit hider = Add(TeamId.Team2, V(17.5f, 3.5f));
        Unit beyond = Add(TeamId.Team2, V(20.5f, 3.5f));
        Unit aside = Add(TeamId.Team2, V(17.5f, 6.5f));

        _match.Step();
        Assert.That(Team1Sees(hider), Is.False, "in brush, seen only from the same brush");
        Assert.That(Team1Sees(beyond), Is.False, "brush blocks the line of sight through it");
        Assert.That(Team1Sees(aside), Is.True);

        watcher.Position = V(16.5f, 2.5f); // step into the same brush
        for (int i = 0; i < VisionSystem.UpdateTicks; i++) _match.Step();
        Assert.That(Team1Sees(hider), Is.True, "from inside the patch you see the patch");
        Assert.That(Team1Sees(beyond), Is.True, "and out of it");
    }

    [Test]
    public void Without_fog_everyone_sees_everything_and_neutral_observers_see_all()
    {
        Unit hidden = Add(TeamId.Team2, V(35.5f, 18.5f));
        _match.Step();
        Assert.That(Team1Sees(hidden), Is.False);
        Assert.That(_world.CanSee(TeamId.Neutral, hidden), Is.True);

        _world.Vision = null;
        Assert.That(Team1Sees(hidden), Is.True);
    }

    [Test]
    public void Vision_updates_at_10_Hz_and_the_dead_see_nothing()
    {
        Unit scout = Add(TeamId.Team1, V(5.5f, 5.5f), sight: 6);
        Unit enemy = Add(TeamId.Team2, V(5.5f, 15.5f));
        _match.Step(); // tick 1: an update
        Assert.That(Team1Sees(enemy), Is.False);

        enemy.Position = V(7.5f, 5.5f);
        _match.Step(); // tick 2
        _match.Step(); // tick 3
        Assert.That(Team1Sees(enemy), Is.False, "no update on ticks 2 and 3");
        _match.Step(); // tick 4
        Assert.That(Team1Sees(enemy), Is.True);

        _world.Combat.Deal(null, scout, DamageType.True, 1e6f);
        for (int i = 0; i < VisionSystem.UpdateTicks; i++) _match.Step();
        Assert.That(Team1Sees(enemy), Is.False);
    }

    // ---------------- Fighting in the fog ----------------

    [Test]
    public void Brains_do_not_target_what_their_team_cannot_see()
    {
        Unit levy = Add(TeamId.Team1, V(14.5f, 3.5f), sight: 9);
        levy.Brain.AssignLevy(new Lane("x", new[] { V(14.5f, 3.5f), V(14.5f, 10f) }), TeamId.Team1);
        Add(TeamId.Team2, V(17.5f, 3.5f)); // 3 m away, in brush

        _match.Step();
        _match.Step();

        Assert.That(levy.Order.Type, Is.Not.EqualTo(OrderType.Attack));
    }

    [Test]
    public void An_attack_is_dropped_when_the_target_slips_into_brush_and_unseen_targets_cannot_be_ordered()
    {
        Unit hunter = Add(TeamId.Team1, V(14.5f, 6.5f), sight: 9);
        Unit prey = Add(TeamId.Team2, V(17.5f, 6.5f), sight: 9);
        _match.Step();
        _world.Commands.Enqueue(Command.Attack(hunter.Id, prey.Id));
        _match.Step();
        Assert.That(hunter.Order.Type, Is.EqualTo(OrderType.Attack));

        prey.Position = V(17.5f, 3.5f); // into the brush
        for (int i = 0; i < VisionSystem.UpdateTicks + 1; i++) _match.Step();
        Assert.That(hunter.Order.Type, Is.EqualTo(OrderType.None), "lost in the fog");

        _world.Commands.Enqueue(Command.Attack(hunter.Id, prey.Id));
        _match.Step();
        Assert.That(hunter.Order.Type, Is.EqualTo(OrderType.None), "no clicking into the fog");
    }

    // ---------------- The real map ----------------

    private static string ContentPath(string relative)
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null);
        return Path.Combine(dir!.FullName, "content", relative);
    }

    [Test]
    public void On_the_Hollow_Court_vision_is_mirror_fair_fast_and_allocation_free()
    {
        MapDefinition map = MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
        var world = new World(256, seed: 3) { Vision = VisionGrid.Build(map) };
        var match = new Match(world, new ISimSystem[] { new VisionSystem() });
        var rng = new Pcg32(8, 1);

        // 60 observers per team at mirrored positions, plus targets at mirrored positions.
        for (int i = 0; i < 60; i++)
        {
            Vec2 p = V(5 + rng.NextFloat() * 70f, 5 + rng.NextFloat() * 100f);
            Unit a = world.Units.Spawn(TeamId.Team1, p, 0.5f);
            Unit b = world.Units.Spawn(TeamId.Team2, map.Mirror(p), 0.5f);
            a.SightRange = b.SightRange = 9 + (i % 4);
        }

        match.Step(); // JIT
        int team1Sees = 0, team2Sees = 0;
        foreach (Unit u in world.Units)
        {
            if (u.Team == TeamId.Team2 && world.CanSee(TeamId.Team1, u)) team1Sees++;
            if (u.Team == TeamId.Team1 && world.CanSee(TeamId.Team2, u)) team2Sees++;
        }
        Assert.That(team1Sees, Is.EqualTo(team2Sees), "point-symmetric positions see point-symmetric amounts");

        var watch = new Stopwatch();
        long before = GC.GetAllocatedBytesForCurrentThread();
        watch.Start();
        for (int i = 0; i < 30 * VisionSystem.UpdateTicks; i++) match.Step();
        double perUpdate = watch.Elapsed.TotalMilliseconds / 30;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        TestContext.Progress.WriteLine($"Vision: 120 observers on the Hollow Court, {perUpdate:F2} ms per update (10 per second)");
        Assert.That(allocated, Is.EqualTo(0));
        Assert.That(perUpdate, Is.LessThan(25.0), "loose ceiling for slow machines");
    }
}
