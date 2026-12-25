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

/// <summary>Hob, the Potter: each plate of fired clay swallows one enemy ability whole (docs/BLUEPRINT.md §13).</summary>
public class HobTests
{
    private const int Pot = 0, Kiln = 1, Wheel = 2, Burst = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.hob");

    private PlateState Plates => _rig.Me.Plates;

    [Test]
    public void A_plate_swallows_all_that_one_ability_does_and_is_gone()
    {
        Unit foe = _rig.Foe(3f), other = _rig.Foe(-3f);
        float health = _rig.Me.Health;
        Assert.That((Plates.Most, Plates.Count), Is.EqualTo((2, 2)));
        _rig.Land("grael.shield_bash", foe, _rig.Me); // a blow and a stun
        Assert.That((_rig.Me.Health, _rig.Has(_rig.Me, StatusKind.Stun), Plates.Count), Is.EqualTo((health, false, 1)));
        _rig.Land("mordaunt.cleave", other, _rig.Me); // another enemy's at the same moment
        Assert.That((_rig.Me.Health, Plates.Count), Is.EqualTo((health, 0)));
        _rig.Run((int)PlateState.SwallowTicks);
        _rig.Land("grael.shield_bash", foe, _rig.Me);
        Assert.That((_rig.Me.Health < health, _rig.Has(_rig.Me, StatusKind.Stun)), Is.EqualTo((true, true)), "bare");
    }

    [Test]
    public void What_the_same_enemy_does_half_a_second_later_costs_another()
    {
        Unit foe = _rig.Foe(3f);
        _rig.Land("grael.shield_bash", foe, _rig.Me);
        _rig.Run((int)PlateState.SwallowTicks - 1);
        _rig.Land("grael.shield_bash", foe, _rig.Me);
        Assert.That(Plates.Count, Is.EqualTo(1));
        _rig.Run(1);
        _rig.Land("grael.shield_bash", foe, _rig.Me);
        Assert.That(Plates.Count, Is.Zero);
    }

    [Test]
    public void Blows_friends_and_what_misses_him_break_none()
    {
        Unit foe = _rig.Foe(1.8f), friend = _rig.Friend(-3f);
        float health = _rig.Me.Health;
        _rig.Land("wat.third_blow", foe, _rig.Me, isBlow: true);
        Assert.That((_rig.Me.Health < health, Plates.Count), Is.EqualTo((true, 2)), "a blow is no ability");
        _rig.Land("edith.bolster", friend, _rig.Me);
        Assert.That((_rig.Me.Shields.Total > 0f, Plates.Count), Is.EqualTo((true, 2)));
        _rig.World.Combat.Deal(foe, _rig.Me, DamageType.Magic, 50f);
        foreach (IEffect effect in ClaimantCatalogueTests.Abilities().Get("bram.strip_the_bark").Effects)
            effect.Apply(new EffectContext(_rig.World, foe, 1, V(9f), null));
        Assert.That(Plates.Count, Is.EqualTo(2));
    }

    /// <summary>These find their target by themselves.</summary>
    [Test]
    public void Prophecy_hour_sentence_and_reel_are_swallowed_as_well()
    {
        Unit foe = _rig.Foe(3f), me = _rig.Me;
        _rig.Land("ysolt.foretell", foe, me);
        Assert.That((me.Prophecy.IsActive, Plates.Count), Is.EqualTo((false, 1)));
        _rig.Run(20);
        _rig.Land("lambert.mark_the_hour", foe, me);
        Assert.That((me.Hour.IsActive, Plates.Count), Is.EqualTo((false, 0)));

        SetUp();
        (foe, me) = (_rig.Foe(3f), _rig.Me);
        foe.SentenceRatio = 1f;
        _rig.World.Combat.Deal(foe, me, DamageType.True, me.Health * 0.6f);
        _rig.Land("mordaunt.execution", foe, me);
        Assert.That((me.IsDead, Plates.Count), Is.EqualTo((false, 1)));
        _rig.Run(20);
        _rig.Land("mordaunt.execution", foe, me);
        _rig.Run(20);
        _rig.Land("mordaunt.execution", foe, me);
        Assert.That(me.IsDead, Is.True, "the third time there is no clay left");
    }

    [Test]
    public void An_hour_marked_before_strikes_in_vain_against_a_new_plate()
    {
        Unit foe = _rig.Foe(3f), me = _rig.Me;
        Plates.GetType().GetProperty("Count")!.SetValue(Plates, 0);
        _rig.Land("lambert.mark_the_hour", foe, me);
        Assume.That(me.Hour.IsActive, Is.True);
        me.Position = V(0f, 4f);
        _rig.Run(60);
        _rig.Cast(Kiln, me.Position);
        _rig.Run(40);
        Assert.That((me.Position, Plates.Count, me.Hour.IsActive), Is.EqualTo((V(0f, 4f), 0, false)));
    }

    [Test]
    public void One_is_fired_anew_every_fourteen_seconds_and_all_after_a_death()
    {
        Unit foe = _rig.Foe(3f), other = _rig.Foe(-3f);
        _rig.Run(5);
        long lost = _rig.World.Tick;
        _rig.Land("mordaunt.cleave", foe, _rig.Me);
        _rig.Run(60);
        _rig.Land("mordaunt.cleave", other, _rig.Me);
        Assert.That(Plates.Count, Is.Zero);
        while (Plates.Count == 0) _rig.Run(1);
        Assert.That(_rig.World.Tick - lost, Is.InRange(14 * 30, 14 * 30 + 1));
        while (Plates.Count == 1) _rig.Run(1);
        Assert.That(_rig.World.Tick - lost, Is.InRange(28 * 30, 28 * 30 + 2), "one after the other");
        _rig.Run(14 * 30 + 5);
        Assert.That((Plates.Count, Plates.NextAt), Is.EqualTo((2, 0L)));
    }

    [Test]
    public void The_kiln_gives_one_more_but_never_a_third()
    {
        _rig.Land("mordaunt.cleave", _rig.Foe(3f), _rig.Me);
        _rig.Cast(Kiln, _rig.Me.Position);
        _rig.Run(2);
        Assert.That((Plates.Count, _rig.Me.Shields.Total > 0f), Is.EqualTo((2, true)));
        _rig.Run(5);
        Assert.That((Plates.Count, Plates.NextAt), Is.EqualTo((2, 0L)), "nothing in the fire then");
        _rig.Land("hob.kiln", _rig.Me, _rig.Me);
        Assert.That(Plates.Count, Is.EqualTo(2));
    }

    [Test]
    public void Bursting_what_he_wears_hurts_the_more_for_each_and_leaves_him_bare()
    {
        float Hurt(int plates)
        {
            SetUp();
            Plates.GetType().GetProperty("Count")!.SetValue(Plates, plates);
            Unit foe = _rig.Foe(3f), far = _rig.Foe(6f);
            _rig.Cast(Burst, _rig.Me.Position);
            _rig.Run(12);
            Assert.That((far.Health, _rig.Has(foe, StatusKind.Stun), Plates.Count), Is.EqualTo((5000f, true, 0)));
            return 5000f - foe.Health;
        }
        float none = Hurt(0), one = Hurt(1), two = Hurt(2);
        Assert.That((one - none, two - one), Is.EqualTo((50f, 50f)).Within(0.05f));
    }

    [Test]
    public void The_pot_stops_at_the_first_and_the_wheel_throws_all_around_him_off()
    {
        Unit first = _rig.Foe(4f), second = _rig.Foe(6f);
        _rig.Cast(Pot, V(7f));
        _rig.Run(20);
        Assert.That((first.Health < 5000f, _rig.Has(first, StatusKind.Slow), second.Health), Is.EqualTo((true, true, 5000f)));
        first.Position = V(2f);
        _rig.Cast(Wheel, _rig.Me.Position);
        _rig.Run(20);
        Assert.That(Vec2.Distance(first.Position, V(3.5f)), Is.LessThan(0.1f));
    }

    [Test]
    public void One_plate_swallows_all_of_what_strikes_an_area()
    {
        Unit foe = _rig.Foe(3f), friend = _rig.Friend(0f, 1f);
        float health = _rig.Me.Health;
        _rig.Land("perrin.dazzle", foe, _rig.Me); // blinds and hurts
        Assert.That((_rig.Me.Health, _rig.Has(_rig.Me, StatusKind.Blind), Plates.Count), Is.EqualTo((health, false, 1)));
        Assert.That((friend.Health < 5000f, _rig.Has(friend, StatusKind.Blind)), Is.EqualTo((true, true)), "only what was for him");
    }

    [Test]
    public void To_be_hauled_costs_a_plate_and_to_be_leapt_from_none()
    {
        Unit foe = _rig.Foe(4f), me = _rig.Me;
        typeof(Unit).GetProperty(nameof(Unit.Tethers))!.SetValue(me, 3);
        typeof(Unit).GetProperty(nameof(Unit.TetheredBy))!.SetValue(me, foe.Id);
        typeof(Unit).GetProperty(nameof(Unit.TetheredUntilTick))!.SetValue(me, _rig.World.Tick + 300);
        Assume.That(me.TethersFrom(foe, _rig.World.Tick), Is.EqualTo(3));
        _rig.Land("ilse.reel_in", foe, me);
        Assert.That((me.Displacement.IsActive, Plates.Count, me.TethersFrom(foe, _rig.World.Tick)), Is.EqualTo((false, 1, 3)));
        _rig.Run(20);
        _rig.Land("ilse.slip_the_line", foe, me);
        Assert.That((foe.Displacement.IsActive, Plates.Count), Is.EqualTo((true, 1)), "that does nothing to him");
    }

    [Test]
    public void Death_gives_him_all_his_plates_back()
    {
        _rig.Land("mordaunt.cleave", _rig.Foe(3f), _rig.Me);
        _rig.Land("mordaunt.cleave", _rig.Foe(-3f), _rig.Me);
        Assume.That(Plates.Count, Is.Zero);
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 1e6f);
        _rig.Run(2);
        Assert.That((_rig.Me.IsDead, Plates.Count, Plates.NextAt), Is.EqualTo((true, 2, 0L)));
    }

    /// <summary>Wat's third blow comes with an attack: to the plates it is one.</summary>
    [Test]
    public void What_comes_with_an_attack_goes_past_them()
    {
        var wat = new ClaimantRig("claimant.wat");
        Unit hob = wat.Foe(1.6f);
        hob.Plates.GetType().GetProperty("Most")!.SetValue(hob.Plates, 2);
        hob.Plates.GetType().GetProperty("Count")!.SetValue(hob.Plates, 2);
        wat.Strike(hob);
        wat.Run(240);
        Assert.That(hob.Health, Is.LessThan(5000f - 4f * wat.Me.Stats.Get(StatId.AttackDamage)), "more than three blows");
        Assert.That(hob.Plates.Count, Is.EqualTo(2));
    }
}
