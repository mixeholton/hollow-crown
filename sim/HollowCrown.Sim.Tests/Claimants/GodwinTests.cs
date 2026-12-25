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

/// <summary>Godwin, the Turnkey: whom he has chained gets no further from him than the chain is long.</summary>
public class GodwinTests
{
    private const int Shackle = 1, Nobody = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.godwin");

    private Unit Chained(float east)
    {
        Unit foe = _rig.Foe(east);
        _rig.Land("godwin.shackle", _rig.Me, foe);
        return foe;
    }

    [Test]
    public void Whoever_walks_past_the_end_of_the_chain_is_jerked_back_and_hurt()
    {
        Unit foe = Chained(3);
        float health = foe.Health;
        _rig.Run(20);
        Assert.That((foe.Position, foe.Health), Is.EqualTo((V(3), health)), "within its length nothing happens");
        foe.Position = V(4.5f);
        _rig.Run(1);
        Assert.That((foe.Displacement.Kind, foe.Health < health, _rig.Has(foe, StatusKind.Slow)), Is.EqualTo((DisplacementKind.Knockback, true, true)));
        _rig.Run(6);
        Assert.That(Vec2.Distance(foe.Position, _rig.Me.Position), Is.EqualTo(4f - ChainSystem.Hang).Within(0.01f));
    }

    [Test]
    public void It_jerks_once_a_second_and_no_oftener()
    {
        Unit foe = Chained(4.2f);
        _rig.Run(1);
        float once = foe.Health;
        _rig.Run(10);
        foe.Position = V(4.2f);
        _rig.Run(19);
        Assert.That((foe.Health, foe.Position), Is.EqualTo((once, V(4.2f))));
        _rig.Run(1);
        Assert.That(foe.Health, Is.LessThan(once));
        // The same chain put on again begins no new count; another keeper's does.
        float twice = foe.Health;
        _rig.Run(10);
        foe.Position = V(4.2f);
        _rig.Land("godwin.shackle", _rig.Me, foe);
        twice = foe.Health;
        _rig.Run(5);
        Assert.That(foe.Health, Is.EqualTo(twice));
        Unit other = _rig.Friend(-0.2f);
        _rig.Land("godwin.shackle", other, foe);
        twice = foe.Health;
        _rig.Run(1);
        Assert.That(foe.Health, Is.LessThan(twice));
    }

    [Test]
    public void He_drags_them_after_him_when_he_walks()
    {
        Unit foe = Chained(3);
        for (int i = 0; i < 55; i++)
        {
            _rig.Me.Position -= new Vec2(0.1f, 0f);
            _rig.Run(1);
        }
        Assert.That(foe.Position.X, Is.LessThan(V(0).X));
        Assert.That(Vec2.Distance(foe.Position, _rig.Me.Position), Is.LessThan(7f));
        Assert.That(foe.Chain.IsOn, Is.True);
    }

    [Test]
    public void A_dash_breaks_it_and_so_does_a_long_way_at_once()
    {
        Unit foe = Chained(3);
        foe.Displacement.Start(DisplacementKind.Dash, new Vec2(1f, 0f), 18f, 5f);
        _rig.Run(12);
        Assert.That((foe.Chain.IsOn, foe.Position.X > V(7f).X), Is.EqualTo((false, true)));
        foe = Chained(3);
        foe.Position = V(7f); // four metres and three
        foe.Chain.GetType().GetProperty("NextAt", Any)!.SetValue(foe.Chain, 1_000_000L);
        _rig.Run(1);
        Assert.That(foe.Chain.IsOn, Is.True);
        foe.Position = V(7.1f);
        _rig.Run(1);
        Assert.That(foe.Chain.IsOn, Is.False);
    }

    [Test]
    public void It_ends_with_its_time_and_with_either_life()
    {
        Unit foe = Chained(3);
        _rig.Run(104);
        Assert.That(foe.Chain.IsOn, Is.True);
        _rig.Run(2);
        Assert.That(foe.Chain.IsOn, Is.False, "three and a half seconds");
        foe = Chained(3);
        foe.Role = UnitRole.Claimant;
        _rig.World.Combat.Deal(null, foe, DamageType.True, 1e6f);
        _rig.Run(1);
        Assert.That(foe.Chain.IsOn, Is.False);
        foe = Chained(3);
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 1e6f);
        _rig.Run(2);
        Assert.That(foe.Chain.IsOn, Is.False);
    }

    [Test]
    public void No_stone_is_chained_and_nobody_who_is_about_him_leaves()
    {
        Unit stone = _rig.Foe(3, 1), near = _rig.Foe(4), far = _rig.Foe(6), friend = _rig.Friend(2, -1);
        stone.Role = UnitRole.Structure;
        _rig.Cast(Nobody, V(0));
        _rig.Run(13);
        Assert.That((stone.Chain.IsOn, near.Chain.IsOn, far.Chain.IsOn, friend.Chain.IsOn), Is.EqualTo((false, true, false, false)));
        near.Position = V(4.6f);
        _rig.Run(1);
        Assert.That(_rig.Has(near, StatusKind.Stun), Is.True);
    }

    [Test]
    public void He_casts_it_at_one_in_reach()
    {
        Unit foe = _rig.Foe(4.5f);
        _rig.Cast(Shackle, foe);
        _rig.Run(8);
        Assert.That((foe.Chain.Keeper, foe.Displacement.Kind), Is.EqualTo((_rig.Me.Id, DisplacementKind.Knockback)), "from further than the chain is long it draws them in at once");
    }
}
