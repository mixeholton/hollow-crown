using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Abilities;

public class StatusAndStatEffectsTests
{
    private World _world = null!;
    private Match _match = null!;
    private Unit _caster = null!;
    private CastingPhaseHook _casting = null!;
    private MovementProbe _probe = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 16, seed: 1);
        _casting = new CastingPhaseHook();
        _probe = new MovementProbe();
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), _casting, new MovementSystem(), _probe, new AttackSystem(),
        });
        _caster = Spawn(TeamId.Team1, Vec2.Zero);
        _caster.Stats.SetBase(StatId.AbilityPower, 100);
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, 3);
        u.RestoreFullHealth();
        return u;
    }

    private static IEffect Effect(string effectJson, string targeting = "{ \"type\": \"Point\", \"range\": 10 }") =>
        AbilityLibrary.Load("{ \"schema\": 1, \"abilities\": [ { \"id\": \"test.ability\", \"maxRank\": 5, \"targeting\": " +
                            targeting + ", \"cooldown\": 1, \"effects\": [ " + effectJson + " ] } ] }", Registry())
            .Get("test.ability").Effects[0];

    private static EffectRegistry Registry()
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        return registry;
    }

    private void Cast(IEffect effect, Vec2 point, Unit? target = null, int rank = 1) =>
        effect.Apply(new EffectContext(_world, _caster, rank, point, target));

    /// <summary>Casts during the Casting phase of the next tick, as a real ability would.</summary>
    private void CastMidTick(IEffect effect, Vec2 point, Unit? target = null) => _casting.Next = () => Cast(effect, point, target);

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private const string StunCircle = "{ \"type\": \"ApplyStatus\", \"status\": \"Stun\", \"duration\": 1, " +
                                      "\"area\": { \"shape\": \"Circle\", \"radius\": 2 } }";

    // ---------------- ApplyStatus ----------------

    [Test]
    public void Area_stun_hits_enemies_inside_for_exactly_its_duration()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(5, 0));
        Unit ally = Spawn(TeamId.Team1, new Vec2(5, 1));
        Unit far = Spawn(TeamId.Team2, new Vec2(9, 0));
        foreach (Unit u in new[] { enemy, ally, far }) _world.Commands.Enqueue(Command.Move(u.Id, u.Position + new Vec2(0, 50)));
        Run(1);
        float y0 = enemy.Position.Y;

        CastMidTick(Effect(StunCircle), new Vec2(5, 0));
        Run(30);
        Assert.That(enemy.Position.Y, Is.EqualTo(y0), "stunned for all 30 ticks");
        Assert.That(ally.Position.Y, Is.GreaterThan(y0));
        Assert.That(far.Position.Y, Is.GreaterThan(y0));
        Run(1);
        Assert.That(enemy.Position.Y, Is.GreaterThan(y0), "free on tick 31");
        Assert.That(enemy.Statuses.Count, Is.Zero);
    }

    [Test]
    public void Slow_uses_the_cast_rank()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(3, 0));
        IEffect slow = Effect("{ \"type\": \"ApplyStatus\", \"status\": \"Slow\", \"duration\": 2, \"magnitude\": [0.1, 0.2, 0.3, 0.4, 0.5] }",
            "{ \"type\": \"Unit\", \"range\": 10 }");
        Cast(slow, enemy.Position, enemy, rank: 4);
        Assert.That(enemy.MoveSpeed(_world.Tick), Is.EqualTo(3f * 0.6f).Within(1e-5f));
    }

    [Test]
    public void Damage_over_time_fixes_its_damage_with_scaling_when_applied()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(3, 0));
        IEffect burn = Effect("{ \"type\": \"ApplyStatus\", \"status\": \"DamageOverTime\", \"duration\": 2, \"magnitude\": 10, " +
                              "\"scaling\": { \"abilityPower\": 0.1 }, \"damageType\": \"True\", \"interval\": 0.5 }",
            "{ \"type\": \"Unit\", \"range\": 10 }");
        Cast(burn, enemy.Position, enemy);
        _caster.Stats.SetBase(StatId.AbilityPower, 1000); // too late to matter
        Run(100);
        Assert.That(enemy.Health, Is.EqualTo(1000f - 4 * 20f)); // (10 + 0.1 × 100) × 4 pulses
    }

    [Test]
    public void Each_cast_is_its_own_source_and_can_be_cleansed_alone()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(3, 0));
        IEffect root = Effect("{ \"type\": \"ApplyStatus\", \"status\": \"Root\", \"duration\": 5 }", "{ \"type\": \"Unit\", \"range\": 10 }");
        Cast(root, enemy.Position, enemy);
        Cast(root, enemy.Position, enemy);
        Assert.That(enemy.Statuses.At(0).Source, Is.Not.EqualTo(enemy.Statuses.At(1).Source));

        enemy.RemoveStatuses(enemy.Statuses.At(0).Source);
        Assert.That(enemy.CanMove(_world.Tick), Is.False);
        enemy.RemoveStatuses(enemy.Statuses.At(0).Source);
        Assert.That(enemy.CanMove(_world.Tick), Is.True);
    }

    // ---------------- ModifyStat ----------------

    [Test]
    public void Speed_buff_lasts_exactly_its_duration()
    {
        IEffect haste = Effect("{ \"type\": \"ModifyStat\", \"stat\": \"moveSpeed\", \"kind\": \"PercentAdd\", \"value\": 0.3, \"duration\": 2 }",
            "{ \"type\": \"Self\" }");
        _probe.Watch = _caster;
        CastMidTick(haste, _caster.Position);
        Run(100);

        int boosted = 0;
        foreach (float speed in _probe.Speeds) if (Math.Abs(speed - 3.9f) < 1e-4f) boosted++;
        Assert.That(boosted, Is.EqualTo(60));
        Assert.That(_caster.Stats.ModifierCount, Is.Zero);
        Assert.That(_caster.Statuses.Count, Is.Zero);
    }

    [Test]
    public void Negative_value_on_enemies_is_a_debuff()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(3, 0));
        enemy.Stats.SetBase(StatId.Armor, 50);
        IEffect shred = Effect("{ \"type\": \"ModifyStat\", \"stat\": \"armor\", \"kind\": \"Flat\", \"value\": -20, \"duration\": 3, \"affects\": \"Enemies\", " +
                               "\"area\": { \"shape\": \"Circle\", \"radius\": 2 } }");
        Cast(shred, enemy.Position);
        Assert.That(enemy.Stats.Get(StatId.Armor), Is.EqualTo(30f));
        Assert.That(_caster.Stats.Get(StatId.Armor), Is.EqualTo(0f));
        Run(91);
        Assert.That(enemy.Stats.Get(StatId.Armor), Is.EqualTo(50f));
    }

    [Test]
    public void Buff_value_scales_and_recasts_stack()
    {
        IEffect might = Effect("{ \"type\": \"ModifyStat\", \"stat\": \"attackDamage\", \"kind\": \"Flat\", \"value\": 10, " +
                               "\"scaling\": { \"abilityPower\": 0.2 }, \"duration\": 3 }", "{ \"type\": \"Self\" }");
        Cast(might, _caster.Position);
        Cast(might, _caster.Position);
        Assert.That(_caster.Stats.Get(StatId.AttackDamage), Is.EqualTo(60f)); // 2 × (10 + 20)
    }

    [Test]
    public void Losing_a_max_health_buff_lowers_health_to_the_new_maximum()
    {
        IEffect vigour = Effect("{ \"type\": \"ModifyStat\", \"stat\": \"maxHealth\", \"kind\": \"Flat\", \"value\": 500, \"duration\": 1 }",
            "{ \"type\": \"Self\" }");
        Cast(vigour, _caster.Position);
        Assert.That(_caster.Health, Is.EqualTo(1000f), "gaining max health adds none");
        _world.Combat.Heal(null, _caster, 400);
        Assert.That(_caster.Health, Is.EqualTo(1400f));
        Run(31);
        Assert.That(_caster.Health, Is.EqualTo(1000f));
    }

    [Test]
    public void Max_health_and_resource_debuffs_lower_current_values_at_once()
    {
        // Found by the property tests: health stayed above a freshly lowered maximum until something else clamped it.
        Unit enemy = Spawn(TeamId.Team2, new Vec2(3, 0));
        enemy.Stats.SetBase(StatId.MaxResource, 200);
        enemy.RestoreFullResource();
        IEffect wither = Effect("{ \"type\": \"ModifyStat\", \"stat\": \"maxHealth\", \"kind\": \"PercentAdd\", \"value\": -0.3, \"duration\": 2, \"affects\": \"Enemies\" }",
            "{ \"type\": \"Unit\", \"range\": 10 }");
        IEffect drain = Effect("{ \"type\": \"ModifyStat\", \"stat\": \"maxResource\", \"kind\": \"Flat\", \"value\": -150, \"duration\": 2, \"affects\": \"Enemies\" }",
            "{ \"type\": \"Unit\", \"range\": 10 }");

        Cast(wither, enemy.Position, enemy);
        Cast(drain, enemy.Position, enemy);

        Assert.That(enemy.Health, Is.EqualTo(700f));
        Assert.That(enemy.Resource, Is.EqualTo(50f));
    }

    [Test]
    public void Cleansing_a_buff_removes_its_stat_modifier()
    {
        IEffect haste = Effect("{ \"type\": \"ModifyStat\", \"stat\": \"moveSpeed\", \"kind\": \"Flat\", \"value\": 1, \"duration\": 10 }",
            "{ \"type\": \"Self\" }");
        Cast(haste, _caster.Position);
        Assert.That(_caster.RemoveStatuses(_caster.Statuses.At(0).Source), Is.EqualTo(1));
        Assert.That(_caster.Stats.Get(StatId.MoveSpeed), Is.EqualTo(3f));
    }

    [Test]
    public void Full_status_list_adds_no_stat_modifier()
    {
        for (int i = 0; i < StatusList.Capacity; i++)
            _caster.ApplyStatus(StatusKind.Silence, _world.NewModifierSource(), UnitId.None, _world.Tick, 100);
        var modifier = new StatModifier(StatId.Armor, ModifierKind.Flat, 10, _world.NewModifierSource());
        Assert.That(_caster.AddTimedModifier(modifier, _caster.Id, _world.Tick, 100), Is.False);
        Assert.That(_caster.Stats.ModifierCount, Is.Zero);
    }

    // ---------------- Data and allocations ----------------

    [TestCase("{ \"type\": \"ApplyStatus\", \"status\": \"Sleep\", \"duration\": 1 }", "Sleep")]
    [TestCase("{ \"type\": \"ApplyStatus\", \"status\": \"Stun\", \"duration\": 0 }", "duration")]
    [TestCase("{ \"type\": \"ApplyStatus\", \"status\": \"Stun\", \"duration\": 1, \"magnitude\": 3 }", "magnitude")]
    [TestCase("{ \"type\": \"ApplyStatus\", \"status\": \"Slow\", \"duration\": 1, \"magnitude\": 1.5 }", "slow magnitude")]
    [TestCase("{ \"type\": \"ApplyStatus\", \"status\": \"DamageOverTime\", \"duration\": 1, \"magnitude\": 5, \"interval\": 1 }", "damageType")]
    [TestCase("{ \"type\": \"ApplyStatus\", \"status\": \"StatModifier\", \"duration\": 1 }", "ModifyStat")]
    [TestCase("{ \"type\": \"ModifyStat\", \"stat\": \"luck\", \"kind\": \"Flat\", \"value\": 1, \"duration\": 1 }", "luck")]
    [TestCase("{ \"type\": \"ModifyStat\", \"stat\": \"armor\", \"kind\": \"Double\", \"value\": 1, \"duration\": 1 }", "Double")]
    [TestCase("{ \"type\": \"ModifyStat\", \"stat\": \"armor\", \"kind\": \"PercentMult\", \"value\": -1, \"duration\": 1 }", "PercentMult")]
    public void Bad_status_and_stat_data_is_reported(string effectJson, string expectedInMessage)
    {
        var ex = Assert.Throws<ContentException>(() => Effect(effectJson));
        Assert.That(ex!.Message, Does.Contain(expectedInMessage));
    }

    [Test]
    public void Status_and_stat_effects_allocate_nothing()
    {
        for (int i = 0; i < 8; i++) Spawn(TeamId.Team2, new Vec2(i % 3, i / 3 + 1));
        IEffect stun = Effect(StunCircle.Replace("\"radius\": 2", "\"radius\": 9").Replace("\"duration\": 1", "\"duration\": 0.1"));
        IEffect shred = Effect("{ \"type\": \"ModifyStat\", \"stat\": \"armor\", \"kind\": \"Flat\", \"value\": -1, \"duration\": 0.2, " +
                               "\"affects\": \"Enemies\", \"area\": { \"shape\": \"Circle\", \"radius\": 9 } }");
        Cast(stun, Vec2.Zero);
        Cast(shred, Vec2.Zero);
        Run(10);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++)
        {
            Cast(stun, Vec2.Zero);
            Cast(shred, Vec2.Zero);
            Run(2);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }

    private sealed class CastingPhaseHook : ISimSystem
    {
        public Action? Next;
        public SimPhase Phase => SimPhase.Casting;
        public string Name => "test-casting";

        public void Tick(World world)
        {
            Action? action = Next;
            Next = null;
            action?.Invoke();
        }
    }

    /// <summary>Records one unit's MoveSpeed stat as the movement phase sees it, once per tick.</summary>
    private sealed class MovementProbe : ISimSystem
    {
        public Unit? Watch;
        public readonly List<float> Speeds = new List<float>();
        public SimPhase Phase => SimPhase.Movement;
        public string Name => "test-probe";

        public void Tick(World world)
        {
            if (Watch != null) Speeds.Add(Watch.Stats.Get(StatId.MoveSpeed));
        }
    }
}
