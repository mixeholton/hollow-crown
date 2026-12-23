using System;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Combat;

public class DamageTests
{
    private static readonly ModifierSource ShieldA = new(10);
    private static readonly ModifierSource ShieldB = new(11);

    private World _world = null!;
    private Unit _attacker = null!;
    private Unit _target = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 8, seed: 1);
        _attacker = _world.Units.Spawn(TeamId.Team1, Vec2.Zero, 0.5f);
        _target = _world.Units.Spawn(TeamId.Team2, new Vec2(1, 0), 0.5f);
        _target.Stats.SetBase(StatId.MaxHealth, 1000);
        _target.RestoreFullHealth();
    }

    private DamageResult Hit(DamageType type, float amount) => _world.Combat.Deal(_attacker, _target, type, amount);

    [Test]
    public void True_damage_ignores_armor_and_resist()
    {
        _target.Stats.SetBase(StatId.Armor, 200);
        _target.Stats.SetBase(StatId.Resist, 200);
        DamageResult r = Hit(DamageType.True, 100);
        Assert.That(r.HealthLost, Is.EqualTo(100f));
        Assert.That(_target.Health, Is.EqualTo(900f));
    }

    [Test]
    public void Physical_damage_is_halved_by_100_armor()
    {
        _target.Stats.SetBase(StatId.Armor, 100);
        Assert.That(Hit(DamageType.Physical, 100).HealthLost, Is.EqualTo(50f).Within(1e-4f));
    }

    [Test]
    public void Magic_damage_uses_resist_not_armor()
    {
        _target.Stats.SetBase(StatId.Armor, 300);
        _target.Stats.SetBase(StatId.Resist, 50);
        Assert.That(Hit(DamageType.Magic, 150).HealthLost, Is.EqualTo(100f).Within(1e-4f));
    }

    [Test]
    public void What_pierces_takes_its_share_off_armor_or_resist_and_no_more_than_most()
    {
        _target.Stats.SetBase(StatId.Armor, 100);
        _target.Stats.SetBase(StatId.Resist, 100);
        _attacker.Stats.SetBase(StatId.ArmorPierce, 30);
        Assert.That(Hit(DamageType.Physical, 170).HealthLost, Is.EqualTo(100f).Within(1e-3f), "as if it were 70");
        Assert.That(Hit(DamageType.Magic, 100).HealthLost, Is.EqualTo(50f).Within(1e-3f), "resist is another matter");
        _attacker.Stats.SetBase(StatId.ResistPierce, 30);
        Assert.That(Hit(DamageType.Magic, 170).HealthLost, Is.EqualTo(100f).Within(1e-3f));
        _attacker.Stats.SetBase(StatId.ArmorPierce, 95);
        Assert.That(Hit(DamageType.Physical, 140).HealthLost, Is.EqualTo(100f).Within(1e-3f), "sixty in the hundred is the most");
        _target.Stats.SetBase(StatId.Armor, -50);
        Assert.That(Hit(DamageType.Physical, 100).HealthLost, Is.EqualTo(133.333f).Within(1e-2f), "there is nothing to pierce below nought");
        Assert.That(_world.Combat.Deal(null, _target, DamageType.Magic, 100f).HealthLost, Is.EqualTo(50f).Within(1e-3f), "nobody pierces nothing");
    }

    [Test]
    public void Negative_armor_amplifies_damage()
    {
        _target.Stats.SetBase(StatId.Armor, -50);
        // 2 − 100 / (100 + 50)
        Assert.That(Hit(DamageType.Physical, 100).HealthLost, Is.EqualTo(133.333f).Within(1e-2f));
    }

    [Test]
    public void Shields_absorb_first_oldest_first_then_health()
    {
        _target.Shields.Add(ShieldA, 30);
        _target.Shields.Add(ShieldB, 50);

        DamageResult r = Hit(DamageType.True, 60);

        Assert.That(r.Absorbed, Is.EqualTo(60f));
        Assert.That(r.HealthLost, Is.EqualTo(0f));
        Assert.That(_target.Shields.Count, Is.EqualTo(1), "the older shield is used up");
        Assert.That(_target.Shields.Total, Is.EqualTo(20f));

        r = Hit(DamageType.True, 50);
        Assert.That(r.Absorbed, Is.EqualTo(20f));
        Assert.That(r.HealthLost, Is.EqualTo(30f));
        Assert.That(_target.Shields.Count, Is.Zero);
        Assert.That(_target.Health, Is.EqualTo(970f));
    }

    [Test]
    public void Lethal_damage_stops_at_zero_and_reports_one_kill()
    {
        DamageResult lethal = Hit(DamageType.True, 5000);
        DamageResult overkill = Hit(DamageType.True, 100);

        Assert.That(_target.Health, Is.EqualTo(0f));
        Assert.That(lethal.Killed, Is.True);
        Assert.That(lethal.HealthLost, Is.EqualTo(1000f));
        Assert.That(overkill.Killed, Is.False, "a unit at zero health cannot be killed again");
        Assert.That(overkill.HealthLost, Is.EqualTo(0f));
    }

    [TestCase(-10f)]
    [TestCase(0f)]
    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    public void Invalid_amounts_do_nothing(float amount)
    {
        DamageResult r = Hit(DamageType.True, amount);
        Assert.That(r.HealthLost, Is.EqualTo(0f));
        Assert.That(_target.Health, Is.EqualTo(1000f));
    }

    private sealed class BonusHook : IDamageHook
    {
        public void BeforeMitigation(ref DamageInfo damage) => damage.Amount *= 2f;
        public void AfterMitigation(ref DamageInfo damage) => damage.Amount -= 10f;
    }

    [Test]
    public void Hooks_run_before_and_after_mitigation()
    {
        _world.Combat.AddHook(new BonusHook());
        _target.Stats.SetBase(StatId.Armor, 100);

        // 100 × 2 = 200 → armor halves to 100 → −10 = 90.
        Assert.That(Hit(DamageType.Physical, 100).HealthLost, Is.EqualTo(90f).Within(1e-4f));
    }

    private sealed class ImmunityHook : IDamageHook
    {
        public void BeforeMitigation(ref DamageInfo damage) { }
        public void AfterMitigation(ref DamageInfo damage) => damage.Amount = -50f;
    }

    [Test]
    public void A_hook_can_never_turn_damage_into_healing()
    {
        _world.Combat.AddHook(new ImmunityHook());
        Assert.That(Hit(DamageType.True, 100).HealthLost, Is.EqualTo(0f));
        Assert.That(_target.Health, Is.EqualTo(1000f));
    }

    [Test]
    public void Full_shield_list_refuses_more_shields()
    {
        for (int i = 0; i < ShieldList.Capacity; i++)
            Assert.That(_target.Shields.Add(new ModifierSource(100 + i), 1), Is.True);
        Assert.That(_target.Shields.Add(ShieldA, 1), Is.False);
    }

    [Test]
    public void Reused_unit_has_no_health_and_no_shields()
    {
        _target.Shields.Add(ShieldA, 40);
        _world.Units.Despawn(_target.Id);
        _world.Units.Despawn(_attacker.Id);

        Unit reused = _world.Units.Spawn(TeamId.Team1, Vec2.Zero, 0.5f);
        Assert.That(reused.Health, Is.EqualTo(0f));
        Assert.That(reused.Shields.Count, Is.Zero);
    }

    [Test]
    public void Health_and_shields_are_part_of_the_state_hash()
    {
        var hasher = new StateHasher();
        ulong start = hasher.Hash(_world);
        Hit(DamageType.True, 1);
        ulong afterHit = hasher.Hash(_world);
        _target.Shields.Add(ShieldA, 5);

        Assert.That(afterHit, Is.Not.EqualTo(start));
        Assert.That(hasher.Hash(_world), Is.Not.EqualTo(afterHit));
    }

    [Test]
    public void Dealing_damage_allocates_nothing()
    {
        _target.Stats.SetBase(StatId.MaxHealth, 1e9f);
        _target.Stats.SetBase(StatId.Armor, 40);
        _target.RestoreFullHealth();
        _world.Combat.AddHook(new BonusHook());

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++)
        {
            _target.Shields.Add(ShieldA, 5);
            Hit(DamageType.Physical, 20);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }
}
