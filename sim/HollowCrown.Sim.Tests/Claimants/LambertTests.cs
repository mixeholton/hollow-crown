using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Lambert, the Clockmaker: what swings out swings back, and when the hour strikes so do you (docs/BLUEPRINT.md §13).</summary>
public class LambertTests
{
    private const int Pendulum = 0, Hour = 1, Spring = 2, Clock = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.lambert");

    [Test]
    public void The_pendulum_strikes_on_its_way_out_and_once_more_on_its_way_back()
    {
        Unit foe = _rig.Foe(5), other = _rig.Foe(3);
        _rig.Cast(Pendulum, V(8));
        _rig.Run(18);
        float once = 5000f - foe.Health;
        Assert.That(once, Is.GreaterThan(0f));
        _rig.Run(30);
        Assert.That(5000f - foe.Health, Is.EqualTo(once * 2f).Within(0.01f));
        Assert.That(5000f - other.Health, Is.EqualTo(once * 2f).Within(0.01f));
        Assert.That(_rig.World.Projectiles.Count, Is.Zero, "caught");
    }

    [Test]
    public void It_swings_back_to_where_he_stands_by_then()
    {
        Unit onTheWay = _rig.Foe(5), above = _rig.Foe(3.5f, 4);
        _rig.Cast(Pendulum, V(8));
        _rig.Run(8);
        _rig.Me.Position = V(0, 8);
        _rig.Run(45);
        Assert.That(above.Health, Is.LessThan(5000f), "between its end and his new place");
        Assert.That(onTheWay.Health, Is.LessThan(5000f));
    }

    [Test]
    public void A_wall_stops_it_for_good()
    {
        Unit foe = _rig.Foe(3);
        _rig.World.Terrain.Raise(_rig.World.Navigation, V(5), new Vec2(1, 0), 6f, 1f, 1000);
        _rig.Cast(Pendulum, V(8));
        _rig.Run(14);
        float once = 5000f - foe.Health;
        _rig.Run(30);
        Assert.That(once, Is.GreaterThan(0f));
        Assert.That(5000f - foe.Health, Is.EqualTo(once));
    }

    [Test]
    public void When_the_hour_strikes_the_marked_one_is_thrown_back_to_where_it_stood()
    {
        Unit foe = _rig.Foe(5);
        _rig.Cast(Hour, foe);
        _rig.Run(8);
        Assert.That((foe.Hour.IsActive, foe.Hour.Place, foe.Health), Is.EqualTo((true, V(5), 5000f)));
        foe.Position = V(9);
        _rig.Run(60);
        Assert.That(foe.Position, Is.EqualTo(V(9)), "not yet");
        _rig.Run(20);
        Assert.That(Vec2.Distance(foe.Position, V(5)), Is.LessThan(0.05f));
        Assert.That((foe.Health < 5000f, foe.Hour.IsActive), Is.EqualTo((true, false)));
    }

    [Test]
    public void It_throws_no_further_than_it_can_and_not_through_walls()
    {
        Unit foe = _rig.Foe(5);
        _rig.Cast(Hour, foe);
        _rig.Run(8);
        foe.Position = V(15);
        _rig.Run(85);
        Assert.That(foe.Position.X, Is.EqualTo(V(10).X).Within(0.05f), "5 m at its first rank");

        SetUp();
        foe = _rig.Foe(5);
        _rig.Cast(Hour, foe);
        _rig.Run(8);
        foe.Position = V(9);
        _rig.World.Terrain.Raise(_rig.World.Navigation, V(7), new Vec2(1, 0), 6f, 1f, 1000);
        _rig.Run(85);
        Assert.That(foe.Position.X, Is.GreaterThan(V(7.5f).X));
    }

    /// <summary>What his mark does, straight onto someone.</summary>
    private void Mark(Unit on)
    {
        global::HollowCrown.Sim.Abilities.AbilityDefinition hour = Setup.MatchFactoryTests.Content().Abilities.Get("lambert.mark_the_hour");
        hour.Effects[0].Apply(new global::HollowCrown.Sim.Abilities.EffectContext(_rig.World, _rig.Me, 1, on.Position, on));
    }

    [Test]
    public void It_strikes_two_and_a_half_seconds_later_to_the_tick()
    {
        Unit foe = _rig.Foe(5);
        Mark(foe);
        long due = _rig.World.Tick + 75;
        Assert.That(foe.Hour.StrikesAt, Is.EqualTo(due));
        while (foe.Hour.IsActive) _rig.Run(1);
        Assert.That(_rig.World.Tick, Is.EqualTo(due));
    }

    [Test]
    public void No_friend_is_marked_and_who_goes_into_hiding_takes_the_mark_nowhere()
    {
        Unit friend = _rig.Friend(3), foe = _rig.Foe(5);
        Mark(friend);
        Assert.That(friend.Hour.IsActive, Is.False);
        Mark(foe);
        typeof(HiddenState).GetProperty("IsActive")!.SetValue(foe.Hidden, true);
        _rig.Run(1);
        Assert.That(foe.Hour.IsActive, Is.False);
    }

    [Test]
    public void A_wall_catches_the_pendulum_and_it_does_not_swing_back()
    {
        Unit foe = _rig.Foe(3);
        _rig.World.Terrain.Raise(_rig.World.Navigation, V(5), new Vec2(1, 0), 6f, 1f, 1000);
        _rig.Cast(Pendulum, V(8));
        _rig.Run(20);
        float once = 5000f - foe.Health;
        Assert.That((once > 0f, _rig.World.Projectiles.Count), Is.EqualTo((true, 0)));
        _rig.Run(40);
        Assert.That(5000f - foe.Health, Is.EqualTo(once));
    }

    [Test]
    public void Death_ends_the_mark()
    {
        Unit foe = _rig.Foe(5);
        foe.Role = UnitRole.Claimant;
        _rig.Cast(Hour, foe);
        _rig.Run(8);
        _rig.World.Combat.Deal(_rig.Me, foe, global::HollowCrown.Sim.Combat.DamageType.True, 9999f);
        _rig.Run(2);
        Assert.That(foe.Hour.IsActive, Is.False);
    }

    [Test]
    public void The_spring_shields_and_speeds_him_and_the_clock_stops_them_after_a_moment()
    {
        _rig.Cast(Spring, V(0));
        _rig.Run(2);
        Assert.That((_rig.Me.Shields.Total, _rig.Me.MoveSpeed(_rig.World.Tick)), Is.EqualTo((60f, 3.3f * 1.25f)));
        Unit foe = _rig.Foe(6), outside = _rig.Foe(6, 5);
        _rig.Cast(Clock, V(6));
        _rig.Run(30);
        Assert.That(foe.Health, Is.EqualTo(5000f), "time to walk out");
        _rig.Run(12);
        Assert.That((foe.Health < 5000f, _rig.Has(foe, StatusKind.Stun), outside.Health), Is.EqualTo((true, true, 5000f)));
    }
}
