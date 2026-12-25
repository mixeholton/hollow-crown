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

/// <summary>Osmund, the Drover: whoever turns their back on him pays for it.</summary>
public class OsmundTests
{
    private const int Crack = 0, Stampede = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.osmund");

    private static float Blow(Vec2 facing, UnitRole role = UnitRole.Claimant)
    {
        var rig = new ClaimantRig("claimant.osmund");
        Unit foe = rig.Foe(4);
        foe.Role = role;
        foe.Facing = facing.Normalized;
        rig.Strike(foe);
        for (int i = 0; i < 60 && foe.Health == 5000; i++) rig.Run(1);
        return 5000 - foe.Health;
    }

    [Test]
    public void A_back_costs_three_tenths_more()
    {
        float face = Blow(new Vec2(-1, 0));
        Assert.That(face, Is.GreaterThan(40));
        Assert.That(Blow(new Vec2(1, 0)), Is.EqualTo(face * 1.3f).Within(0.5f));
        Assert.That(Blow(new Vec2(1, 1.6f)), Is.EqualTo(face * 1.3f).Within(0.5f), "nearly sixty degrees off");
        Assert.That(Blow(new Vec2(1, 1.9f)), Is.EqualTo(face).Within(0.5f), "a flank is no back");
        Assert.That(Blow(new Vec2(0, 1)), Is.EqualTo(face).Within(0.5f));
        Assert.That(Blow(new Vec2(1, 0), UnitRole.Structure), Is.EqualTo(face).Within(0.5f), "stone has none");
    }

    [Test]
    public void Nobody_else_minds_which_way_they_look()
    {
        var rig = new ClaimantRig("claimant.nell");
        Unit foe = rig.Foe(1.5f);
        foe.Facing = new Vec2(1, 0);
        rig.Strike(foe);
        for (int i = 0; i < 60 && foe.Health == 5000; i++) rig.Run(1);
        Assert.That(5000 - foe.Health, Is.EqualTo(rig.Me.Stats.Get(global::HollowCrown.Sim.Stats.StatId.AttackDamage)).Within(0.5f));
    }

    [Test]
    public void The_whip_drives_them_off_and_turns_them_round()
    {
        Unit foe = _rig.Foe(3);
        foe.Facing = new Vec2(-1, 0);
        _rig.Cast(Crack, V(6));
        _rig.Run(30);
        Assert.That(foe.Position.X, Is.EqualTo(V(4.5f).X).Within(0.15f));
        Assert.That(foe.Facing.X, Is.EqualTo(1f).Within(0.01f));
        Assert.That(global::HollowCrown.Sim.Combat.AttackSystem.TurnsItsBack(_rig.Me, foe), Is.True);
    }

    [Test]
    public void The_stampede_carries_all_before_it()
    {
        Unit a = _rig.Foe(5, 1), b = _rig.Foe(9, -1), beside = _rig.Foe(7, 4);
        a.Facing = b.Facing = new Vec2(-1, 0);
        _rig.Cast(Stampede, V(10));
        _rig.Run(80);
        Assert.That((a.Position.X > V(7.5f).X, b.Position.X > V(11.5f).X, beside.Health), Is.EqualTo((true, true, 5000f)));
        Assert.That((a.Facing.X > 0.9f, b.Facing.X > 0.9f), Is.EqualTo((true, true)));
    }

    [Test]
    public void Other_knocks_turn_nobody()
    {
        Unit foe = _rig.Foe(3);
        foe.Facing = new Vec2(0, 1);
        foreach (IEffect effect in ClaimantCatalogueTests.Abilities().Get("griselda.pull_the_strings").Effects) effect.Apply(new EffectContext(_rig.World, _rig.Me, 1, V(4), foe));
        Assert.That(foe.Displacement.Kind, Is.EqualTo(DisplacementKind.Knockback));
        Assert.That(foe.Facing, Is.EqualTo(new Vec2(0, 1)));
    }
}
