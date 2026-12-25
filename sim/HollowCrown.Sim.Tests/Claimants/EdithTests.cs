using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Edith, the Draper: a curtain to walk through and not to see or shoot through (docs/BLUEPRINT.md §13).</summary>
public class EdithTests
{
    private const int Pin = 0, Curtain = 1, Bolster = 2, Drop = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.edith");

    [Test]
    public void The_pin_holds_the_first_it_meets()
    {
        Unit foe = _rig.Foe(4), behind = _rig.Foe(6);
        _rig.Cast(Pin, V(8));
        _rig.Run(20);
        Assert.That((foe.Health < 5000f, _rig.Has(foe, StatusKind.Root), behind.Health), Is.EqualTo((true, true, 5000f)));
    }

    [Test]
    public void Nobody_sees_through_the_curtain_from_either_side_until_it_falls()
    {
        Unit foe = _rig.Foe(8, 0, sight: 12);
        _rig.Run(8);
        Assume.That((_rig.Seen(_rig.Me), _rig.Seen(foe)), Is.EqualTo((true, true)));
        _rig.Cast(Curtain, V(4));
        _rig.Run(8);
        Assert.That((_rig.Seen(_rig.Me), _rig.Seen(foe)), Is.EqualTo((false, false)));
        _rig.Run(120);
        Assert.That((_rig.Seen(_rig.Me), _rig.Seen(foe)), Is.EqualTo((true, true)));
    }

    [TestCase(3f, 3f)]
    [TestCase(2f, 3.4f)]
    [TestCase(-3f, 2.5f)]
    public void Hung_aslant_it_has_no_holes(float east, float north)
    {
        Unit foe = _rig.Foe(east * 2.4f, north * 2.4f, sight: 14);
        _rig.Cast(Curtain, V(east, north));
        _rig.Run(8);
        Assert.That((_rig.Seen(_rig.Me), _rig.Seen(foe)), Is.EqualTo((false, false)));
    }

    [Test]
    public void One_walks_through_it()
    {
        _rig.Cast(Curtain, V(4));
        _rig.Run(4);
        int revision = _rig.World.Navigation!.Revision;
        _rig.World.Commands.Enqueue(global::HollowCrown.Sim.Commands.Command.Move(_rig.Me.Id, V(7)));
        _rig.Run(75);
        Assert.That((_rig.Me.Position, _rig.World.Navigation.Revision), Is.EqualTo((V(7), revision)), "straight on, and no ground was shut");
    }

    [Test]
    public void It_stops_their_shots_and_not_her_own()
    {
        _rig.Cast(Curtain, V(4));
        _rig.Run(4);
        Unit foe = _rig.Foe(6);
        _rig.Cast(Pin, V(8));
        _rig.Run(20);
        Assert.That(foe.Health, Is.LessThan(5000f));
        float health = _rig.Me.Health;
        _rig.World.Projectiles.SpawnLine(foe, new Vec2(-1, 0), 24f, 9f, 0.6f, 1, global::HollowCrown.Sim.Abilities.Affects.Enemies, 1,
            ClaimantCatalogueTests.Abilities().Get("lambert.the_clock_stops").Effects is { Count: > 0 } ? ((global::HollowCrown.Sim.Abilities.SpawnAreaEffect)ClaimantCatalogueTests.Abilities().Get("lambert.the_clock_stops").Effects[0]).OnPulse : null!);
        _rig.Run(20);
        Assert.That((_rig.Me.Health, _rig.World.Projectiles.Count), Is.EqualTo((health, 0)));
    }

    [Test]
    public void The_bolster_shields_a_friend()
    {
        Unit friend = _rig.Friend(3);
        _rig.Cast(Bolster, friend);
        _rig.Run(2);
        Assert.That(friend.Shields.Total, Is.EqualTo(75f));
    }

    [Test]
    public void Under_the_drop_cloth_friends_are_unseen_and_shielded()
    {
        Unit friend = _rig.Friend(3), left = _rig.Friend(0, 9), watcher = _rig.Foe(9, 0, sight: 14);
        _rig.Run(8);
        Assume.That(_rig.Seen(friend), Is.True);
        _rig.Cast(Drop, V(0));
        _rig.Run(18);
        Assert.That((_rig.Seen(friend), _rig.Seen(_rig.Me)), Is.EqualTo((false, false)));
        Assert.That((friend.Shields.Total, left.Shields.Total, watcher.Shields.Total), Is.EqualTo((60f, 0f, 0f)));
        _rig.Run(120);
        Assert.That((_rig.Seen(friend), friend.Shields.Total), Is.EqualTo((true, 0f)));
    }
}
