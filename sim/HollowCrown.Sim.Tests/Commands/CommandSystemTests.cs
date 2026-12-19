using System;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Commands;

public class CommandSystemTests
{
    private World _world = null!;
    private Match _match = null!;
    private Unit _hero = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 8, seed: 1);
        _match = new Match(_world, new ISimSystem[] { new CommandSystem() });
        _hero = _world.Units.Spawn(TeamId.Team1, Vec2.Zero, 0.5f);
    }

    [Test]
    public void Move_gives_the_unit_a_move_order()
    {
        _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(10, 5)));
        _match.Step();

        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.Move));
        Assert.That(_hero.Order.Point, Is.EqualTo(new Vec2(10, 5)));
    }

    [Test]
    public void Stop_clears_the_order()
    {
        _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(10, 5)));
        _match.Step();
        _world.Commands.Enqueue(Command.Stop(_hero.Id));
        _match.Step();

        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.None));
    }

    [Test]
    public void Later_command_in_the_same_tick_wins()
    {
        _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(1, 1)));
        _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(2, 2)));
        _match.Step();

        Assert.That(_hero.Order.Point, Is.EqualTo(new Vec2(2, 2)));
    }

    [Test]
    public void Commands_for_dead_or_stale_units_are_ignored_and_counted()
    {
        UnitId deadId = _world.Units.Spawn(TeamId.Team2, Vec2.Zero, 0.5f).Id;
        _world.Units.Despawn(deadId);

        _world.Commands.Enqueue(Command.Move(deadId, new Vec2(3, 3)));
        _world.Commands.Enqueue(Command.Move(UnitId.None, new Vec2(3, 3)));

        Assert.DoesNotThrow(() => _match.Step());
        Assert.That(_world.Commands.Rejected, Is.EqualTo(2));
    }

    [TestCase(float.NaN, 0f)]
    [TestCase(0f, float.PositiveInfinity)]
    [TestCase(float.NegativeInfinity, 1f)]
    public void Move_to_a_non_finite_point_is_rejected(float x, float y)
    {
        _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(x, y)));
        _match.Step();

        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.None));
        Assert.That(_world.Commands.Rejected, Is.EqualTo(1));
    }

    [Test]
    public void Queue_is_empty_after_the_commands_phase()
    {
        _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(1, 1)));
        _match.Step();

        Assert.That(_world.Commands.Count, Is.Zero);
    }

    [Test]
    public void Overflowing_the_queue_drops_and_counts_instead_of_throwing()
    {
        var world = new World(unitCapacity: 2, seed: 1, commandCapacity: 3);
        Unit unit = world.Units.Spawn(TeamId.Team1, Vec2.Zero, 0.5f);

        for (int i = 0; i < 5; i++)
            world.Commands.Enqueue(Command.Move(unit.Id, new Vec2(i, 0)));

        Assert.That(world.Commands.Count, Is.EqualTo(3));
        Assert.That(world.Commands.Dropped, Is.EqualTo(2));
    }

    [Test]
    public void Despawned_unit_loses_its_order()
    {
        _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(1, 1)));
        _match.Step();
        _world.Units.Despawn(_hero.Id);

        Unit reused = _world.Units.Spawn(TeamId.Team1, Vec2.Zero, 0.5f);

        Assert.That(reused.Order.Type, Is.EqualTo(OrderType.None));
    }

    [Test]
    public void Enqueue_and_apply_allocate_nothing()
    {
        for (int i = 0; i < 10; i++)
        {
            _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(i, i)));
            _match.Step();
        }

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(i, i)));
            _world.Commands.Enqueue(Command.Stop(_hero.Id));
            _match.Step();
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }
}
