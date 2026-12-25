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

/// <summary>Dunstan, the Ploughman: furrows that carry friends and hinder enemies (docs/BLUEPRINT.md §13).</summary>
public class DunstanTests
{
    private const int Furrow = 0, Harrow = 1, Plough = 2, Field = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.dunstan");

    private float Speed(Unit u) => u.Stats.Get(StatId.MoveSpeed);

    [Test]
    public void In_a_furrow_friends_are_quicker_and_enemies_slower_all_along_it()
    {
        Unit friend = _rig.Friend(5.8f, 0.5f), foe = _rig.Foe(3f), beside = _rig.Foe(3f, 2f), beyond = _rig.Foe(7.2f), stone = _rig.Foe(4.5f);
        stone.Role = UnitRole.Structure;
        _rig.Cast(Furrow, V(6f));
        _rig.Run(12);
        Assert.That(Speed(friend), Is.EqualTo(3.6f).Within(0.01f));
        Assert.That((_rig.Has(foe, StatusKind.Slow), _rig.Has(beside, StatusKind.Slow), _rig.Has(beyond, StatusKind.Slow), _rig.Has(stone, StatusKind.Slow)), Is.EqualTo((true, false, false, false)));
        for (float along = 0.3f; along < 6f; along += 0.3f)
        {
            Unit other = _rig.Foe(along, 0.9f);
            _rig.Run(5);
            Assert.That(_rig.Has(other, StatusKind.Slow), Is.True, $"at {along} m");
            other.Position = V(along, 9f);
        }
    }

    /// <summary>Where the row's areas overlap, or two furrows cross, it is one ground.</summary>
    [Test]
    public void It_does_its_work_once_in_half_a_second_however_often_one_is_in_it()
    {
        Unit friend = _rig.Friend(3f);
        _rig.Cast(Furrow, V(6f));
        _rig.Run(8);
        _rig.Land("dunstan.furrow", _rig.Me, friend);
        var seen = new HashSet<float>();
        for (int i = 0; i < 90; i++)
        {
            _rig.Run(1);
            seen.Add((float)Math.Round(Speed(friend), 2));
        }
        Assert.That(seen, Is.SubsetOf(new[] { 3f, 3.6f, 4.2f }));
        int fast = 0;
        for (int i = 0; i < 15; i++)
        {
            if (Speed(friend) > 3.7f) fast++;
            _rig.Run(1);
        }
        Assert.That(fast, Is.LessThanOrEqualTo(3), "but for the moment in which one goes and the next has come");
    }

    [Test]
    public void It_closes_after_four_seconds()
    {
        Unit foe = _rig.Foe(3f);
        _rig.Cast(Furrow, V(6f));
        _rig.Run(8);
        long until = _rig.World.Tick + 120;
        Assume.That(_rig.World.Areas.Count, Is.GreaterThan(3));
        while (_rig.World.Tick < until + 2) _rig.Run(1);
        Assert.That(_rig.World.Areas.Count, Is.Zero);
        _rig.Run(20);
        Assert.That(_rig.Has(foe, StatusKind.Slow), Is.False);
    }

    [Test]
    public void The_harrow_holds_only_those_who_stand_in_a_furrow_of_his()
    {
        Unit inIt = _rig.Foe(2f), offIt = _rig.Foe(-2f);
        _rig.Cast(Furrow, V(6f));
        _rig.Run(12);
        float before = inIt.Health;
        _rig.Cast(Harrow, _rig.Me.Position);
        _rig.Run(8);
        Assert.That((_rig.Has(inIt, StatusKind.Root), _rig.Has(offIt, StatusKind.Root)), Is.EqualTo((true, false)));
        Assert.That((offIt.Health < 5000f, before - inIt.Health > 5000f - offIt.Health + 25f), Is.EqualTo((true, true)));
        inIt.Position = V(-2f, 1f);
        _rig.Run(60);
        Assert.That(inIt.Furrow.IsIn(_rig.Me.Id, _rig.World.Tick), Is.False);
        _rig.Land("dunstan.harrow", _rig.Me, _rig.Me);
        Assert.That(_rig.Has(inIt, StatusKind.Root), Is.False, "out of it");
    }

    [Test]
    public void Another_s_furrow_holds_nobody_for_him()
    {
        Unit foe = _rig.Foe(2f), other = _rig.Friend(0f, 0.2f);
        _rig.Land("dunstan.furrow", other, foe);
        _rig.Run(4);
        Assume.That((foe.Furrow.IsIn(other.Id, _rig.World.Tick), foe.Furrow.IsIn(_rig.Me.Id, _rig.World.Tick)), Is.EqualTo((true, false)));
        _rig.Land("dunstan.harrow", _rig.Me, _rig.Me);
        Assert.That(_rig.Has(foe, StatusKind.Root), Is.False);
    }

    [Test]
    public void He_goes_behind_the_plough_and_leaves_a_furrow()
    {
        _rig.Cast(Plough, V(3f));
        _rig.Run(14);
        Assert.That(Vec2.Distance(_rig.Me.Position, V(4.5f)), Is.LessThan(0.1f));
        Unit foe = _rig.Foe(0.8f);
        _rig.Run(5);
        Assert.That(_rig.Has(foe, StatusKind.Slow), Is.True);
    }

    [Test]
    public void The_field_is_three_furrows_and_they_cut()
    {
        Unit[] rows = { _rig.Foe(5f, -2f), _rig.Foe(5f), _rig.Foe(5f, 2f) };
        Unit outside = _rig.Foe(5f, 3.6f);
        _rig.Cast(Field, V(8f));
        _rig.Run(14);
        float[] first = rows.Select(u => u.Health).ToArray();
        Assert.That(first, Is.All.LessThan(4900f));
        _rig.Run(30);
        Assert.That(rows.Select((u, i) => u.Health < first[i]), Is.All.True);
        Assert.That(outside.Health, Is.EqualTo(5000f));
    }
}
