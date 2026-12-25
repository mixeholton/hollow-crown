using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Mabel, the Chandler: her candles mend the more the longer they burn, and a blow puts them out.</summary>
public class MabelTests
{
    private const int Taper = 1, Every = 3;
    private const long Each = TaperState.EveryTicks;
    private ClaimantRig _rig = null!;
    private Unit _friend = null!, _foe = null!;

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.mabel");
        _friend = _rig.Friend(3);
        _foe = _rig.Foe(8);
        _friend.Role = _foe.Role = UnitRole.Claimant;
        Hurt(_friend);
        Hurt(_rig.Me);
    }

    private void Hurt(Unit unit) => _rig.World.Combat.Deal(null, unit, DamageType.True, 400f);

    private TaperEffect Effect(string ability) => ClaimantCatalogueTests.Abilities().Get(ability).Effects.OfType<TaperEffect>().Single();

    [Test]
    public void It_mends_a_little_more_every_time_and_burns_down()
    {
        _rig.Land("mabel.taper", _rig.Me, _friend);
        float before = _friend.Health, first = _friend.Taper.Amount;
        Assert.That(first, Is.EqualTo(10f + 0.07f * _rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.AbilityPower)).Within(1e-3f));
        var mended = new List<float>();
        for (int i = 0; i < 170; i++)
        {
            float health = _friend.Health;
            _rig.Run(1);
            if (_friend.Health > health) mended.Add(_friend.Health - health);
        }
        Assert.That(mended, Has.Count.EqualTo(10));
        for (int i = 0; i < 10; i++) Assert.That(mended[i], Is.EqualTo(first * (1f + 0.15f * i)).Within(0.01f));
        Assert.That(_friend.Health - before, Is.EqualTo(first * Effect("mabel.taper").Whole(1)).Within(0.1f), "and that is what it says it mends");
        Assert.That(_friend.Taper.IsLit, Is.False);
    }

    [Test]
    public void An_enemy_Claimants_blow_puts_it_out_and_nothing_else_does()
    {
        Unit levy = _rig.Foe(6);
        levy.Role = UnitRole.Expendable;
        _rig.Land("mabel.taper", _rig.Me, _friend);
        _rig.Run(2);
        _rig.World.Combat.Deal(levy, _friend, DamageType.True, 5f);
        _rig.World.Combat.Deal(null, _friend, DamageType.True, 5f);
        _rig.Run(1);
        Assert.That(_friend.Taper.IsLit, Is.True);
        _rig.World.Combat.Deal(_foe, _friend, DamageType.True, 5f);
        _rig.Run(1);
        Assert.That(_friend.Taper.IsLit, Is.False);
        float health = _friend.Health;
        _rig.Run(60);
        Assert.That(_friend.Health, Is.EqualTo(health));
    }

    [Test]
    public void A_blow_before_it_was_lit_does_not_count_and_a_new_one_burns_from_the_start()
    {
        _rig.World.Combat.Deal(_foe, _friend, DamageType.True, 5f);
        _rig.Land("mabel.taper", _rig.Me, _friend);
        _rig.Run((int)Each * 3 + 1);
        Assert.That((_friend.Taper.IsLit, _friend.Taper.Burnt), Is.EqualTo((true, 3)));
        _rig.Land("mabel.taper", _rig.Me, _friend, 3);
        Assert.That((_friend.Taper.Burnt, _friend.Taper.Amount > 19f), Is.EqualTo((0, true)));
    }

    [Test]
    public void Every_candle_is_lit_for_all_who_stand_by_her_and_no_blow_puts_those_out()
    {
        Unit far = _rig.Friend(9), levy = _rig.Friend(2, 2);
        far.Role = UnitRole.Claimant;
        levy.Role = UnitRole.Expendable;
        _rig.Cast(Every, V(0));
        _rig.Run(10);
        Assert.That((_rig.Me.Taper.IsLit, _friend.Taper.IsLit, far.Taper.IsLit, levy.Taper.IsLit, _foe.Taper.IsLit), Is.EqualTo((true, true, false, false, false)));
        _rig.World.Combat.Deal(_foe, _friend, DamageType.True, 5f);
        _rig.Run(5);
        Assert.That(_friend.Taper.IsLit, Is.True);
    }

    [Test]
    public void It_goes_out_with_whoever_carries_it_and_burns_on_without_her()
    {
        _rig.Land("mabel.taper", _rig.Me, _friend);
        _rig.World.Units.Despawn(_rig.Me.Id);
        float health = _friend.Health;
        _rig.Run((int)Each + 1);
        Assert.That(_friend.Health, Is.GreaterThan(health));
        _rig.World.Combat.Deal(null, _friend, DamageType.True, 1e6f);
        _rig.Run(1);
        Assert.That(_friend.Taper.IsLit, Is.False);
    }

    [Test]
    public void The_snuffer_silences()
    {
        _rig.Cast(2, V(8));
        _rig.Run(40);
        Assert.That(_rig.Has(_foe, StatusKind.Silence), Is.True);
    }
}
