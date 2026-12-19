using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Abilities;

public class BasicEffectsTests
{
    private World _world = null!;
    private Unit _caster = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 32, seed: 1);
        _caster = Spawn(TeamId.Team1, Vec2.Zero);
        _caster.Stats.SetBase(StatId.AbilityPower, 100);
        _caster.Stats.SetBase(StatId.AttackDamage, 50);
    }

    private Unit Spawn(TeamId team, Vec2 at, float health = 1000)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, health);
        u.RestoreFullHealth();
        return u;
    }

    /// <summary>Loads a one-effect ability through the real loader and returns its effect.</summary>
    private static IEffect Effect(string effectJson, string targeting = "{ \"type\": \"Unit\", \"range\": 10 }", int maxRank = 5)
    {
        string json = "{ \"schema\": 1, \"abilities\": [ { \"id\": \"test.ability\", \"maxRank\": " + maxRank +
                      ", \"targeting\": " + targeting + ", \"cooldown\": 1, \"effects\": [ " + effectJson + " ] } ] }";
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        return AbilityLibrary.Load(json, registry).Get("test.ability").Effects[0];
    }

    private void Cast(IEffect effect, Vec2 point, Unit? target = null, int rank = 1) =>
        effect.Apply(new EffectContext(_world, _caster, rank, point, target));

    private static float Lost(Unit u) => u.Stats.Get(StatId.MaxHealth) - u.Health;

    [Test]
    public void Damage_adds_scaling_from_the_casters_stats()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(3, 0));
        IEffect fireball = Effect("{ \"type\": \"Damage\", \"damageType\": \"Magic\", \"amount\": 80, \"scaling\": { \"abilityPower\": 0.6 } }");

        Cast(fireball, enemy.Position, enemy);

        Assert.That(Lost(enemy), Is.EqualTo(140f).Within(1e-3f)); // 80 + 0.6 × 100
    }

    [Test]
    public void Damage_uses_the_cast_rank()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(3, 0));
        IEffect hit = Effect("{ \"type\": \"Damage\", \"damageType\": \"True\", \"amount\": [10, 20, 30, 40, 50] }");

        Cast(hit, enemy.Position, enemy, rank: 4);

        Assert.That(Lost(enemy), Is.EqualTo(40f));
    }

    [Test]
    public void Circle_area_hits_enemies_inside_including_those_touching_the_edge()
    {
        Unit inside = Spawn(TeamId.Team2, new Vec2(10, 1));
        Unit touching = Spawn(TeamId.Team2, new Vec2(12.4f, 0)); // centre 2.4 from point, radius 0.5 reaches into 2 m
        Unit outside = Spawn(TeamId.Team2, new Vec2(13, 0));
        Unit ally = Spawn(TeamId.Team1, new Vec2(10, 0));
        IEffect blast = Effect("{ \"type\": \"Damage\", \"damageType\": \"True\", \"amount\": 100, \"area\": { \"shape\": \"Circle\", \"radius\": 2 } }",
            targeting: "{ \"type\": \"Point\", \"range\": 15 }");

        Cast(blast, new Vec2(10, 0));

        Assert.That(Lost(inside), Is.EqualTo(100f));
        Assert.That(Lost(touching), Is.EqualTo(100f));
        Assert.That(Lost(outside), Is.Zero);
        Assert.That(Lost(ally), Is.Zero);
    }

    [Test]
    public void Line_area_hits_along_the_line_only()
    {
        Unit onLine = Spawn(TeamId.Team2, new Vec2(4, 0.4f));
        Unit atEnd = Spawn(TeamId.Team2, new Vec2(6.3f, 0)); // edge reaches the 6 m end
        Unit beyond = Spawn(TeamId.Team2, new Vec2(8, 0));
        Unit behind = Spawn(TeamId.Team2, new Vec2(-2, 0));
        Unit aside = Spawn(TeamId.Team2, new Vec2(3, 2));
        IEffect beam = Effect("{ \"type\": \"Damage\", \"damageType\": \"True\", \"amount\": 50, \"area\": { \"shape\": \"Line\", \"length\": 6, \"width\": 1 } }",
            targeting: "{ \"type\": \"Direction\", \"range\": 6 }");

        Cast(beam, new Vec2(1, 0)); // aim along +X

        Assert.That(Lost(onLine), Is.EqualTo(50f));
        Assert.That(Lost(atEnd), Is.EqualTo(50f));
        Assert.That(Lost(beyond), Is.Zero);
        Assert.That(Lost(behind), Is.Zero);
        Assert.That(Lost(aside), Is.Zero);
    }

    [Test]
    public void Neutral_monsters_count_as_enemies()
    {
        Unit monster = Spawn(TeamId.Neutral, new Vec2(1, 0));
        IEffect blast = Effect("{ \"type\": \"Damage\", \"damageType\": \"True\", \"amount\": 10, \"area\": { \"shape\": \"Circle\", \"radius\": 3 } }",
            targeting: "{ \"type\": \"Self\" }");

        Cast(blast, _caster.Position);

        Assert.That(Lost(monster), Is.EqualTo(10f));
        Assert.That(Lost(_caster), Is.Zero, "never hits the caster's own team");
    }

    [Test]
    public void Heal_restores_up_to_max_health_and_not_beyond()
    {
        Unit ally = Spawn(TeamId.Team1, new Vec2(1, 0));
        _world.Combat.Deal(null, ally, DamageType.True, 100);
        IEffect heal = Effect("{ \"type\": \"Heal\", \"amount\": 60, \"scaling\": { \"abilityPower\": 0.5 } }",
            targeting: "{ \"type\": \"Unit\", \"range\": 5, \"filter\": \"Ally\" }");

        Cast(heal, ally.Position, ally);

        Assert.That(ally.Health, Is.EqualTo(1000f), "110 heal on 100 missing health caps at max");
    }

    [Test]
    public void Heal_area_defaults_to_allies_including_the_caster()
    {
        _world.Combat.Deal(null, _caster, DamageType.True, 200);
        Unit ally = Spawn(TeamId.Team1, new Vec2(1, 0));
        _world.Combat.Deal(null, ally, DamageType.True, 200);
        Unit enemy = Spawn(TeamId.Team2, new Vec2(1, 1));
        _world.Combat.Deal(null, enemy, DamageType.True, 200);
        IEffect aura = Effect("{ \"type\": \"Heal\", \"amount\": 50, \"area\": { \"shape\": \"Circle\", \"radius\": 3 } }",
            targeting: "{ \"type\": \"Self\" }");

        Cast(aura, _caster.Position);

        Assert.That(_caster.Health, Is.EqualTo(850f));
        Assert.That(ally.Health, Is.EqualTo(850f));
        Assert.That(enemy.Health, Is.EqualTo(800f));
    }

    [Test]
    public void Dead_units_cannot_be_healed()
    {
        Unit ally = Spawn(TeamId.Team1, new Vec2(1, 0));
        _world.Combat.Deal(null, ally, DamageType.True, 5000);
        IEffect heal = Effect("{ \"type\": \"Heal\", \"amount\": 60 }", targeting: "{ \"type\": \"Unit\", \"range\": 5, \"filter\": \"Ally\" }");

        Cast(heal, ally.Position, ally);

        Assert.That(ally.Health, Is.Zero);
    }

    [Test]
    public void Self_targeted_shield_protects_the_caster_and_expires()
    {
        _caster.Stats.SetBase(StatId.MaxHealth, 1000);
        _caster.RestoreFullHealth();
        var match = new Match(_world, new ISimSystem[] { new StatusSystem() });
        IEffect shield = Effect("{ \"type\": \"Shield\", \"amount\": 100, \"duration\": 2 }", targeting: "{ \"type\": \"Self\" }");

        Cast(shield, _caster.Position);
        Assert.That(_caster.Shields.Total, Is.EqualTo(100f));

        for (int i = 0; i < 59; i++) match.Step();
        Assert.That(_caster.Shields.Total, Is.EqualTo(100f), "still there just before 2 s");
        match.Step();
        Assert.That(_caster.Shields.Count, Is.Zero, "gone at 2 s");
    }

    [Test]
    public void Each_cast_gets_its_own_shield_source()
    {
        IEffect shield = Effect("{ \"type\": \"Shield\", \"amount\": 10, \"duration\": 5 }", targeting: "{ \"type\": \"Self\" }");
        Cast(shield, _caster.Position);
        Cast(shield, _caster.Position);

        Assert.That(_caster.Shields.Count, Is.EqualTo(2));
        Assert.That(_caster.Shields.SourceAt(0), Is.Not.EqualTo(_caster.Shields.SourceAt(1)));
    }

    [TestCase("{ \"type\": \"Damage\", \"damageType\": \"Magic\", \"amount\": 10, \"scaling\": { \"luck\": 1 } }", "luck")]
    [TestCase("{ \"type\": \"Damage\", \"damageType\": \"Fire\", \"amount\": 10 }", "Fire")]
    [TestCase("{ \"type\": \"Damage\", \"damageType\": \"Magic\", \"amount\": 10, \"affects\": \"Everyone\" }", "Everyone")]
    [TestCase("{ \"type\": \"Damage\", \"damageType\": \"Magic\", \"amount\": 10, \"area\": { \"shape\": \"Cone\" } }", "Cone")]
    [TestCase("{ \"type\": \"Damage\", \"damageType\": \"Magic\", \"amount\": 10, \"area\": { \"shape\": \"Circle\" } }", "radius")]
    [TestCase("{ \"type\": \"Shield\", \"amount\": 10 }", "duration")]
    public void Bad_effect_data_is_reported(string effectJson, string expectedInMessage)
    {
        var ex = Assert.Throws<ContentException>(() => Effect(effectJson));
        Assert.That(ex!.Message, Does.Contain(expectedInMessage));
    }

    [Test]
    public void Area_damage_allocates_nothing()
    {
        for (int i = 0; i < 20; i++) Spawn(TeamId.Team2, new Vec2(i % 5, i / 5), health: 1e9f);
        IEffect blast = Effect("{ \"type\": \"Damage\", \"damageType\": \"Magic\", \"amount\": 10, \"scaling\": { \"abilityPower\": 0.3 }, \"area\": { \"shape\": \"Circle\", \"radius\": 4 } }",
            targeting: "{ \"type\": \"Point\", \"range\": 10 }");
        Cast(blast, new Vec2(2, 2));

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Cast(blast, new Vec2(2, 2));
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }
}
