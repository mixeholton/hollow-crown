using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Piers, the Fletcher: three arrowheads in turn, then all at once (docs/BLUEPRINT.md §13).</summary>
public class PiersTests
{
    private const int Fan = 0, Fletch = 1, Step = 2, Three = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.piers");

    /// <summary>What the foe carries when an attack has just landed: corroded, bleeding, slowed.</summary>
    private (bool Corroded, bool Bleeds, bool Slowed) Next(Unit foe)
    {
        for (int t = 0; t < 300; t++)
        {
            float before = foe.Health;
            _rig.Run(1);
            if (before - foe.Health > 30f) break; // an attack; a bleeding wound costs far less
        }
        return (foe.Corrosion.Splashes > 0, _rig.Has(foe, StatusKind.DamageOverTime), _rig.Has(foe, StatusKind.Slow));
    }

    [Test]
    public void The_three_heads_come_in_turn_whoever_is_struck()
    {
        Unit one = _rig.Foe(4), two = _rig.Foe(-4), three = _rig.Foe(0, 4);
        _rig.Strike(one);
        Assert.That(Next(one), Is.EqualTo((true, false, false)));
        _rig.Strike(two);
        Assert.That(Next(two), Is.EqualTo((false, true, false)));
        _rig.Strike(three);
        Assert.That(Next(three), Is.EqualTo((false, false, true)));
        _rig.Strike(two);
        Assert.That(Next(two).Corroded, Is.True, "and round again");
    }

    [Test]
    public void For_a_while_each_shaft_carries_all_three()
    {
        Unit foe = _rig.Foe(4), later = _rig.Foe(-4);
        _rig.Cast(Three, V(0));
        _rig.Run(2);
        _rig.Strike(foe);
        Assert.That(Next(foe), Is.EqualTo((true, true, true)));
        _rig.World.Commands.Enqueue(global::HollowCrown.Sim.Commands.Command.Stop(_rig.Me.Id));
        _rig.Run(150);
        _rig.Strike(later);
        Assert.That(Next(later), Is.EqualTo((false, true, false)), "5 s and it is one at a time, the next in turn");
    }

    [Test]
    public void On_the_tick_his_time_is_up_it_is_one_head_again()
    {
        Unit foe = _rig.Foe(4);
        System.Reflection.MethodInfo land = typeof(global::HollowCrown.Sim.Combat.AttackSystem).GetMethod("LandBlow", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        System.Reflection.PropertyInfo until = typeof(BlowState).GetProperty("AllUntil")!;
        until.SetValue(_rig.Me.Blows, _rig.World.Tick);
        land.Invoke(null, new object[] { _rig.World, _rig.Me, foe });
        Assert.That((foe.Corrosion.Splashes, _rig.Has(foe, StatusKind.DamageOverTime)), Is.EqualTo((1, false)));
        until.SetValue(_rig.Me.Blows, _rig.World.Tick + 1);
        land.Invoke(null, new object[] { _rig.World, _rig.Me, foe });
        Assert.That((foe.Corrosion.Splashes, _rig.Has(foe, StatusKind.DamageOverTime), _rig.Has(foe, StatusKind.Slow)), Is.EqualTo((2, true, true)));
    }

    [Test]
    public void The_heads_sharpen_every_five_levels()
    {
        Unit foe = _rig.Foe(4);
        _rig.Strike(foe);
        Next(foe);
        Next(foe);
        Next(foe);
        Assert.That(foe.Statuses.StrongestSlow(_rig.World.Tick), Is.EqualTo(0.25f).Within(1e-4f), "level 6 is the second rank");
    }

    [Test]
    public void Five_arrows_fly_apart_and_each_stops_at_one()
    {
        Unit middle = _rig.Foe(7), behind = _rig.Foe(8.2f), side = _rig.Foe(7, 1.4f), edge = _rig.Foe(7, -2.8f), beyond = _rig.Foe(7, 5);
        _rig.Cast(Fan, V(8));
        _rig.Run(8);
        Assert.That(_rig.World.Projectiles.Count, Is.EqualTo(5));
        _rig.Run(25);
        float one = 5000f - middle.Health;
        Assert.That(one, Is.GreaterThan(0f));
        Assert.That((5000f - side.Health, 5000f - edge.Health, 5000f - behind.Health, 5000f - beyond.Health), Is.EqualTo((one, one, 0f, 0f)));
    }

    [Test]
    public void At_arm_s_length_all_five_go_into_one()
    {
        Unit foe = _rig.Foe(1.2f);
        _rig.Cast(Fan, V(8));
        _rig.Run(20);
        float ad = _rig.Me.Stats.Get(StatId.AttackDamage);
        Assert.That(5000f - foe.Health, Is.EqualTo(5f * (25f + 0.3f * ad)).Within(0.1f));
    }

    [Test]
    public void He_fletches_faster_and_steps_aside()
    {
        float speed = _rig.Me.Stats.Get(StatId.AttackSpeed);
        _rig.Cast(Fletch, V(0));
        _rig.Run(2);
        Assert.That(_rig.Me.Stats.Get(StatId.AttackSpeed), Is.EqualTo(speed * 1.25f).Within(0.01f));
        _rig.Cast(Step, V(0, 2));
        _rig.Run(12);
        Assert.That(_rig.Me.Position.Y, Is.EqualTo(24.5f).Within(0.05f));
    }
}
