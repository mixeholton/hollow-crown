using System;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Combat;

public class RangedAttackTests
{
    private World _world = null!;
    private Match _match = null!;
    private Unit _archer = null!;
    private Unit _target = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 8, seed: 1);
        _match = new Match(_world, new ISimSystem[]
        {
            new CommandSystem(), new MovementSystem(), new AttackSystem(), new ProjectileSystem(),
        });
        _archer = Spawn(TeamId.Team1, Vec2.Zero);
        _archer.Stats.SetBase(StatId.AttackRange, 6f);
        _archer.AutoAttack.ProjectileSpeed = 20f;
        _target = Spawn(TeamId.Team2, new Vec2(6, 0)); // centres 6 m apart, edges 5 m
    }

    private Unit Spawn(TeamId team, Vec2 at)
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
    public void Wind_up_launches_a_projectile_instead_of_hitting()
    {
        _world.Commands.Enqueue(Command.Attack(_archer.Id, _target.Id));
        Run(8); // wind-up ends on tick 8

        Assert.That(_world.Projectiles.Count, Is.EqualTo(1));
        Assert.That(DamageTaken(_target), Is.Zero);
    }

    [Test]
    public void Projectile_hits_after_its_travel_time()
    {
        _world.Commands.Enqueue(Command.Attack(_archer.Id, _target.Id));
        Run(8);
        // 6 m to the centre minus 0.5 m radius = 5.5 m at 20 m/s = 0.275 s ≈ 8.25 ticks.
        Run(8);
        Assert.That(DamageTaken(_target), Is.Zero, "still in flight");
        Run(1);
        Assert.That(DamageTaken(_target), Is.EqualTo(50f));
        Assert.That(_world.Projectiles.Count, Is.Zero, "projectile is gone after the hit");
    }

    [Test]
    public void Projectile_follows_a_moving_target()
    {
        _world.Commands.Enqueue(Command.Attack(_archer.Id, _target.Id));
        Run(8);
        _world.Commands.Enqueue(Command.Move(_target.Id, new Vec2(6, 10)));
        Run(40);

        Assert.That(DamageTaken(_target), Is.EqualTo(50f).Or.EqualTo(100f));
        Assert.That(DamageTaken(_target), Is.GreaterThan(0f));
    }

    [Test]
    public void Projectile_fizzles_if_the_target_disappears()
    {
        _world.Commands.Enqueue(Command.Attack(_archer.Id, _target.Id));
        Run(9);
        _world.Units.Despawn(_target.Id);

        Assert.DoesNotThrow(() => Run(30));
        Assert.That(_world.Projectiles.Count, Is.Zero);
    }

    [Test]
    public void Projectile_still_hits_if_the_shooter_dies_after_launch()
    {
        _world.Commands.Enqueue(Command.Attack(_archer.Id, _target.Id));
        Run(9);
        _world.Units.Despawn(_archer.Id);
        Run(30);

        Assert.That(DamageTaken(_target), Is.EqualTo(50f));
    }

    [Test]
    public void Damage_is_fixed_at_launch()
    {
        _world.Commands.Enqueue(Command.Attack(_archer.Id, _target.Id));
        Run(9);
        _archer.Stats.SetBase(StatId.AttackDamage, 500); // buff after launch
        _world.Commands.Enqueue(Command.Stop(_archer.Id));
        Run(30);

        Assert.That(DamageTaken(_target), Is.EqualTo(50f));
    }

    [Test]
    public void Full_projectile_pool_drops_and_counts()
    {
        var world = new World(unitCapacity: 4, seed: 1, projectileCapacity: 1);
        Unit a = world.Units.Spawn(TeamId.Team1, Vec2.Zero, 0.5f);
        Unit b = world.Units.Spawn(TeamId.Team2, new Vec2(10, 0), 0.5f);

        Assert.That(world.Projectiles.SpawnHoming(a, b, 10f, DamageType.Physical, 5f), Is.True);
        Assert.That(world.Projectiles.SpawnHoming(a, b, 10f, DamageType.Physical, 5f), Is.False);
        Assert.That(world.Projectiles.Dropped, Is.EqualTo(1));
    }

    [Test]
    public void Projectiles_are_part_of_the_state_hash()
    {
        var hasher = new StateHasher();
        ulong before = hasher.Hash(_world);
        _world.Projectiles.SpawnHoming(_archer, _target, 20f, DamageType.Physical, 50f);
        Assert.That(hasher.Hash(_world), Is.Not.EqualTo(before));
    }

    [Test]
    public void Ranged_fighting_allocates_nothing()
    {
        _world.Commands.Enqueue(Command.Attack(_archer.Id, _target.Id));
        _target.AutoAttack.ProjectileSpeed = 15f;
        _target.Stats.SetBase(StatId.AttackRange, 6f);
        _world.Commands.Enqueue(Command.Attack(_target.Id, _archer.Id));
        Run(40);

        long before = GC.GetAllocatedBytesForCurrentThread();
        Run(1000);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }
}
