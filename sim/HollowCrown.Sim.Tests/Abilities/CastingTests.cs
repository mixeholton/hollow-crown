using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Abilities;

public class CastingTests
{
    // Slot layout used by every test.
    private const int Ward = 0, Smite = 1, Boulder = 2, Bolt = 3, Mend = 4;

    private const string Library = """
    { "schema": 1, "abilities": [
      { "id": "test.ward", "maxRank": 3, "targeting": { "type": "Self" }, "cooldown": [10, 8, 6], "cost": 40,
        "effects": [ { "type": "Shield", "amount": [100, 200, 300], "duration": 5 } ] },
      { "id": "test.smite", "targeting": { "type": "Unit", "range": 4 }, "castTime": 0.5, "cooldown": 6, "cost": 20,
        "effects": [ { "type": "Damage", "damageType": "True", "amount": 100 } ] },
      { "id": "test.boulder", "targeting": { "type": "Point", "range": 6 }, "cooldown": 4,
        "effects": [ { "type": "Damage", "damageType": "True", "amount": 50, "area": { "shape": "Circle", "radius": 1.5 } } ] },
      { "id": "test.bolt", "targeting": { "type": "Direction", "range": 10 }, "cooldown": 2,
        "effects": [ { "type": "SpawnProjectile", "speed": 30, "range": 10, "width": 1,
                       "onHit": [ { "type": "Damage", "damageType": "True", "amount": 70 } ] } ] },
      { "id": "test.mend", "targeting": { "type": "Unit", "range": 5, "filter": "Ally" }, "cooldown": 3,
        "effects": [ { "type": "Heal", "amount": 100 } ] }
    ] }
    """;

    private World _world = null!;
    private Match _match = null!;
    private Unit _hero = null!;
    private AbilityLibrary _library = null!;

    [SetUp]
    public void SetUp()
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        _library = AbilityLibrary.Load(Library, registry);

        _world = new World(unitCapacity: 16, seed: 1);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
            new ProjectileSystem(), new AreaSystem(),
        });
        _hero = Spawn(TeamId.Team1, Vec2.Zero);
        _hero.Stats.SetBase(StatId.MaxResource, 100);
        _hero.RestoreFullResource();
        string[] ids = { "test.ward", "test.smite", "test.boulder", "test.bolt", "test.mend" };
        for (int slot = 0; slot < ids.Length; slot++)
        {
            _hero.Abilities.Assign(slot, _library.Get(ids[slot]));
            _hero.Abilities.Learn(slot);
        }
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, 3); // 0.1 m per tick
        u.RestoreFullHealth();
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private void Cast(int slot, Vec2 point = default, Unit? target = null) =>
        _world.Commands.Enqueue(Command.Cast(_hero.Id, slot, point, target?.Id ?? UnitId.None));

    private static float Lost(Unit u) => 1000f - u.Health;

    // ---------------- Instant casts, cost, cooldown, rank ----------------

    [Test]
    public void Instant_cast_goes_off_the_same_tick_and_pays_cost_and_cooldown()
    {
        Cast(Ward);
        Run(1);
        Assert.That(_hero.Shields.Total, Is.EqualTo(100f));
        Assert.That(_hero.Resource, Is.EqualTo(60f));
        Assert.That(_hero.Abilities[Ward].ReadyAtTick, Is.EqualTo(_world.Tick + 300));
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.None));
    }

    [Test]
    public void Ability_is_castable_again_exactly_when_its_cooldown_ends()
    {
        Cast(Boulder, new Vec2(3, 0));
        Run(1);
        long readyAt = _hero.Abilities[Boulder].ReadyAtTick; // 4 s = 120 ticks later

        Run((int)(readyAt - _world.Tick) - 2);
        Cast(Boulder, new Vec2(3, 0));
        Run(1); // tick readyAt - 1: not yet
        Assert.That(_hero.Abilities[Boulder].ReadyAtTick, Is.EqualTo(readyAt));

        Run(1); // tick readyAt: goes off (it waited: InputBufferTests)
        Assert.That(_hero.Abilities[Boulder].ReadyAtTick, Is.EqualTo(readyAt + 120));
    }

    [Test]
    public void Ability_haste_shortens_cooldowns()
    {
        _hero.Stats.SetBase(StatId.AbilityHaste, 100);
        Cast(Boulder, new Vec2(3, 0));
        Run(1);
        Assert.That(_hero.Abilities[Boulder].ReadyAtTick - _world.Tick, Is.EqualTo(60)); // 4 s × 100/200
    }

    [Test]
    public void Rank_sets_effect_values_and_cooldown_and_caps_at_max_rank()
    {
        Assert.That(_hero.Abilities.Learn(Ward), Is.True);
        Assert.That(_hero.Abilities.Learn(Ward), Is.True);
        Assert.That(_hero.Abilities.Learn(Ward), Is.False);
        Assert.That(_hero.Abilities[Ward].Rank, Is.EqualTo(3));

        Cast(Ward);
        Run(1);
        Assert.That(_hero.Shields.Total, Is.EqualTo(300f));
        Assert.That(_hero.Abilities[Ward].ReadyAtTick - _world.Tick, Is.EqualTo(180)); // 6 s
    }

    [Test]
    public void Unlearned_ability_or_missing_resource_cannot_be_cast()
    {
        _hero.Abilities.Assign(Ward, _library.Get("test.ward")); // back to rank 0
        Cast(Ward);
        Run(1);
        Assert.That(_hero.Shields.Total, Is.Zero);

        _hero.Abilities.Learn(Ward);
        _hero.AddResource(-61);
        Cast(Ward);
        Run(1);
        Assert.That(_hero.Shields.Total, Is.Zero);
        Assert.That(_hero.Resource, Is.EqualTo(39f));
    }

    // ---------------- Range and targeting ----------------

    [Test]
    public void Out_of_range_unit_target_makes_the_caster_walk_until_the_target_edge_is_in_range()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(6.5f, 0)); // edge 6.0; range 4 → walk 2 m = 20 ticks
        Cast(Smite, target: enemy);
        Run(21);
        Assert.That(_hero.Position.X, Is.EqualTo(2f).Within(1e-4f));
        Assert.That(_hero.Casting.IsActive, Is.True);
        Run(15); // 0.5 s wind-up
        Assert.That(Lost(enemy), Is.EqualTo(100f));
    }

    [Test]
    public void Two_casters_walking_into_range_of_each_other_stop_at_mirror_image_points()
    {
        // Each judges the range from where the other stood when the tick began, as a chase does; judged from where
        // the earlier slot has just walked, the later caster would take a shorter last step.
        Unit west = Spawn(TeamId.Team1, Vec2.Zero), east = Spawn(TeamId.Team2, new Vec2(10.05f, 0));
        foreach (Unit u in new[] { west, east })
        {
            u.Stats.SetBase(StatId.MaxResource, 100);
            u.RestoreFullResource();
            u.Abilities.Assign(Smite, _library.Get("test.smite"));
            u.Abilities.Learn(Smite);
        }
        _world.Commands.Enqueue(Command.Cast(west.Id, Smite, default, east.Id));
        _world.Commands.Enqueue(Command.Cast(east.Id, Smite, default, west.Id));

        Run(40);

        Assert.That(west.Casting.IsActive && east.Casting.IsActive, Is.True, "both reached range and began the wind-up");
        Assert.That(west.Position.X, Is.EqualTo(10.05f - east.Position.X).Within(1e-4f));
    }

    [Test]
    public void Out_of_range_point_makes_the_caster_walk_but_direction_casts_never_walk()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(10, 0));
        Cast(Boulder, new Vec2(10, 0)); // range 6
        Run(42);
        Assert.That(_hero.Position.X, Is.EqualTo(4f).Within(1e-4f));
        Assert.That(Lost(enemy), Is.EqualTo(50f));

        Vec2 before = _hero.Position;
        Cast(Bolt, new Vec2(100, 0));
        Run(15);
        Assert.That(_hero.Position, Is.EqualTo(before));
        Assert.That(Lost(enemy), Is.EqualTo(120f), "bolt flew and hit");
    }

    [Test]
    public void A_caster_micrometres_short_of_range_far_from_the_origin_still_casts()
    {
        // Found by a bot at the Gaoler pit: 2.4 µm short at x = 75, a step that small is lost to float precision,
        // so the caster neither moved nor cast, and the order hung for good.
        _hero.Position = new Vec2(75.251f, 27.86f);
        Unit enemy = Spawn(TeamId.Team2, new Vec2(81.25f, 27.75f));
        float gap = Vec2.Distance(_hero.Position, enemy.Position) - 6f;
        Assert.That(gap, Is.GreaterThan(0f).And.LessThan(1e-5f), "the case as found");
        Cast(Boulder, enemy.Position); // range 6
        Run(3);
        Assert.That(Lost(enemy), Is.EqualTo(50f));
    }

    [Test]
    public void Unit_targets_must_match_the_filter()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(2, 0));
        Unit ally = Spawn(TeamId.Team1, new Vec2(0, 2));
        _world.Combat.Deal(null, ally, DamageType.True, 300);
        _world.Combat.Deal(null, enemy, DamageType.True, 300);

        Cast(Mend, target: enemy);
        Run(1);
        Assert.That(enemy.Health, Is.EqualTo(700f));
        Cast(Mend, target: ally);
        Run(1);
        Assert.That(ally.Health, Is.EqualTo(800f));

        Cast(Smite, target: ally);
        Run(20);
        Assert.That(ally.Health, Is.EqualTo(800f));
    }

    // ---------------- Wind-ups and interrupts ----------------

    [Test]
    public void Wind_up_lasts_exactly_the_cast_time_and_the_caster_stands_still_facing_the_target()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(0, 3));
        Cast(Smite, target: enemy);
        Run(1);
        Assert.That(_hero.Casting.IsActive, Is.True);
        Assert.That(_hero.Facing, Is.EqualTo(new Vec2(0, 1)));
        Run(14);
        Assert.That(Lost(enemy), Is.Zero);
        Run(1); // 15 ticks after the start
        Assert.That(Lost(enemy), Is.EqualTo(100f));
        Assert.That(_hero.Resource, Is.EqualTo(80f));
        Assert.That(_hero.Position, Is.EqualTo(Vec2.Zero));
    }

    [Test]
    public void Stun_during_the_wind_up_cancels_it_and_costs_nothing()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(0, 3));
        Cast(Smite, target: enemy);
        Run(5);
        _hero.ApplyStatus(StatusKind.Stun, _world.NewModifierSource(), enemy.Id, _world.Tick, 3);
        Run(30);
        Assert.That(Lost(enemy), Is.Zero);
        Assert.That(_hero.Resource, Is.EqualTo(100f));
        Assert.That(_hero.Abilities[Smite].IsReady(_world.Tick), Is.True);
        Assert.That(_hero.Casting.IsActive, Is.False);
    }

    [Test]
    public void Silence_blocks_starting_a_cast()
    {
        _hero.ApplyStatus(StatusKind.Silence, _world.NewModifierSource(), UnitId.None, _world.Tick, 60);
        Cast(Ward);
        Run(1);
        Assert.That(_hero.Shields.Total, Is.Zero);
    }

    [Test]
    public void Stop_cancels_the_wind_up_and_a_move_does_not()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(0, 3));
        Cast(Smite, target: enemy);
        Run(5);
        _world.Commands.Enqueue(Command.Stop(_hero.Id));
        Run(30);
        Assert.That(Lost(enemy), Is.Zero);

        Cast(Smite, target: enemy);
        Run(5);
        _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(-5, 0)));
        Run(30);
        Assert.That(Lost(enemy), Is.EqualTo(100f));
        Assert.That(_hero.Position.X, Is.LessThan(0f));
    }

    [Test]
    public void Target_dying_during_the_wind_up_cancels_it()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(0, 3));
        Cast(Smite, target: enemy);
        Run(5);
        _world.Combat.Deal(null, enemy, DamageType.True, 5000);
        Run(20);
        Assert.That(_hero.Resource, Is.EqualTo(100f));
        Assert.That(_hero.Casting.IsActive, Is.False);
    }

    [Test]
    public void Dead_units_cannot_cast()
    {
        _world.Combat.Deal(null, _hero, DamageType.True, 5000);
        Cast(Ward);
        Run(1);
        Assert.That(_hero.Shields.Total, Is.Zero);
    }

    // ---------------- Commands, hashing, allocations ----------------

    [Test]
    public void Malformed_cast_commands_are_rejected()
    {
        long rejected = _world.Commands.Rejected;
        _world.Commands.Enqueue(Command.Cast(_hero.Id, 6, Vec2.Zero));
        _world.Commands.Enqueue(Command.Cast(_hero.Id, -1, Vec2.Zero));
        _world.Commands.Enqueue(Command.Cast(_hero.Id, Boulder, new Vec2(float.NaN, 0)));
        _world.Commands.Enqueue(Command.Cast(_hero.Id, 5, Vec2.Zero)); // empty slot
        Run(1);
        Assert.That(_world.Commands.Rejected - rejected, Is.EqualTo(4));
    }

    [Test]
    public void Abilities_casting_and_resource_are_part_of_the_state_hash()
    {
        var hasher = new StateHasher();
        ulong a = hasher.Hash(_world);
        _hero.Abilities.Learn(Ward);
        ulong b = hasher.Hash(_world);
        _hero.AddResource(-95);
        ulong c = hasher.Hash(_world);
        Assert.That(new[] { a, b, c }, Is.Unique);
    }

    [Test]
    public void Casting_allocates_nothing()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(0, 3));
        enemy.Stats.SetBase(StatId.MaxHealth, 1e9f);
        enemy.RestoreFullHealth();
        _hero.Stats.SetBase(StatId.AbilityHaste, 1e6f);
        _hero.Stats.SetBase(StatId.MaxResource, 1e9f);
        _hero.RestoreFullResource();
        Cast(Bolt, new Vec2(0, 5));
        Run(20);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++)
        {
            Cast(i % 2 == 0 ? Bolt : Boulder, new Vec2(0, 3));
            Run(1);
            Cast(Smite, target: enemy);
            Run(17);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
        Assert.That(enemy.Health, Is.LessThan(1e9f), "the casts really happened");
    }
}
