using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Corvin, the Chimney Sweep: soot nobody outside sees into (docs/BLUEPRINT.md §13).</summary>
public class CorvinTests
{
    private const int Brush = 0, Soot = 1, Flue = 2, Fire = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.corvin");

    [Test]
    public void The_brush_sweeps_what_stands_before_him()
    {
        Unit foe = _rig.Foe(2.5f), behind = _rig.Foe(-2);
        _rig.Cast(Brush, V(3));
        _rig.Run(8);
        Assert.That((foe.Health < 5000f, behind.Health, _rig.Has(foe, StatusKind.Slow)), Is.EqualTo((true, 5000f, true)));
    }

    [Test]
    public void In_his_soot_he_is_seen_only_from_inside_and_sees_out()
    {
        Unit outside = _rig.Foe(6, 0, sight: 10);
        _rig.Run(8);
        Assume.That((_rig.Seen(_rig.Me), _rig.Seen(outside)), Is.EqualTo((true, true)));
        _rig.Cast(Soot, V(0));
        _rig.Run(8);
        Assert.That((_rig.Seen(_rig.Me), _rig.Seen(outside)), Is.EqualTo((false, true)));
        outside.Position = V(2);
        _rig.Run(15);
        Assert.That(_rig.Seen(_rig.Me), Is.True, "whoever comes in sees him");
        Assert.That(_rig.Has(outside, StatusKind.Slow), Is.True);
        outside.Position = V(6);
        _rig.Run(80);
        Assert.That(_rig.Seen(_rig.Me), Is.True, "3 s and the air is clear");
    }

    [Test]
    public void Out_of_one_cloud_of_soot_nobody_sees_into_another()
    {
        Unit foe = _rig.Foe(6.5f, 0, sight: 14), friend = _rig.Friend(0);
        _rig.Run(8);
        foreach (Unit u in new[] { _rig.Me, foe })
            _rig.World.Areas.Spawn(u, u.Position, 2f, global::HollowCrown.Sim.Abilities.Affects.Enemies, 1, _rig.World.Tick, 0, 30, 90, System.Array.Empty<global::HollowCrown.Sim.Abilities.IEffect>(), dark: true);
        _rig.Run(8);
        Assert.That((_rig.Seen(_rig.Me), _rig.Seen(friend), _rig.Seen(foe)), Is.EqualTo((false, false, false)));
    }

    [Test]
    public void Nobody_sees_through_it_either()
    {
        Unit watcher = _rig.Foe(6, 0, sight: 14), friend = _rig.Friend(-6), beside = _rig.Friend(-6, 9);
        _rig.Run(8);
        Assume.That((_rig.Seen(friend), _rig.Seen(beside)), Is.EqualTo((true, false)), "9 m aside is out of its sight");
        _rig.Cast(Soot, V(0));
        _rig.Run(8);
        Assert.That(_rig.Seen(friend), Is.False);
        watcher.Position = V(-6, 4);
        _rig.Run(6);
        Assert.That(_rig.Seen(friend), Is.True, "round it one sees well enough");
    }

    [Test]
    public void Up_the_flue_he_is_gone_and_the_soot_lies_where_he_stood()
    {
        Unit left = _rig.Friend(0.5f), watcher = _rig.Foe(6, 0, sight: 10);
        _rig.Run(8);
        _rig.Cast(Flue, V(0, 9));
        _rig.Run(12);
        Assert.That(Vec2.Distance(_rig.Me.Position, V(0, 4.5f)), Is.LessThan(0.05f));
        Assert.That((_rig.Seen(left), _rig.Seen(_rig.Me)), Is.EqualTo((false, true)));
        _rig.Run(45);
        Assert.That(_rig.Seen(left), Is.True);
        Assert.That(watcher.Health, Is.EqualTo(5000f));
    }

    [Test]
    public void The_chimney_takes_fire_after_two_seconds_and_not_before()
    {
        Unit slow = _rig.Foe(3), quick = _rig.Foe(-3), watcher = _rig.Foe(0, 8, sight: 12);
        _rig.Run(8);
        _rig.Cast(Fire, V(0));
        _rig.Run(30);
        Assert.That((_rig.Seen(_rig.Me), slow.Health), Is.EqualTo((false, 5000f)));
        quick.Position = V(-6);
        _rig.Run(45);
        Assert.That((slow.Health < 4800f, quick.Health, watcher.Health), Is.EqualTo((true, 5000f, 5000f)));
        Assert.That(_rig.Seen(_rig.Me), Is.True, "and it burns the soot away");
    }
}
