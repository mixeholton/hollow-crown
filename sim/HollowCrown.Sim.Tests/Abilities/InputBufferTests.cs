using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Abilities;

/// <summary>
/// Keys and clicks that come a little early, or during a cast (docs/BLUEPRINT.md §5): none is lost, and none stops what
/// the unit was doing.
/// </summary>
public class InputBufferTests
{
    private const int Ward = 0, Smite = 1, Boulder = 2;

    private const string Library = """
    { "schema": 1, "abilities": [
      { "id": "test.ward", "targeting": { "type": "Self" }, "cooldown": 4, "cost": 10,
        "effects": [ { "type": "Shield", "amount": 100, "duration": 1 } ] },
      { "id": "test.smite", "targeting": { "type": "Unit", "range": 4 }, "castTime": 0.5, "cooldown": 6, "cost": 20,
        "effects": [ { "type": "Damage", "damageType": "True", "amount": 100 } ] },
      { "id": "test.boulder", "targeting": { "type": "Point", "range": 6 }, "cooldown": 4,
        "effects": [ { "type": "Damage", "damageType": "True", "amount": 50, "area": { "shape": "Circle", "radius": 1.5 } } ] }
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
        _world = new World(unitCapacity: 8, seed: 1);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new AttackMoveSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(), new DeathSystem(),
        });
        _hero = Spawn(TeamId.Team1, Vec2.Zero);
        _hero.Stats.SetBase(StatId.MaxResource, 1000);
        _hero.Stats.SetBase(StatId.AttackDamage, 10);
        _hero.Stats.SetBase(StatId.AttackSpeed, 1);
        _hero.Stats.SetBase(StatId.AttackRange, 1);
        _hero.RestoreFullResource();
        string[] ids = { "test.ward", "test.smite", "test.boulder" };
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
        u.Stats.SetBase(StatId.MoveSpeed, 3); // 0.1 m per tick
        u.RestoreFullHealth();
        return u;
    }

    private void Run(long ticks)
    {
        for (long i = 0; i < ticks; i++) _match.Step();
    }

    private void Cast(int slot, Vec2 point = default, Unit? target = null) =>
        _world.Commands.Enqueue(Command.Cast(_hero.Id, slot, point, target?.Id ?? UnitId.None));

    private void Walk(float x, float y = 0f) => _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(x, y)));

    private void Stun(int ticks) => _hero.ApplyStatus(StatusKind.Stun, _world.NewModifierSource(), _enemy.Id, _world.Tick, ticks);

    private long Ready(int slot) => _hero.Abilities[slot].ReadyAtTick;
    private float Lost => 1000f - _enemy.Health;

    // ---------------- Too early ----------------

    [TestCase(1, true)]
    [TestCase(5, true)]
    [TestCase(6, false)]
    public void A_key_pressed_up_to_five_ticks_early_goes_off_the_tick_the_ability_is_ready(int early, bool goesOff)
    {
        Cast(Boulder, new Vec2(3, 0));
        Run(1);
        long readyAt = Ready(Boulder);
        Run(readyAt - _world.Tick - 1 - early);
        Cast(Boulder, new Vec2(3, 0));
        Run(early);
        Assert.That(Ready(Boulder), Is.EqualTo(readyAt), "not before");
        Run(1);
        Assert.That(Ready(Boulder), Is.EqualTo(goesOff ? readyAt + 120 : readyAt));
        Run(20);
        Assert.That(_hero.HeldCast.IsActive, Is.False);
        Assert.That(Ready(Boulder), Is.EqualTo(goesOff ? readyAt + 120 : readyAt), "nor later");
    }

    [Test]
    public void A_key_for_an_ability_that_cannot_go_off_stops_neither_a_walk_nor_an_attack()
    {
        Cast(Boulder, new Vec2(3, 0));
        Run(1);
        Walk(5);
        for (int i = 0; i < 30; i++)
        {
            Cast(Boulder, new Vec2(3, 0));
            Run(1);
        }
        Assert.That(_hero.Position.X, Is.EqualTo(3f).Within(1e-4f), "30 ticks of walking");

        _hero.Position = new Vec2(0, 1.5f);
        _world.Commands.Enqueue(Command.Attack(_hero.Id, _enemy.Id));
        for (int i = 0; i < 9; i++)
        {
            Cast(Boulder, new Vec2(3, 0));
            Run(1);
        }
        Assert.That(Lost, Is.EqualTo(10f));
    }

    [TestCase(5, true)]
    [TestCase(7, false)]
    public void A_key_pressed_as_a_stun_ends_goes_off_when_it_has(int stunned, bool goesOff)
    {
        Stun(stunned);
        Cast(Ward);
        Run(4);
        Assert.That(_hero.Shields.Total, Is.Zero);
        Run(6);
        Assert.That(_hero.Shields.Total, Is.EqualTo(goesOff ? 100f : 0f));
    }

    [Test]
    public void The_last_key_pressed_is_the_one_that_waits()
    {
        Stun(4);
        Cast(Ward);
        Cast(Boulder, _enemy.Position);
        Run(10);
        Assert.That(_hero.Shields.Total, Is.Zero);
        Assert.That(Lost, Is.EqualTo(50f));
    }

    [Test]
    public void A_waiting_cast_out_of_range_is_walked_for_unless_another_order_came_after_it()
    {
        Stun(4);
        Cast(Boulder, new Vec2(7, 0));
        Run(20);
        Assert.That(_hero.Position.X, Is.EqualTo(1f).Within(1e-4f), "walked into range");
        Assert.That(_hero.Abilities[Boulder].IsReady(_world.Tick), Is.False, "and cast");

        _hero.Position = Vec2.Zero;
        Run(120); // ready again
        Stun(4);
        Cast(Boulder, new Vec2(7, 0));
        Run(1);
        Walk(-9);
        Run(30);
        Assert.That(_hero.Abilities[Boulder].IsReady(_world.Tick), Is.True, "told to walk away since");
        Assert.That(_hero.Position.X, Is.LessThan(-2f));
    }

    [Test]
    public void A_waiting_cast_in_range_goes_off_though_another_order_came_after_it()
    {
        Stun(4);
        Cast(Boulder, _enemy.Position);
        Run(1);
        Walk(-9);
        Run(9);
        Assert.That(Lost, Is.EqualTo(50f));
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.Move));
        Assert.That(_hero.Position.X, Is.LessThan(-0.4f));
    }

    // ---------------- Going on afterwards ----------------

    [Test]
    public void An_instant_cast_costs_a_walk_no_step()
    {
        Walk(5);
        Run(10);
        Cast(Ward);
        Run(10);
        Assert.That(_hero.Shields.Total, Is.EqualTo(100f));
        Assert.That(_hero.Position.X, Is.EqualTo(2f).Within(1e-4f));
        Run(40);
        Assert.That(_hero.Position.X, Is.EqualTo(5f).Within(1e-4f), "all the way");
    }

    [Test]
    public void An_instant_cast_costs_an_attack_no_wind_up()
    {
        _hero.Position = new Vec2(0, 1.5f);
        _world.Commands.Enqueue(Command.Attack(_hero.Id, _enemy.Id));
        Run(4);
        Assert.That(_hero.AutoAttack.IsWindingUp, Is.True);
        Cast(Ward);
        Run(4); // 0.25 s from the start
        Assert.That(_hero.Shields.Total, Is.EqualTo(100f));
        Assert.That(Lost, Is.EqualTo(10f));
        Run(60);
        Assert.That(Lost, Is.EqualTo(30f), "and goes on attacking");
    }

    [Test]
    public void An_attack_move_goes_on_after_a_cast()
    {
        _world.Commands.Enqueue(Command.AttackMove(_hero.Id, new Vec2(5, 0)));
        Run(2);
        Cast(Ward);
        Run(2);
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.AttackMove));
        Assert.That(_hero.Order.Point, Is.EqualTo(new Vec2(5, 0)));
    }

    [Test]
    public void After_a_walk_into_range_the_old_walk_is_not_taken_up_but_an_attack_is()
    {
        Walk(-5);
        Run(5);
        Cast(Boulder, new Vec2(7, 0));
        Run(30);
        Assert.That(_hero.Abilities[Boulder].IsReady(_world.Tick), Is.False);
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.None));

        _hero.Position = new Vec2(0, -4);
        _world.Commands.Enqueue(Command.Attack(_hero.Id, _enemy.Id));
        Run(1);
        Cast(Smite, target: _enemy);
        Run(60);
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.Attack));
        Assert.That(Lost, Is.GreaterThanOrEqualTo(100f));
    }

    [Test]
    public void A_recall_is_not_taken_up_again_after_a_cast_but_a_key_that_does_nothing_leaves_it()
    {
        _hero.Role = UnitRole.Claimant;
        Cast(Boulder);
        Run(1);
        _world.Commands.Enqueue(Command.Recall(_hero.Id));
        Run(1);
        Cast(Boulder);
        Run(8);
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.Recall));
        Cast(Ward);
        Run(1);
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.None));
    }

    // ---------------- During a wind-up ----------------

    [Test]
    public void A_click_during_a_wind_up_does_not_break_it_and_the_last_one_counts()
    {
        Cast(Smite, target: _enemy);
        Run(2);
        Walk(-5);
        Run(2);
        Walk(5);
        Run(11);
        Assert.That(_hero.Position.X, Is.EqualTo((11 - 2) * 0.06f).Within(1e-4f), "slowly there, and slowly back");
        Assert.That(Lost, Is.Zero);
        Run(1); // 15 ticks after the start
        Assert.That(Lost, Is.EqualTo(100f));
        Assert.That(_hero.Position.X, Is.EqualTo(0.64f).Within(1e-4f), "a whole step on the tick it ends");
        Run(9);
        Assert.That(_hero.Position.X, Is.EqualTo(1.54f).Within(1e-4f));
    }

    [Test]
    public void A_walk_goes_on_after_a_wind_up()
    {
        Walk(5);
        Run(5);
        Cast(Smite, target: _enemy);
        Run(16);
        Assert.That(Lost, Is.EqualTo(100f));
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.Move));
        Assert.That(_hero.Position.X, Is.EqualTo(0.5f + 15 * 0.06f + 0.1f).Within(1e-4f));
    }

    [Test]
    public void Stop_ends_a_wind_up_and_all_that_waits_and_costs_nothing()
    {
        Walk(5);
        Run(1);
        Cast(Smite, target: _enemy);
        Run(3);
        Walk(-5);
        Cast(Ward);
        Run(1);
        _world.Commands.Enqueue(Command.Stop(_hero.Id));
        Vec2 at = _hero.Position;
        Run(30);
        Assert.That(Lost, Is.Zero);
        Assert.That(_hero.Resource, Is.EqualTo(1000f));
        Assert.That(_hero.Shields.Total, Is.Zero);
        Assert.That(_hero.Position, Is.EqualTo(at));
    }

    [Test]
    public void A_key_during_a_wind_up_goes_off_after_it_however_early_and_never_breaks_it()
    {
        Cast(Smite, target: _enemy);
        Run(2);
        Cast(Boulder, _enemy.Position);
        Run(14);
        Assert.That(Lost, Is.EqualTo(100f), "the first");
        Run(1);
        Assert.That(Lost, Is.EqualTo(150f), "then the second");
    }

    [Test]
    public void A_key_during_a_wind_up_waits_as_long_again_after_it()
    {
        Cast(Boulder, new Vec2(-5, 0));
        Run(1);
        long readyAt = Ready(Boulder);
        Run(readyAt - _world.Tick - 20);
        Cast(Smite, target: _enemy);
        Run(1); // goes off three ticks before the boulder is ready
        Cast(Boulder, _enemy.Position);
        Run(18);
        Assert.That(Lost, Is.EqualTo(100f));
        Run(1);
        Assert.That(Lost, Is.EqualTo(150f));
        Assert.That(Ready(Boulder), Is.EqualTo(readyAt + 120));
    }

    [Test]
    public void What_comes_after_a_cast_outlives_neither_the_cast_nor_a_new_order_but_does_another_cast()
    {
        _hero.Position = new Vec2(0, -9);
        _world.Commands.Enqueue(Command.Attack(_hero.Id, _enemy.Id));
        Run(1);
        Cast(Smite, target: _enemy);
        Run(1);
        Assert.That((_hero.Order.Type, _hero.AfterCast.Type), Is.EqualTo((OrderType.Cast, OrderType.Attack)), "walking into range");
        Cast(Ward);
        Run(1);
        Assert.That((_hero.Order.Type, _hero.AfterCast.Type), Is.EqualTo((OrderType.Attack, OrderType.None)), "the other cast went off");
        Cast(Smite, target: _enemy);
        Run(1);
        Walk(-5, -9);
        Run(1);
        Assert.That((_hero.Order.Type, _hero.AfterCast.Type), Is.EqualTo((OrderType.Move, OrderType.None)));
    }

    [Test]
    public void The_same_key_again_during_its_wind_up_casts_once()
    {
        for (int i = 0; i < 16; i++)
        {
            Cast(Smite, target: _enemy);
            Run(1);
        }
        Run(60);
        Assert.That(Lost, Is.EqualTo(100f));
        Assert.That(_hero.Resource, Is.EqualTo(980f));
    }

    [Test]
    public void A_wind_up_that_is_broken_leaves_the_unit_with_what_it_was_told_since()
    {
        Cast(Smite, target: _enemy);
        Run(2);
        Walk(5);
        Run(1);
        Stun(3);
        Run(20);
        Assert.That(Lost, Is.Zero);
        Assert.That(_hero.Position.X, Is.GreaterThan(1f));
    }

    [Test]
    public void Nothing_waits_beyond_death()
    {
        Cast(Smite, target: _enemy);
        Run(2);
        Walk(5);
        Cast(Boulder, _enemy.Position);
        Run(1);
        Assert.That((_hero.AfterCast.Type, _hero.HeldCast.IsActive), Is.EqualTo((OrderType.Move, true)));
        _world.Combat.Deal(_enemy, _hero, DamageType.True, 5000f);
        Run(1);
        Assert.That((_hero.Order.Type, _hero.AfterCast.Type, _hero.HeldCast.IsActive, _hero.Casting.IsActive), Is.EqualTo((OrderType.None, OrderType.None, false, false)));
    }

    [Test]
    public void What_waits_is_part_of_the_state_hash()
    {
        // The same tick each time: only what waits differs.
        ulong After(params Action[] orders)
        {
            SetUp();
            Cast(Smite, target: _enemy);
            Run(2);
            foreach (Action order in orders) order();
            Run(1);
            return new StateHasher().Hash(_world);
        }

        ulong[] hashes =
        {
            After(), After(() => Cast(Ward)), After(() => Cast(Boulder)), After(() => Walk(5)), After(() => Walk(4)),
            After(() => Walk(5), () => Cast(Ward)), After(() => Cast(Ward), () => Walk(5)),
        };
        Assert.That(hashes, Is.Unique);
    }

    [Test]
    public void Waiting_allocates_nothing()
    {
        _enemy.Stats.SetBase(StatId.MaxHealth, 1e9f);
        _enemy.RestoreFullHealth();
        _hero.Stats.SetBase(StatId.MaxResource, 1e9f);
        _hero.RestoreFullResource();
        Assert.That(Allocations.Fewest(() =>
        {
            for (int i = 0; i < 30; i++)
            {
                Cast(Smite, target: _enemy);
                Walk(i % 2);
                Cast(Boulder, _enemy.Position);
                Run(10);
            }
        }), Is.Zero);
    }
}
