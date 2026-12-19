using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Abilities;

public class DisplacementEffectsTests
{
    private World _world = null!;
    private Match _match = null!;
    private Unit _caster = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 32, seed: 1);
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new MovementSystem(), new AttackSystem() });
        _caster = Spawn(TeamId.Team1, Vec2.Zero);
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, 3);
        u.Stats.SetBase(StatId.AttackDamage, 50);
        u.Stats.SetBase(StatId.AttackSpeed, 1);
        u.Stats.SetBase(StatId.AttackRange, 1.5f);
        u.RestoreFullHealth();
        return u;
    }

    private static IEffect Effect(string effectJson, string targeting = "{ \"type\": \"Point\", \"range\": 10 }")
    {
        string json = "{ \"schema\": 1, \"abilities\": [ { \"id\": \"test.ability\", \"maxRank\": 5, \"targeting\": " +
                      targeting + ", \"cooldown\": 1, \"effects\": [ " + effectJson + " ] } ] }";
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        return AbilityLibrary.Load(json, registry).Get("test.ability").Effects[0];
    }

    private void Cast(IEffect effect, Vec2 point, Unit? target = null, Unit? caster = null) =>
        effect.Apply(new EffectContext(_world, caster ?? _caster, 1, point, target));

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    // 30 m/s at 30 ticks/s = 1 m per tick: easy to count.
    private const string Dash4 = "{ \"type\": \"Dash\", \"distance\": 4, \"speed\": 30 }";
    private const string Push3 = "{ \"type\": \"Knockback\", \"distance\": 3, \"speed\": 30, \"area\": { \"shape\": \"Circle\", \"radius\": 3 } }";

    private static void AssertAt(Unit u, float x, float y)
    {
        Assert.That(u.Position.X, Is.EqualTo(x).Within(1e-4f), "x");
        Assert.That(u.Position.Y, Is.EqualTo(y).Within(1e-4f), "y");
    }

    [Test]
    public void Dash_moves_the_caster_over_time_at_its_speed()
    {
        Cast(Effect(Dash4), new Vec2(10, 0));

        Run(1);
        AssertAt(_caster, 1, 0);
        Run(3);
        AssertAt(_caster, 4, 0);
        Assert.That(_caster.Displacement.IsActive, Is.False);
        Run(5);
        AssertAt(_caster, 4, 0); // stays put afterwards
    }

    [Test]
    public void Dash_stops_on_a_closer_aimed_point_and_faces_its_direction()
    {
        Cast(Effect(Dash4), new Vec2(0, 2.5f));
        Run(10);
        AssertAt(_caster, 0, 2.5f);
        Assert.That(_caster.Facing, Is.EqualTo(new Vec2(0, 1)));
    }

    [Test]
    public void Full_mode_dash_travels_the_whole_distance_even_past_the_aimed_point()
    {
        Cast(Effect("{ \"type\": \"Dash\", \"distance\": 4, \"speed\": 30, \"mode\": \"Full\" }"), new Vec2(-1, 0));
        Run(10);
        AssertAt(_caster, -4, 0);
    }

    [Test]
    public void Dash_at_a_unit_stops_touching_it()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(3, 0));
        Cast(Effect(Dash4, "{ \"type\": \"Unit\", \"range\": 10 }"), enemy.Position, enemy);
        Run(10);
        AssertAt(_caster, 2, 0); // radii 0.5 + 0.5
    }

    [Test]
    public void Dash_aimed_at_own_position_uses_facing()
    {
        _caster.Facing = new Vec2(-1, 0);
        Cast(Effect("{ \"type\": \"Dash\", \"distance\": 2, \"speed\": 30, \"mode\": \"Full\" }"), _caster.Position);
        Run(5);
        AssertAt(_caster, -2, 0);
    }

    [Test]
    public void Move_order_pauses_during_a_dash_and_resumes_after()
    {
        _world.Commands.Enqueue(Command.Move(_caster.Id, new Vec2(0, 10)));
        Run(1);
        Vec2 start = _caster.Position;

        Cast(Effect(Dash4), start + new Vec2(10, 0));
        Run(4);
        AssertAt(_caster, 4, start.Y); // only the dash moved it
        Assert.That(_caster.Order.Type, Is.EqualTo(OrderType.Move));

        Run(1);
        Assert.That(_caster.Position.Y, Is.GreaterThan(start.Y)); // walking again
    }

    [Test]
    public void Knockback_pushes_enemies_away_from_the_caster_and_leaves_allies()
    {
        Unit east = Spawn(TeamId.Team2, new Vec2(2, 0));
        Unit north = Spawn(TeamId.Team2, new Vec2(0, 1));
        Unit ally = Spawn(TeamId.Team1, new Vec2(-2, 0));
        Unit far = Spawn(TeamId.Team2, new Vec2(10, 0));

        Cast(Effect(Push3), _caster.Position);
        Run(1);
        AssertAt(east, 3, 0);
        Run(5);
        AssertAt(east, 5, 0);
        AssertAt(north, 0, 4);
        AssertAt(ally, -2, 0);
        AssertAt(far, 10, 0);
        AssertAt(_caster, 0, 0);
    }

    [Test]
    public void Knockback_from_point_pushes_away_from_the_blast_centre()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(5, 1));
        Cast(Effect("{ \"type\": \"Knockback\", \"distance\": 2, \"speed\": 30, \"from\": \"Point\", \"area\": { \"shape\": \"Circle\", \"radius\": 2 } }"),
            new Vec2(5, 0));
        Run(5);
        AssertAt(enemy, 5, 3);
    }

    [Test]
    public void Knockback_interrupts_a_dash_and_blocks_new_dashes()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(10, 0));
        Cast(Effect(Dash4), new Vec2(10, 10), caster: enemy); // enemy dashes north
        Run(1);
        AssertAt(enemy, 10, 1);

        Cast(Effect("{ \"type\": \"Knockback\", \"distance\": 3, \"speed\": 30 }", "{ \"type\": \"Unit\", \"range\": 20 }"), enemy.Position, enemy);
        Cast(Effect(Dash4), new Vec2(10, 10), caster: enemy); // refused: being knocked back
        Assert.That(enemy.Displacement.Kind, Is.EqualTo(DisplacementKind.Knockback));

        Run(10);
        Vec2 pushed = new Vec2(10, 1) + new Vec2(10, 1).Normalized * 3f;
        AssertAt(enemy, pushed.X, pushed.Y);
    }

    [Test]
    public void Displaced_units_cannot_auto_attack()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(1.5f, 0));
        _world.Commands.Enqueue(Command.Attack(enemy.Id, _caster.Id));
        Run(3); // winding up (0.25 s = 8 ticks)
        Assert.That(enemy.AutoAttack.IsWindingUp, Is.True);

        Cast(Effect("{ \"type\": \"Knockback\", \"distance\": 0.5, \"speed\": 1 }", "{ \"type\": \"Unit\", \"range\": 5 }"), enemy.Position, enemy);
        Run(14); // knocked back for 15 ticks, still in range
        Assert.That(enemy.AutoAttack.IsWindingUp, Is.False);
        Assert.That(_caster.Health, Is.EqualTo(1000f));

        Run(25); // free again; the cancelled cycle's cooldown (1 s) still runs out first, then it winds up and lands
        Assert.That(_caster.Health, Is.LessThan(1000f));
    }

    [Test]
    public void Despawn_clears_displacement()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(2, 0));
        Cast(Effect(Push3), _caster.Position);
        _world.Units.Despawn(enemy.Id);
        Assert.That(enemy.Displacement.IsActive, Is.False);
    }

    [Test]
    public void Displacement_is_part_of_the_state_hash()
    {
        var hasher = new StateHasher();
        ulong before = hasher.Hash(_world);
        _caster.Displacement.Start(DisplacementKind.Dash, new Vec2(1, 0), 10, 1);
        Assert.That(hasher.Hash(_world), Is.Not.EqualTo(before));
    }

    [Test]
    public void Invalid_starts_are_refused()
    {
        Displacement d = _caster.Displacement;
        Assert.That(d.Start(DisplacementKind.Dash, Vec2.Zero, 10, 1), Is.False);
        Assert.That(d.Start(DisplacementKind.Dash, new Vec2(1, 0), 0, 1), Is.False);
        Assert.That(d.Start(DisplacementKind.Dash, new Vec2(1, 0), 10, float.NaN), Is.False);
        Assert.That(d.Start(DisplacementKind.None, new Vec2(1, 0), 10, 1), Is.False);
        Assert.That(d.IsActive, Is.False);
    }

    [TestCase("{ \"type\": \"Dash\", \"distance\": 0, \"speed\": 10 }", "distance")]
    [TestCase("{ \"type\": \"Dash\", \"distance\": 3 }", "speed")]
    [TestCase("{ \"type\": \"Dash\", \"distance\": 3, \"speed\": 10, \"mode\": \"Blink\" }", "Blink")]
    [TestCase("{ \"type\": \"Knockback\", \"distance\": 3, \"speed\": -1 }", "speed")]
    [TestCase("{ \"type\": \"Knockback\", \"distance\": 3, \"speed\": 10, \"from\": \"Sky\" }", "Sky")]
    public void Bad_displacement_data_is_reported(string effectJson, string expectedInMessage)
    {
        var ex = Assert.Throws<ContentException>(() => Effect(effectJson));
        Assert.That(ex!.Message, Does.Contain(expectedInMessage));
    }

    [Test]
    public void Dashes_and_knockbacks_allocate_nothing()
    {
        for (int i = 0; i < 20; i++) Spawn(TeamId.Team2, new Vec2(1 + i % 5, i / 5));
        IEffect dash = Effect(Dash4);
        IEffect push = Effect("{ \"type\": \"Knockback\", \"distance\": 1, \"speed\": 30, \"area\": { \"shape\": \"Circle\", \"radius\": 50 } }");
        Cast(dash, new Vec2(1, 1));
        Cast(push, Vec2.Zero);
        Run(5);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++)
        {
            Cast(dash, new Vec2(i % 3, 1));
            Cast(push, _caster.Position);
            Run(2);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }
}
