using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Units;

public class DeathTests
{
    private World _world = null!;
    private Match _match = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 16, seed: 1);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
            new ProjectileSystem(), new AreaSystem(), new DeathSystem(),
        });
    }

    private Unit Spawn(TeamId team, Vec2 at, UnitRole role = UnitRole.Expendable)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Role = role;
        u.Stats.SetBase(StatId.MaxHealth, 500);
        u.Stats.SetBase(StatId.MaxResource, 200);
        u.Stats.SetBase(StatId.MoveSpeed, 3);
        u.Stats.SetBase(StatId.AttackDamage, 50);
        u.Stats.SetBase(StatId.AttackSpeed, 1);
        u.Stats.SetBase(StatId.AttackRange, 1.5f);
        u.RestoreFullHealth();
        u.RestoreFullResource();
        return u;
    }

    private void Kill(Unit victim, Unit? killer = null) => _world.Combat.Deal(killer, victim, DamageType.True, 1e6f);

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    [Test]
    public void Killing_blow_marks_the_unit_dead_and_records_the_killer_once()
    {
        Unit killer = Spawn(TeamId.Team1, Vec2.Zero);
        Unit other = Spawn(TeamId.Team1, new Vec2(1, 0));
        Unit victim = Spawn(TeamId.Team2, new Vec2(2, 0), UnitRole.Claimant);

        DamageResult first = _world.Combat.Deal(killer, victim, DamageType.True, 600);
        DamageResult second = _world.Combat.Deal(other, victim, DamageType.True, 600);

        Assert.That(first.Killed, Is.True);
        Assert.That(second.Killed, Is.False);
        Assert.That(victim.IsDead, Is.True);
        Assert.That(victim.Killer, Is.EqualTo(killer.Id));
    }

    [Test]
    public void Damage_with_no_source_kills_with_no_killer()
    {
        Unit victim = Spawn(TeamId.Team2, Vec2.Zero, UnitRole.Claimant);
        Kill(victim);
        Assert.That(victim.IsDead, Is.True);
        Assert.That(victim.Killer, Is.EqualTo(UnitId.None));
    }

    [Test]
    public void Expendable_units_are_removed_at_the_end_of_the_tick_they_die()
    {
        Unit levy = Spawn(TeamId.Team2, Vec2.Zero);
        UnitId id = levy.Id;
        Kill(levy);
        Assert.That(_world.Units.TryGet(id, out _), Is.True, "still there until cleanup");
        Run(1);
        Assert.That(_world.Units.TryGet(id, out _), Is.False);
    }

    [Test]
    public void Structures_stay_dead_in_the_match()
    {
        Unit bulwark = Spawn(TeamId.Team2, Vec2.Zero, UnitRole.Structure);
        Kill(bulwark);
        Run(10_000);
        Assert.That(_world.Units.TryGet(bulwark.Id, out _), Is.True);
        Assert.That(bulwark.IsDead, Is.True);
    }

    [Test]
    public void Claimant_respawns_at_its_respawn_point_exactly_when_the_timer_ends()
    {
        Unit hero = Spawn(TeamId.Team1, new Vec2(30, 30), UnitRole.Claimant);
        hero.RespawnPoint = new Vec2(-50, -50);
        _world.Combat.Deal(null, hero, DamageType.True, 100);
        hero.AddResource(-150);

        Run(1);
        Kill(hero);
        Run(1); // tick T: dies, timer set
        long deathTick = _world.Tick;
        Assert.That(hero.RespawnAtTick, Is.EqualTo(deathTick + 180)); // level 1: 6 s

        Run(179);
        Assert.That(hero.IsDead, Is.True);
        Run(1);
        Assert.That(hero.IsDead, Is.False);
        Assert.That(hero.Position, Is.EqualTo(new Vec2(-50, -50)));
        Assert.That(hero.Health, Is.EqualTo(500f));
        Assert.That(hero.Resource, Is.EqualTo(200f));
        Assert.That(hero.Killer, Is.EqualTo(UnitId.None));
    }

    [Test]
    public void Respawn_timer_grows_with_level()
    {
        Assert.That(Progression.RespawnSeconds(1), Is.EqualTo(6f));
        Assert.That(Progression.RespawnSeconds(18), Is.EqualTo(48.5f));
        Assert.That(Progression.RespawnSeconds(99), Is.EqualTo(48.5f));

        Unit hero = Spawn(TeamId.Team1, Vec2.Zero, UnitRole.Claimant);
        hero.Stats.Level = 10;
        Kill(hero);
        Run(1);
        Assert.That(hero.RespawnAtTick - _world.Tick, Is.EqualTo(SimInfo.SecondsToTicks(28.5f)));
    }

    [Test]
    public void Death_clears_orders_wind_ups_displacement_statuses_buffs_and_shields()
    {
        Unit hero = Spawn(TeamId.Team1, Vec2.Zero, UnitRole.Claimant);
        Unit enemy = Spawn(TeamId.Team2, new Vec2(1.5f, 0));
        _world.Commands.Enqueue(Command.Attack(hero.Id, enemy.Id));
        Run(3);
        hero.Displacement.Start(DisplacementKind.Knockback, new Vec2(0, 1), 1, 5);
        hero.ApplyStatus(StatusKind.Slow, _world.NewModifierSource(), UnitId.None, _world.Tick, 300, 0.5f);
        hero.AddTimedModifier(new StatModifier(StatId.Armor, ModifierKind.Flat, 30, _world.NewModifierSource()), hero.Id, _world.Tick, 300);
        hero.Shields.Add(_world.NewModifierSource(), 50);

        Kill(hero);
        Run(1);

        Assert.That(hero.Order.Type, Is.EqualTo(OrderType.None));
        Assert.That(hero.AutoAttack.IsWindingUp, Is.False);
        Assert.That(hero.Displacement.IsActive, Is.False);
        Assert.That(hero.Statuses.Count, Is.Zero);
        Assert.That(hero.Stats.Get(StatId.Armor), Is.EqualTo(0f));
        Assert.That(hero.Shields.Count, Is.Zero);
    }

    [Test]
    public void The_dead_cannot_act_be_ordered_or_be_targeted()
    {
        Unit hero = Spawn(TeamId.Team1, Vec2.Zero, UnitRole.Claimant);
        Unit enemy = Spawn(TeamId.Team2, new Vec2(1.5f, 0), UnitRole.Claimant);
        Kill(hero);
        Run(1);

        long rejected = _world.Commands.Rejected;
        _world.Commands.Enqueue(Command.Move(hero.Id, new Vec2(5, 5)));
        _world.Commands.Enqueue(Command.Attack(enemy.Id, hero.Id));
        Run(30);
        Assert.That(_world.Commands.Rejected - rejected, Is.EqualTo(2));
        Assert.That(hero.Position, Is.EqualTo(Vec2.Zero));

        hero.Displacement.Start(DisplacementKind.Knockback, new Vec2(1, 0), 30, 3); // forced in by a test
        Run(5);
        Assert.That(hero.Position, Is.EqualTo(Vec2.Zero), "dead bodies are not displaced");
        Assert.That(EffectTargets.Matches(TeamId.Team2, hero, Affects.Enemies), Is.False);
    }

    [Test]
    public void Attackers_drop_a_target_that_died()
    {
        Unit hero = Spawn(TeamId.Team1, Vec2.Zero);
        Unit enemy = Spawn(TeamId.Team2, new Vec2(1.5f, 0), UnitRole.Claimant);
        _world.Commands.Enqueue(Command.Attack(hero.Id, enemy.Id));
        Run(3);
        Kill(enemy);
        Run(1);
        Assert.That(hero.Order.Type, Is.EqualTo(OrderType.None));
    }

    [Test]
    public void Units_spawned_without_health_are_not_dead()
    {
        Unit statue = _world.Units.Spawn(TeamId.Team1, Vec2.Zero, 0.5f);
        statue.Stats.SetBase(StatId.MoveSpeed, 3);
        _world.Commands.Enqueue(Command.Move(statue.Id, new Vec2(0, 5)));
        Run(5);
        Assert.That(statue.IsDead, Is.False);
        Assert.That(statue.Position.Y, Is.GreaterThan(0f));
    }

    [Test]
    public void Death_state_is_part_of_the_state_hash()
    {
        Unit hero = Spawn(TeamId.Team1, Vec2.Zero, UnitRole.Claimant);
        var hasher = new StateHasher();
        ulong alive = hasher.Hash(_world);
        Kill(hero);
        ulong dead = hasher.Hash(_world);
        Run(1);
        Assert.That(new[] { alive, dead, hasher.Hash(_world) }, Is.Unique);
    }

    [Test]
    public void Death_and_respawn_allocate_nothing()
    {
        Unit hero = Spawn(TeamId.Team1, Vec2.Zero, UnitRole.Claimant);
        Kill(hero);
        Run(200);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 50; i++)
        {
            Kill(hero);
            Spawn(TeamId.Team2, new Vec2(i % 5, 3)).Role = UnitRole.Expendable;
            Kill(_world.Units.Count > 1 ? FirstEnemy() : hero);
            Run(181);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
        Assert.That(_world.Units.Count, Is.EqualTo(1), "every killed Levy was removed; only the hero remains");
    }

    private Unit FirstEnemy()
    {
        foreach (Unit u in _world.Units)
            if (u.Team == TeamId.Team2) return u;
        throw new InvalidOperationException();
    }
}
