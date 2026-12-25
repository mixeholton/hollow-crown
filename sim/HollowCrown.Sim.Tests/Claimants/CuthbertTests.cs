using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Cuthbert, the Cooper: part of every blow runs into his cask and drips out later (docs/BLUEPRINT.md §13).</summary>
public class CuthbertTests
{
    private const int Barrel = 0, StaveIn = 1, Hoops = 2, Tun = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.cuthbert");
        _rig.Me.Stats.SetBase(StatId.HealthRegen, 0f, 0f);
    }

    private CaskState Cask => _rig.Me.Cask;
    private void Hurt(Unit? by, float amount, DamageType type = DamageType.True) => _rig.World.Combat.Deal(by, _rig.Me, type, amount);

    [Test]
    public void Three_tenths_of_a_blow_run_into_the_cask_and_drip_out_in_five_seconds()
    {
        Unit foe = _rig.Foe(3f);
        float health = _rig.Me.Health;
        Hurt(foe, 100f);
        Assert.That((health - _rig.Me.Health, Cask.Pool), Is.EqualTo((70f, 30f)).Within(0.01f));
        _rig.Run((int)CaskState.DripTicks - 1);
        Assert.That(Cask.Pool, Is.EqualTo(30f).Within(0.01f), "the first drip after half a second");
        _rig.Run(1);
        Assert.That((health - _rig.Me.Health, Cask.Pool), Is.EqualTo((73f, 27f)).Within(0.01f));
        _rig.Run(134);
        Assert.That(Cask.Pool, Is.GreaterThan(1f));
        _rig.Run(2);
        Assert.That((health - _rig.Me.Health, Cask.Pool), Is.EqualTo((100f, 0f)).Within(0.02f), "nothing is forgiven");
    }

    [Test]
    public void Armor_has_its_say_once_and_more_blows_drip_faster_not_longer()
    {
        Unit foe = _rig.Foe(3f);
        _rig.Me.Stats.SetBase(StatId.Armor, 100, 0);
        float health = _rig.Me.Health;
        Hurt(foe, 200f, DamageType.Physical);
        Assert.That((health - _rig.Me.Health, Cask.Pool, Cask.PerDrip), Is.EqualTo((70f, 30f, 3f)).Within(0.01f));
        _rig.Run(20);
        float left = Cask.Pool;
        Hurt(foe, 200f, DamageType.Physical);
        Assert.That((Cask.Pool, Cask.PerDrip), Is.EqualTo((left + 30f, (left + 30f) / 10f)).Within(0.01f));
        _rig.Run(160);
        Assert.That((health - _rig.Me.Health, Cask.Pool), Is.EqualTo((200f, 0f)).Within(0.05f));
    }

    [Test]
    public void Friends_and_nobody_fill_nothing_and_a_shield_takes_the_drips()
    {
        Hurt(null, 100f);
        Hurt(_rig.Friend(2f), 100f);
        Assert.That(Cask.Pool, Is.Zero);
        Hurt(_rig.Foe(3f), 100f);
        _rig.Land("grael.last_stand", _rig.Me, _rig.Me);
        float health = _rig.Me.Health;
        _rig.Run(160);
        Assert.That((_rig.Me.Health, Cask.Pool), Is.EqualTo((health, 0f)));
    }

    [Test]
    public void A_drip_can_be_the_death_of_him_and_is_his_enemy_s_doing()
    {
        Unit foe = _rig.Foe(3f), other = _rig.Foe(-3f);
        Hurt(other, 200f);
        Hurt(foe, 200f);
        Hurt(null, _rig.Me.Health - 5f);
        Assume.That(_rig.Me.IsDead, Is.False);
        _rig.Run(20);
        Assert.That((_rig.Me.IsDead, _rig.Me.Killer), Is.EqualTo((true, foe.Id)));
        _rig.Run(2);
        Assert.That(Cask.Pool, Is.Zero, "and is drained with him");
    }

    [Test]
    public void Staved_in_it_goes_over_the_enemy_and_he_is_rid_of_it()
    {
        Unit foe = _rig.Foe(2f), far = _rig.Foe(5f);
        _rig.Land("cuthbert.stave_in", _rig.Me, _rig.Me);
        float empty = 5000f - foe.Health;
        Hurt(foe, 500f);
        float health = _rig.Me.Health, before = foe.Health;
        _rig.Land("cuthbert.stave_in", _rig.Me, _rig.Me);
        Assert.That(before - foe.Health, Is.EqualTo(empty + 135f).Within(0.05f), "nine tenths of 150");
        Assert.That((Cask.Pool, far.Health), Is.EqualTo((0f, 5000f)));
        _rig.Run(60);
        Assert.That(_rig.Me.Health, Is.EqualTo(health));
    }

    [Test]
    public void The_great_tun_takes_most_of_every_blow_for_five_seconds()
    {
        Unit foe = _rig.Foe(3f);
        _rig.Cast(Tun, _rig.Me.Position);
        _rig.Run(12);
        Assert.That((_rig.Has(foe, StatusKind.Stun), foe.Health < 5000f), Is.EqualTo((true, true)));
        Hurt(foe, 100f);
        Assert.That(Cask.Pool, Is.EqualTo(60f).Within(0.01f));
        while (_rig.World.Tick < Cask.WideUntil) _rig.Run(1);
        Cask.GetType().GetMethod("Empty", Any)!.Invoke(Cask, null);
        Hurt(foe, 100f);
        Assert.That(Cask.Pool, Is.EqualTo(30f).Within(0.01f), "and then no more than before");
    }

    [Test]
    public void The_barrel_rolls_through_all_and_the_hoops_hold()
    {
        Unit first = _rig.Foe(3f), second = _rig.Foe(6f), beside = _rig.Foe(4f, 2f);
        _rig.Cast(Barrel, V(7f));
        _rig.Run(35);
        Assert.That((first.Health < 5000f, second.Health < 5000f, beside.Health, _rig.Has(second, StatusKind.Slow)), Is.EqualTo((true, true, 5000f, true)));
        float armor = _rig.Me.Stats.Get(StatId.Armor);
        _rig.Cast(Hoops, _rig.Me.Position);
        _rig.Run(2);
        Assert.That(_rig.Me.Stats.Get(StatId.Armor), Is.EqualTo(armor + 15f).Within(0.01f));
    }
}
