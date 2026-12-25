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

/// <summary>Hugh, the Wheelwright: the further he runs straight on, the harder he hits.</summary>
public class HughTests
{
    private const int Spoke = 0, Grease = 1, Wheel = 3;
    private ClaimantRig _rig = null!;
    private RollState Roll => _rig.Me.Roll;

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.hugh");
        _rig.Run(1); // from where he is, not from nowhere
    }

    private void Go(Vec2 at) => _rig.World.Commands.Enqueue(Command.Move(_rig.Me.Id, at));

    /// <summary>Until he has so many metres on him.</summary>
    private void Gather(float metres, Vec2 toward)
    {
        Go(toward);
        for (int i = 0; i < 300 && Roll.Metres < metres; i++) _rig.Run(1);
        Assert.That(Roll.Metres, Is.GreaterThanOrEqualTo(metres));
    }

    [Test]
    public void Running_straight_on_he_gathers_way_and_speed_up_to_ten_metres()
    {
        float standing = _rig.Me.MoveSpeed(_rig.World.Tick);
        Go(V(18));
        _rig.Run(30);
        float ran = _rig.Me.Position.X - V(0).X;
        Assert.That(Roll.Metres, Is.EqualTo(ran).Within(0.05f));
        Assert.That(_rig.Me.MoveSpeed(_rig.World.Tick), Is.EqualTo(standing * (1f + 0.01f * Roll.Metres)).Within(1e-3f));
        _rig.Run(100);
        Assert.That((Roll.Metres, Roll.IsFull), Is.EqualTo((10f, true)));
        Assert.That(_rig.Me.MoveSpeed(_rig.World.Tick), Is.EqualTo(standing * 1.1f).Within(1e-3f));
    }

    [Test]
    public void A_sharp_turn_loses_it_and_a_wide_bend_does_not()
    {
        Gather(6f, V(15));
        Go(_rig.Me.Position + new Vec2(0f, 8f));
        _rig.Run(3);
        Assert.That(Roll.Metres, Is.LessThan(0.6f));

        Gather(5f, _rig.Me.Position + new Vec2(0f, 12f));
        float before = Roll.Metres;
        Vec2 way = new Vec2(0f, 1f);
        for (int i = 0; i < 8; i++)
        {
            way = (way + new Vec2(-way.Y, way.X) * 0.35f).Normalized; // some twenty degrees every fifth of a second
            Go(_rig.Me.Position + way * 5f);
            _rig.Run(6);
        }
        Assert.That(way.X, Is.LessThan(-0.3f), "it was a bend");
        Assert.That(Roll.Metres, Is.GreaterThan(before + 3f));
    }

    [Test]
    public void He_may_stand_for_less_than_a_second()
    {
        Gather(4f, V(4.1f));
        _rig.Run(5);
        float there = Roll.Metres;
        _rig.Run((int)RollState.StandsTicks - 8);
        Assert.That(Roll.Metres, Is.EqualTo(there));
        _rig.Run(12);
        Assert.That(Roll.Metres, Is.Zero);
    }

    [Test]
    public void His_next_blow_takes_all_of_it()
    {
        Unit foe = _rig.Foe(9);
        Gather(5f, V(6.5f));
        _rig.Strike(foe);
        float health = foe.Health, metres = 0f;
        for (int i = 0; i < 60 && foe.Health == health; i++)
        {
            metres = Roll.Metres;
            _rig.Run(1);
        }
        float plain = _rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.AttackDamage);
        Assert.That(metres, Is.GreaterThan(4f));
        Assert.That(health - foe.Health, Is.EqualTo(plain * (1f + 0.05f * metres)).Within(0.5f));
        Assert.That(Roll.Metres, Is.Zero);
    }

    [Test]
    public void The_spoke_spends_it_on_all_it_meets_and_stuns_them_only_from_a_full_run()
    {
        Unit first = _rig.Foe(2), second = _rig.Foe(2, 1f);
        _rig.Land("hugh.spoke", _rig.Me, first);
        float plain = 5000 - first.Health;
        Assert.That(_rig.Has(first, StatusKind.Stun), Is.False);

        Set(9.9f);
        float before = first.Health;
        _rig.Land("hugh.spoke", _rig.Me, first);
        Assert.That(before - first.Health, Is.EqualTo(plain + 9.9f * 5f).Within(0.5f));
        Assert.That((_rig.Has(first, StatusKind.Stun), Roll.Metres), Is.EqualTo((false, 0f)));

        Set(10f);
        before = second.Health;
        _rig.Land("hugh.spoke", _rig.Me, first);
        Assert.That(before - second.Health, Is.EqualTo(plain + 50f).Within(0.5f));
        Assert.That((_rig.Has(first, StatusKind.Stun), _rig.Has(second, StatusKind.Stun)), Is.EqualTo((true, true)));
    }

    private void Set(float metres) => typeof(RollState).GetProperty("Metres", Any)!.SetValue(Roll, metres);

    [Test]
    public void Greased_he_turns_and_stands_and_keeps_it()
    {
        Gather(5f, V(15));
        _rig.Cast(Grease, _rig.Me.Position);
        _rig.Run(2);
        float before = Roll.Metres;
        Go(_rig.Me.Position + new Vec2(0f, 2f));
        _rig.Run(70);
        Assert.That(Roll.Metres, Is.GreaterThan(before + 1.5f), "round the corner, and then he stood");
        _rig.Run(40);
        Assert.That(Roll.Metres, Is.Zero, "it wears off");
    }

    [Test]
    public void The_great_wheel_gives_all_of_it_at_once_and_no_blow_takes_it()
    {
        Unit foe = _rig.Foe(2);
        _rig.Cast(Wheel, V(0));
        _rig.Run(8);
        Assert.That(Roll.IsFull, Is.True);
        _rig.Land("hugh.spoke", _rig.Me, foe);
        Assert.That((Roll.IsFull, _rig.Has(foe, StatusKind.Stun)), Is.EqualTo((true, true)));
        _rig.Run(150);
        _rig.Land("hugh.spoke", _rig.Me, foe);
        Assert.That(Roll.Metres, Is.Zero);
    }

    [Test]
    public void Being_thrown_loses_it_and_so_does_a_leap_and_so_does_death()
    {
        Gather(4f, V(15));
        _rig.Me.Displacement.Start(DisplacementKind.Knockback, new Vec2(1f, 0f), 8f, 2f);
        _rig.Run(2);
        Assert.That(Roll.Metres, Is.Zero);

        _rig = new ClaimantRig("claimant.hugh");
        Gather(4f, V(15));
        _rig.Me.Position += new Vec2(6f, 0f);
        _rig.Run(1);
        Assert.That(Roll.Metres, Is.Zero);

        Gather(4f, V(15, 5));
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 1e6f);
        _rig.Run(1);
        Assert.That((Roll.Metres, Roll.Rule.IsAny), Is.EqualTo((0f, true)));
    }

    [Test]
    public void Nobody_else_gathers_any()
    {
        Unit friend = _rig.Friend(0, 3);
        _rig.World.Commands.Enqueue(Command.Move(friend.Id, V(8, 3)));
        _rig.Run(60);
        _rig.Land("hugh.grease", friend, friend);
        Assert.That((friend.Roll.Metres, friend.Roll.GreasedUntil), Is.EqualTo((0f, 0L)));
    }
}
