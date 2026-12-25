using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Ambrose, the Moneylender: whom he strikes owes him, and what is owed grows until he calls it in.</summary>
public class AmbroseTests
{
    private const int Call = 0, Coin = 1, Foreclosure = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.ambrose");

    private void Lend(Unit foe, float amount, Unit? lender = null) =>
        typeof(DebtState).GetMethod("Lend", Any)!.Invoke(foe.Debt, new object[] { lender ?? _rig.Me, amount, _rig.World.Tick });

    [Test]
    public void His_attacks_lend_a_fifth_of_what_they_do_and_nothing_to_stone()
    {
        Unit foe = _rig.Foe(4), stone = _rig.Foe(-4);
        stone.Role = UnitRole.Structure;
        _rig.Strike(foe);
        for (int i = 0; i < 90 && foe.Health == 5000f; i++) _rig.Run(1);
        Assert.That((foe.Debt.Lender, foe.Debt.Owed), Is.EqualTo((_rig.Me.Id, 0.2f * (5000f - foe.Health))));
        _rig.Strike(stone);
        for (int i = 0; i < 90 && stone.Health == 5000f; i++) _rig.Run(1);
        Assert.That((stone.Health < 5000f, stone.Debt.IsOwed), Is.EqualTo((true, false)));
        foreach (IEffect e in ClaimantCatalogueTests.Abilities().Get("ambrose.foreclosure").Effects.OfType<SpawnProjectileEffect>().Single().OnHit.OfType<LendEffect>())
            e.Apply(new EffectContext(_rig.World, _rig.Me, 1, stone.Position, stone));
        Assert.That(stone.Debt.IsOwed, Is.False);
    }

    [Test]
    public void It_grows_twice_a_second_to_a_limit_and_lapses_six_seconds_after_the_last_loan()
    {
        Unit foe = _rig.Foe(4);
        Lend(foe, 50f);
        _rig.Run(14);
        Assert.That(foe.Debt.Owed, Is.EqualTo(50f));
        _rig.Run(2);
        Assert.That(foe.Debt.Owed, Is.EqualTo(53f).Within(0.01f));
        _rig.Run(15);
        Assert.That(foe.Debt.Owed, Is.EqualTo(56.18f).Within(0.01f));
        _rig.Run(148);
        Assert.That(foe.Debt.IsOwed, Is.True);
        _rig.Run(3);
        Assert.That(foe.Debt.IsOwed, Is.False);
        Lend(foe, 1000f);
        Assert.That(foe.Debt.Owed, Is.EqualTo(80f + 15f * 5));
        _rig.Run(40);
        Assert.That(foe.Debt.Owed, Is.EqualTo(155f));
    }

    [Test]
    public void He_calls_in_what_is_owed_to_him_with_interest_and_the_page_is_empty()
    {
        Unit foe = _rig.Foe(4), free = _rig.Foe(4, 2), far = _rig.Foe(9.5f), others = _rig.Foe(3, -2);
        Unit rival = _rig.Friend(1);
        rival.GetType().GetProperty("Usury", Any)!.SetValue(rival, _rig.Me.Usury);
        Lend(foe, 100f);
        Lend(far, 100f);
        Lend(others, 50f, rival);
        _rig.Cast(Call, V(0));
        _rig.Run(8);
        float attack = _rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.AttackDamage);
        Assert.That(5000f - foe.Health, Is.EqualTo(25f + 0.3f * attack + 0.8f * 100f).Within(6f));
        Assert.That((free.Health, far.Health, others.Health), Is.EqualTo((5000f, 5000f, 5000f)));
        Assert.That((foe.Debt.IsOwed, far.Debt.IsOwed, others.Debt.IsOwed), Is.EqualTo((false, true, true)));
    }

    [Test]
    public void Whoever_strikes_him_works_it_off()
    {
        Unit foe = _rig.Foe(4), friend = _rig.Friend(1);
        Lend(foe, 100f);
        _rig.World.Combat.Deal(foe, friend, DamageType.True, 40f);
        Assert.That(foe.Debt.Owed, Is.EqualTo(100f));
        _rig.World.Combat.Deal(foe, _rig.Me, DamageType.True, 40f);
        Assert.That(foe.Debt.Owed, Is.EqualTo(60f));
        _rig.World.Combat.Deal(foe, _rig.Me, DamageType.True, 59.8f);
        Assert.That((foe.Debt.IsOwed, foe.Debt.Lender), Is.EqualTo((false, UnitId.None)));
    }

    [Test]
    public void Another_lender_begins_a_new_page_and_a_dead_ones_debts_are_nobody_s()
    {
        Unit foe = _rig.Foe(4), rival = _rig.Friend(1);
        rival.GetType().GetProperty("Usury", Any)!.SetValue(rival, _rig.Me.Usury);
        Lend(foe, 60f);
        Lend(foe, 20f, rival);
        Assert.That((foe.Debt.Owed, foe.Debt.Lender), Is.EqualTo((20f, rival.Id)));
        Lend(foe, 30f, _rig.Friend(2));
        Assert.That(foe.Debt.Lender, Is.EqualTo(rival.Id), "who has no terms lends nothing");
        Lend(foe, 60f);
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 1e6f);
        _rig.Run(2);
        Assert.That(foe.Debt.IsOwed, Is.False);
    }

    [Test]
    public void He_knows_what_the_worst_of_his_debtors_owes()
    {
        Unit one = _rig.Foe(4), two = _rig.Foe(4, 2), levy = _rig.Foe(4, -2);
        (one.Role, two.Role) = (UnitRole.Claimant, UnitRole.Claimant);
        Lend(one, 40f);
        Lend(two, 70f);
        Lend(levy, 90f);
        _rig.Run(1);
        Assert.That(_rig.Me.LentOut, Is.EqualTo(70f));
        Lend(two, 0f);
        two.Debt.GetType().GetMethod("Clear", Any)!.Invoke(two.Debt, null);
        _rig.Run(1);
        Assert.That(_rig.Me.LentOut, Is.EqualTo(40f));
    }

    [Test]
    public void A_handful_of_coin_and_a_foreclosure_are_loans_too()
    {
        Unit foe = _rig.Foe(2);
        _rig.Cast(Coin, V(2));
        _rig.Run(12);
        Assert.That((foe.Health < 5000f, foe.Debt.Owed >= 45f), Is.EqualTo((true, true)), "so near, at least three of the five");
        Unit far = _rig.Foe(12);
        _rig.Cast(Foreclosure, V(12));
        _rig.Run(40);
        Assert.That((far.Debt.Owed >= 120f, _rig.Has(far, StatusKind.Root)), Is.EqualTo((true, true)));
    }
}
