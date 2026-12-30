using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;
using static HollowCrown.Sim.Tests.Claimants.TenthFive;

namespace HollowCrown.Sim.Tests.Claimants;

internal static class TenthFive
{
    public static void Set(object on, string property, object value) => on.GetType().GetProperty(property, Any)!.SetValue(on, value);
}

/// <summary>Fitch, the Firework-maker: four rockets, then he loads; the fourth bursts.</summary>
public class FitchTests
{
    private const int FreshFuses = 1, GrandFinale = 3, Loads = 33, Idle = 90;
    private ClaimantRig _rig = null!;
    private Unit _foe = null!, _beside = null!, _far = null!;
    private LoadState Load => _rig.Me.Load;

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.fitch");
        _foe = _rig.Foe(4);
        _beside = _rig.Foe(4, 2);
        _far = _rig.Foe(4, 3);
        _rig.Strike(_foe);
    }

    private void UntilShots(int left)
    {
        for (int i = 0; i < 400 && Load.Left != left; i++) _rig.Run(1);
        Assert.That(Load.Left, Is.EqualTo(left));
    }

    [Test]
    public void The_fourth_bursts_round_whom_it_strikes_and_only_the_fourth()
    {
        Assert.That(Load.Left, Is.EqualTo(4));
        UntilShots(1);
        _rig.Run(8); // it has arrived
        Assert.That(_beside.Health, Is.EqualTo(5000f));
        UntilShots(0);
        _rig.Run(12);
        Assert.That(_beside.Health, Is.LessThan(5000f));
        Assert.That(_far.Health, Is.EqualTo(5000f));
    }

    [Test]
    public void Then_he_loads_and_cannot_shoot_until_he_has()
    {
        UntilShots(0);
        long since = _rig.World.Tick;
        Assert.That(Load.IsLoading(_rig.World.Tick), Is.True);
        Assert.That(Load.LoadedAt - since, Is.EqualTo(Loads));
        _rig.Run(12);
        float health = _foe.Health;
        while (_rig.World.Tick < Load.LoadedAt)
        {
            Assert.That(_rig.Me.AutoAttack.IsWindingUp, Is.False);
            _rig.Run(1);
        }
        Assert.That(_foe.Health, Is.EqualTo(health));
        Assert.That((Load.Left, Load.LoadedAt), Is.EqualTo((4, 0L)));
        _rig.Run(30);
        Assert.That(_foe.Health, Is.LessThan(health));
    }

    [Test]
    public void Left_alone_he_fills_up_what_is_missing()
    {
        UntilShots(2);
        _rig.Order(Command.Stop(_rig.Me.Id));
        _rig.Run(Idle - 2);
        Assert.That((Load.Left, Load.LoadedAt), Is.EqualTo((2, 0L)));
        _rig.Run(3);
        Assert.That(Load.LoadedAt, Is.EqualTo(Load.LastShotAt + Idle + Loads));
        _rig.Run(Loads + 1);
        Assert.That((Load.Left, Load.LoadedAt), Is.EqualTo((4, 0L)));
        _rig.Run(2 * Idle);
        Assert.That(Load.LoadedAt, Is.Zero, "nothing is missing");
    }

    [Test]
    public void Fresh_fuses_fill_them_at_once()
    {
        UntilShots(0);
        _rig.Cast(FreshFuses, V(0));
        _rig.Run(2);
        Assert.That((Load.Left, Load.LoadedAt), Is.EqualTo((4, 0L)));
    }

    [Test]
    public void At_the_grand_finale_every_one_bursts_and_none_is_used_up()
    {
        UntilShots(3);
        _rig.Cast(GrandFinale, V(0));
        _rig.Run(10);
        Assert.That(Load.Left, Is.EqualTo(4));
        long until = Load.FreeUntil;
        Assert.That(until, Is.GreaterThan(_rig.World.Tick + 120));
        _rig.Run(15);
        float last = _beside.Health;
        int bursts = 0;
        while (_rig.World.Tick < until)
        {
            _rig.Run(1);
            if (_beside.Health < last) bursts++;
            last = _beside.Health;
            Assert.That(Load.Left, Is.EqualTo(4));
        }
        Assert.That(bursts, Is.GreaterThanOrEqualTo(4));
    }

    [Test]
    public void One_that_kills_bursts_all_the_same()
    {
        UntilShots(1);
        _rig.Run(10);
        Set(_foe, "Health", 1f);
        UntilShots(0);
        _rig.Run(12);
        Assert.That(_rig.World.Units.TryGet(_foe.Id, out _), Is.False);
        Assert.That(_beside.Health, Is.LessThan(5000f));
    }

    [Test]
    public void Blinded_he_has_shot_it_all_the_same()
    {
        _foe.Position = V(4);
        _rig.Me.Statuses.Add(StatusKind.Blind, default, _foe.Id, _rig.World.Tick, 60, 0f);
        UntilShots(3);
        _rig.Run(12);
        Assert.That(_foe.Health, Is.EqualTo(5000f));
    }

    [Test]
    public void He_rises_with_everything_loaded()
    {
        UntilShots(0);
        Set(Load, "FreeUntil", 100000L);
        _rig.World.Combat.Deal(_foe, _rig.Me, DamageType.True, 99999f);
        _rig.Run(2);
        Assert.That((Load.Left, Load.LoadedAt, Load.FreeUntil), Is.EqualTo((4, 0L, 0L)));
    }
}

/// <summary>Florian, the Dancing Master: what he begins on the beat does more and is ready sooner.</summary>
public class FlorianTests
{
    private const int Glissade = 0, Pirouette = 1, DeepBow = 2, LastWaltz = 3, Every = 45, Within = 6;
    private ClaimantRig _rig = null!;
    private Unit _foe = null!;
    private BeatState Beat => _rig.Me.Beat;

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.florian");
        _foe = _rig.Foe(1.8f);
    }

    /// <summary>So that the cast begins so many ticks after a beat.</summary>
    private void At(int past)
    {
        while ((_rig.World.Tick + 1) % Every != (past + Every) % Every) _rig.Run(1); // the next tick is the one it begins on
    }

    private float Loss(int slot, int past)
    {
        At(past);
        float before = _foe.Health;
        _rig.Cast(slot, V(3));
        _rig.Run(8);
        return before - _foe.Health;
    }

    [TestCase(0, true)]
    [TestCase(Within, true)]
    [TestCase(-Within, true)]
    [TestCase(Within + 1, false)]
    [TestCase(-Within - 1, false)]
    [TestCase(22, false)]
    public void On_the_beat_or_a_fifth_of_a_second_beside_it(int past, bool inStep)
    {
        Loss(Pirouette, past);
        Assert.That(Beat.Row, Is.EqualTo(inStep ? 1 : 0));
    }

    [Test]
    public void In_step_it_hurts_more_mends_him_and_is_ready_sooner()
    {
        float beside = Loss(Pirouette, 20);
        long ready = _rig.Me.Abilities[Pirouette].ReadyAtTick - _rig.World.Tick;
        Set(_rig.Me.Abilities[Pirouette], "ReadyAtTick", 0L);
        Set(_rig.Me, "Health", _rig.Me.Health - 200f);
        float health = _rig.Me.Health;
        float on = Loss(Pirouette, 0);
        Assert.That(on, Is.GreaterThan(beside * 1.15f));
        Assert.That(_rig.Me.Health, Is.GreaterThan(health + 10f));
        long sooner = _rig.Me.Abilities[Pirouette].ReadyAtTick - _rig.World.Tick;
        Assert.That(ready - sooner, Is.EqualTo((ready + 3) * Beat.Rule!.Sooner).Within(3));
    }

    [Test]
    public void The_third_in_a_row_is_a_flourish_and_the_row_begins_anew()
    {
        Loss(Pirouette, 0);
        Loss(DeepBow, 0);
        Assert.That(Beat.Row, Is.EqualTo(2));
        Vec2 stood = _foe.Position;
        Set(_rig.Me.Abilities[Pirouette], "ReadyAtTick", 0L);
        float third = Loss(Pirouette, 0);
        Assert.That(Beat.Row, Is.Zero);
        Assert.That(third, Is.GreaterThan(125f));
        Assert.That(_foe.Position.X, Is.GreaterThan(stood.X + 0.8f));
    }

    [Test]
    public void One_beside_the_beat_or_four_beats_of_standing_about_break_the_row()
    {
        Loss(Pirouette, 0);
        Loss(DeepBow, 20);
        Assert.That(Beat.Row, Is.Zero);
        Set(_rig.Me.Abilities[Pirouette], "ReadyAtTick", 0L);
        Loss(Pirouette, 0);
        _rig.Run(5 * Every);
        Set(_rig.Me.Abilities[DeepBow], "ReadyAtTick", 0L);
        Loss(DeepBow, 0);
        Assert.That(Beat.Row, Is.EqualTo(1));
    }

    [Test]
    public void At_the_last_waltz_everything_is_on_the_beat()
    {
        _rig.Cast(LastWaltz, V(0));
        _rig.Run(10);
        Assert.That(Beat.MusicUntil, Is.GreaterThan(_rig.World.Tick + 150));
        int row = Beat.Row;
        Loss(Pirouette, 20);
        Assert.That(Beat.Row, Is.EqualTo(row + 1));
        while (_rig.World.Tick < Beat.MusicUntil) _rig.Run(1);
        Loss(DeepBow, 20);
        Assert.That(Beat.Row, Is.Zero);
    }

    [Test]
    public void The_ultimate_in_step_is_not_ready_sooner()
    {
        At(0);
        _rig.Cast(LastWaltz, V(0));
        _rig.Run(10);
        Assert.That(Beat.Row, Is.EqualTo(1));
        Assert.That(_rig.Me.Abilities[LastWaltz].ReadyAtTick - _rig.World.Tick, Is.GreaterThan(100 * 30));
    }

    [Test]
    public void What_he_begins_and_does_not_end_is_no_step()
    {
        At(0);
        _rig.Cast(Pirouette, V(3));
        _rig.Run(2);
        Assert.That(Beat.InStep, Is.True);
        _rig.Me.ApplyStatus(StatusKind.Stun, default, _foe.Id, _rig.World.Tick, 5);
        _rig.Run(10);
        Assert.That(Beat.Row, Is.Zero);
    }

    [Test]
    public void A_spell_from_the_shop_is_no_dancing()
    {
        const int Spell = 6;
        _rig.Me.Abilities.Assign(Spell, global::HollowCrown.Sim.Tests.Setup.MatchFactoryTests.Content().Abilities.Get("spell.riders_haste"));
        _rig.Me.Abilities.Learn(Spell);
        At(0);
        _rig.Cast(Spell, V(0));
        _rig.Run(1);
        Assert.That(_rig.Me.Abilities[Spell].IsReady(_rig.World.Tick), Is.False, "or this proves nothing");
        Assert.That((Beat.InStep, Beat.Row), Is.EqualTo((false, 0)));
    }

    [Test]
    public void His_glissade_carries_him()
    {
        _foe.Position = V(2, 0);
        Loss(Glissade, 20);
        _rig.Run(6);
        Assert.That(_rig.Me.Position.X, Is.GreaterThan(V(2.5f).X));
        Assert.That(_foe.Health, Is.LessThan(5000f));
    }

    [Test]
    public void Death_ends_the_dance()
    {
        Loss(Pirouette, 0);
        Set(Beat, "MusicUntil", 100000L);
        _rig.World.Combat.Deal(_foe, _rig.Me, DamageType.True, 99999f);
        _rig.Run(2);
        Assert.That((Beat.Row, Beat.MusicUntil, Beat.LastAt), Is.EqualTo((0, 0L, 0L)));
    }
}

/// <summary>Mags, the Bird-catcher: her magpie says everything after her from where it sits.</summary>
public class MagsTests
{
    private const int LimeTwig = 0, Rattle = 1, OffYouGo = 2, EveryCageOpen = 3, Delay = 30, Scared = 180;
    private ClaimantRig _rig = null!;
    private EchoState Echo => _rig.Me.Echo;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.mags");

    private Unit Send(Vec2 at)
    {
        _rig.Cast(OffYouGo, at);
        _rig.Run(2);
        Assert.That(_rig.World.Units.TryGet(Echo.Bird, out Unit? bird), Is.True);
        return bird!;
    }

    [Test]
    public void It_sits_where_she_sends_it()
    {
        Unit bird = Send(V(5, 3));
        Assert.That((bird.Archetype, bird.Role, bird.Summon.Kind, bird.Position), Is.EqualTo((SummonKinds.Magpie, UnitRole.Device, SummonKind.Magpie, V(5, 3))));
        Set(_rig.Me.Abilities[OffYouGo], "ReadyAtTick", 0L);
        UnitId first = bird.Id;
        Assert.That(Send(V(4, -3)).Id, Is.Not.EqualTo(first));
        Assert.That(_rig.World.Units.TryGet(first, out _), Is.False);
        Assert.That(Echo.ScaredUntil, Is.Zero);
    }

    [Test]
    public void A_second_after_her_rattle_it_rattles_less_hard_round_itself()
    {
        Unit near = _rig.Foe(2), there = _rig.Foe(6, 2);
        Send(V(6));
        _rig.Cast(Rattle, V(0));
        _rig.Run(Delay - 5);
        float hers = 5000f - near.Health;
        Assert.That(hers, Is.GreaterThan(0f));
        Assert.That(there.Health, Is.EqualTo(5000f));
        _rig.Run(15);
        Assert.That(5000f - there.Health, Is.EqualTo(hers * Echo.Rule.Share).Within(0.5f));
        Assert.That(5000f - near.Health, Is.EqualTo(hers).Within(0.5f), "out of its reach");
        Assert.That(_rig.Has(there, StatusKind.Slow), Is.True);
        _rig.Run(60);
        Assert.That(5000f - there.Health, Is.EqualTo(hers * Echo.Rule.Share).Within(0.5f), "once");
    }

    [Test]
    public void Its_twig_flies_from_where_it_sits_to_where_she_aimed()
    {
        Unit onHers = _rig.Foe(3), onIts = _rig.Foe(6, 3), beyond = _rig.Foe(6, -2);
        Send(V(6, 5));
        _rig.Cast(LimeTwig, V(6));
        _rig.Run(25);
        float hers = 5000f - onHers.Health;
        Assert.That((hers > 0f, onIts.Health), Is.EqualTo((true, 5000f)));
        _rig.Run(40);
        Assert.That(5000f - onIts.Health, Is.EqualTo(hers * Echo.Rule.Share).Within(0.5f));
        Assert.That(beyond.Health, Is.LessThan(5000f), "it flies on through her aim");
        Assert.That(5000f - onHers.Health, Is.EqualTo(hers).Within(0.5f));
    }

    [Test]
    public void On_her_shoulder_it_does_so_from_where_she_stands_by_then()
    {
        Unit foe = _rig.Foe(2);
        _rig.Cast(Rattle, V(0));
        _rig.Run(10);
        float hers = 5000f - foe.Health;
        _rig.Run(40);
        Assert.That(5000f - foe.Health, Is.EqualTo(hers * (1f + Echo.Rule.Share)).Within(0.5f));
        Set(_rig.Me.Abilities[Rattle], "ReadyAtTick", 0L);
        float before = foe.Health;
        _rig.Cast(Rattle, V(0));
        _rig.Run(10);
        _rig.Me.Position = V(-6);
        _rig.Run(40);
        Assert.That(before - foe.Health, Is.EqualTo(hers).Within(0.5f));
    }

    [Test]
    public void It_does_not_send_itself()
    {
        Send(V(5));
        for (int slot = 0; slot < EchoState.Room; slot++) Assert.That(Echo.At(slot).At, Is.Zero);
    }

    [Test]
    public void Struck_twice_it_is_chased_off_and_silent_for_six_seconds()
    {
        Unit foe = _rig.Foe(2), bird = Send(V(4));
        _rig.World.Combat.Deal(foe, bird, DamageType.True, 1f);
        _rig.Run(2);
        Assert.That(Echo.Bird, Is.EqualTo(bird.Id));
        _rig.Cast(Rattle, V(0));
        _rig.Run(5);
        _rig.World.Combat.Deal(foe, bird, DamageType.True, 1f);
        _rig.Run(2);
        Assert.That(Echo.Bird, Is.EqualTo(UnitId.None));
        Assert.That(Echo.ScaredUntil - _rig.World.Tick, Is.EqualTo(Scared).Within(3));
        float health = foe.Health;
        _rig.Run(60);
        Assert.That(foe.Health, Is.EqualTo(health));
        Set(_rig.Me.Abilities[OffYouGo], "ReadyAtTick", 0L);
        Send(V(3));
        Assert.That(Echo.ScaredUntil, Is.Zero, "sent again it is brave again");
    }

    [Test]
    public void Its_time_up_or_left_far_behind_it_comes_back_unafraid()
    {
        UnitId bird = Send(V(5)).Id;
        _rig.Run(20 * 30 + 2);
        Assert.That(_rig.World.Units.TryGet(bird, out _), Is.False);
        Assert.That((Echo.Bird, Echo.ScaredUntil), Is.EqualTo((UnitId.None, 0L)));
        Set(_rig.Me.Abilities[OffYouGo], "ReadyAtTick", 0L);
        bird = Send(V(5)).Id;
        _rig.Me.Position = V(-11.5f);
        _rig.Run(2);
        Assert.That(_rig.World.Units.TryGet(bird, out _), Is.False);
        Assert.That((Echo.Bird, Echo.ScaredUntil), Is.EqualTo((UnitId.None, 0L)));
    }

    [Test]
    public void Its_cages_open_too()
    {
        Unit foe = _rig.Foe(6);
        Send(V(6, 5));
        _rig.Cast(EveryCageOpen, V(6));
        _rig.Run(45);
        float hers = 5000f - foe.Health;
        _rig.Run(50);
        Assert.That(5000f - foe.Health, Is.EqualTo(hers * (1f + Echo.Rule.Share)).Within(1f));
    }

    [Test]
    public void The_dead_have_no_echo()
    {
        Unit foe = _rig.Foe(2);
        _rig.Cast(Rattle, V(0));
        _rig.Run(10);
        float health = foe.Health;
        _rig.World.Combat.Deal(foe, _rig.Me, DamageType.True, 99999f);
        _rig.Run(40);
        Assert.That(foe.Health, Is.EqualTo(health));
        Assert.That(Echo.At(Rattle).At, Is.Zero);
    }

    [Test]
    public void It_does_not_sit_by_her_grave()
    {
        Unit bird = Send(V(3));
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 99999f);
        _rig.Run(2);
        Assert.That((_rig.World.Units.TryGet(bird.Id, out _), Echo.Bird, Echo.ScaredUntil), Is.EqualTo((false, UnitId.None, 0L)));
    }

    [Test]
    public void On_her_shoulder_it_does_not_talk_over_what_she_is_at()
    {
        _rig.Cast(Rattle, V(0));
        while (Echo.At(Rattle).At == 0) _rig.Run(1);
        while (_rig.World.Tick < Echo.At(Rattle).At - 4) _rig.Run(1);
        _rig.Cast(EveryCageOpen, V(6));
        while (Echo.At(Rattle).At != 0) _rig.Run(1);
        Assert.That(_rig.Me.Casting.IsActive, Is.True, "or this proves nothing");
        LoggedCast last = _rig.World.Casts[_rig.World.Casts.Count - 1];
        Assert.That((last.Ability.Id, last.WentOff, last.Dropped), Is.EqualTo(("mags.every_cage_open", false, false)));
    }

    [Test]
    public void It_is_told_like_a_cast_of_its_own()
    {
        Unit bird = Send(V(6));
        _rig.Cast(Rattle, V(0));
        _rig.Run(Delay + 10);
        LoggedCast last = _rig.World.Casts[_rig.World.Casts.Count - 1];
        Assert.That((last.Caster, last.Ability.Id, last.At, last.WentOff), Is.EqualTo((bird.Id, "mags.rattle", V(6), true)));
    }
}

/// <summary>Capel, the Scapegoat: takes upon himself what lies on others, and butts it into an enemy.</summary>
public class CapelTests
{
    private const int Butt = 0, LayItOnMe = 1, ThornPatch = 2, Wilderness = 3;
    private ClaimantRig _rig = null!;
    private Unit _friend = null!, _foe = null!;
    private BurdenState Burden => _rig.Me.Burden;

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.capel");
        _friend = _rig.Friend(-3);
        _foe = _rig.Foe(3);
    }

    private void Lay(Unit on, StatusKind kind, int ticks, float magnitude = 0f, Unit? by = null) =>
        on.ApplyStatus(kind, _rig.World.NewModifierSource(), (by ?? _foe).Id, _rig.World.Tick, ticks, magnitude, DamageType.True, 15);

    private long Left(Unit u, StatusKind kind) => Enumerable.Range(0, u.Statuses.Count).Select(i => u.Statuses.At(i)).Where(s => s.Kind == kind)
        .Select(s => s.ExpiresAt - _rig.World.Tick).DefaultIfEmpty(0).Max();

    private void TakeIt()
    {
        _rig.World.Commands.Enqueue(Command.Cast(_rig.Me.Id, LayItOnMe, _friend.Position, _friend.Id));
        _rig.Run(1);
    }

    [Test]
    public void What_lies_on_a_friend_lies_on_him_for_half_the_time()
    {
        Lay(_friend, StatusKind.Root, 60);
        Lay(_friend, StatusKind.Slow, 80, 0.4f);
        TakeIt();
        Assert.That((_rig.Has(_friend, StatusKind.Root), _rig.Has(_friend, StatusKind.Slow)), Is.EqualTo((false, false)));
        Assert.That(Left(_rig.Me, StatusKind.Root), Is.EqualTo(30).Within(1));
        Assert.That(Left(_rig.Me, StatusKind.Slow), Is.EqualTo(40).Within(1));
        Assert.That(_rig.Me.Statuses.StrongestSlow(_rig.World.Tick), Is.EqualTo(0.4f));
        Assert.That(Burden.Count, Is.EqualTo(2));
    }

    [Test]
    public void A_stun_he_cannot_take_nor_what_a_friend_did()
    {
        Lay(_friend, StatusKind.Stun, 60);
        Lay(_friend, StatusKind.KnockUp, 60);
        Lay(_friend, StatusKind.Slow, 60, 0.2f, by: _friend);
        TakeIt();
        Assert.That(Burden.Count, Is.Zero);
        Assert.That(new[] { StatusKind.Stun, StatusKind.KnockUp, StatusKind.Slow }.All(k => _rig.Has(_friend, k)), Is.True);
        Assert.That(_rig.Me.Statuses.Count, Is.Zero);
    }

    [Test]
    public void Whom_he_butts_gets_all_of_it_in_full_and_he_is_rid_of_it()
    {
        Lay(_friend, StatusKind.Silence, 60);
        Lay(_friend, StatusKind.Slow, 80, 0.4f);
        TakeIt();
        Assert.That(_rig.Has(_rig.Me, StatusKind.Silence), Is.True);
        _rig.Run(32); // he has his voice back
        Lay(_rig.Me, StatusKind.Slow, 90, 0.1f);
        _rig.Cast(Butt, V(3));
        for (int i = 0; i < 20 && !_rig.Has(_foe, StatusKind.Silence); i++) _rig.Run(1);
        Assert.That(Left(_foe, StatusKind.Silence), Is.EqualTo(60).Within(2));
        Assert.That(Left(_foe, StatusKind.Slow), Is.EqualTo(80).Within(2));
        Assert.That(_foe.Statuses.StrongestSlow(_rig.World.Tick), Is.EqualTo(0.4f));
        Assert.That(_foe.Statuses.At(0).Caster, Is.EqualTo(_rig.Me.Id));
        Assert.That(Burden.Count, Is.Zero);
        Assert.That(_rig.Me.Statuses.StrongestSlow(_rig.World.Tick), Is.EqualTo(0.1f), "what was his own stays");
    }

    [Test]
    public void What_was_nearly_over_still_lasts_an_enemy_a_second()
    {
        Lay(_friend, StatusKind.Slow, 6, 0.4f);
        TakeIt();
        Assert.That(Burden.At(0).Ticks, Is.EqualTo(30));
    }

    [Test]
    public void A_fire_burns_on_with_whoever_has_it()
    {
        Lay(_friend, StatusKind.DamageOverTime, 90, 20f);
        TakeIt();
        float friend = _friend.Health, me = _rig.Me.Health + _rig.Me.Shields.Total;
        _rig.Run(48);
        Assert.That(_friend.Health, Is.EqualTo(friend));
        Assert.That(me - _rig.Me.Health, Is.EqualTo(60f).Within(3f), "three of its six pulses fall into half the time");
        _rig.Cast(Butt, V(3));
        _rig.Run(10);
        float foe = _foe.Health;
        _rig.Run(90);
        Assert.That(foe - _foe.Health, Is.GreaterThan(80f));
    }

    [Test]
    public void With_nobody_there_he_keeps_it_eight_seconds()
    {
        Lay(_friend, StatusKind.Slow, 60, 0.4f);
        TakeIt();
        _rig.Cast(Butt, V(0, 4));
        _rig.Run(20);
        Assert.That(Burden.Count, Is.EqualTo(1));
        while (_rig.World.Tick < Burden.DroppedAt - 1) _rig.Run(1);
        Assert.That(Burden.Count, Is.EqualTo(1));
        _rig.Run(1);
        Assert.That(Burden.Count, Is.Zero);
    }

    [Test]
    public void No_stone_takes_it_off_him()
    {
        Lay(_friend, StatusKind.Slow, 60, 0.4f);
        TakeIt();
        _foe.Role = UnitRole.Structure;
        _rig.Cast(Butt, V(3));
        _rig.Run(20);
        Assert.That((Burden.Count, _rig.Has(_foe, StatusKind.Slow)), Is.EqualTo((1, false)));
    }

    [Test]
    public void He_bears_six_things_at_most()
    {
        for (int i = 0; i < 8; i++) Lay(_friend, StatusKind.Slow, 60 + i, 0.3f);
        TakeIt();
        Assert.That(Burden.Count, Is.EqualTo(BurdenState.Room));
        Assert.That(_friend.Statuses.Count, Is.EqualTo(2));
    }

    [Test]
    public void Into_the_wilderness_he_takes_it_off_everybody()
    {
        Unit second = _rig.Friend(0, 5), far = _rig.Friend(0, 9);
        foreach (Unit u in new[] { _friend, second, far }) Lay(u, StatusKind.Slow, 90, 0.3f);
        Lay(_foe, StatusKind.Slow, 90, 0.3f, by: _friend);
        Lay(_rig.Me, StatusKind.Slow, 90, 0.3f); // his own he has already
        _rig.Cast(Wilderness, V(0));
        _rig.Run(10);
        Assert.That(new[] { _friend, second, far, _foe }.Select(u => _rig.Has(u, StatusKind.Slow)), Is.EqualTo(new[] { false, false, true, true }));
        Assert.That(Burden.Count, Is.EqualTo(2));
        Assert.That((_friend.Shields.Total > 100f, _rig.Me.Shields.Total > 100f), Is.EqualTo((true, true)));
    }

    [Test]
    public void His_thorns_hold_whoever_goes_through()
    {
        _rig.Cast(ThornPatch, V(3));
        _rig.Run(12);
        Assert.That(_rig.Has(_foe, StatusKind.Slow), Is.True);
        Assert.That(_foe.Health, Is.LessThan(5000f));
    }

    [Test]
    public void Death_takes_it_from_him()
    {
        Lay(_friend, StatusKind.Slow, 60, 0.4f);
        TakeIt();
        _rig.World.Combat.Deal(_foe, _rig.Me, DamageType.True, 99999f);
        _rig.Run(2);
        Assert.That(Burden.Count, Is.Zero);
    }
}

/// <summary>The Duke of Nowhere: three goblins, worth most round one enemy, and for a while one large duke.</summary>
public class DukeTests
{
    private const int AnkleBiters = 0, BetweenYourLegs = 1, LooseButtons = 2, TheWholeDuke = 3;
    private ClaimantRig _rig = null!;
    private Unit _foe = null!;
    private Unit Head => _rig.Me;
    private Unit Belly => _rig.Me.BodyAt(1)!;
    private Unit Boots => _rig.Me.BodyAt(2)!;
    private IEnumerable<Unit> All => new[] { Head, Belly, Boots };

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.duke");
        _foe = _rig.Foe(3, sight: 12);
    }

    private void Stand(Vec2 head, Vec2 belly, Vec2 boots) =>
         (Head.Position, Belly.Position, Boots.Position) = (head, belly, boots);

    [Test]
    public void They_are_three_with_one_health()
    {
        Assert.That(Head.BodyCount, Is.EqualTo(3));
        float before = Head.Health;
        _rig.World.Combat.Deal(_foe, Boots, DamageType.True, 50f);
        Assert.That((Head.Health, Belly.Health, Boots.Health), Is.EqualTo((before - 50f, before - 50f, before - 50f)));
    }

    /// <summary>What the first blow of the head does.</summary>
    private float Blow()
    {
        Unit target = _foe;
        _rig.World.Commands.Enqueue(Command.Stop(Head.Id));
        _rig.Run(1);
        Set(Head.AutoAttack, "CooldownLeft", 0f);
        Head.Order = UnitOrder.AttackUnit(target.Id);
        float before = target.Health;
        for (int i = 0; i < 60 && target.Health >= before; i++)
        {
            Belly.Order = Boots.Order = UnitOrder.None;
            _rig.Run(1);
        }
        return before - target.Health;
    }

    [Test]
    public void A_blow_is_worth_more_for_each_other_on_another_side()
    {
        _rig.Run(VisionSystem.UpdateTicks);
        Stand(V(2), V(-4, 1), V(-4, -1));
        float alone = Blow();
        Assert.That(alone, Is.GreaterThan(0f));
        Stand(V(2), V(4), V(-4, -1));
        Assert.That(Blow(), Is.EqualTo(alone * (1f + Head.Gang.Each)).Within(0.2f));
        Stand(V(2), V(3.5f, 0.95f), V(3.5f, -0.95f));
        Assert.That(Blow(), Is.EqualTo(alone * (1f + 2f * Head.Gang.Each)).Within(0.2f));
        Stand(V(2), V(2.2f, 0.9f), V(3, 4));
        Assert.That(Blow(), Is.EqualTo(alone).Within(0.2f), "one beside him, one out of reach");
    }

    [Test]
    public void Each_bites_round_itself()
    {
        Unit byBelly = _rig.Foe(0, 7), byBoots = _rig.Foe(0, -7), byNobody = _rig.Foe(-6);
        Stand(V(2), V(0, 6), V(0, -6));
        _rig.Cast(AnkleBiters, V(0));
        _rig.Run(8);
        float one = 5000f - _foe.Health;
        Assert.That(one, Is.GreaterThan(0f));
        Assert.That((5000f - byBelly.Health, 5000f - byBoots.Health, 5000f - byNobody.Health), Is.EqualTo((one, one, 0f)));
        Set(Head.Abilities[AnkleBiters], "ReadyAtTick", 0L);
        Stand(V(2), V(4), V(3, 1));
        _rig.Cast(AnkleBiters, V(0));
        _rig.Run(8);
        Assert.That(5000f - _foe.Health, Is.EqualTo(4f * one).Within(0.5f));
    }

    [Test]
    public void Through_between_your_legs_they_come_out_round_you()
    {
        Stand(V(0), V(0, 1), V(0, -1));
        _rig.Cast(BetweenYourLegs, _foe);
        _rig.Run(14);
        Assert.That(Head.Position.X, Is.GreaterThan(_foe.Position.X + 0.6f));
        foreach (Unit body in All)
        {
            Assert.That(body.EdgeDistanceTo(_foe), Is.LessThan(0.6f));
            Assert.That(body.Order.Target, Is.EqualTo(_foe.Id));
        }
        Assert.That(All.Select(b => (int)typeof(Unit).GetMethod("Others", Any)!.Invoke(b, new object[] { _foe })!), Is.EqualTo(new[] { 2, 2, 2 }));
        Assert.That(Belly.Position.Y, Is.GreaterThan(_foe.Position.Y), "each to its own side");
        Assert.That(Boots.Position.Y, Is.LessThan(_foe.Position.Y));
        Assert.That(_rig.Has(_foe, StatusKind.Slow), Is.True);
    }

    [Test]
    public void One_too_far_off_or_rooted_stays()
    {
        Stand(V(0), V(-7.5f), V(0, -1));
        Boots.ApplyStatus(StatusKind.Root, default, _foe.Id, _rig.World.Tick, 90);
        _rig.Cast(BetweenYourLegs, _foe);
        _rig.Run(12);
        Assert.That(Head.EdgeDistanceTo(_foe), Is.LessThan(0.6f));
        Assert.That(Belly.EdgeDistanceTo(_foe), Is.GreaterThan(3f));
        Assert.That(Boots.EdgeDistanceTo(_foe), Is.GreaterThan(1.5f));
    }

    [Test]
    public void Buttons_lie_where_each_of_them_stood()
    {
        Stand(V(2), V(0, 5), V(0, -5));
        _rig.Cast(LooseButtons, V(0));
        _rig.Run(3);
        var centers = new List<Vec2>();
        foreach (var area in _rig.World.Areas) centers.Add(area.Center);
        Assert.That(centers, Has.Exactly(3).Items);
        Assert.That(_rig.Has(_foe, StatusKind.Slow), Is.True);
    }

    [Test]
    public void In_the_enemy_s_fountain_they_burn_as_one()
    {
        var content = global::HollowCrown.Sim.Tests.Setup.MatchFactoryTests.Content();
        var fountain = new HollowCrown.Sim.Economy.FountainSystem(content.Economy, content.Map);
        Vec2 there = content.Map.Spawns.Single(s => s.Team != _rig.Me.Team).Position, off = there + new Vec2(0f, 9f);
        while (_rig.World.Tick % HollowCrown.Sim.Economy.FountainSystem.BurnTicks != 0) _rig.Run(1);
        float Burnt()
        {
            float before = Head.Health;
            fountain.Tick(_rig.World);
            return (before - Head.Health) / Head.MaxHealth;
        }
        Stand(there, there + new Vec2(1f, 0f), there - new Vec2(1f, 0f));
        Assert.That(Burnt(), Is.EqualTo(0.15f).Within(1e-3f), "all three");
        Stand(off, there, there - new Vec2(1f, 0f));
        Assert.That(Burnt(), Is.EqualTo(0.15f).Within(1e-3f), "two of them");
        Stand(off, off, there);
        Assert.That(Burnt(), Is.EqualTo(0.15f).Within(1e-3f), "one");
        Stand(off, there, there);
        _rig.Cast(TheWholeDuke, V(0));
        _rig.Run(14);
        while (_rig.World.Tick % HollowCrown.Sim.Economy.FountainSystem.BurnTicks != 0) _rig.Run(1);
        (Head.Position, Belly.Position, Boots.Position) = (off, there, there);
        Assert.That((Belly.IsAway, Burnt()), Is.EqualTo((true, 0f)), "who is in the coat is nowhere else");
    }

    [Test]
    public void In_the_coat_there_is_one_and_it_strikes_with_all_its_weight()
    {
        _rig.Run(VisionSystem.UpdateTicks);
        Stand(V(2), V(-4, 1), V(-4, -1));
        float alone = Blow();
        float health = Head.Health;
        _rig.Cast(TheWholeDuke, V(0));
        _rig.Run(14);
        Assert.That((Belly.IsAway, Boots.IsAway, Head.IsAway, Head.IsDead), Is.EqualTo((true, true, false, false)));
        Assert.That((_rig.Seen(Belly), _rig.Seen(Head)), Is.EqualTo((false, true)));
        Assert.That(Head.Health, Is.EqualTo(health).Within(2f));
        Assert.That(Blow(), Is.GreaterThan(alone * 3f));
        Belly.Position = V(4); // wherever it was last
        Assert.That(typeof(Unit).GetMethod("Others", Any)!.Invoke(Head, new object[] { _foe }), Is.Zero);
        float before = _foe.Health;
        Head.Order = UnitOrder.None;
        Belly.Position = Boots.Position = Head.Position;
        _rig.Cast(AnkleBiters, V(0));
        _rig.Run(8);
        Assert.That(before - _foe.Health, Is.InRange(1f, 28f + 44f + 0.6f * Head.Stats.Get(StatId.AttackDamage)), "one bites, not three");
        while (_rig.World.Tick < Head.CoatUntil) _rig.Run(1);
        _rig.Run(1);
        Assert.That(Head.CoatUntil, Is.Zero);
        foreach (Unit body in All)
        {
            Assert.That((body.IsAway, body.IsDead, body.DeathProcessed), Is.EqualTo((false, false, false)));
            Assert.That(Vec2.Distance(body.Position, Head.Position), Is.LessThan(1.5f));
        }
        Assert.That(Blow(), Is.LessThan(alone * 1.4f));
    }

    [Test]
    public void Nothing_reaches_those_in_the_coat()
    {
        _rig.Cast(TheWholeDuke, V(0));
        _rig.Run(14);
        Assert.That(EffectTargets.Matches(TeamId.Team2, Belly, Affects.Enemies), Is.False);
        Assert.That(EffectTargets.Matches(TeamId.Team2, Head, Affects.Enemies), Is.True);
    }

    [Test]
    public void Killed_in_the_coat_he_rises_as_three()
    {
        _rig.Cast(TheWholeDuke, V(0));
        _rig.Run(14);
        _rig.World.Combat.Deal(_foe, Head, DamageType.True, 99999f);
        _rig.Run(2);
        Assert.That(All.Select(b => (b.IsDead, b.IsAway)), Is.All.EqualTo((true, false)));
        Assert.That(Head.CoatUntil, Is.Zero);
        for (int i = 0; i < 3000 && Head.IsDead; i++) _rig.Run(1);
        Assert.That(All.Select(b => (b.IsDead, b.IsAway)), Is.All.EqualTo((false, false)));
        Assert.That(All.Max(b => Vec2.Distance(b.Position, Head.Position)), Is.LessThan(2f));
    }
}
