using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Sir Grael, the Oathbound: oaths that power him up when kept and stun him when broken (docs/BLUEPRINT.md §13).</summary>
public class GraelTests
{
    private const int Advance = 1;
    private const int Guard = 2;

    private World _world = null!;
    private Match _match = null!;
    private Unit _grael = null!;
    private float _baseDamage;
    private float _baseSpeed;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 7);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
            new OathSystem(), new DeathSystem(),
        });
        _grael = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.grael"), TeamId.Team1, V(10, 10));
        for (int slot = 0; slot < 3; slot++) _grael.Abilities.Learn(slot);
        _baseDamage = _grael.Stats.Get(StatId.AttackDamage);
        _baseSpeed = _grael.Stats.Get(StatId.MoveSpeed);
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, 4);
        u.RestoreFullHealth();
        return u;
    }

    private void Swear(int slot, Unit to)
    {
        _world.Commands.Enqueue(Command.Cast(_grael.Id, slot, to.Position, to.Id));
        _match.Step();
        Assert.That(_grael.Oath.IsActive, Is.True, "sworn");
        Assert.That(_grael.Oath.SwornTo, Is.EqualTo(to.Id));
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private bool Stunned => _grael.Statuses.Has(StatusKind.Stun, _world.Tick + 1);

    [Test]
    public void Standing_firm_for_four_seconds_keeps_the_oath_of_advance_and_powers_him_up()
    {
        Unit foe = Spawn(TeamId.Team2, V(13, 10));
        Swear(Advance, foe);
        long sworn = _world.Tick;

        while (_world.Tick < sworn + SimInfo.SecondsToTicks(4) - 2) _match.Step();
        Assert.That(_grael.Oath.IsActive, Is.True, "not settled early");
        Assert.That(_grael.Stats.Get(StatId.AttackDamage), Is.EqualTo(_baseDamage));

        _match.Step();
        Assert.That(_grael.Oath.IsActive, Is.False);
        Assert.That(_grael.Stats.Get(StatId.AttackDamage), Is.EqualTo(_baseDamage * 1.2f).Within(1e-3f));
        Assert.That(_grael.Stats.Get(StatId.MoveSpeed), Is.EqualTo(_baseSpeed * 1.2f).Within(1e-3f));
        Assert.That(Stunned, Is.False);
        Assert.That(foe.Stats.Get(StatId.MoveSpeed), Is.EqualTo(4f), "the enemy gets nothing");
    }

    [Test]
    public void Retreating_out_of_range_breaks_the_oath_and_stuns_him()
    {
        Unit foe = Spawn(TeamId.Team2, V(13, 10));
        Swear(Advance, foe);
        _world.Commands.Enqueue(Command.Move(_grael.Id, V(0, 10)));

        bool broke = false;
        for (int i = 0; i < 90 && !broke; i++)
        {
            _match.Step();
            broke = !_grael.Oath.IsActive;
        }

        Assert.That(broke, Is.True);
        Assert.That(Vec2.Distance(_grael.Position, foe.Position), Is.GreaterThan(6f).And.LessThan(6.3f), "the tick he strays past 6 m");
        Assert.That(Stunned, Is.True);
        Assert.That(_grael.Stats.Get(StatId.AttackDamage), Is.EqualTo(_baseDamage), "no reward");
    }

    [Test]
    public void The_foe_dying_keeps_the_oath_of_advance_at_once()
    {
        Unit foe = Spawn(TeamId.Team2, V(13, 10));
        Swear(Advance, foe);
        _world.Combat.Deal(_grael, foe, DamageType.True, 1e6f);
        _match.Step();

        Assert.That(_grael.Oath.IsActive, Is.False);
        Assert.That(_grael.Stats.Get(StatId.AttackDamage), Is.GreaterThan(_baseDamage));
    }

    [Test]
    public void Guarding_an_ally_shields_both_but_letting_it_die_breaks_the_oath()
    {
        Unit ally = Spawn(TeamId.Team1, V(12, 11));
        Swear(Guard, ally);
        Run((int)SimInfo.SecondsToTicks(4));
        Assert.That(_grael.Oath.IsActive, Is.False);
        Assert.That(_grael.Shields.Total, Is.GreaterThan(0f));
        Assert.That(ally.Shields.Total, Is.GreaterThan(0f), "the guarded ally too");

        Run((int)SimInfo.SecondsToTicks(13)); // shields fade and the 16 s cooldown runs out
        Unit doomed = Spawn(TeamId.Team1, V(12, 9));
        Swear(Guard, doomed);
        _world.Combat.Deal(null, doomed, DamageType.True, 1e6f);
        _match.Step();
        Assert.That(_grael.Oath.IsActive, Is.False);
        Assert.That(Stunned, Is.True, "failed to guard: broken");
        Assert.That(_grael.Shields.Total, Is.EqualTo(0f));
    }

    [Test]
    public void Dying_ends_the_oath_with_no_outcome_and_a_new_oath_replaces_the_old()
    {
        Unit foe = Spawn(TeamId.Team2, V(13, 10));
        Unit ally = Spawn(TeamId.Team1, V(11, 11));
        Swear(Advance, foe);
        Swear(Guard, ally);
        Assert.That(Stunned, Is.False, "replacing an oath is not breaking it");
        Assert.That(_grael.Stats.Get(StatId.AttackDamage), Is.EqualTo(_baseDamage), "nor keeping it");

        _world.Combat.Deal(foe, _grael, DamageType.True, 1e6f);
        _match.Step();
        Assert.That(_grael.Oath.IsActive, Is.False);
        Assert.That(ally.Shields.Total, Is.EqualTo(0f), "no reward from a dead knight");
    }

    [Test]
    public void Oaths_are_deterministic_and_allocation_free()
    {
        ulong Play()
        {
            SetUp();
            Unit foe = Spawn(TeamId.Team2, V(13, 10));
            long allocated = 0;
            for (int i = 0; i < 1200; i++)
            {
                if (i % 400 == 0) _world.Commands.Enqueue(Command.Cast(_grael.Id, Advance, foe.Position, foe.Id));
                if (i % 400 == 60) _world.Commands.Enqueue(Command.Move(foe.Id, i % 800 == 60 ? V(30, 10) : V(13, 10)));
                long before = GC.GetAllocatedBytesForCurrentThread();
                _match.Step();
                if (i > 5) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Assert.That(allocated, Is.EqualTo(0));
            return new StateHasher().Hash(_world);
        }

        ulong first = Play();
        ulong second = Play();
        Assert.That(second, Is.EqualTo(first));
    }
}
