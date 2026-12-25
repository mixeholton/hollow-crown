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

/// <summary>Osric, the Smith: his blows heat his iron, and white hot the next ability does more (docs/BLUEPRINT.md §13).</summary>
public class OsricTests
{
    private const int Hammer = 0, Bellows = 1, Iron = 2, Forge = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.osric");

    private HeatState Heat => _rig.Me.Heat;

    private void Blows(Unit foe, int more)
    {
        int before = Heat.Count;
        _rig.Strike(foe);
        for (int t = 0; t < 400 && Heat.Count < before + more; t++) _rig.Run(1);
        Assert.That(Heat.Count, Is.EqualTo(before + more));
    }

    [Test]
    public void Every_blow_heats_it_and_the_fifth_makes_it_white()
    {
        Unit foe = _rig.Foe(1.7f);
        Blows(foe, 4);
        Assert.That(Heat.IsWhite, Is.False);
        Blows(foe, 1);
        Assert.That(Heat.IsWhite, Is.True);
        _rig.Run(60);
        Assert.That(Heat.Count, Is.EqualTo(5), "no hotter than that");
    }

    [Test]
    public void Stone_and_devices_heat_nothing()
    {
        Unit stone = _rig.Foe(1.7f), thing = _rig.Foe(0, 1.7f);
        stone.Role = UnitRole.Structure;
        thing.Role = UnitRole.Device;
        _rig.Strike(stone);
        _rig.Run(90);
        Assert.That(stone.Health, Is.LessThan(5000f));
        _rig.Strike(thing);
        _rig.Run(90);
        Assert.That((thing.Health < 5000f, Heat.Count), Is.EqualTo((true, 0)));
    }

    [Test]
    public void Left_alone_five_seconds_it_cools_by_one_a_second()
    {
        Heat.GetType().GetMethod("Add", Any)!.Invoke(Heat, new object[] { 3, _rig.World.Tick });
        _rig.Run(149);
        Assert.That(Heat.Count, Is.EqualTo(3));
        _rig.Run(1);
        Assert.That(Heat.Count, Is.EqualTo(2));
        _rig.Run(29);
        Assert.That(Heat.Count, Is.EqualTo(2));
        _rig.Run(1);
        Assert.That(Heat.Count, Is.EqualTo(1));
        _rig.Run(60);
        Assert.That(Heat.Count, Is.Zero);
    }

    private void MakeWhite() => Heat.GetType().GetMethod("Add", Any)!.Invoke(Heat, new object[] { 9, _rig.World.Tick });

    [Test]
    public void White_hot_the_hammer_does_more_and_burns_and_the_iron_is_cold()
    {
        Unit foe = _rig.Foe(2f);
        _rig.Cast(Hammer, V(2));
        _rig.Run(8);
        float cold = 5000f - foe.Health;
        Assert.That((cold > 0f, _rig.Has(foe, StatusKind.DamageOverTime)), Is.EqualTo((true, false)));

        SetUp();
        foe = _rig.Foe(2f);
        MakeWhite();
        _rig.Cast(Hammer, V(2));
        _rig.Run(8);
        float ad = _rig.Me.Stats.Get(StatId.AttackDamage);
        Assert.That(5000f - foe.Health, Is.EqualTo(cold + 45f + 0.5f * ad).Within(0.1f));
        Assert.That((_rig.Has(foe, StatusKind.DamageOverTime), Heat.Count), Is.EqualTo((true, 0)));
    }

    [Test]
    public void The_shield_quenches_it_just_as_well_and_only_one_of_them_does()
    {
        Unit foe = _rig.Foe(2f);
        MakeWhite();
        _rig.Cast(Iron, V(0));
        _rig.Run(2);
        float max = _rig.Me.Stats.Get(StatId.MaxHealth);
        Assert.That(_rig.Me.Shields.Total, Is.EqualTo(120f + 0.07f * max).Within(0.1f));
        Assert.That((foe.Health < 5000f, _rig.Has(foe, StatusKind.Slow), Heat.Count), Is.EqualTo((true, true, 0)));
        _rig.Cast(Hammer, V(2));
        _rig.Run(8);
        Assert.That(_rig.Has(foe, StatusKind.DamageOverTime), Is.False);
    }

    [Test]
    public void The_bellows_heat_it_by_two_and_the_forge_all_the_way()
    {
        _rig.Cast(Bellows, V(0));
        _rig.Run(2);
        Assert.That(Heat.Count, Is.EqualTo(2));
        Unit foe = _rig.Foe(3f);
        _rig.Cast(Forge, V(3));
        _rig.Run(13);
        float first = foe.Health;
        Assert.That((first < 5000f, _rig.Has(foe, StatusKind.KnockUp), Heat.IsWhite), Is.EqualTo((true, true, true)));
        _rig.Run(60);
        Assert.That(foe.Health, Is.LessThan(first), "the ground burns on");
    }

    [Test]
    public void Death_puts_it_out_and_nobody_else_has_any()
    {
        MakeWhite();
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 1e6f);
        _rig.Run(2);
        Assert.That((Heat.Count, Heat.Rule.Most), Is.EqualTo((0, 5)));
        Unit other = new ClaimantRig("claimant.wat").Me;
        other.Heat.GetType().GetMethod("Add", Any)!.Invoke(other.Heat, new object[] { 9, 1L });
        Assert.That((other.Heat.Count, other.Heat.IsWhite), Is.EqualTo((0, false)));
    }
}
