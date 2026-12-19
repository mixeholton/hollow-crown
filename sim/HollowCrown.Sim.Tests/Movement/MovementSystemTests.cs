using System;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Movement;

public class MovementSystemTests
{
    private World _world = null!;
    private Match _match = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 8, seed: 1);
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new MovementSystem() });
    }

    private Unit SpawnWalker(Vec2 at, float speed)
    {
        Unit unit = _world.Units.Spawn(TeamId.Team1, at, 0.5f);
        unit.Stats.SetBase(StatId.MoveSpeed, speed);
        return unit;
    }

    [Test]
    public void Moves_speed_times_tick_length_each_tick()
    {
        Unit unit = SpawnWalker(Vec2.Zero, speed: 3f);
        _world.Commands.Enqueue(Command.Move(unit.Id, new Vec2(10, 0)));

        _match.Step();

        Assert.That(unit.Position.X, Is.EqualTo(3f / 30f).Within(1e-6f));
        Assert.That(unit.Position.Y, Is.EqualTo(0f));
    }

    [Test]
    public void Arrives_exactly_without_overshooting_and_clears_the_order()
    {
        Unit unit = SpawnWalker(Vec2.Zero, speed: 3f);
        var target = new Vec2(1, 1);
        _world.Commands.Enqueue(Command.Move(unit.Id, target));

        for (int i = 0; i < 60; i++) _match.Step();

        Assert.That(unit.Position, Is.EqualTo(target));
        Assert.That(unit.Order.Type, Is.EqualTo(OrderType.None));
    }

    [Test]
    public void Arrival_takes_the_expected_number_of_ticks()
    {
        Unit unit = SpawnWalker(Vec2.Zero, speed: 3f);
        _world.Commands.Enqueue(Command.Move(unit.Id, new Vec2(0, 6)));
        // 6 m at 3 m/s = 2 s = 60 ticks.
        int expectedTicks = 60;

        int ticks = 0;
        do { _match.Step(); ticks++; } while (unit.Order.Type == OrderType.Move && ticks < 1000);

        Assert.That(ticks, Is.InRange(expectedTicks, expectedTicks + 1));
    }

    [Test]
    public void Unit_without_an_order_stays_put()
    {
        Unit unit = SpawnWalker(new Vec2(4, 4), speed: 3f);
        for (int i = 0; i < 10; i++) _match.Step();
        Assert.That(unit.Position, Is.EqualTo(new Vec2(4, 4)));
    }

    [Test]
    public void Unit_with_zero_speed_does_not_move()
    {
        Unit tower = SpawnWalker(new Vec2(2, 2), speed: 0f);
        _world.Commands.Enqueue(Command.Move(tower.Id, new Vec2(9, 9)));
        for (int i = 0; i < 10; i++) _match.Step();
        Assert.That(tower.Position, Is.EqualTo(new Vec2(2, 2)));
    }

    [Test]
    public void Facing_points_along_the_movement()
    {
        Unit unit = SpawnWalker(Vec2.Zero, speed: 3f);
        _world.Commands.Enqueue(Command.Move(unit.Id, new Vec2(0, -5)));
        _match.Step();
        Assert.That(unit.Facing.X, Is.EqualTo(0f).Within(1e-6f));
        Assert.That(unit.Facing.Y, Is.EqualTo(-1f).Within(1e-6f));
    }

    [Test]
    public void Moving_many_units_allocates_nothing()
    {
        for (int i = 0; i < 8; i++)
        {
            Unit u = SpawnWalker(new Vec2(i, 0), speed: 3.5f);
            _world.Commands.Enqueue(Command.Move(u.Id, new Vec2(i, 1000)));
        }
        for (int i = 0; i < 10; i++) _match.Step();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) _match.Step();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }
}
