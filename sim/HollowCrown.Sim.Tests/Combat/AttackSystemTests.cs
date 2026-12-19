using System;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Combat;

public class AttackSystemTests
{
    private World _world = null!;
    private Match _match = null!;
    private Unit _attacker = null!;
    private Unit _target = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 8, seed: 1);
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new MovementSystem(), new AttackSystem() });
        _attacker = SpawnFighter(TeamId.Team1, Vec2.Zero);
        _target = SpawnFighter(TeamId.Team2, new Vec2(2, 0)); // edge distance 1 m
    }

    private Unit SpawnFighter(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 10_000);
        u.Stats.SetBase(StatId.AttackDamage, 50);
        u.Stats.SetBase(StatId.AttackSpeed, 1f);
        u.Stats.SetBase(StatId.AttackRange, 1.5f);
        u.Stats.SetBase(StatId.MoveSpeed, 3f);
        u.RestoreFullHealth();
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private float DamageTaken(Unit u) => 10_000 - u.Health;

    [Test]
    public void Attack_command_sets_an_attack_order()
    {
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, _target.Id));
        _match.Step();
        Assert.That(_attacker.Order.Type, Is.EqualTo(OrderType.Attack));
        Assert.That(_attacker.Order.Target, Is.EqualTo(_target.Id));
    }

    [Test]
    public void Cannot_attack_an_ally_itself_or_a_dead_unit()
    {
        Unit ally = SpawnFighter(TeamId.Team1, new Vec2(0, 2));
        UnitId dead = SpawnFighter(TeamId.Team2, new Vec2(0, -2)).Id;
        _world.Units.Despawn(dead);

        _world.Commands.Enqueue(Command.Attack(_attacker.Id, ally.Id));
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, _attacker.Id));
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, dead));
        _match.Step();

        Assert.That(_attacker.Order.Type, Is.EqualTo(OrderType.None));
        Assert.That(_world.Commands.Rejected, Is.EqualTo(3));
    }

    [Test]
    public void First_hit_lands_when_the_wind_up_ends()
    {
        // Attack speed 1 → 1 s per attack; wind-up 25% → 0.25 s ≈ 8 ticks.
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, _target.Id));
        Run(7);
        Assert.That(DamageTaken(_target), Is.Zero, "no damage during the wind-up");
        Run(1);
        Assert.That(DamageTaken(_target), Is.EqualTo(50f));
    }

    [Test]
    public void Hits_repeat_once_per_attack_period()
    {
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, _target.Id));
        Run(90); // 3 s at attack speed 1
        Assert.That(DamageTaken(_target), Is.EqualTo(150f));
    }

    [Test]
    public void Doubling_attack_speed_doubles_the_hits()
    {
        _attacker.Stats.SetBase(StatId.AttackSpeed, 2f);
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, _target.Id));
        Run(90);
        Assert.That(DamageTaken(_target), Is.EqualTo(300f));
    }

    [Test]
    public void Hits_are_physical_damage_reduced_by_armor()
    {
        _target.Stats.SetBase(StatId.Armor, 100);
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, _target.Id));
        Run(8);
        Assert.That(DamageTaken(_target), Is.EqualTo(25f).Within(1e-3f));
    }

    [Test]
    public void Out_of_range_attacker_walks_into_range_then_attacks()
    {
        _target.Position = new Vec2(10, 0); // edge distance 9 m, range 1.5 m
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, _target.Id));
        Run(120);

        float edgeDistance = Vec2.Distance(_attacker.Position, _target.Position) - 1f;
        Assert.That(edgeDistance, Is.EqualTo(1.5f).Within(0.01f), "stops at the edge of its range");
        Assert.That(DamageTaken(_target), Is.GreaterThan(0f));
    }

    [Test]
    public void Moving_away_during_the_wind_up_cancels_the_hit()
    {
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, _target.Id));
        Run(4);
        _world.Commands.Enqueue(Command.Move(_attacker.Id, new Vec2(-5, 0)));
        Run(20);
        Assert.That(DamageTaken(_target), Is.Zero);
    }

    [Test]
    public void Attack_order_ends_when_the_target_dies()
    {
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, _target.Id));
        _match.Step();
        _world.Units.Despawn(_target.Id);
        _match.Step();
        Assert.That(_attacker.Order.Type, Is.EqualTo(OrderType.None));
    }

    [Test]
    public void Attack_timer_is_part_of_the_state_hash()
    {
        var hasher = new StateHasher();
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, _target.Id));
        _match.Step();
        ulong windingUp = hasher.Hash(_world);
        _attacker.AttackTimer.CancelWindup();
        Assert.That(hasher.Hash(_world), Is.Not.EqualTo(windingUp));
    }

    [Test]
    public void Fighting_allocates_nothing()
    {
        _world.Commands.Enqueue(Command.Attack(_attacker.Id, _target.Id));
        _world.Commands.Enqueue(Command.Attack(_target.Id, _attacker.Id));
        Run(10);

        long before = GC.GetAllocatedBytesForCurrentThread();
        Run(1000);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }
}
