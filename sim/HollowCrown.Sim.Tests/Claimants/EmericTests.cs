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

/// <summary>Emeric, the Steeplejack: lightning along the lines between him and his rods (docs/BLUEPRINT.md §13).</summary>
public class EmericTests
{
    private const int Rod = 0, Lightning = 1, Flash = 2, Thunder = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.emeric");

    private List<Unit> Rods()
    {
        var rods = new List<Unit>();
        foreach (Unit u in _rig.World.Units) if (u.Summon.Kind == SummonKind.Rod && !u.IsDead) rods.Add(u);
        return rods;
    }

    /// <summary>As the ability sets one, cooldown or not.</summary>
    private void Set(Vec2 at, Unit? by = null)
    {
        by ??= _rig.Me;
        foreach (IEffect effect in ClaimantCatalogueTests.Abilities().Get("emeric.rod").Effects) effect.Apply(new EffectContext(_rig.World, by, 1, at, null));
        _rig.Run(1);
    }

    private void Strike()
    {
        _rig.Cast(Lightning, _rig.Me.Position);
        _rig.Run(10);
    }

    [Test]
    public void A_rod_strikes_where_it_comes_down()
    {
        Unit under = _rig.Foe(6f), beside = _rig.Foe(8.5f), friend = _rig.Friend(6.5f);
        Set(V(6f));
        Assert.That(Rods(), Has.Count.EqualTo(1));
        Assert.That((under.Health, beside.Health, friend.Health == friend.Stats.Get(StatId.MaxHealth)), Is.EqualTo((4970f, 5000f, true)));
    }

    [Test]
    public void It_runs_from_him_to_each_rod_and_between_the_rods_and_strikes_each_once()
    {
        Set(V(6f));
        Set(V(6f, 6f));
        Unit first = _rig.Foe(3f), between = _rig.Foe(6f, 3f), beside = _rig.Foe(3f, -1.5f), atTheRod = _rig.Foe(6.5f, 0.5f), friend = _rig.Friend(4f), beyond = _rig.Foe(9f);
        Strike();
        Assert.That((first.Health < 5000f, between.Health < 5000f, atTheRod.Health < 5000f), Is.EqualTo((true, true, true)));
        Assert.That((beside.Health, friend.Health, beyond.Health), Is.EqualTo((5000f, 5000f, 5000f)));
        Assert.That(atTheRod.Health, Is.EqualTo(first.Health), "where two lines meet it strikes once");
        Assert.That(_rig.Has(first, StatusKind.Slow), Is.True);
    }

    [Test]
    public void Too_far_apart_there_is_no_line_and_without_a_rod_none_at_all()
    {
        Unit foe = _rig.Foe(3f);
        Strike();
        Assert.That(foe.Health, Is.EqualTo(5000f));
        SetUp();
        foe = _rig.Foe(3f);
        Set(V(8.1f));
        Strike();
        Assert.That(foe.Health, Is.EqualTo(5000f));
        SetUp();
        foe = _rig.Foe(3f);
        Set(V(7.9f));
        Strike();
        Assert.That(foe.Health, Is.LessThan(5000f));
    }

    [Test]
    public void Another_s_rods_are_not_his_and_a_broken_one_carries_nothing()
    {
        Unit foe = _rig.Foe(3f), other = _rig.Friend(-9f, 5f);
        Set(V(6f), other);
        Strike();
        Assert.That(foe.Health, Is.EqualTo(5000f));
        SetUp();
        foe = _rig.Foe(3f);
        Set(V(6f));
        Unit rod = Rods()[0];
        Assert.That((rod.Role, rod.Health), Is.EqualTo((UnitRole.Device, 2f)));
        for (int i = 0; i < 2; i++) _rig.World.Combat.Deal(foe, rod, DamageType.True, 1f);
        Strike();
        Assert.That((foe.Health, Rods().Count), Is.EqualTo((5000f, 0)));
    }

    [Test]
    public void There_are_three_at_most_and_the_oldest_makes_room()
    {
        for (int i = 0; i < 4; i++) Set(V(2f + i));
        Assert.That(Rods().Select(r => r.Position.X - V(0f).X), Is.EquivalentTo(new[] { 3f, 4f, 5f }));
        Assert.That(_rig.Me.Order.Type, Is.EqualTo(OrderType.None), "they are in nobody's way and run nowhere");
        _rig.Run(20 * 30);
        Assert.That(Rods(), Is.Empty, "their time is up");
    }

    [Test]
    public void Those_whom_it_strikes_are_as_many_as_stand_there()
    {
        Set(V(6f));
        Unit[] row = Enumerable.Range(0, 12).Select(i => _rig.Foe(1f + 0.4f * i)).ToArray();
        Strike();
        Assert.That(row.Select(u => u.Health), Is.All.EqualTo(row[0].Health).And.All.LessThan(5000f));
    }

    [Test]
    public void The_thunderhead_sets_three_in_a_ring_and_stuns_within_it_after_a_moment()
    {
        Set(V(-3f));
        Unit foe = _rig.Foe(6f), out_ = _rig.Foe(6f, 5f);
        _rig.Cast(Thunder, V(6f));
        _rig.Run(13);
        Assert.That(Rods().Select(r => Vec2.Distance(r.Position, V(6f))), Is.EqualTo(new[] { 3f, 3f, 3f }).Within(1e-3f));
        Assert.That(foe.Health, Is.EqualTo(5000f), "time to walk out");
        _rig.Run(25);
        Assert.That((foe.Health < 5000f, _rig.Has(foe, StatusKind.Stun), out_.Health), Is.EqualTo((true, true, 5000f)));
    }

    [Test]
    public void The_flash_blinds_and_throws_back_who_is_near()
    {
        Unit near = _rig.Foe(2f), far = _rig.Foe(4.5f);
        _rig.Cast(Flash, _rig.Me.Position);
        _rig.Run(16);
        Assert.That((_rig.Has(near, StatusKind.Blind), _rig.Has(far, StatusKind.Blind)), Is.EqualTo((true, false)));
        Assert.That(Vec2.Distance(near.Position, V(4f)), Is.LessThan(0.1f));
    }

    [Test]
    public void Whom_it_struck_before_it_does_not_strike_again_from_afar()
    {
        Set(V(6f));
        Unit first = _rig.Foe(3f), second = _rig.Foe(3f, 5f);
        _rig.Land("emeric.lightning", _rig.Me, _rig.Me);
        float once = first.Health;
        Assume.That((once < 5000f, second.Health), Is.EqualTo((true, 5000f)));
        (first.Position, second.Position) = (second.Position, first.Position);
        _rig.Run(1);
        once = first.Health;
        _rig.Land("emeric.lightning", _rig.Me, _rig.Me);
        Assert.That((first.Health, second.Health < 5000f), Is.EqualTo((once, true)));
    }

    [Test]
    public void A_rod_broken_this_very_moment_carries_nothing()
    {
        Set(V(6f));
        Unit foe = _rig.Foe(3f), rod = Rods()[0];
        for (int i = 0; i < 2; i++) _rig.World.Combat.Deal(foe, rod, DamageType.True, 1f);
        Assume.That((rod.IsDead, rod.IsAlive), Is.EqualTo((true, true)));
        _rig.Land("emeric.lightning", _rig.Me, _rig.Me);
        Assert.That(foe.Health, Is.EqualTo(5000f));
    }
}
