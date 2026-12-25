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

/// <summary>Isolde, the Weaver: what hurts one of two she has tied hurts the other a little, and drawn tight they meet.</summary>
public class IsoldeTests
{
    private const int Shuttle = 0, Thread = 1, Tight = 2, Loom = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.isolde");

    private float Hurt(Unit unit, float amount, DamageType type = DamageType.True, Unit? by = null)
    {
        float before = unit.Health;
        _rig.World.Combat.Deal(by ?? _rig.Me, unit, type, amount);
        return before - unit.Health;
    }

    [Test]
    public void What_hurts_one_hurts_the_other_a_little_both_ways_and_goes_no_further()
    {
        Unit one = _rig.Foe(5), two = _rig.Foe(5, 2), three = _rig.Foe(5, -3);
        _rig.Cast(Thread, one);
        _rig.Run(8);
        Assert.That((one.Thread.Other, two.Thread.Other, three.Thread.IsTied), Is.EqualTo((two.Id, one.Id, false)), "the nearest");
        float before = two.Health;
        Assert.That(Hurt(one, 100f), Is.EqualTo(100f).Within(0.01f));
        Assert.That(before - two.Health, Is.EqualTo(30f).Within(0.01f));
        before = one.Health;
        Hurt(two, 50f);
        Assert.That((before - one.Health, three.Health), Is.EqualTo((15f, 5000f)));
    }

    [Test]
    public void It_is_what_got_through_that_goes_along_the_thread()
    {
        Unit one = _rig.Foe(5), two = _rig.Foe(5, 2);
        one.Stats.SetBase(StatId.Armor, 100f);
        _rig.Run(3); // the fog
        _rig.Land("isolde.thread", _rig.Me, one);
        float before = two.Health;
        Hurt(one, 100f, DamageType.Physical);
        Assert.That(before - two.Health, Is.EqualTo(15f).Within(0.01f));
    }

    [Test]
    public void A_Claimant_is_tied_before_anyone_nearer_and_nobody_out_of_reach_or_sight_or_of_stone()
    {
        Unit one = _rig.Foe(5), near = _rig.Foe(5, 1.5f), claimant = _rig.Foe(5, 4);
        claimant.Role = UnitRole.Claimant;
        _rig.Run(3);
        _rig.Land("isolde.thread", _rig.Me, one);
        Assert.That((one.Thread.Other, near.Thread.IsTied), Is.EqualTo((claimant.Id, false)));

        SetUp();
        one = _rig.Foe(9);
        Unit stone = _rig.Foe(9, 1), far = _rig.Foe(9, 6.2f), dark = _rig.Foe(13);
        stone.Role = UnitRole.Structure;
        _rig.Run(3);
        Assume.That((_rig.Seen(one), _rig.Seen(dark)), Is.EqualTo((true, false)));
        _rig.Land("isolde.thread", _rig.Me, one);
        Assert.That((one.Thread.IsTied, one.Health < 5000f, stone.Thread.IsTied, far.Thread.IsTied, dark.Thread.IsTied), Is.EqualTo((false, true, false, false, false)));
    }

    [Test]
    public void Apart_from_each_other_it_snaps_and_so_it_does_with_time_and_death()
    {
        Unit one = _rig.Foe(5), two = _rig.Foe(5, 2);
        _rig.Run(3); // the fog
        _rig.Land("isolde.thread", _rig.Me, one);
        two.Position = V(5, 7.9f);
        _rig.Run(1);
        Assert.That((one.Thread.IsTied, two.Thread.IsTied), Is.EqualTo((true, true)));
        two.Position = V(5, 8.1f);
        _rig.Run(1);
        Assert.That((one.Thread.IsTied, two.Thread.IsTied), Is.EqualTo((false, false)));

        two.Position = V(5, 2);
        _rig.Run(3); // the fog
        _rig.Land("isolde.thread", _rig.Me, one);
        _rig.Run(149);
        Assert.That(one.Thread.IsTied, Is.True);
        _rig.Run(1);
        Assert.That((one.Thread.IsTied, two.Thread.IsTied), Is.EqualTo((false, false)));

        _rig.Land("isolde.thread", _rig.Me, one);
        two.Role = UnitRole.Claimant;
        Hurt(two, 1e6f);
        Assert.That(one.Thread.LivingOther, Is.Null);
        _rig.Run(1);
        Assert.That((one.Thread.IsTied, two.Thread.IsTied), Is.EqualTo((false, false)));
    }

    [Test]
    public void Drawn_tight_the_two_are_thrown_together_and_stunned()
    {
        Unit one = _rig.Foe(5), two = _rig.Foe(5, 4), three = _rig.Foe(5, -5.5f);
        _rig.Run(3); // the fog
        _rig.Land("isolde.thread", _rig.Me, one);
        float was = two.Health;
        _rig.Cast(Tight, V(0));
        _rig.Run(15);
        Assert.That((one.Position.Y - 20.5f, two.Position.Y - 20.5f), Is.EqualTo((1.5f, 2.5f)).Within(0.05f));
        Assert.That((two.Health < was, _rig.Has(one, StatusKind.Stun), _rig.Has(two, StatusKind.Stun), one.Thread.IsTied, two.Thread.IsTied), Is.EqualTo((true, true, true, false, false)));
        Assert.That((three.Position, three.Health), Is.EqualTo((V(5, -5.5f), 5000f)));
    }

    [Test]
    public void Only_her_own_threads_are_drawn()
    {
        Unit one = _rig.Foe(5), two = _rig.Foe(5, 4);
        _rig.Run(3); // the fog
        _rig.Land("isolde.thread", _rig.Friend(2), one);
        _rig.Land("isolde.draw_tight", _rig.Me, _rig.Me);
        _rig.Run(10);
        Assert.That((one.Position, two.Thread.IsTied), Is.EqualTo((V(5), true)));
    }

    [Test]
    public void The_loom_ties_everyone_in_a_ring()
    {
        Unit[] all = { _rig.Foe(6), _rig.Foe(6, 2), _rig.Foe(7, -2) };
        Unit outside = _rig.Foe(6, 5);
        _rig.Cast(Loom, V(6));
        _rig.Run(35);
        Assert.That(all.Select(u => u.Health < 5000f), Is.All.True);
        Assert.That(all.Select(u => u.Thread.Other), Is.EquivalentTo(all.Select(u => u.Id)));
        Assert.That(all.Select(u => u.Thread.Other == u.Id), Is.All.False);
        Assert.That((outside.Health, outside.Thread.IsTied), Is.EqualTo((5000f, false)));
        _rig.Cast(Shuttle, V(9));
        float before = all[0].Health;
        _rig.Run(20);
        Assert.That(all[0].Health, Is.LessThan(before));
    }

    [Test]
    public void A_friend_of_who_strikes_is_not_hurt_through_it()
    {
        Unit one = _rig.Foe(5), two = _rig.Foe(5, 2);
        _rig.Run(3); // the fog
        _rig.Land("isolde.thread", _rig.Me, one);
        Assert.That(one.Thread.IsTied, Is.True);
        float before = two.Health;
        Hurt(one, 100f, by: _rig.Foe(0, 5));
        Assert.That(two.Health, Is.EqualTo(before));
    }
}
