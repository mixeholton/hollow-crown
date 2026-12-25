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

/// <summary>Fulk, the Falconer: his hawk sits on whom he loosed it at, sees for him and strikes with him.</summary>
public class FulkTests
{
    private const int Loose = 0, Aloft = 1, Lure = 2, Stoop = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.fulk");

    private Unit? Hawk()
    {
        foreach (Unit u in _rig.World.Units) if (u.Summon.Kind == SummonKind.Hawk) return u;
        return null;
    }

    private float Blow(Unit foe)
    {
        for (int t = 0; t < 200; t++)
        {
            float before = foe.Health;
            _rig.Run(1);
            if (foe.Health < before) return before - foe.Health;
        }
        throw new InvalidOperationException("no blow");
    }

    [Test]
    public void The_hawk_sits_on_its_quarry_wherever_that_goes_and_strikes_with_each_of_his_attacks()
    {
        Unit foe = _rig.Foe(5), other = _rig.Foe(-5);
        _rig.Strike(other);
        float alone = Blow(other);
        _rig.Cast(Loose, foe);
        _rig.Run(8);
        Unit hawk = Hawk()!;
        Assert.That((hawk.Summon.Quarry, hawk.Role, hawk.Position), Is.EqualTo((foe.Id, UnitRole.Device, V(5) + SummonSystem.Perch)));
        foe.Position = V(4, 3);
        _rig.Run(1);
        Assert.That(hawk.Position, Is.EqualTo(V(4, 3) + SummonSystem.Perch));
        _rig.Strike(foe);
        float ad = _rig.Me.Stats.Get(StatId.AttackDamage);
        Assert.That(Blow(foe), Is.EqualTo(alone + 16f + 0.15f * ad).Within(0.1f), "level 6 is the second rank");
        _rig.Strike(other);
        Assert.That(Blow(other), Is.EqualTo(alone).Within(0.1f));
    }

    [Test]
    public void It_shows_him_its_quarry_in_the_dark()
    {
        Unit foe = _rig.Foe(5);
        _rig.Cast(Loose, foe);
        _rig.Run(8);
        foe.Position = V(25);
        _rig.Run(6);
        Assert.That(_rig.Seen(foe), Is.True);
        _rig.World.Combat.Deal(foe, Hawk()!, DamageType.True, 2f);
        _rig.Run(6);
        Assert.That((Hawk(), _rig.Seen(foe)), Is.EqualTo(((Unit?)null, false)), "struck down with two blows");
    }

    [Test]
    public void It_comes_home_when_its_quarry_dies_and_when_its_time_is_up_and_there_is_one()
    {
        Unit foe = _rig.Foe(5), next = _rig.Foe(5, 3);
        _rig.Land("fulk.loose", _rig.Me, foe);
        _rig.Land("fulk.loose", _rig.Me, next);
        Assert.That(Hawk()!.Summon.Quarry, Is.EqualTo(next.Id));
        int hawks = 0;
        foreach (Unit u in _rig.World.Units) if (u.Summon.Kind == SummonKind.Hawk) hawks++;
        Assert.That(hawks, Is.EqualTo(1));
        _rig.World.Combat.Deal(null, next, DamageType.True, 1e6f);
        _rig.Run(2);
        Assert.That(Hawk(), Is.Null);
        _rig.Land("fulk.loose", _rig.Me, foe);
        _rig.Run(209);
        Assert.That(Hawk(), Is.Not.Null);
        _rig.Run(1);
        Assert.That(Hawk(), Is.Null);
    }

    [Test]
    public void It_sits_on_no_friend_and_no_stone()
    {
        Unit stone = _rig.Foe(5);
        stone.Role = UnitRole.Structure;
        _rig.Land("fulk.loose", _rig.Me, _rig.Friend(3));
        _rig.Land("fulk.loose", _rig.Me, stone);
        Assert.That(Hawk(), Is.Null);
    }

    [Test]
    public void Sent_up_it_shows_him_a_place_and_the_lure_moves_him()
    {
        Unit foe = _rig.Foe(15);
        _rig.Run(3);
        Assert.That(_rig.Seen(foe), Is.False);
        _rig.Cast(Aloft, V(12));
        _rig.Run(6);
        Assert.That(_rig.Seen(foe), Is.True);
        _rig.Cast(Lure, V(0, 4));
        _rig.Run(12);
        Assert.That(_rig.Me.Position.Y, Is.EqualTo(24.5f).Within(0.05f));
    }

    [Test]
    public void The_stoop_strikes_hard_and_the_hawk_stays()
    {
        Unit foe = _rig.Foe(8);
        _rig.Cast(Stoop, foe);
        _rig.Run(15);
        float ad = _rig.Me.Stats.Get(StatId.AttackDamage);
        Assert.That(5000f - foe.Health, Is.EqualTo(160f + 0.9f * ad).Within(0.1f));
        Assert.That((_rig.Has(foe, StatusKind.Slow), Hawk()!.Summon.Quarry), Is.EqualTo((true, foe.Id)));
    }
}
