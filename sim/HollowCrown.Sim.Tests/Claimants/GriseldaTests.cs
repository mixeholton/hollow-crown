using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Griselda, the Dollmaker: what strikes her doll is felt by whom it is made after.</summary>
public class GriseldaTests
{
    private const int Needle = 0, Likeness = 1, Strings = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.griselda");

    private List<Unit> Dolls()
    {
        var found = new List<Unit>();
        foreach (Unit u in _rig.World.Units) if (u.Summon.Kind == SummonKind.Doll && !u.IsDead) found.Add(u);
        return found;
    }

    private Unit Made(Unit foe)
    {
        _rig.Run(3);
        _rig.Land("griselda.likeness", _rig.Me, foe);
        return Dolls().Single();
    }

    [Test]
    public void It_stands_at_her_hand_on_the_side_of_the_one_it_is_made_after()
    {
        Unit foe = _rig.Foe(6);
        _rig.Cast(Likeness, foe);
        _rig.Run(8);
        Unit doll = Dolls().Single();
        Assert.That((doll.Team, doll.Position, doll.Thread.Other, doll.Summon.Owner, foe.Thread.IsTied), Is.EqualTo((TeamId.Team2, V(SummonEffect.AtHand), foe.Id, _rig.Me.Id, false)));
        UnitId first = doll.Id;
        Made(_rig.Foe(5, 3));
        Assert.That((Dolls().Count, _rig.World.Units.TryGet(first, out _)), Is.EqualTo((1, false)), "one at a time");
    }

    [Test]
    public void What_strikes_the_doll_is_felt_through_the_armor_of_the_one_it_is_made_after()
    {
        Unit foe = _rig.Foe(6), other = _rig.Foe(6, 3);
        foe.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.Armor, 100f);
        Unit doll = Made(foe);
        float health = foe.Health;
        _rig.World.Combat.Deal(_rig.Me, doll, DamageType.True, 100f);
        Assert.That(health - foe.Health, Is.EqualTo(60f).Within(0.01f));
        _rig.World.Combat.Deal(_rig.Me, doll, DamageType.Physical, 100f);
        Assert.That(health - foe.Health, Is.EqualTo(90f).Within(0.01f));
        Assert.That((other.Health, doll.IsDead, doll.Health), Is.EqualTo((5000f, false, 1f)));
        _rig.World.Combat.Deal(other, doll, DamageType.True, 100f);
        _rig.World.Combat.Deal(null, doll, DamageType.True, 100f);
        Assert.That(health - foe.Health, Is.EqualTo(90f).Within(0.01f), "their own side does it no harm");
    }

    [Test]
    public void Her_needle_and_anyones_attack_find_it_and_no_heal_or_hold_does()
    {
        Unit foe = _rig.Foe(9.5f), friend = _rig.Friend(0, 1);
        friend.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.AttackDamage, 50f);
        Unit doll = Made(foe);
        float health = foe.Health;
        _rig.Cast(Needle, V(3));
        _rig.Run(10);
        Assert.That(foe.Health, Is.LessThan(health), "further off than her needle flies");
        health = foe.Health;
        AttackSystem.InRange(friend, doll);
        typeof(AttackSystem).GetMethod("Hit", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.Invoke(null, new object[] { _rig.World, friend, doll, 50f, false });
        Assert.That(health - foe.Health, Is.EqualTo(30f).Within(0.01f));
        Assert.That((EffectTargets.Matches(TeamId.Team1, doll, Affects.Enemies), EffectTargets.Matches(TeamId.Team2, doll, Affects.Allies), EffectTargets.Matches(TeamId.Team2, doll, Affects.All), EffectTargets.Matches(TeamId.Team2, doll, Affects.Enemies)),
            Is.EqualTo((true, false, false, false)));
    }

    [Test]
    public void Any_of_that_side_treads_it_down_but_not_in_the_first_half_second()
    {
        Unit foe = _rig.Foe(6), other = _rig.Foe(1.5f, 0.5f), friend = _rig.Friend(1.5f, -0.5f);
        Unit doll = Made(foe);
        friend.Role = UnitRole.Claimant;
        _rig.Run(20);
        Assert.That(Dolls(), Has.Count.EqualTo(1), "a creature does not, nor does a friend of hers");
        other.Role = UnitRole.Claimant;
        _rig.Run(1);
        Assert.That(Dolls(), Is.Empty);
        doll = Made(foe);
        long since = doll.Summon.SinceTick;
        _rig.Run((int)DollSystem.StandsTicks - 1);
        Assert.That(Dolls(), Has.Count.EqualTo(1));
        _rig.Run(2);
        Assert.That((Dolls().Count, since > 0), Is.EqualTo((0, true)));
        other.Position = V(1.5f, DollSystem.Edge + 0.1f);
        Made(foe);
        _rig.Run(30);
        Assert.That(Dolls(), Has.Count.EqualTo(1), "beside it is not on it");
    }

    [Test]
    public void It_falls_apart_when_the_one_it_is_made_after_is_far_or_gone_or_its_time_is_up()
    {
        Unit foe = _rig.Foe(6);
        Made(foe);
        foe.Position = V(15.4f); // 13.9 from the doll
        _rig.Run(2);
        Assert.That(Dolls(), Has.Count.EqualTo(1));
        foe.Position = V(15.6f);
        _rig.Run(2);
        Assert.That(Dolls(), Is.Empty);
        foe.Position = V(6);
        Made(foe);
        foe.Role = UnitRole.Claimant;
        _rig.World.Combat.Deal(null, foe, DamageType.True, 1e6f);
        _rig.Run(2);
        Assert.That(Dolls(), Is.Empty);
        Unit next = _rig.Foe(6);
        Made(next);
        _rig.Run(148);
        Assert.That(Dolls(), Has.Count.EqualTo(1));
        _rig.Run(4);
        Assert.That(Dolls(), Is.Empty, "five seconds");
    }

    [Test]
    public void No_doll_is_made_of_stone_or_of_nobody_and_no_thread_is_tied_to_one()
    {
        Unit stone = _rig.Foe(6), foe = _rig.Foe(5);
        stone.Role = UnitRole.Structure;
        _rig.Run(3);
        _rig.Land("griselda.likeness", _rig.Me, stone);
        _rig.Land("griselda.likeness", _rig.Me, _rig.Friend(2));
        Assert.That(Dolls(), Is.Empty);
        Unit doll = Made(foe);
        _rig.Land("isolde.thread", _rig.Me, foe);
        Assert.That((foe.Thread.IsTied, doll.Thread.Other), Is.EqualTo((false, foe.Id)));
    }

    [Test]
    public void She_pulls_everyone_together()
    {
        Unit one = _rig.Foe(4), two = _rig.Foe(8);
        _rig.Cast(Strings, V(6));
        _rig.Run(25);
        Assert.That((one.Position.X > V(5.5f).X, two.Position.X < V(6.5f).X, one.Health < 5000f), Is.EqualTo((true, true, true)));
    }
}
