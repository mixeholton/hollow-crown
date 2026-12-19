using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Stats;

public class UnitStatsTests
{
    private static readonly ModifierSource ItemA = new(1);
    private static readonly ModifierSource ItemB = new(2);
    private static readonly ModifierSource Buff = new(3);

    private static UnitStats NewStats() => new(modifierCapacity: 16);

    [Test]
    public void Base_value_with_no_modifiers()
    {
        var stats = NewStats();
        stats.SetBase(StatId.AttackDamage, 60);
        Assert.That(stats.Get(StatId.AttackDamage), Is.EqualTo(60f));
    }

    [Test]
    public void Growth_adds_per_level_above_one()
    {
        var stats = NewStats();
        stats.SetBase(StatId.MaxHealth, 600, perLevel: 100);

        Assert.That(stats.Get(StatId.MaxHealth), Is.EqualTo(600f));
        stats.Level = 5;
        Assert.That(stats.Get(StatId.MaxHealth), Is.EqualTo(1000f));
    }

    [Test]
    public void Full_formula_flat_then_percent_add_then_percent_mult()
    {
        var stats = NewStats();
        stats.SetBase(StatId.AbilityPower, 100);
        stats.AddModifier(new StatModifier(StatId.AbilityPower, ModifierKind.Flat, 20, ItemA));
        stats.AddModifier(new StatModifier(StatId.AbilityPower, ModifierKind.PercentAdd, 0.10f, ItemA));
        stats.AddModifier(new StatModifier(StatId.AbilityPower, ModifierKind.PercentAdd, 0.20f, ItemB));
        stats.AddModifier(new StatModifier(StatId.AbilityPower, ModifierKind.PercentMult, 0.50f, Buff));
        stats.AddModifier(new StatModifier(StatId.AbilityPower, ModifierKind.PercentMult, -0.20f, Buff));

        // (100 + 20) × (1 + 0.1 + 0.2) × 1.5 × 0.8
        Assert.That(stats.Get(StatId.AbilityPower), Is.EqualTo(187.2f).Within(1e-3f));
    }

    [Test]
    public void Modifiers_only_touch_their_own_stat()
    {
        var stats = NewStats();
        stats.SetBase(StatId.Armor, 30);
        stats.SetBase(StatId.Resist, 30);
        stats.AddModifier(new StatModifier(StatId.Armor, ModifierKind.Flat, 25, ItemA));

        Assert.That(stats.Get(StatId.Armor), Is.EqualTo(55f));
        Assert.That(stats.Get(StatId.Resist), Is.EqualTo(30f));
    }

    [Test]
    public void Removing_a_source_removes_all_and_only_its_modifiers()
    {
        var stats = NewStats();
        stats.SetBase(StatId.AttackDamage, 50);
        stats.AddModifier(new StatModifier(StatId.AttackDamage, ModifierKind.Flat, 10, ItemA));
        stats.AddModifier(new StatModifier(StatId.AttackDamage, ModifierKind.PercentAdd, 0.5f, ItemA));
        stats.AddModifier(new StatModifier(StatId.AttackDamage, ModifierKind.Flat, 5, ItemB));

        int removed = stats.RemoveSource(ItemA);

        Assert.That(removed, Is.EqualTo(2));
        Assert.That(stats.Get(StatId.AttackDamage), Is.EqualTo(55f));
        Assert.That(stats.ModifierCount, Is.EqualTo(1));
    }

    [Test]
    public void Order_of_adding_does_not_change_the_result()
    {
        StatModifier[] mods =
        {
            new(StatId.MoveSpeed, ModifierKind.Flat, 15, ItemA),
            new(StatId.MoveSpeed, ModifierKind.PercentAdd, 0.07f, ItemB),
            new(StatId.MoveSpeed, ModifierKind.PercentMult, -0.3f, Buff),
        };
        var forward = NewStats();
        var backward = NewStats();
        forward.SetBase(StatId.MoveSpeed, 3.3f);
        backward.SetBase(StatId.MoveSpeed, 3.3f);
        foreach (var m in mods) forward.AddModifier(m);
        for (int i = mods.Length - 1; i >= 0; i--) backward.AddModifier(mods[i]);

        Assert.That(forward.Get(StatId.MoveSpeed), Is.EqualTo(backward.Get(StatId.MoveSpeed)).Within(1e-5f));
    }

    [Test]
    public void Most_stats_never_go_below_zero_but_armor_and_resist_can()
    {
        var stats = NewStats();
        stats.SetBase(StatId.MoveSpeed, 3);
        stats.SetBase(StatId.Armor, 10);
        stats.AddModifier(new StatModifier(StatId.MoveSpeed, ModifierKind.Flat, -10, Buff));
        stats.AddModifier(new StatModifier(StatId.Armor, ModifierKind.Flat, -25, Buff));

        Assert.That(stats.Get(StatId.MoveSpeed), Is.EqualTo(0f));
        Assert.That(stats.Get(StatId.Armor), Is.EqualTo(-15f));
    }

    [Test]
    public void Full_modifier_list_refuses_new_modifiers()
    {
        var stats = new UnitStats(modifierCapacity: 2);
        Assert.That(stats.AddModifier(new StatModifier(StatId.Armor, ModifierKind.Flat, 1, ItemA)), Is.True);
        Assert.That(stats.AddModifier(new StatModifier(StatId.Armor, ModifierKind.Flat, 1, ItemA)), Is.True);
        Assert.That(stats.AddModifier(new StatModifier(StatId.Armor, ModifierKind.Flat, 1, ItemA)), Is.False);
    }

    [Test]
    public void Level_must_be_at_least_one()
    {
        var stats = NewStats();
        Assert.Throws<ArgumentOutOfRangeException>(() => stats.Level = 0);
    }

    [Test]
    public void Reused_unit_gets_clean_stats()
    {
        var pool = new UnitPool(capacity: 1);
        Unit first = pool.Spawn(TeamId.Team1, Vec2.Zero, 0.5f);
        first.Stats.SetBase(StatId.MaxHealth, 900, perLevel: 50);
        first.Stats.Level = 7;
        first.Stats.AddModifier(new StatModifier(StatId.MaxHealth, ModifierKind.Flat, 300, ItemA));
        pool.Despawn(first.Id);

        Unit second = pool.Spawn(TeamId.Team1, Vec2.Zero, 0.5f);

        Assert.That(second.Stats.Get(StatId.MaxHealth), Is.EqualTo(0f));
        Assert.That(second.Stats.Level, Is.EqualTo(1));
        Assert.That(second.Stats.ModifierCount, Is.Zero);
    }

    [Test]
    public void Adding_removing_and_reading_allocate_nothing()
    {
        var stats = NewStats();
        stats.SetBase(StatId.AttackDamage, 50);
        float sink = 0;

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++)
        {
            stats.AddModifier(new StatModifier(StatId.AttackDamage, ModifierKind.Flat, 1, ItemA));
            stats.AddModifier(new StatModifier(StatId.AttackDamage, ModifierKind.PercentMult, 0.1f, Buff));
            sink += stats.Get(StatId.AttackDamage);
            stats.RemoveSource(ItemA);
            stats.RemoveSource(Buff);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
        Assert.That(sink, Is.GreaterThan(0));
    }
}
