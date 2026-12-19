using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Abilities;

public class SpawnEffectsTests
{
    private World _world = null!;
    private Match _match = null!;
    private Unit _caster = null!;

    // 30 m/s = 1 m per tick.
    private const string Bolt = "{ \"type\": \"SpawnProjectile\", \"speed\": 30, \"range\": 10, \"width\": 1, " +
                                "\"onHit\": [ { \"type\": \"Damage\", \"damageType\": \"True\", \"amount\": 100 } ] }";

    private const string Fire = "{ \"type\": \"SpawnArea\", \"radius\": 2, \"duration\": 3, \"interval\": 0.5, " +
                                "\"onPulse\": [ { \"type\": \"Damage\", \"damageType\": \"True\", \"amount\": 10 } ] }";

    [SetUp]
    public void SetUp() => Build(projectiles: 64);

    private void Build(int projectiles)
    {
        _world = new World(unitCapacity: 32, seed: 1, projectileCapacity: projectiles);
        _match = new Match(_world, new ISimSystem[]
        {
            new CommandSystem(), new MovementSystem(), new AttackSystem(), new ProjectileSystem(), new AreaSystem(), new StatusSystem(),
        });
        _caster = Spawn(TeamId.Team1, Vec2.Zero);
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, 3);
        u.RestoreFullHealth();
        return u;
    }

    private static IEffect Effect(string effectJson, int maxRank = 5) =>
        AbilityLibrary.Load(Ability(effectJson, maxRank), Registry()).Get("test.ability").Effects[0];

    private static string Ability(string effectJson, int maxRank = 5) =>
        "{ \"schema\": 1, \"abilities\": [ { \"id\": \"test.ability\", \"maxRank\": " + maxRank +
        ", \"targeting\": { \"type\": \"Point\", \"range\": 10 }, \"cooldown\": 1, \"effects\": [ " + effectJson + " ] } ] }";

    private static EffectRegistry Registry()
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        return registry;
    }

    private void Cast(IEffect effect, Vec2 point, Unit? caster = null) =>
        effect.Apply(new EffectContext(_world, caster ?? _caster, 1, point, null));

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private static float Lost(Unit u) => 1000f - u.Health;

    // ---------------- Skillshots ----------------

    [Test]
    public void Skillshot_flies_at_its_speed_and_hits_when_it_reaches_the_unit()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(5, 0));
        Cast(Effect(Bolt), new Vec2(10, 0));

        Run(4); // launch tick + 3 m flown; body edge (radius + half width = 1 m) reached at x = 4
        Assert.That(Lost(enemy), Is.Zero);
        Run(1);
        Assert.That(Lost(enemy), Is.EqualTo(100f));
        Assert.That(_world.Projectiles.Count, Is.Zero);
    }

    [Test]
    public void Single_hit_skillshot_hits_the_first_unit_on_its_path_not_the_lowest_slot()
    {
        Unit far = Spawn(TeamId.Team2, new Vec2(3.4f, 0));
        Unit near = Spawn(TeamId.Team2, new Vec2(3, 0)); // both inside the same tick's sweep
        Cast(Effect(Bolt), new Vec2(10, 0));
        Run(10);
        Assert.That(Lost(near), Is.EqualTo(100f));
        Assert.That(Lost(far), Is.Zero);
    }

    [Test]
    public void Piercing_skillshot_hits_each_unit_once()
    {
        Unit a = Spawn(TeamId.Team2, new Vec2(2, 0));
        Unit b = Spawn(TeamId.Team2, new Vec2(4, 0.3f));
        Unit c = Spawn(TeamId.Team2, new Vec2(6, -0.3f));
        Unit d = Spawn(TeamId.Team2, new Vec2(8, 0));
        string pierce3 = Bolt.Replace("\"width\": 1,", "\"width\": 1, \"maxHits\": 3,");
        Cast(Effect(pierce3), new Vec2(10, 0));
        Run(20);
        Assert.That(new[] { Lost(a), Lost(b), Lost(c), Lost(d) }, Is.EqualTo(new[] { 100f, 100f, 100f, 0f }));
    }

    [Test]
    public void Skillshot_ignores_allies_the_caster_and_units_outside_its_width()
    {
        Unit ally = Spawn(TeamId.Team1, new Vec2(2, 0));
        Unit beside = Spawn(TeamId.Team2, new Vec2(4, 1.01f)); // 1.01 > 0.5 + 0.5
        Unit grazed = Spawn(TeamId.Team2, new Vec2(6, -0.99f));
        Cast(Effect(Bolt), new Vec2(10, 0));
        Run(20);
        Assert.That(Lost(ally), Is.Zero);
        Assert.That(Lost(_caster), Is.Zero);
        Assert.That(Lost(beside), Is.Zero);
        Assert.That(Lost(grazed), Is.EqualTo(100f));
    }

    [Test]
    public void Skillshot_vanishes_at_the_end_of_its_range()
    {
        Unit beyond = Spawn(TeamId.Team2, new Vec2(11.1f, 0)); // reach = range 10 + half width 0.5 + radius 0.5 = 11
        Cast(Effect(Bolt), new Vec2(1, 0));
        Run(11);
        Assert.That(_world.Projectiles.Count, Is.Zero);
        Run(5);
        Assert.That(Lost(beyond), Is.Zero);
    }

    [Test]
    public void Skillshot_effects_compose_damage_and_knockback()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(3, 0));
        IEffect hook = Effect("{ \"type\": \"SpawnProjectile\", \"speed\": 30, \"range\": 10, \"width\": 1, \"onHit\": [" +
                              " { \"type\": \"Damage\", \"damageType\": \"Physical\", \"amount\": 50 }," +
                              " { \"type\": \"Knockback\", \"distance\": 2, \"speed\": 30 } ] }");
        Cast(hook, new Vec2(10, 0));
        Run(15);
        Assert.That(Lost(enemy), Is.GreaterThan(0f));
        Assert.That(enemy.Position.X, Is.EqualTo(5f).Within(1e-4f));
    }

    [Test]
    public void Skillshot_aimed_at_the_casters_feet_flies_where_it_faces()
    {
        _caster.Facing = new Vec2(0, -1);
        Unit south = Spawn(TeamId.Team2, new Vec2(0, -4));
        Cast(Effect(Bolt), _caster.Position);
        Run(10);
        Assert.That(Lost(south), Is.EqualTo(100f));
    }

    [Test]
    public void Skillshot_fizzles_when_its_caster_is_removed_from_the_match()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(5, 0));
        Unit other = Spawn(TeamId.Team1, new Vec2(0, 0));
        Cast(Effect(Bolt), new Vec2(10, 0), caster: other);
        Run(2);
        _world.Units.Despawn(other.Id);
        Run(10);
        Assert.That(Lost(enemy), Is.Zero);
        Assert.That(_world.Projectiles.Count, Is.Zero);
    }

    [Test]
    public void Full_projectile_pool_drops_and_counts_the_launch()
    {
        Build(projectiles: 1);
        IEffect bolt = Effect(Bolt);
        Cast(bolt, new Vec2(10, 0));
        Cast(bolt, new Vec2(10, 0));
        Assert.That(_world.Projectiles.Count, Is.EqualTo(1));
        Assert.That(_world.Projectiles.Dropped, Is.EqualTo(1));
    }

    // ---------------- Ground areas ----------------

    [Test]
    public void Area_pulses_every_interval_for_its_duration_then_disappears()
    {
        Unit inside = Spawn(TeamId.Team2, new Vec2(5, 1));
        Unit outside = Spawn(TeamId.Team2, new Vec2(8, 0));
        Unit ally = Spawn(TeamId.Team1, new Vec2(5, 0));
        Cast(Effect(Fire), new Vec2(5, 0));

        Run(1);
        Assert.That(Lost(inside), Is.EqualTo(10f));
        Run(200);
        Assert.That(Lost(inside), Is.EqualTo(60f)); // 3 s / 0.5 s = 6 pulses
        Assert.That(Lost(outside), Is.Zero);
        Assert.That(Lost(ally), Is.Zero);
        Assert.That(_world.Areas.Count, Is.Zero);
    }

    [Test]
    public void Area_with_a_delay_waits_before_its_first_pulse()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(5, 0));
        Cast(Effect(Fire.Replace("\"interval\": 0.5,", "\"interval\": 0.5, \"delay\": 1,")), new Vec2(5, 0));
        Run(30); // ticks 1–30: the first pulse is due at +30 ticks (1 s)
        Assert.That(Lost(enemy), Is.EqualTo(10f));
        Run(14); // next pulse is 15 ticks (0.5 s) after the first
        Assert.That(Lost(enemy), Is.EqualTo(10f));
        Run(200);
        Assert.That(Lost(enemy), Is.EqualTo(40f)); // pulses at 1, 1.5, 2, 2.5 s
    }

    [Test]
    public void Units_walking_in_are_hit_by_later_pulses()
    {
        Unit walker = Spawn(TeamId.Team2, new Vec2(10, 0));
        Cast(Effect(Fire), new Vec2(5, 0));
        Run(1);
        Assert.That(Lost(walker), Is.Zero);
        _world.Commands.Enqueue(Command.Move(walker.Id, new Vec2(5, 0)));
        Run(200);
        Assert.That(Lost(walker), Is.GreaterThan(0f).And.LessThan(60f));
    }

    [Test]
    public void Healing_area_affects_allies()
    {
        Unit ally = Spawn(TeamId.Team1, new Vec2(1, 0));
        _world.Combat.Deal(null, ally, DamageType.True, 500);
        IEffect grove = Effect("{ \"type\": \"SpawnArea\", \"radius\": 3, \"duration\": 2, \"interval\": 1, \"affects\": \"Allies\", " +
                               "\"onPulse\": [ { \"type\": \"Heal\", \"amount\": 50 } ] }");
        Cast(grove, Vec2.Zero);
        Run(100);
        Assert.That(ally.Health, Is.EqualTo(600f));
    }

    [Test]
    public void Area_ends_when_its_caster_is_removed_from_the_match()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(5, 0));
        Unit other = Spawn(TeamId.Team1, new Vec2(0, 0));
        Cast(Effect(Fire), new Vec2(5, 0), caster: other);
        Run(1);
        _world.Units.Despawn(other.Id);
        Run(100);
        Assert.That(Lost(enemy), Is.EqualTo(10f));
        Assert.That(_world.Areas.Count, Is.Zero);
    }

    // ---------------- Data, hashing, allocations ----------------

    [Test]
    public void Projectiles_and_areas_are_part_of_the_state_hash()
    {
        var hasher = new StateHasher();
        ulong empty = hasher.Hash(_world);
        Cast(Effect(Bolt), new Vec2(10, 0));
        ulong withBolt = hasher.Hash(_world);
        Cast(Effect(Fire), new Vec2(5, 0));
        Assert.That(withBolt, Is.Not.EqualTo(empty));
        Assert.That(hasher.Hash(_world), Is.Not.EqualTo(withBolt));
    }

    [TestCase("{ \"type\": \"SpawnProjectile\", \"speed\": 30, \"range\": 10, \"width\": 1, \"onHit\": [] }", "onHit")]
    [TestCase("{ \"type\": \"SpawnProjectile\", \"speed\": 30, \"range\": 10, \"width\": 1, \"maxHits\": 17, \"onHit\": [ { \"type\": \"Heal\", \"amount\": 1 } ] }", "maxHits")]
    [TestCase("{ \"type\": \"SpawnProjectile\", \"speed\": 30, \"range\": 10, \"width\": 1, \"onHit\": [ { \"type\": \"Explode\" } ] }", "onHit[0]")]
    [TestCase("{ \"type\": \"SpawnProjectile\", \"speed\": 30, \"range\": 10, \"width\": 1, \"onHit\": [ { \"type\": \"Heal\", \"amount\": 1, \"colour\": 1 } ] }", "colour")]
    [TestCase("{ \"type\": \"SpawnArea\", \"radius\": 2, \"duration\": 3, \"interval\": 0, \"onPulse\": [ { \"type\": \"Heal\", \"amount\": 1 } ] }", "interval")]
    [TestCase("{ \"type\": \"SpawnArea\", \"radius\": 2, \"duration\": 3, \"interval\": 1 }", "onPulse")]
    [TestCase("{ \"type\": \"SpawnArea\", \"radius\": 2, \"duration\": 3, \"interval\": 1, \"onPulse\": [ { \"type\": \"Heal\", \"amount\": [1, 2, 3] } ] }", "3 values")]
    public void Bad_spawn_data_is_reported_with_nested_paths(string effectJson, string expectedInMessage)
    {
        var ex = Assert.Throws<ContentException>(() => Effect(effectJson));
        Assert.That(ex!.Message, Does.Contain(expectedInMessage));
    }

    [Test]
    public void Nested_effects_use_the_cast_rank()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(3, 0));
        IEffect bolt = Effect("{ \"type\": \"SpawnProjectile\", \"speed\": 30, \"range\": 10, \"width\": 1, " +
                              "\"onHit\": [ { \"type\": \"Damage\", \"damageType\": \"True\", \"amount\": [10, 20, 30, 40, 50] } ] }");
        bolt.Apply(new EffectContext(_world, _caster, 3, new Vec2(10, 0), null));
        Run(10);
        Assert.That(Lost(enemy), Is.EqualTo(30f));
    }

    [Test]
    public void Skillshots_and_areas_allocate_nothing()
    {
        for (int i = 0; i < 20; i++)
        {
            Unit u = Spawn(TeamId.Team2, new Vec2(2 + i % 5, i / 5 - 2));
            u.Stats.SetBase(StatId.MaxHealth, 1e9f);
            u.RestoreFullHealth();
        }
        IEffect bolt = Effect(Bolt.Replace("\"width\": 1,", "\"width\": 1, \"maxHits\": 5,"));
        IEffect fire = Effect(Fire);
        Cast(bolt, new Vec2(10, 0));
        Cast(fire, new Vec2(4, 0));
        Run(10);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++)
        {
            Cast(bolt, new Vec2(10, i % 5 - 2));
            if (i % 20 == 0) Cast(fire, new Vec2(4, 0));
            Run(3);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }
}
