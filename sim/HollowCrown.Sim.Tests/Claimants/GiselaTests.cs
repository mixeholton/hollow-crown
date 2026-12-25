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

/// <summary>Gisela, the Alewife: whoever has had her strong ale aims beside it, to one side and then to the other.</summary>
public class GiselaTests
{
    private const int Small = 0, Strong = 1, Froth = 2, House = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.gisela");

    private static float Degrees(Vec2 way) => MathF.Atan2(way.Y, way.X) * 180f / MathF.PI;

    [Test]
    public void The_tipsy_aim_beside_it_first_to_one_side_and_then_to_the_other()
    {
        _rig.Me.ApplyStatus(StatusKind.Tipsy, _rig.World.NewModifierSource(), _rig.Me.Id, _rig.World.Tick, 300, 1f);
        AbilityDefinition strong = _rig.Me.Abilities[Strong].Definition!, froth = _rig.Me.Abilities[Froth].Definition!, house = _rig.Me.Abilities[House].Definition!;
        Vec2[] aims = Enumerable.Range(0, 3).Select(_ => Drink.Aim(_rig.Me, strong, V(8), _rig.World.Tick) - V(0)).ToArray();
        Assert.That(aims.Select(Degrees), Is.EqualTo(new[] { 18f, -18f, 18f }).Within(0.01f));
        Assert.That(aims.Select(a => a.Length), Is.All.EqualTo(8f).Within(0.001f), "as far as it was meant");
        Assert.That((Drink.Aim(_rig.Me, froth, V(5), _rig.World.Tick), Drink.Aim(_rig.Me, house, V(5), _rig.World.Tick)), Is.EqualTo((V(5), V(5))));
        Assert.That(Degrees(Drink.Aim(_rig.Me, _rig.Me.Abilities[Small].Definition!, V(5), _rig.World.Tick) - V(0)), Is.EqualTo(-18f).Within(0.01f), "those two did not count");
    }

    [Test]
    public void The_sober_aim_straight()
    {
        AbilityDefinition strong = _rig.Me.Abilities[Strong].Definition!;
        Assert.That((Drink.Aim(_rig.Me, strong, V(8, 1), _rig.World.Tick), _rig.Me.LeansRight), Is.EqualTo((V(8, 1), false)));
    }

    [Test]
    public void A_cast_really_goes_there_and_the_caster_faces_it()
    {
        _rig.Me.ApplyStatus(StatusKind.Tipsy, _rig.World.NewModifierSource(), _rig.Me.Id, _rig.World.Tick, 300, 1f);
        Unit straight = _rig.Foe(6), beside = _rig.Foe(6f * 0.951f, 6f * 0.309f);
        _rig.Cast(Strong, V(6));
        _rig.Run(25);
        Assert.That((straight.Health, beside.Health < 5000f, _rig.Me.LeansRight), Is.EqualTo((5000f, true, true)));
        Assert.That(Degrees(_rig.Me.Facing), Is.EqualTo(18f).Within(0.01f));
    }

    [Test]
    public void Her_strong_ale_makes_two_of_them_tipsy_and_her_small_ale_mends_and_scalds()
    {
        Unit one = _rig.Foe(4), two = _rig.Foe(5.5f), three = _rig.Foe(7), friend = _rig.Friend(5, 1);
        _rig.World.Combat.Deal(null, friend, DamageType.True, 1000f);
        _rig.Cast(Strong, V(8));
        _rig.Run(25);
        Assert.That(new[] { one, two, three, friend }.Select(u => _rig.Has(u, StatusKind.Tipsy)), Is.EqualTo(new[] { true, true, false, false }));
        float health = one.Health;
        _rig.Cast(Small, V(5));
        _rig.Run(8);
        Assert.That((friend.Health > 4000f, one.Health < health), Is.EqualTo((true, true)));
    }

    [Test]
    public void The_whole_house_drinks_and_only_the_enemy_reels()
    {
        Unit foe = _rig.Foe(4), friend = _rig.Friend(3), far = _rig.Foe(6);
        friend.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.AttackSpeed, 1f);
        _rig.World.Combat.Deal(null, friend, DamageType.True, 1000f);
        _rig.Cast(House, V(0));
        _rig.Run(12);
        Assert.That((_rig.Has(foe, StatusKind.Tipsy), _rig.Has(far, StatusKind.Tipsy), _rig.Has(friend, StatusKind.Tipsy), friend.Health >= 4110f), Is.EqualTo((true, false, false, true)));
        Assert.That(friend.Stats.Get(global::HollowCrown.Sim.Stats.StatId.AttackSpeed), Is.EqualTo(1.25f).Within(0.001f));
        _rig.Cast(Froth, friend);
        _rig.Run(3);
        Assert.That(friend.Shields.Total, Is.GreaterThan(0f));
    }

    [Test]
    public void The_dead_sleep_it_off()
    {
        Unit foe = _rig.Foe(4);
        foe.Role = UnitRole.Claimant;
        foe.GetType().GetProperty("LeansRight", Any)!.SetValue(foe, true);
        _rig.World.Combat.Deal(null, foe, DamageType.True, 1e6f);
        _rig.Run(1);
        Assert.That(foe.LeansRight, Is.False);
    }
}
