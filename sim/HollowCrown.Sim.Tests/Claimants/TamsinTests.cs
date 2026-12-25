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

/// <summary>Tamsin, the Tinker: her nails spring on to the next enemy (docs/BLUEPRINT.md §13).</summary>
public class TamsinTests
{
    private const int Punch = 0, Clatter = 1, Pack = 2, Box = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.tamsin");

    private float Attack => _rig.Me.Stats.Get(StatId.AttackDamage);

    /// <summary>Until the first attack has struck and sprung as often as it will.</summary>
    private void One(Unit at)
    {
        _rig.Strike(at);
        float before = at.Health;
        for (int i = 0; i < 90 && at.IsAlive && at.Health >= before; i++) _rig.Run(1);
        _rig.World.Commands.Enqueue(global::HollowCrown.Sim.Commands.Command.Stop(_rig.Me.Id));
        _rig.Run(25);
    }

    [Test]
    public void A_nail_springs_on_to_the_nearest_other_enemy_with_less_than_half()
    {
        Unit first = _rig.Foe(4f), next = _rig.Foe(5.5f), farther = _rig.Foe(4f, 3f), friend = _rig.Friend(4f, 1f);
        One(first);
        Assert.That((5000f - first.Health, 5000f - next.Health), Is.EqualTo((Attack, 0.45f * Attack)).Within(0.05f));
        Assert.That((farther.Health, friend.Health), Is.EqualTo((5000f, 5000f)), "once only");
    }

    [Test]
    public void Out_of_reach_or_out_of_sight_there_is_no_next()
    {
        Unit first = _rig.Foe(4f), far = _rig.Foe(9.2f), stone = _rig.Foe(4f, 2f), rod = _rig.Foe(4f, -1f);
        stone.Role = UnitRole.Structure;
        rod.Role = UnitRole.Device;
        One(first);
        Assert.That((first.Health < 5000f, far.Health, stone.Health, rod.Health), Is.EqualTo((true, 5000f, 5000f, 5000f)));
        SetUp();
        first = _rig.Foe(4f);
        Unit hidden = _rig.Foe(7.5f);
        _rig.Me.SightRange = 5.5f;
        One(first);
        Assert.That((first.Health < 5000f, hidden.Health), Is.EqualTo((true, 5000f)));
    }

    [Test]
    public void From_stone_nothing_springs_and_what_dies_of_it_passes_it_on()
    {
        Unit stone = _rig.Foe(4f), by = _rig.Foe(5f);
        stone.Role = UnitRole.Structure;
        One(stone);
        Assert.That((stone.Health < 5000f, by.Health), Is.EqualTo((true, 5000f)));
        SetUp();
        Unit weak = _rig.Foe(4f), behind = _rig.Foe(5f);
        _rig.World.Combat.Deal(null, weak, DamageType.True, 4999f);
        One(weak);
        Assert.That((weak.IsAlive && !weak.IsDead, behind.Health < 5000f), Is.EqualTo((false, true)));
    }

    [Test]
    public void Out_of_the_whole_box_they_spring_three_times_and_lose_less()
    {
        Unit[] ring = { _rig.Foe(4f), _rig.Foe(5.4f), _rig.Foe(7.2f), _rig.Foe(9.4f), _rig.Foe(12f) };
        float plain = Attack;
        _rig.Me.SightRange = 20f;
        _rig.Cast(Box, _rig.Me.Position);
        _rig.Run(2);
        Assert.That(Attack, Is.EqualTo(plain + 12f).Within(0.01f));
        One(ring[0]);
        // Back and forth between the nearest two: the one it came from may be the next again.
        float a = Attack;
        Assert.That(ring.Sum(u => 5000f - u.Health), Is.EqualTo(a * (1f + 0.7f + 0.49f + 0.343f)).Within(0.1f));
        Assert.That(ring[1].Health, Is.LessThan(5000f));
        long until = _rig.Me.Spring.MoreUntil;
        Assert.That(until - _rig.World.Tick, Is.InRange(60, 180));
        while (_rig.World.Tick < until) _rig.Run(1);
        Unit lone = _rig.Foe(-4f), next = _rig.Foe(-5.4f);
        One(lone);
        Assert.That(5000f - next.Health, Is.EqualTo(0.45f * Attack).Within(0.05f));
    }

    /// <summary>What it does as an attack it does once: the bounce brings nothing of the sort.</summary>
    [Test]
    public void Where_it_springs_to_it_is_no_attack()
    {
        Unit first = _rig.Foe(4f), next = _rig.Foe(5.5f);
        next.ClaimantAttackBonus = first.ClaimantAttackBonus = 50f;
        One(first);
        Assert.That((5000f - first.Health, 5000f - next.Health), Is.EqualTo((Attack + 50f, 0.45f * Attack)).Within(0.05f));
        Assert.That(next.LastAttacker, Is.EqualTo(_rig.Me.Id));
    }

    [Test]
    public void The_punch_stops_at_the_first_and_she_is_quick_with_hands_and_feet()
    {
        Unit first = _rig.Foe(4f), second = _rig.Foe(6f);
        _rig.Cast(Punch, V(8f));
        _rig.Run(20);
        Assert.That((first.Health < 5000f, _rig.Has(first, StatusKind.Slow), second.Health), Is.EqualTo((true, true, 5000f)));
        float speed = _rig.Me.Stats.Get(StatId.AttackSpeed);
        _rig.Cast(Clatter, _rig.Me.Position);
        _rig.Run(2);
        Assert.That(_rig.Me.Stats.Get(StatId.AttackSpeed), Is.GreaterThan(speed * 1.1f));
        _rig.Cast(Pack, V(-1f));
        _rig.Run(12);
        Assert.That(Vec2.Distance(_rig.Me.Position, V(-4f)), Is.LessThan(0.1f));
    }
}
