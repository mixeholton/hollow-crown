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

/// <summary>Wilmot, the Gravedigger: graves where someone dies near him, for an enemy to fall into and for him to come up out of.</summary>
public class WilmotTests
{
    private const int Spade = 0, Dig = 1, Up = 2, Open = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.wilmot");

    private List<Unit> Graves()
    {
        var found = new List<Unit>();
        foreach (Unit u in _rig.World.Units) if (u.Summon.Kind == SummonKind.Grave) found.Add(u);
        return found;
    }

    private Unit Walker(float east, float north = 0f)
    {
        Unit foe = _rig.Foe(east, north);
        foe.Role = UnitRole.Claimant;
        return foe;
    }

    private void Kill(Unit unit) => _rig.World.Combat.Deal(null, unit, DamageType.True, 1e6f);

    [Test]
    public void Where_someone_dies_near_him_there_is_a_grave_but_not_again_for_ten_seconds()
    {
        Unit near = _rig.Foe(5), far = _rig.Foe(9.5f), next = _rig.Foe(-4);
        Kill(far);
        _rig.Run(1);
        Assert.That(Graves(), Is.Empty, "too far");
        Kill(near);
        _rig.Run(1);
        Assert.That(Graves().Select(g => g.Position), Is.EqualTo(new[] { V(5) }));
        Kill(next);
        _rig.Run(1);
        Assert.That(Graves(), Has.Count.EqualTo(1));
        _rig.Run(297);
        Kill(_rig.Friend(3));
        _rig.Run(1);
        Assert.That(Graves(), Has.Count.EqualTo(1), "a tick too soon");
        Kill(_rig.Friend(2));
        _rig.Run(1);
        Assert.That(Graves().Select(g => g.Position), Is.EquivalentTo(new[] { V(5), V(2) }), "his own side's dead he buries too");
    }

    [Test]
    public void Broken_things_are_not_buried_and_a_fallen_Claimant_goes_before_the_rest()
    {
        Unit thing = _rig.Foe(3);
        thing.Role = UnitRole.Device;
        Kill(thing);
        _rig.Run(1);
        Assert.That(Graves(), Is.Empty);
        Unit one = _rig.Foe(4), two = Walker(-4), three = _rig.Foe(0, 4);
        Kill(one);
        Kill(two);
        Kill(three);
        _rig.Run(1);
        Assert.That(Graves().Select(g => g.Position), Is.EqualTo(new[] { V(-4) }));
    }

    [Test]
    public void Who_falls_with_two_bodies_is_buried_once_where_the_first_lies()
    {
        Unit odo = global::HollowCrown.Sim.Claimants.ClaimantSetup.Spawn(_rig.World, ClaimantCatalogueTests.Roster().Get("claimant.odo"), TeamId.Team2, V(11));
        odo.BodyAt(1)!.Position = V(4);
        Kill(odo);
        _rig.Run(1);
        Assert.That(Graves(), Is.Empty, "Odo fell too far away");
    }

    [Test]
    public void The_first_enemy_Claimant_to_set_foot_in_it_falls_in_and_it_is_filled()
    {
        _rig.Cast(Dig, V(5));
        _rig.Run(10);
        Assert.That(Graves().Select(g => g.Position), Is.EqualTo(new[] { V(5) }));
        Unit creature = _rig.Foe(5), friend = _rig.Friend(5), beside = Walker(5, 0.7f);
        friend.Role = UnitRole.Claimant;
        _rig.Run(40);
        Assert.That((Graves().Count, creature.Health, friend.Health, beside.Health), Is.EqualTo((1, 5000f, 5000f, 5000f)));
        beside.Position = V(5, 0.55f);
        _rig.Run(1);
        float max = _rig.Me.Stats.Get(StatId.MaxHealth);
        Assert.That(Graves(), Is.Empty);
        Assert.That(5000f - beside.Health, Is.EqualTo(85f + 0.02f * max).Within(0.1f), "level 6 is the second rank");
        Assert.That((_rig.Has(beside, StatusKind.Root), creature.Health), Is.EqualTo((true, 5000f)));
    }

    [Test]
    public void It_takes_three_quarters_of_a_second_to_open_under_somebodys_feet()
    {
        Unit foe = Walker(5);
        _rig.Land("wilmot.grave", _rig.Me, foe);
        _rig.Run((int)GraveSystem.OpenTicks - 1);
        Assert.That((foe.Health, Graves().Count), Is.EqualTo((5000f, 1)));
        _rig.Run(1);
        Assert.That((foe.Health < 5000f, Graves().Count), Is.EqualTo((true, 0)));
    }

    [Test]
    public void There_are_three_at_most_each_filled_in_with_two_blows()
    {
        for (int i = 0; i < 4; i++) _rig.Land("wilmot.dig", _rig.Me, _rig.Foe(2 + i));
        Assert.That(Graves().Select(g => g.Position), Is.EquivalentTo(new[] { V(3), V(4), V(5) }), "the oldest goes");
        Unit grave = Graves()[0];
        _rig.World.Combat.Deal(null, grave, DamageType.True, 1f);
        Assert.That(grave.IsDead, Is.False);
        _rig.World.Combat.Deal(null, grave, DamageType.True, 1f);
        Assert.That(grave.IsDead, Is.True);
        Kill(_rig.Foe(-5));
        _rig.Run(1);
        Assert.That(Graves(), Has.Count.EqualTo(3), "nobody buries a grave");
    }

    [Test]
    public void He_comes_up_out_of_the_one_nearest_to_where_he_points()
    {
        _rig.Land("wilmot.dig", _rig.Me, _rig.Foe(-6));
        _rig.Land("wilmot.dig", _rig.Me, _rig.Foe(8));
        Unit about = _rig.Foe(9.5f), here = _rig.Foe(1.5f);
        _rig.Cast(Up, V(4));
        _rig.Run(12);
        Assert.That((_rig.Me.Position, Graves().Count), Is.EqualTo((V(8), 1)));
        Assert.That((about.Health < 5000f, here.Health, _rig.Me.Shields.Total > 0f), Is.EqualTo((true, 5000f, true)));
    }

    [Test]
    public void Without_a_grave_in_reach_or_free_feet_he_stays_where_he_is()
    {
        Unit foe = _rig.Foe(1.5f);
        _rig.Land("wilmot.dig", _rig.Me, _rig.Foe(14.5f));
        _rig.Land("wilmot.up_again", _rig.Me, foe);
        Assert.That((_rig.Me.Position, foe.Health, Graves().Count), Is.EqualTo((V(0), 5000f, 1)), "further than 14 m");
        _rig.Land("wilmot.dig", _rig.Me, _rig.Foe(6));
        _rig.Me.ApplyStatus(StatusKind.Root, _rig.World.NewModifierSource(), foe.Id, _rig.World.Tick, 30, 1f);
        _rig.Land("wilmot.up_again", _rig.Me, foe);
        Assert.That((_rig.Me.Position, Graves().Count), Is.EqualTo((V(0), 2)));
    }

    [Test]
    public void Another_gravediggers_graves_are_not_his()
    {
        _rig.Land("wilmot.dig", _rig.Friend(3), _rig.Foe(6));
        _rig.Land("wilmot.up_again", _rig.Me, _rig.Foe(6));
        Assert.That(_rig.Me.Position, Is.EqualTo(V(0)));
    }

    [Test]
    public void He_tears_the_ground_open_in_three_places()
    {
        Unit foe = Walker(4);
        _rig.Cast(Open, V(4));
        _rig.Run(13);
        Assert.That((foe.Health < 5000f, _rig.Has(foe, StatusKind.Slow), Graves().Count), Is.EqualTo((true, true, 3)));
        Assert.That(Graves().Select(g => Vec2.Distance(g.Position, V(4))), Is.All.EqualTo(2.4f).Within(0.01f));
        _rig.Cast(Spade, V(3));
        foe.Position = V(2.5f);
        float health = foe.Health;
        _rig.Run(8);
        Assert.That(foe.Health, Is.LessThan(health));
    }
}
