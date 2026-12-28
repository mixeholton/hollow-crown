using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Ursel, the Cook: fire, fat and salt, and what two of them make.</summary>
public class UrselTests
{
    private const int Fire = 0, Fat = 1, Salt = 2, Stove = 3;
    private static readonly int FireAndFat = AbilitySlots.PairOf(Fire, Fat), FireAndSalt = AbilitySlots.PairOf(Fire, Salt), FatAndSalt = AbilitySlots.PairOf(Fat, Salt);
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.ursel");

    [Test]
    public void Fire_and_fire_burns_all_in_its_way()
    {
        Unit near = _rig.Foe(4), far = _rig.Foe(7), aside = _rig.Foe(5, 3);
        _rig.Cast(Fire, V(8));
        _rig.Run(25);
        Assert.That((near.Health < 5000f, far.Health < 5000f, aside.Health), Is.EqualTo((true, true, 5000f)));
    }

    [Test]
    public void Fat_and_fat_is_slippery_and_hurts_nobody()
    {
        Unit foe = _rig.Foe(5);
        _rig.Cast(Fat, V(5));
        _rig.Run(30);
        Assert.That((_rig.Has(foe, StatusKind.Slow), foe.Health), Is.EqualTo((true, 5000f)));
        _rig.Run(120);
        Assert.That(_rig.Has(foe, StatusKind.Slow), Is.False, "it dries up");
    }

    [Test]
    public void Salt_and_salt_keeps_a_friend_or_herself()
    {
        Unit friend = _rig.Friend(4);
        _rig.Cast(Salt, friend);
        _rig.Run(2);
        Assert.That((friend.Shields.Total > 0f, _rig.Me.Shields.Total), Is.EqualTo((true, 0f)));
        _rig.Me.Abilities[Salt].GetType().GetProperty("ReadyAtTick")!.SetValue(_rig.Me.Abilities[Salt], 0L);
        _rig.Cast(Salt, _rig.Me);
        _rig.Run(2);
        Assert.That(_rig.Me.Shields.Total, Is.GreaterThan(0f));
    }

    [Test]
    public void Fat_in_the_fire_goes_on_burning_where_it_was_thrown()
    {
        Unit foe = _rig.Foe(5), aside = _rig.Foe(5, 4);
        _rig.Cast(FireAndFat, V(5));
        _rig.Run(30);
        float once = foe.Health;
        _rig.Run(45);
        Assert.That((once < 5000f, foe.Health < once, aside.Health), Is.EqualTo((true, true, 5000f)));
    }

    [Test]
    public void A_spitting_pan_throws_back_whoever_is_close()
    {
        Unit close = _rig.Foe(2), far = _rig.Foe(5);
        _rig.Cast(FireAndSalt, V(0));
        _rig.Run(15);
        Assert.That(Vec2.Distance(close.Position, _rig.Me.Position), Is.GreaterThan(4f));
        Assert.That((close.Health < 5000f, far.Health, far.Position), Is.EqualTo((true, 5000f, V(5))));
    }

    [Test]
    public void Broth_mends_her_and_the_friends_at_her_side_and_no_enemy()
    {
        Unit friend = _rig.Friend(3), far = _rig.Friend(6), foe = _rig.Foe(0, 3);
        foreach (Unit u in new[] { _rig.Me, friend, far, foe }) _rig.World.Combat.Deal(null, u, global::HollowCrown.Sim.Combat.DamageType.True, 300f);
        float[] before = new[] { _rig.Me, friend, far, foe }.Select(u => u.Health).ToArray();
        _rig.Cast(FatAndSalt, V(0));
        _rig.Run(10);
        Assert.That((_rig.Me.Health > before[0] + 30f, friend.Health > before[1] + 30f, far.Health, foe.Health), Is.EqualTo((true, true, before[2], before[3])));
    }

    /// <summary>The whole stove alight: every dish at once again, and nothing that is no dish.</summary>
    [Test]
    public void Everything_on_the_stove_burns_and_makes_every_dish_ready_again()
    {
        Unit foe = _rig.Foe(5);
        for (int slot = 0; slot < AbilitySlots.Count; slot++) Wait(slot, 3000);
        Wait(Stove, 0);
        Wait(Fat, 0); // ready since long: it stays so
        _rig.Cast(Stove, V(5));
        _rig.Run(20);
        Assert.That(foe.Health, Is.LessThan(5000f));
        long tick = _rig.World.Tick;
        Assert.That(new[] { Fire, Fat, Salt, FireAndFat, FireAndSalt, FatAndSalt }.All(s => _rig.Me.Abilities[s].IsReady(tick)), Is.True);
        Assert.That(new[] { Stove, DeviceCatalogue.FirstSlot, SpellCatalogue.FirstSlot, SpellCatalogue.FirstSlot + 1 }.Any(s => _rig.Me.Abilities[s].IsReady(tick)), Is.False);
        Assert.That(_rig.Me.Abilities[Fat].ReadyAtTick, Is.Zero);
    }

    [Test]
    public void Each_dish_has_a_wait_of_its_own()
    {
        _rig.Foe(5);
        _rig.Cast(FireAndFat, V(5));
        _rig.Run(10);
        long tick = _rig.World.Tick;
        Assert.That(Enumerable.Range(0, AbilitySlots.Count).Where(s => _rig.Me.Abilities[s].Definition != null && !_rig.Me.Abilities[s].IsReady(tick)), Is.EqualTo(new[] { FireAndFat }));
    }

    private void Wait(int slot, long ticks) => typeof(AbilitySlot).GetProperty("ReadyAtTick")!.SetValue(_rig.Me.Abilities[slot], ticks);
}
