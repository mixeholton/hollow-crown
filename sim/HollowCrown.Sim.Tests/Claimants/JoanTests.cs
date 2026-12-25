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

/// <summary>Joan, the Laundress: washes ills off her friends and empties the tub over the enemy (docs/BLUEPRINT.md §13).</summary>
public class JoanTests
{
    private const int Slops = 0, Wash = 1, Starch = 2, Day = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.joan");

    private void Ail(Unit by, Unit on, StatusKind kind, int ticks, float magnitude = 0f, int interval = 15) =>
        on.ApplyStatus(kind, _rig.World.NewModifierSource(), by.Id, _rig.World.Tick, ticks, magnitude, DamageType.Magic, interval);

    [Test]
    public void She_takes_off_what_an_enemy_put_on_and_leaves_what_a_friend_did()
    {
        Unit friend = _rig.Friend(3f), foe = _rig.Foe(5.5f);
        friend.Stats.SetBase(StatId.Armor, 50);
        friend.Stats.SetBase(StatId.AttackDamage, 50);
        friend.Stats.SetBase(StatId.AttackSpeed, 1);
        _rig.World.Combat.Deal(null, friend, DamageType.True, 1000f);
        Ail(foe, friend, StatusKind.Slow, 90, 0.4f);
        Ail(foe, friend, StatusKind.Stun, 60);
        Ail(foe, friend, StatusKind.KnockUp, 40);
        foreach (IEffect effect in ClaimantCatalogueTests.Abilities().Get("bram.strip_the_bark").Effects.OfType<ModifyStatEffect>())
            effect.Apply(new EffectContext(_rig.World, foe, 1, friend.Position, null));
        _rig.Land("piers.fletch", friend, friend);
        _rig.Land("aldous.fire_pot", foe, _rig.Foe(15f));
        friend.Corrosion.GetType().GetMethod("Splash", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(friend.Corrosion, new object[] { 0.03f, 10, 5000L });
        _rig.Land("rolf.cleaver", foe, friend);
        Assume.That((friend.Stats.Get(StatId.Armor), friend.Wound.IsOpen), Is.EqualTo((35f, true)));
        Assume.That(friend.Stats.Get(StatId.AttackSpeed), Is.GreaterThan(1.2f));
        float quick = friend.Stats.Get(StatId.AttackSpeed), health = friend.Health;
        _rig.Land("joan.wash", _rig.Me, friend);
        Assert.That((_rig.Has(friend, StatusKind.Slow), _rig.Has(friend, StatusKind.Stun), _rig.Has(friend, StatusKind.KnockUp)), Is.EqualTo((false, false, true)), "who is in the air comes down by himself");
        Assert.That((friend.Stats.Get(StatId.Armor), friend.Stats.Get(StatId.AttackSpeed)), Is.EqualTo((50f, quick)));
        Assert.That((friend.Corrosion.Splashes, friend.Wound.IsOpen), Is.EqualTo((0, false)));
        Assert.That(friend.Health, Is.GreaterThan(health));
        Assert.That(_rig.Me.Tub.Count, Is.EqualTo(2), "the slow and the stun");
    }

    [Test]
    public void The_tub_goes_over_the_enemy_with_all_that_was_in_it()
    {
        Unit friend = _rig.Friend(3f), foe = _rig.Foe(6f), beside = _rig.Foe(6f, 1f), far = _rig.Foe(-6f);
        Ail(foe, friend, StatusKind.Slow, 90, 0.4f);
        Ail(foe, friend, StatusKind.DamageOverTime, 20, 30f, 5);
        _rig.Cast(Wash, friend);
        _rig.Run(8);
        Assume.That(_rig.Me.Tub.Count, Is.EqualTo(2));
        foreach (IEffect effect in ClaimantCatalogueTests.Abilities().Get("joan.slops").Effects) effect.Apply(new EffectContext(_rig.World, _rig.Me, 1, foe.Position, null));
        _rig.Run(1);
        Assert.That((_rig.Me.Tub.Count, _rig.Me.Tub.ColdAt), Is.EqualTo((0, 0L)));
        foreach (Unit u in new[] { foe, beside })
        {
            Assert.That((_rig.Has(u, StatusKind.Slow), _rig.Has(u, StatusKind.DamageOverTime)), Is.EqualTo((true, true)));
            for (int i = 0; i < u.Statuses.Count; i++)
            {
                StatusInstance s = u.Statuses.At(i);
                Assert.That(s.Caster, Is.EqualTo(_rig.Me.Id));
                if (s.Kind == StatusKind.Slow) Assert.That((s.Magnitude, s.ExpiresAt - _rig.World.Tick), Is.EqualTo((0.4f, 45L)).Within(1.01), "a second and a half at most");
                else Assert.That((s.Magnitude, s.IntervalTicks, s.ExpiresAt - _rig.World.Tick < 15), Is.EqualTo((30f, 5L, true)), "no longer than it had left");
            }
        }
        Assert.That(far.Statuses.Count, Is.Zero);
        float health = foe.Health;
        _rig.Run(40);
        Assert.That(foe.Health, Is.LessThan(health - 50f));
    }

    [Test]
    public void It_holds_four_and_goes_cold()
    {
        Unit foe = _rig.Foe(9f);
        for (int i = 0; i < 6; i++) Ail(foe, _rig.Me, StatusKind.Slow, 60 + i, 0.1f * (i + 1));
        _rig.Land("joan.great_wash_day", _rig.Me, _rig.Me);
        Assert.That(_rig.Me.Statuses.Has(StatusKind.Slow, _rig.World.Tick), Is.False, "off come all of them");
        Assert.That((_rig.Me.Tub.Count, _rig.Me.Tub[3].Magnitude), Is.EqualTo((TubState.Room, 0.4f)).Within(1e-5f));
        _rig.Run((int)TubState.KeepsTicks - 1);
        Assert.That(_rig.Me.Tub.Count, Is.EqualTo(4));
        _rig.Run(1);
        Assert.That((_rig.Me.Tub.Count, _rig.Me.Tub[0].Magnitude), Is.EqualTo((0, 0f)));
    }

    [Test]
    public void A_clean_friend_is_only_mended_and_an_empty_tub_only_wet()
    {
        Unit friend = _rig.Friend(3f), foe = _rig.Foe(5f);
        _rig.World.Combat.Deal(null, friend, DamageType.True, 1000f);
        _rig.Cast(Wash, friend);
        _rig.Run(8);
        Assert.That((friend.Health > 4000f, _rig.Me.Tub.Count), Is.EqualTo((true, 0)));
        _rig.Cast(Slops, foe.Position);
        _rig.Run(26);
        Assert.That((foe.Health < 5000f, foe.Statuses.Count), Is.EqualTo((true, 0)));
    }

    [Test]
    public void Structures_are_not_poisoned_by_it()
    {
        Unit friend = _rig.Friend(3f), foe = _rig.Foe(6f), tower = _rig.Foe(6f, 1f);
        tower.Role = UnitRole.Structure;
        Ail(foe, friend, StatusKind.DamageOverTime, 60, 30f);
        _rig.Land("joan.wash", _rig.Me, friend);
        _rig.Land("joan.slops", _rig.Me, foe);
        _rig.Run(20);
        Assert.That((foe.Statuses.Count, tower.Statuses.Count), Is.EqualTo((1, 0)));
    }

    [Test]
    public void Starch_guards_one_and_the_great_wash_day_reaches_all_about_her()
    {
        Unit friend = _rig.Friend(3f), far = _rig.Friend(8f), foe = _rig.Foe(-9f);
        _rig.Cast(Starch, friend);
        _rig.Run(2);
        Assert.That((friend.Shields.Total > 50f, friend.Stats.Get(StatId.Resist)), Is.EqualTo((true, 12f)));
        foreach (Unit u in new[] { friend, far }) Ail(foe, u, StatusKind.Slow, 300, 0.4f);
        _rig.Cast(Day, _rig.Me.Position);
        _rig.Run(10);
        Assert.That((_rig.Has(friend, StatusKind.Slow), _rig.Has(far, StatusKind.Slow)), Is.EqualTo((false, true)));
    }

    /// <summary>Whose it was can no longer be asked: an ill is an ill, but a changed stat may have been a friend's gift.</summary>
    [Test]
    public void Of_one_who_is_gone_she_takes_the_ills_and_leaves_the_stats()
    {
        Unit friend = _rig.Friend(3f), foe = _rig.Foe(9f), gone = _rig.Friend(-3f);
        friend.Stats.SetBase(StatId.AttackSpeed, 1);
        Ail(foe, friend, StatusKind.Slow, 200, 0.4f);
        foreach (IEffect effect in ClaimantCatalogueTests.Abilities().Get("piers.fletch").Effects.OfType<ModifyStatEffect>())
            effect.Apply(new EffectContext(_rig.World, gone, 1, friend.Position, friend));
        float quick = friend.Stats.Get(StatId.AttackSpeed);
        Assume.That(quick, Is.GreaterThan(1.2f));
        _rig.World.Units.Despawn(foe.Id);
        _rig.World.Units.Despawn(gone.Id);
        _rig.Land("joan.wash", _rig.Me, friend);
        Assert.That((_rig.Has(friend, StatusKind.Slow), friend.Stats.Get(StatId.AttackSpeed), _rig.Me.Tub.Count), Is.EqualTo((false, quick, 1)));
    }
}
