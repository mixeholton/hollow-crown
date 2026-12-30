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

/// <summary>Pell, the Jester: nobody stays where they stood.</summary>
public class PellTests
{
    private const int Change = 1, Box = 2, Everybody = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.pell");

    private Unit Claimant(float east, float north = 0f)
    {
        Unit foe = _rig.Foe(east, north);
        foe.Role = UnitRole.Claimant;
        return foe;
    }

    private static void At(Unit unit, Vec2 at) => Assert.That(Vec2.Distance(unit.Position, at), Is.LessThan(0.3f), $"{unit.Position}, not {at}");

    [Test]
    public void He_and_the_first_it_hits_change_places()
    {
        Unit near = Claimant(5), far = Claimant(7);
        _rig.Cast(Change, V(8));
        _rig.Run(25);
        At(_rig.Me, V(5));
        At(near, V(0));
        At(far, V(7));
        Assert.That((near.Health < 5000, far.Health), Is.EqualTo((true, 5000f)));
    }

    [Test]
    public void It_ends_what_was_carrying_them_and_where_they_were_going()
    {
        Unit foe = Claimant(5);
        foe.Displacement.Start(DisplacementKind.Dash, new Vec2(0f, 1f), 10f, 8f);
        new SwapEffect().Apply(new EffectContext(_rig.World, _rig.Me, 1, foe.Position, foe));
        Assert.That(foe.Displacement.IsActive, Is.False);
        _rig.Run(10);
        At(foe, V(0));
    }

    [Test]
    public void Neither_a_beast_nor_stone_nor_a_friend_nor_the_dead_change_with_him()
    {
        Unit beast = _rig.Foe(5), stone = _rig.Foe(6), friend = _rig.Friend(7), dead = Claimant(8), knight = _rig.Foe(9);
        knight.Role = UnitRole.Expendable;
        knight.Brain.GetType().GetProperty("Kind", Any)!.SetValue(knight.Brain, BrainKind.Knight);
        beast.Role = UnitRole.Expendable;
        beast.Brain.GetType().GetProperty("Kind", Any)!.SetValue(beast.Brain, BrainKind.Monster);
        stone.Role = UnitRole.Structure;
        friend.Role = UnitRole.Claimant;
        _rig.World.Combat.Deal(null, dead, DamageType.True, 1e6f);
        foreach (Unit other in new[] { beast, stone, friend, dead, knight })
        {
            Vec2 stood = other.Position;
            new SwapEffect().Apply(new EffectContext(_rig.World, _rig.Me, 1, other.Position, other));
            Assert.That((other.Position, _rig.Me.Position), Is.EqualTo((stood, V(0))));
        }
        Unit levy = _rig.Foe(4);
        levy.Role = UnitRole.Expendable;
        new SwapEffect().Apply(new EffectContext(_rig.World, _rig.Me, 1, levy.Position, levy));
        Assert.That((levy.Position, _rig.Me.Position), Is.EqualTo((V(0), V(4))));
    }

    [Test]
    public void The_box_opens_where_he_stood_when_he_has_gone()
    {
        Unit there = Claimant(1.5f), later = Claimant(5);
        _rig.Cast(Box, V(8));
        _rig.Run(5);
        _rig.Me.Position = V(5, 0.5f);
        _rig.Run(20);
        Assert.That(there.Health, Is.EqualTo(5000), "it has not opened yet");
        _rig.Run(15);
        Assert.That((_rig.Has(there, StatusKind.Stun), later.Health), Is.EqualTo((true, 5000f)));
        Assert.That(there.Health, Is.LessThan(4950));
    }

    [Test]
    public void Everybody_goes_where_the_next_stood()
    {
        Unit a = Claimant(5), b = Claimant(6, 1), c = Claimant(4, -1), levy = _rig.Foe(5, 1.5f), outside = Claimant(11);
        levy.Role = UnitRole.Expendable;
        _rig.Cast(Everybody, V(5));
        _rig.Run(16);
        At(a, V(6, 1));
        At(b, V(4, -1));
        At(c, V(5));
        At(levy, V(5, 1.5f));
        At(outside, V(11));
        At(_rig.Me, V(0));
        Assert.That((_rig.Has(a, StatusKind.Silence), _rig.Has(outside, StatusKind.Silence)), Is.EqualTo((true, false)));
    }

    [Test]
    public void One_alone_changes_with_him_and_with_nobody_there_he_stays()
    {
        _rig.Cast(Everybody, V(5));
        _rig.Run(16);
        At(_rig.Me, V(0));
        Unit alone = Claimant(5);
        _rig.Land("pell.everybody_change", _rig.Me, alone);
        At(alone, V(0));
        At(_rig.Me, V(5));
    }

    [Test]
    public void The_dead_jester_changes_with_nobody()
    {
        Unit alone = Claimant(5);
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 1e6f);
        _rig.Land("pell.everybody_change", _rig.Me, alone);
        new SwapEffect().Apply(new EffectContext(_rig.World, _rig.Me, 1, alone.Position, alone));
        Assert.That((alone.Position, _rig.Me.Position), Is.EqualTo((V(5), V(0))));
    }
}
