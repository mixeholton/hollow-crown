using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Units;

/// <summary>What a unit is seen to begin (<see cref="UnitAct"/>): the clips follow it, so its blow must fall when it says.</summary>
public class UnitActTests
{
    private const int Ward = 0, Smite = 1;

    private const string Library = """
    { "schema": 1, "abilities": [
      { "id": "test.ward", "targeting": { "type": "Self" }, "cooldown": 1, "cost": 10,
        "effects": [ { "type": "Shield", "amount": 100, "duration": 1 } ] },
      { "id": "test.smite", "targeting": { "type": "Unit", "range": 4 }, "castTime": 0.5, "cooldown": 6, "cost": 20,
        "effects": [ { "type": "Damage", "damageType": "True", "amount": 100 } ] }
    ] }
    """;

    private World _world = null!;
    private Match _match = null!;
    private Unit _hero = null!, _enemy = null!;

    [SetUp]
    public void SetUp()
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        AbilityLibrary library = AbilityLibrary.Load(Library, registry);
        _world = new World(unitCapacity: 4, seed: 1);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new AttackMoveSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(), new DeathSystem(),
        });
        _hero = Spawn(TeamId.Team1, Vec2.Zero);
        _hero.Stats.SetBase(StatId.MaxResource, 1000);
        _hero.Stats.SetBase(StatId.AttackDamage, 10);
        _hero.Stats.SetBase(StatId.AttackSpeed, 1);
        _hero.Stats.SetBase(StatId.AttackRange, 3);
        _hero.RestoreFullResource();
        string[] ids = { "test.ward", "test.smite" };
        for (int slot = 0; slot < ids.Length; slot++)
        {
            _hero.Abilities.Assign(slot, library.Get(ids[slot]));
            _hero.Abilities.Learn(slot);
        }
        _enemy = Spawn(TeamId.Team2, new Vec2(0, 3));
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, 3);
        u.RestoreFullHealth();
        return u;
    }

    private void Run(long ticks)
    {
        for (long i = 0; i < ticks; i++) _match.Step();
    }

    private void Attack() => _world.Commands.Enqueue(Command.Attack(_hero.Id, _enemy.Id));
    private void Cast(int slot, Unit? target = null) => _world.Commands.Enqueue(Command.Cast(_hero.Id, slot, Vec2.Zero, target?.Id ?? UnitId.None));
    private void Walk() => _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(-5, 0)));

    private (UnitActKind, int, long, int) Act => (_hero.Act.Kind, _hero.Act.Slot, _hero.Act.BeganAtTick, _hero.Act.WindupTicks);
    private static readonly (UnitActKind, int, long, int) Nothing = (UnitActKind.None, 0, 0L, 0);

    /// <summary>At every attack speed the first blow, and the second, fall on the tick the act names.</summary>
    [Test]
    public void An_attacks_blow_falls_when_its_act_says()
    {
        var lengths = new HashSet<int>();
        var speeds = new List<float>();
        for (float speed = 0.2f; speed <= 12f; speed *= 1.07f) speeds.Add(speed);
        for (int ticks = 1; ticks <= 36; ticks++) speeds.Add(7.5f / ticks); // a wind-up of so many ticks to the dot
        foreach (float speed in speeds)
        {
            SetUp();
            _hero.Stats.SetBase(StatId.AttackSpeed, speed);
            Attack();
            for (int blow = 0; blow < 2; blow++)
            {
                long last = _hero.Act.BeganAtTick;
                float before;
                do
                {
                    before = _enemy.Health;
                    Run(1);
                }
                while (_hero.Act.BeganAtTick == last && _world.Tick < 1000);
                UnitAct act = _hero.Act;
                Assert.That(act.Kind, Is.EqualTo(UnitActKind.Attack));
                Assert.That(act.BeganAtTick, Is.EqualTo(_world.Tick));
                long lands = act.BeganAtTick + act.WindupTicks;
                while (_world.Tick < lands)
                {
                    Assert.That(_enemy.Health, Is.EqualTo(before), $"speed {speed}: not before");
                    Run(1);
                }
                Assert.That(_enemy.Health, Is.LessThan(before), $"speed {speed}: on tick {lands}");
                Assert.That(_hero.Act.BeganAtTick, Is.EqualTo(act.BeganAtTick), "still told: the follow-through is part of it");
                lengths.Add(act.WindupTicks);
            }
        }
        Assert.That(lengths, Does.Contain(0).And.Contain(7));
        Assert.That(lengths, Has.Count.GreaterThan(10));
    }

    [Test]
    public void An_attack_walked_away_from_was_never_struck()
    {
        Attack();
        Run(3);
        Assert.That(Act, Is.EqualTo((UnitActKind.Attack, 0, 1L, 7)));
        Walk();
        Run(1);
        Assert.That(Act, Is.EqualTo(Nothing));
    }

    [Test]
    public void An_attack_whose_blow_has_fallen_stays_when_she_walks_away()
    {
        Attack();
        Run(8);
        Assert.That(_enemy.Health, Is.LessThan(1000));
        Walk();
        Run(5);
        Assert.That(Act, Is.EqualTo((UnitActKind.Attack, 0, 1L, 7)));
    }

    [Test]
    public void An_attack_is_called_off_when_its_target_leaves_or_dies()
    {
        Attack();
        Run(3);
        _enemy.Position = new Vec2(0, 30);
        Run(1);
        Assert.That(Act, Is.EqualTo(Nothing), "out of reach");

        SetUp();
        Attack();
        Run(3);
        _world.Combat.Deal(null, _enemy, DamageType.True, 5000);
        Run(1);
        Assert.That(Act, Is.EqualTo(Nothing), "dead");
    }

    [Test]
    public void An_ability_that_goes_off_at_once_says_so()
    {
        Run(4);
        Cast(Ward);
        Run(1);
        Assert.That(_hero.Shields.Total, Is.EqualTo(100));
        Assert.That(Act, Is.EqualTo((UnitActKind.Cast, Ward, 5L, 0)));
        Run(20);
        Assert.That(Act, Is.EqualTo((UnitActKind.Cast, Ward, 5L, 0)), "until it does something else");
    }

    [Test]
    public void A_cast_with_a_wind_up_goes_off_when_its_act_says()
    {
        Cast(Smite, _enemy);
        Run(1);
        Assert.That(Act, Is.EqualTo((UnitActKind.Cast, Smite, 1L, 15)));
        Run(14);
        Assert.That(_enemy.Health, Is.EqualTo(1000));
        Run(1);
        Assert.That(_enemy.Health, Is.EqualTo(900));
        Assert.That(Act, Is.EqualTo((UnitActKind.Cast, Smite, 1L, 15)));
    }

    [Test]
    public void A_wind_up_broken_off_is_dropped()
    {
        void Begin()
        {
            SetUp();
            Cast(Smite, _enemy);
            Run(5);
            Assert.That(_hero.Act.Kind, Is.EqualTo(UnitActKind.Cast));
        }

        Begin();
        _world.Commands.Enqueue(Command.Stop(_hero.Id));
        Run(1);
        Assert.That(Act, Is.EqualTo(Nothing), "Stop");

        Begin();
        _hero.ApplyStatus(StatusKind.Stun, _world.NewModifierSource(), _enemy.Id, _world.Tick, 30);
        Run(1);
        Assert.That(Act, Is.EqualTo(Nothing), "a stun");

        Begin();
        _hero.Order = UnitOrder.MoveTo(new Vec2(5, 0));
        Run(1);
        Assert.That(Act, Is.EqualTo(Nothing), "an order put in its place");

        Begin();
        _hero.AddResource(-1000);
        Run(20);
        Assert.That(_enemy.Health, Is.EqualTo(1000));
        Assert.That(Act, Is.EqualTo(Nothing), "nothing left to pay with when it was due");

        Begin();
        _world.Combat.Deal(null, _hero, DamageType.True, 5000);
        Run(1);
        Assert.That(Act, Is.EqualTo(Nothing), "death");
    }

    /// <summary>An instant ability costs an attack no wind-up (§5): the blow still falls, and the cast is what is seen.</summary>
    [Test]
    public void An_instant_ability_during_an_attack_takes_its_place()
    {
        Attack();
        Run(3);
        Cast(Ward);
        Run(1);
        Assert.That(Act, Is.EqualTo((UnitActKind.Cast, Ward, 4L, 0)));
        Walk(); // calls the attack off, not the cast
        Run(2);
        Assert.That(_enemy.Health, Is.EqualTo(1000));
        Assert.That(Act, Is.EqualTo((UnitActKind.Cast, Ward, 4L, 0)));
    }

    [Test]
    public void Death_ends_an_act_already_struck_and_a_new_unit_has_none()
    {
        Attack();
        Run(8);
        Assert.That(_hero.Act.Kind, Is.EqualTo(UnitActKind.Attack));
        _hero.Role = UnitRole.Claimant; // stays, to return: anything else is gone at once
        _world.Combat.Deal(null, _hero, DamageType.True, 5000);
        Run(1);
        Assert.That((_hero.IsDead, Act), Is.EqualTo((true, Nothing)));

        SetUp();
        Attack();
        Run(8);
        _world.Units.Despawn(_hero.Id);
        Unit next = Spawn(TeamId.Team1, Vec2.Zero);
        Assert.That(next, Is.SameAs(_hero), "the same slot");
        Assert.That(Act, Is.EqualTo(Nothing));
    }
}
