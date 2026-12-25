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

/// <summary>Agnes, the Beekeeper: her bees go with a friend and sting whoever hurts that friend.</summary>
public class AgnesTests
{
    private const int Jar = 0, Guards = 1, Honey = 2, Hive = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.agnes");

    private void Hurt(Unit friend, Unit by) => _rig.World.Combat.Deal(by, friend, DamageType.True, 10f);

    [Test]
    public void Whoever_hurts_the_friend_is_stung_and_not_again_at_once()
    {
        Unit friend = _rig.Friend(3), foe = _rig.Foe(6), other = _rig.Foe(6, 3);
        _rig.Cast(Guards, friend);
        _rig.Run(3);
        Assert.That(friend.Swarm.IsActive, Is.True);
        _rig.Run(10);
        Assert.That((foe.Health, other.Health), Is.EqualTo((5000f, 5000f)), "they start nothing");
        Hurt(friend, foe);
        _rig.Run(2);
        float once = 5000f - foe.Health;
        Assert.That((once > 0f, _rig.Has(foe, StatusKind.Slow), other.Health), Is.EqualTo((true, true, 5000f)));
        Hurt(friend, foe);
        _rig.Run(20);
        Assert.That(5000f - foe.Health, Is.EqualTo(once), "they are still busy");
        _rig.Run(5);
        Assert.That(5000f - foe.Health, Is.EqualTo(2f * once).Within(0.01f), "but they do not forget");
        _rig.Run(40);
        Assert.That(5000f - foe.Health, Is.EqualTo(2f * once).Within(0.01f), "one sting for one attack");
    }

    [Test]
    public void They_do_not_fly_far_nor_sting_stone()
    {
        Unit friend = _rig.Friend(0, 1), far = _rig.Foe(8.5f, 1), stone = _rig.Foe(3);
        stone.Role = UnitRole.Structure;
        _rig.Land("agnes.guards", _rig.Me, friend);
        Hurt(friend, far);
        _rig.Run(3);
        Assert.That(far.Health, Is.EqualTo(5000f));
        Hurt(friend, stone);
        _rig.Run(3);
        Assert.That(stone.Health, Is.EqualTo(5000f));
    }

    [Test]
    public void What_was_done_before_they_came_or_after_they_left_is_not_their_quarrel()
    {
        Unit friend = _rig.Friend(3), foe = _rig.Foe(6);
        _rig.Run(5);
        Hurt(friend, foe);
        _rig.Run(1);
        _rig.Land("agnes.guards", _rig.Me, friend);
        _rig.Run(149);
        Assert.That((foe.Health, friend.Swarm.IsActive), Is.EqualTo((5000f, true)));
        _rig.Run(1);
        Assert.That(friend.Swarm.IsActive, Is.False);
        Hurt(friend, foe);
        _rig.Run(5);
        Assert.That(foe.Health, Is.EqualTo(5000f));
    }

    [Test]
    public void The_jar_poisons_a_place_and_honey_heals()
    {
        Unit foe = _rig.Foe(5), friend = _rig.Friend(2);
        _rig.Cast(Jar, V(5));
        _rig.Run(40);
        Assert.That((_rig.Has(foe, StatusKind.DamageOverTime), _rig.Has(foe, StatusKind.Slow), foe.Health < 5000f), Is.EqualTo((true, true, true)));
        _rig.World.Combat.Deal(null, friend, DamageType.True, 4000f);
        _rig.Cast(Honey, friend);
        _rig.Run(8);
        Assert.That(friend.Health, Is.EqualTo(1075f).Within(0.1f));
    }

    [Test]
    public void The_whole_hive_goes_with_everyone_about_her()
    {
        Unit near = _rig.Friend(4), far = _rig.Friend(8), foe = _rig.Foe(5);
        _rig.World.Combat.Deal(null, near, DamageType.True, 4000f);
        _rig.Cast(Hive, V(0));
        _rig.Run(10);
        Assert.That((_rig.Me.Swarm.IsActive, near.Swarm.IsActive, far.Swarm.IsActive, foe.Swarm.IsActive, near.Health), Is.EqualTo((true, true, false, false, 1090f)));
        Hurt(_rig.Me, foe);
        _rig.Run(2);
        Assert.That(foe.Health, Is.LessThan(5000f));
        _rig.World.Combat.Deal(null, near, DamageType.True, 1e6f);
        near.Role = UnitRole.Claimant;
        _rig.Run(2);
        Assert.That(near.Swarm.IsActive, Is.False);
    }
}
