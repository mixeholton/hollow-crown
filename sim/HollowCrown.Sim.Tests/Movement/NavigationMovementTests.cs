using System;
using System.Collections.Generic;
using System.IO;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Movement;

public class NavigationMovementTests
{
    private const float Speed = 3f;
    private const float StepPerTick = Speed / 30f;

    private World _world = null!;
    private Match _match = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    private static Vec2[] Rect(float x0, float y0, float x1, float y1) => new[] { V(x0, y0), V(x1, y0), V(x1, y1), V(x0, y1) };

    /// <summary>The 20 × 20 test field with a wall at x = 10 from the bottom up to y = 15 (the way round is over it).</summary>
    private static readonly Vec2[] Wall = Rect(9.5f, 0, 10.5f, 15);

    private void Build(params Vec2[][] walls)
    {
        _world = new World(unitCapacity: 64, seed: 1)
        {
            Navigation = NavGrid.Build(20, 20, Rect(0, 0, 20, 20), walls),
        };
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new MovementSystem(), new AttackSystem() });
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, Speed);
        u.Stats.SetBase(StatId.AttackDamage, 50);
        u.Stats.SetBase(StatId.AttackSpeed, 1);
        u.Stats.SetBase(StatId.AttackRange, 1.5f);
        u.RestoreFullHealth();
        return u;
    }

    /// <summary>Runs until the unit has no order (or the limit); checks it never stands on shut ground or speeds.</summary>
    private int RunUntilIdle(Unit unit, int limit = 600)
    {
        for (int tick = 1; tick <= limit; tick++)
        {
            Vec2 before = unit.Position;
            _match.Step();
            Assert.That(_world.Navigation!.IsOpen(unit.Position), Is.True, $"tick {tick}: standing on shut ground at {unit.Position}");
            Assert.That(Vec2.Distance(before, unit.Position), Is.LessThanOrEqualTo(StepPerTick + 1e-4f), $"tick {tick}: too fast");
            if (unit.Order.Type == OrderType.None) return tick;
        }
        Assert.Fail("the order never finished");
        return limit;
    }

    private static string ContentPath(string relative)
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null, "could not find the repository's content folder");
        return Path.Combine(dir!.FullName, "content", relative);
    }

    // ---------------- Move orders ----------------

    [Test]
    public void A_move_order_walks_around_a_wall_at_full_speed_and_stops_exactly_on_the_point()
    {
        Build(Wall);
        Unit unit = Spawn(TeamId.Team1, V(5, 5));
        _world.Commands.Enqueue(Command.Move(unit.Id, V(15, 5)));

        var corners = new List<Vec2>();
        _world.Navigation!.TryFindPath(V(5, 5), V(15, 5), corners);
        float length = 0f;
        Vec2 at = V(5, 5);
        foreach (Vec2 c in corners) { length += Vec2.Distance(at, c); at = c; }

        int ticks = RunUntilIdle(unit);

        Assert.That(unit.Position, Is.EqualTo(V(15, 5)));
        Assert.That(ticks, Is.EqualTo((int)Math.Ceiling(length / StepPerTick - 1e-3f)), "full speed, corners included: no time lost turning");
        Assert.That(unit.Path.IsValid, Is.False, "the path is dropped on arrival");
    }

    [Test]
    public void A_move_order_to_an_enclosed_point_is_dropped_and_the_unit_stays()
    {
        Build(Rect(12, 12, 18, 13), Rect(12, 17, 18, 18), Rect(12, 12, 13, 18), Rect(17, 12, 18, 18));
        Unit unit = Spawn(TeamId.Team1, V(3, 3));
        _world.Commands.Enqueue(Command.Move(unit.Id, V(15, 15)));

        _match.Step();

        Assert.That(unit.Order.Type, Is.EqualTo(OrderType.None));
        Assert.That(unit.Position, Is.EqualTo(V(3, 3)));
    }

    [Test]
    public void A_move_order_into_a_wall_ends_on_the_open_ground_beside_it()
    {
        Build(Rect(9, 9, 11, 11));
        Unit unit = Spawn(TeamId.Team1, V(3, 10));
        _world.Commands.Enqueue(Command.Move(unit.Id, V(9.2f, 10)));

        RunUntilIdle(unit);

        Assert.That(Vec2.Distance(unit.Position, V(9.2f, 10)), Is.LessThan(1f));
        Assert.That(unit.Position.X, Is.LessThan(9f), "on the near side of the wall");
    }

    [Test]
    public void A_new_wall_across_the_route_makes_the_unit_plan_again_and_still_arrive()
    {
        Build();
        Unit unit = Spawn(TeamId.Team1, V(3, 5));
        _world.Commands.Enqueue(Command.Move(unit.Id, V(17, 5)));
        for (int i = 0; i < 30; i++) _match.Step(); // 3 m along the straight line

        _world.Navigation!.SetBlocked(Rect(9.5f, 0, 10.5f, 15), true);
        RunUntilIdle(unit);

        Assert.That(unit.Position, Is.EqualTo(V(17, 5)));
    }

    // ---------------- Chasing ----------------

    [Test]
    public void An_attacker_chases_round_a_wall_into_range_and_hits()
    {
        Build(Wall);
        Unit attacker = Spawn(TeamId.Team1, V(5, 5));
        Unit target = Spawn(TeamId.Team2, V(15, 5));
        _world.Commands.Enqueue(Command.Attack(attacker.Id, target.Id));

        for (int tick = 0; tick < 450 && target.Health >= 1000; tick++)
        {
            _match.Step();
            Assert.That(_world.Navigation!.IsOpen(attacker.Position), Is.True, $"standing on shut ground at {attacker.Position}");
        }

        Assert.That(target.Health, Is.LessThan(1000f), "the attack landed");
        Assert.That(attacker.EdgeDistanceTo(target), Is.LessThanOrEqualTo(1.5f + 1e-3f));
    }

    [Test]
    public void A_chase_in_plain_sight_walks_straight_without_a_path()
    {
        Build(Wall);
        Unit attacker = Spawn(TeamId.Team1, V(3, 18));
        Unit target = Spawn(TeamId.Team2, V(17, 18));
        _world.Commands.Enqueue(Command.Attack(attacker.Id, target.Id));

        _match.Step();
        _match.Step();

        Assert.That(attacker.Path.IsValid, Is.False);
        Assert.That(attacker.Position.Y, Is.EqualTo(18f));
    }

    [Test]
    public void A_chase_after_a_still_target_plans_once()
    {
        Build(Wall);
        Unit attacker = Spawn(TeamId.Team1, V(5, 5));
        Unit target = Spawn(TeamId.Team2, V(15, 5));
        _world.Commands.Enqueue(Command.Attack(attacker.Id, target.Id));

        _match.Step();
        long firstPlan = attacker.Path.RepathAtTick;
        Assert.That(attacker.Path.IsValid, Is.True);
        for (int i = 0; i < 60; i++)
        {
            _match.Step();
            if (!attacker.Path.IsValid) break; // in sight: walking straight now
            Assert.That(attacker.Path.RepathAtTick, Is.EqualTo(firstPlan), "no new search while the goal stays put");
        }
    }

    [Test]
    public void A_chase_after_an_unreachable_target_waits_and_retries_rarely()
    {
        Build(Rect(12, 12, 18, 13), Rect(12, 17, 18, 18), Rect(12, 12, 13, 18), Rect(17, 12, 18, 18));
        Unit attacker = Spawn(TeamId.Team1, V(3, 3));
        Unit target = Spawn(TeamId.Team2, V(15, 15));
        _world.Commands.Enqueue(Command.Attack(attacker.Id, target.Id));

        _match.Step();

        Assert.That(attacker.Path.IsValid, Is.False);
        Assert.That(attacker.Path.RepathAtTick, Is.EqualTo(_world.Tick + MovementSystem.UnreachableRetryTicks));
        Assert.That(attacker.Order.Type, Is.EqualTo(OrderType.Attack), "the order is kept: the target may come out");
        Assert.That(attacker.Position, Is.EqualTo(V(3, 3)));
    }

    // ---------------- Dashes, knockbacks and new terrain ----------------

    [Test]
    public void A_dash_into_a_wall_stops_at_the_wall_and_the_order_resumes()
    {
        Build(Rect(9.5f, 0, 10.5f, 15));
        Unit unit = Spawn(TeamId.Team1, V(5, 5));
        _world.Commands.Enqueue(Command.Move(unit.Id, V(5, 18)));
        _match.Step();
        Vec2 start = unit.Position;
        unit.Displacement.Start(DisplacementKind.Dash, V(1, 0), 30f, 10f);

        int ticks = 0;
        while (unit.Displacement.IsActive && ticks < 20)
        {
            _match.Step();
            ticks++;
            Assert.That(_world.Navigation!.IsOpen(unit.Position), Is.True, $"tick {ticks}: inside the wall at {unit.Position}");
        }

        Assert.That(ticks, Is.LessThan(10), "the wall ended the 10-tick dash early");
        Assert.That(unit.Position.X, Is.InRange(8.5f, 9.0f), "stopped in the last open cell before the wall's clearance");
        Assert.That(unit.Position.Y, Is.EqualTo(start.Y), "a dash is straight");
        Assert.That(unit.Order.Type, Is.EqualTo(OrderType.Move), "the move order resumes");
        RunUntilIdle(unit);
        Assert.That(unit.Position, Is.EqualTo(V(5, 18)));
    }

    [Test]
    public void A_knockback_into_a_wall_stops_at_the_wall()
    {
        Build(Rect(9.5f, 0, 10.5f, 15));
        Unit unit = Spawn(TeamId.Team2, V(12, 5));
        unit.Displacement.Start(DisplacementKind.Knockback, V(-1, 0), 30f, 6f);

        for (int i = 0; i < 10; i++)
        {
            _match.Step();
            Assert.That(_world.Navigation!.IsOpen(unit.Position), Is.True, $"tick {i + 1}: inside the wall at {unit.Position}");
        }

        Assert.That(unit.Displacement.IsActive, Is.False);
        Assert.That(unit.Position.X, Is.InRange(11.0f, 11.5f), "pinned in the first open cell on the wall's far side, not through it");
        Assert.That(_world.Navigation!.IsOpen(unit.Position), Is.True);
    }

    [Test]
    public void A_dash_along_open_ground_is_not_shortened()
    {
        Build(Wall);
        Unit unit = Spawn(TeamId.Team1, V(3, 18));
        unit.Displacement.Start(DisplacementKind.Dash, V(1, 0), 30f, 10f);

        for (int i = 0; i < 12; i++) _match.Step();

        Assert.That(unit.Position.X, Is.EqualTo(13f).Within(1e-3f));
    }

    [Test]
    public void Terrain_raised_on_a_unit_pushes_it_to_open_ground_but_never_moves_a_structure()
    {
        Build();
        Unit unit = Spawn(TeamId.Team1, V(10, 10));
        Unit bulwark = Spawn(TeamId.Team1, V(10.2f, 10.2f));
        bulwark.Role = UnitRole.Structure;

        _world.Navigation!.SetBlocked(Rect(9, 9, 11, 11), true);
        _match.Step();

        Assert.That(_world.Navigation.IsOpen(unit.Position), Is.True);
        Assert.That(Vec2.Distance(unit.Position, V(10, 10)), Is.LessThan(2f), "to the nearest open ground");
        Assert.That(bulwark.Position, Is.EqualTo(V(10.2f, 10.2f)));
    }

    // ---------------- Whole map ----------------

    [Test]
    public void On_the_Hollow_Court_both_teams_walk_to_the_enemy_Throne_without_touching_walls_or_allocating()
    {
        // Under load the runtime once put an allocation of its own on this thread. The walk is the same every time, so
        // what it allocates itself it allocates again.
        long allocated = WalkToTheThrones();
        if (allocated != 0) allocated = Math.Min(allocated, WalkToTheThrones());
        Assert.That(allocated, Is.Zero, "walking planned paths must not allocate");
    }

    private long WalkToTheThrones()
    {
        MapDefinition map = MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
        _world = new World(unitCapacity: 64, seed: 7) { Navigation = NavGrid.Build(map) };
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new MovementSystem() });
        var walkers = new List<(Unit Unit, Vec2 Goal)>();
        foreach (TeamSpawn spawn in map.Spawns)
        {
            StructurePlacement enemyThrone = default!;
            foreach (StructurePlacement s in map.Structures)
                if (s.Kind == StructureKind.Throne && s.Team != spawn.Team) enemyThrone = s;
            foreach (Lane lane in map.Lanes)
            {
                // One walker per lane: out to the lane's middle waypoint, then the enemy Throne.
                Vec2 via = lane.Waypoints[lane.Waypoints.Length / 2];
                Unit u = Spawn(spawn.Team, spawn.Position);
                u.Stats.SetBase(StatId.MoveSpeed, 30f); // fast, to keep the test short
                walkers.Add((u, via));
                walkers.Add((u, enemyThrone.Position + (spawn.Position - enemyThrone.Position).Normalized * 3f));
            }
        }

        long allocated = 0;
        for (int leg = 0; leg < 2; leg++)
        {
            for (int i = leg; i < walkers.Count; i += 2) _world.Commands.Enqueue(Command.Move(walkers[i].Unit.Id, walkers[i].Goal));
            for (int tick = 0; tick < 600; tick++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                _match.Step();
                if (leg == 1) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
                bool moving = false;
                foreach (var (u, _) in walkers)
                {
                    Assert.That(_world.Navigation!.IsOpen(u.Position), Is.True, $"{u.Id} on shut ground at {u.Position}");
                    moving |= u.Order.Type != OrderType.None;
                }
                if (!moving) break;
            }
            for (int i = leg; i < walkers.Count; i += 2)
                Assert.That(Vec2.Distance(walkers[i].Unit.Position, walkers[i].Goal), Is.LessThan(0.5f), $"walker {i} did not arrive");
        }
        return allocated;
    }

    [Test]
    public void Walking_with_navigation_is_deterministic()
    {
        ulong Run()
        {
            Build(Wall, Rect(2, 16, 8, 17));
            Unit a = Spawn(TeamId.Team1, V(5, 5));
            Unit b = Spawn(TeamId.Team2, V(15, 5));
            Unit c = Spawn(TeamId.Team1, V(4, 18.5f));
            _world.Commands.Enqueue(Command.Attack(a.Id, b.Id));
            _world.Commands.Enqueue(Command.Move(b.Id, V(5, 12)));
            _world.Commands.Enqueue(Command.Move(c.Id, V(15, 3)));
            for (int i = 0; i < 200; i++) _match.Step();
            return new StateHasher().Hash(_world);
        }

        ulong first = Run();
        ulong second = Run();
        Assert.That(second, Is.EqualTo(first));
    }
}
