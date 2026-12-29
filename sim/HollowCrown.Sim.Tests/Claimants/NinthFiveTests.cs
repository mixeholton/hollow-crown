using System;
using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Ingram, the Night Watchman: the longer he holds his ground, the harder he is to hurt.</summary>
public class IngramTests
{
    private const int StandFast = 2, NobodyPasses = 3, Watch = 24;
    private ClaimantRig _rig = null!;
    private PostState Post => _rig.Me.Post;

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.ingram");
        _rig.Run(1); // from where he is, not from nowhere
    }

    private float Hurt(Unit by, DamageType type = DamageType.True)
    {
        float before = _rig.Me.Health;
        _rig.World.Combat.Deal(by, _rig.Me, type, 100f);
        return before - _rig.Me.Health;
    }

    [Test]
    public void Every_watch_he_keeps_takes_a_twenty_fifth_off_what_enemies_do_to_him_and_five_are_all()
    {
        Unit foe = _rig.Foe(5);
        Assert.That((Post.Watches, Hurt(foe)), Is.EqualTo((0, 100f)));
        _rig.Run(Watch - 1);
        Assert.That(Post.Watches, Is.Zero);
        _rig.Run(1);
        Assert.That(Post.Watches, Is.EqualTo(1));
        Assert.That(Hurt(foe), Is.EqualTo(96f).Within(0.01f));
        _rig.Run(4 * Watch);
        Assert.That(Post.Watches, Is.EqualTo(5));
        _rig.Run(3 * Watch);
        Assert.That(Post.Watches, Is.EqualTo(5));
        Assert.That(Hurt(foe), Is.EqualTo(80f).Within(0.01f));
        float before = _rig.Me.Health;
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 100f);
        Assert.That(before - _rig.Me.Health, Is.EqualTo(100f).Within(0.01f), "only what enemies do");
    }

    [Test]
    public void Within_two_metres_he_is_still_at_his_post_and_further_off_he_begins_anew()
    {
        _rig.Run(3 * Watch);
        Vec2 place = Post.Place;
        _rig.Order(Command.Move(_rig.Me.Id, V(1.8f)));
        _rig.Run(25);
        Assert.That(_rig.Me.Position.X, Is.EqualTo(V(1.8f).X).Within(0.05f));
        Assert.That((Post.Watches, Post.Place), Is.EqualTo((4, place)));
        _rig.Order(Command.Move(_rig.Me.Id, V(2.6f)));
        _rig.Run(Watch / 2);
        Assert.That(Post.Watches, Is.Zero);
        Assert.That(Post.Place.X, Is.GreaterThan(place.X + 2f));
    }

    [Test]
    public void Thrown_off_it_he_has_lost_it_and_death_ends_it_too()
    {
        _rig.Run(3 * Watch);
        Assert.That(Post.Watches, Is.EqualTo(3));
        _rig.Me.Displacement.Start(DisplacementKind.Knockback, new Vec2(1f, 0f), 15f, 3f);
        _rig.Run(6);
        Assert.That(Post.Watches, Is.Zero);
        _rig.Run(2 * Watch + 1);
        Assert.That(Post.Watches, Is.GreaterThan(0));
        _rig.World.Combat.Deal(_rig.Foe(5), _rig.Me, DamageType.True, 99999f);
        _rig.Run(1);
        Assert.That((_rig.Me.IsDead, Post.Watches), Is.EqualTo((true, 0)));
    }

    [TestCase(StandFast)]
    [TestCase(NobodyPasses)]
    public void Standing_fast_he_has_kept_every_watch_at_once_where_he_is(int slot)
    {
        _rig.Order(Command.Move(_rig.Me.Id, V(1.2f)));
        _rig.Run(20);
        Assert.That(Post.Watches, Is.Zero);
        _rig.Cast(slot, _rig.Me.Position);
        _rig.Run(12);
        Assert.That((Post.Watches, Post.Place), Is.EqualTo((5, _rig.Me.Position)));
    }

    [Test]
    public void The_man_catcher_brings_the_first_it_meets_to_him()
    {
        Unit near = _rig.Foe(5), far = _rig.Foe(6.8f);
        _rig.Cast(1, V(7));
        _rig.Run(45);
        Assert.That(near.Position.X, Is.EqualTo(V(2).X).Within(0.05f));
        Assert.That((near.Health < 5000, far.Health, far.Position), Is.EqualTo((true, 5000f, V(6.8f))));
    }

    [Test]
    public void Nobody_passes_holds_whoever_is_near()
    {
        Unit near = _rig.Foe(3), far = _rig.Foe(6);
        _rig.Cast(NobodyPasses, _rig.Me.Position);
        _rig.Run(12);
        Assert.That((_rig.Has(near, StatusKind.Root), _rig.Has(far, StatusKind.Root)), Is.EqualTo((true, false)));
    }
}

/// <summary>Tibb, the Letter Carrier: a blow on somebody else than the last brings his abilities nearer.</summary>
public class TibbTests
{
    private const int Satchel = 0, Letter = 1, Hedge = 2, LastPost = 3, Sooner = 24;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.tibb");
        for (int s = 0; s <= LastPost; s++) Ready(s, 9000);
    }

    private void Ready(int slot, long at) => typeof(AbilitySlot).GetProperty("ReadyAtTick", ClaimantRig.Any)!.SetValue(_rig.Me.Abilities[slot], at);
    private long[] Waits => Enumerable.Range(0, 4).Select(s => _rig.Me.Abilities[s].ReadyAtTick).ToArray();

    /// <summary>He strikes this one once, however long that takes, and no more.</summary>
    private void Blow(Unit at)
    {
        float before = at.Health;
        _rig.Strike(at);
        for (int i = 0; i < 90 && at.Health == before; i++) _rig.Run(1);
        Assert.That(at.Health, Is.LessThan(before));
        _rig.Order(Command.Stop(_rig.Me.Id));
        _rig.Run(1);
    }

    [Test]
    public void Going_from_one_to_the_next_brings_his_basic_abilities_nearer_and_his_great_one_not()
    {
        Unit one = _rig.Foe(1.5f), other = _rig.Foe(0f, 1.5f);
        Blow(one);
        Assert.That(Waits, Is.EqualTo(new long[] { 9000 - Sooner, 9000 - Sooner, 9000 - Sooner, 9000 }));
        Blow(one);
        Assert.That(Waits[0], Is.EqualTo(9000 - Sooner), "he has just been there");
        Blow(other);
        Blow(one);
        Assert.That(Waits[0], Is.EqualTo(9000 - 3 * Sooner));
    }

    [Test]
    public void After_four_seconds_nobody_is_the_last_any_more()
    {
        Unit one = _rig.Foe(1.5f);
        Blow(one);
        _rig.Run((int)RoundState.ForgetsTicks);
        Blow(one);
        Assert.That(Waits[0], Is.EqualTo(9000 - 2 * Sooner));
    }

    [Test]
    public void He_knows_whom_he_has_been_to_until_the_very_tick_it_is_forgotten()
    {
        var round = new RoundState();
        UnitId one = new UnitId(3, 1);
        bool Visit(long tick) => (bool)typeof(RoundState).GetMethod("Visit", ClaimantRig.Any)!.Invoke(round, new object[] { one, tick })!;
        Assert.That(new[] { Visit(10), Visit(10 + RoundState.ForgetsTicks - 1), Visit(9 + 2 * RoundState.ForgetsTicks) }, Is.EqualTo(new[] { true, false, true }));
    }

    [Test]
    public void The_last_post_makes_every_blow_a_delivery_while_it_lasts()
    {
        Unit one = _rig.Foe(4f, 0.8f);
        Ready(LastPost, 0);
        _rig.Cast(LastPost, V(6));
        _rig.Run(30);
        Assert.That(one.Health, Is.LessThan(5000f));
        Assert.That(_rig.Me.Position.X, Is.EqualTo(V(6.5f).X).Within(0.05f), "he runs all of it");
        long until = _rig.Me.Round.ExpressUntil;
        Blow(one);
        Blow(one);
        Assert.That(_rig.World.Tick, Is.LessThan(until));
        Assert.That(Waits[0], Is.EqualTo(9000 - 2 * Sooner));
        _rig.Run((int)(until - _rig.World.Tick));
        Blow(one); // within four seconds of the last or not, this one begins the round again
        long now = Waits[0];
        Blow(one);
        Assert.That(Waits[0], Is.EqualTo(now), "it is over");
    }

    [Test]
    public void A_bulwark_and_a_friend_get_no_letters()
    {
        Unit wall = _rig.Foe(1.5f);
        wall.Role = UnitRole.Structure;
        Blow(wall);
        Assert.That(Waits[Letter], Is.EqualTo(9000));
        Assert.That(_rig.Me.Round.Last, Is.EqualTo(UnitId.None));
    }

    [Test]
    public void His_short_cut_and_satchel_do_what_they_say()
    {
        Ready(Satchel, 0);
        Ready(Hedge, 0);
        Unit near = _rig.Foe(2f), far = _rig.Foe(4f);
        _rig.Cast(Satchel, _rig.Me.Position);
        _rig.Run(8);
        Assert.That((near.Health < 5000f, far.Health), Is.EqualTo((true, 5000f)));
        _rig.Cast(Hedge, V(0, 3));
        _rig.Run(12);
        Assert.That(_rig.Me.Position.Y, Is.EqualTo(V(0, 3).Y).Within(0.05f));
    }
}

/// <summary>Gerta, the Founder: two metals make a third.</summary>
public class GertaTests
{
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.gerta");

    [TestCase(0, 0, "gerta.copper")]
    [TestCase(1, 1, "gerta.tin")]
    [TestCase(2, 2, "gerta.lead")]
    [TestCase(1, 0, "gerta.bronze")]
    [TestCase(0, 2, "gerta.pot_metal")]
    [TestCase(2, 1, "gerta.pewter")]
    public void Two_keys_pour_what_they_should(int first, int second, string ability) =>
        Assert.That(_rig.Me.Abilities[AbilitySlots.PairOf(first, second)].Definition!.Id, Is.EqualTo(ability));

    [Test]
    public void Bronze_stuns_all_on_its_line()
    {
        Unit near = _rig.Foe(2), far = _rig.Foe(6), beside = _rig.Foe(3, 2.5f);
        _rig.Cast(AbilitySlots.PairOf(0, 1), V(6));
        _rig.Run(14);
        Assert.That(new[] { near, far, beside }.Select(u => _rig.Has(u, StatusKind.Stun)), Is.EqualTo(new[] { true, true, false }));
    }

    [Test]
    public void Pot_metal_flies_apart_so_the_near_get_more_of_it()
    {
        Unit near = _rig.Foe(1.3f), far = _rig.Foe(0f, 5.8f);
        _rig.Cast(AbilitySlots.PairOf(0, 2), V(5));
        _rig.Run(40);
        typeof(AbilitySlot).GetProperty("ReadyAtTick", ClaimantRig.Any)!.SetValue(_rig.Me.Abilities[AbilitySlots.PairOf(0, 2)], 0L);
        _rig.Cast(AbilitySlots.PairOf(0, 2), V(0, 5));
        _rig.Run(40);
        Assert.That(far.Health, Is.LessThan(5000f));
        Assert.That(5000f - near.Health, Is.GreaterThan(2f * (5000f - far.Health)));
    }

    [Test]
    public void The_broken_mould_throws_them_up_and_goes_on_burning()
    {
        Unit foe = _rig.Foe(5);
        _rig.Cast(3, V(5));
        _rig.Run(11 + 18);
        Assert.That(foe.Health, Is.EqualTo(5000f));
        _rig.Run(8);
        Assert.That(_rig.Has(foe, StatusKind.KnockUp), Is.True);
        float after = foe.Health;
        _rig.Run(60);
        Assert.That(foe.Health, Is.LessThan(after));
    }
}

/// <summary>Alard, the Fisherman: at the flood he reaches further, at the ebb he is quicker.</summary>
public class AlardTests
{
    private const int Turn = 1, SpringTide = 3, Lasts = 180;
    private ClaimantRig _rig = null!;
    private TideState Tide => _rig.Me.Tide;
    private float Range => _rig.Me.Stats.Get(StatId.AttackRange);
    private float Speed => _rig.Me.Stats.Get(StatId.AttackSpeed);
    private float _range, _speed;

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.alard");
        (_range, _speed) = (Range, Speed);
        _rig.Run(1);
    }

    [Test]
    public void It_begins_with_the_flood_and_turns_every_six_seconds()
    {
        for (int turn = 0; turn < 4; turn++)
        {
            bool flood = turn % 2 == 0;
            Assert.That(Tide.IsFlood, Is.EqualTo(flood));
            Assert.That(Range, Is.EqualTo(_range + (flood ? 1.25f : 0f)).Within(1e-4f));
            // 0.2 and 0.01 a level, at level 6, on the base he has at that level.
            Assert.That(Speed, flood ? Is.EqualTo(_speed).Within(1e-4f) : Is.GreaterThan(_speed * 1.15f));
            _rig.Run(Lasts - 1);
            Assert.That(Tide.IsFlood, Is.EqualTo(flood));
            _rig.Run(1);
        }
    }

    [Test]
    public void At_the_ebb_he_is_quicker_by_a_quarter_at_level_six()
    {
        _rig.Run(Lasts);
        Assert.That(Tide.Rule.SpeedAt(6), Is.EqualTo(0.25f).Within(1e-5f));
        _rig.Me.Stats.AddModifier(new StatModifier(StatId.AttackSpeed, ModifierKind.PercentAdd, -0.25f, new ModifierSource(77777)));
        Assert.That(Speed, Is.EqualTo(_speed).Within(1e-4f));
    }

    [Test]
    public void He_can_turn_it_and_it_lasts_from_then()
    {
        _rig.Run(60);
        _rig.Cast(Turn, _rig.Me.Position);
        _rig.Run(1);
        Assert.That(Tide.IsFlood, Is.False);
        Assert.That(Range, Is.EqualTo(_range).Within(1e-4f));
        _rig.Run(Lasts - 2);
        Assert.That(Tide.IsFlood, Is.False);
        _rig.Run(3);
        Assert.That(Tide.IsFlood, Is.True);
        Assert.That(Range, Is.EqualTo(_range + 1.25f).Within(1e-4f), "once, not twice");
    }

    [Test]
    public void It_does_not_wait_for_him_while_he_is_dead()
    {
        _rig.World.Combat.Deal(_rig.Foe(5), _rig.Me, DamageType.True, 99999f);
        _rig.Run(Lasts + 5);
        Assert.That((_rig.Me.IsDead, Tide.IsFlood), Is.EqualTo((true, false)));
        Assert.That(Range, Is.EqualTo(_range).Within(1e-4f));
    }

    [Test]
    public void The_net_holds_whom_it_falls_on_and_not_before()
    {
        Unit foe = _rig.Foe(5);
        _rig.Cast(0, V(5));
        _rig.Run(6 + 12);
        Assert.That(_rig.Has(foe, StatusKind.Root), Is.False);
        _rig.Run(6);
        Assert.That(_rig.Has(foe, StatusKind.Root), Is.True);
    }

    [Test]
    public void The_spring_tide_is_a_wide_wave_and_both_tides_at_once()
    {
        Unit middle = _rig.Foe(6), beside = _rig.Foe(6, 1.8f), clear = _rig.Foe(6, 3.5f);
        _rig.Cast(SpringTide, V(9));
        _rig.Run(45);
        Assert.That(new[] { middle, beside, clear }.Select(u => u.Health < 5000f), Is.EqualTo(new[] { true, true, false }));
        Assert.That(Range, Is.EqualTo(_range + 2.25f).Within(1e-4f));
        Assert.That(Speed, Is.GreaterThan(_speed * 1.1f));
    }
}

/// <summary>Barnaby, the Ferryman: he takes a friend along.</summary>
public class BarnabyTests
{
    private const int Over = 1, All = 3;
    private ClaimantRig _rig = null!;

    [SetUp]
    public void SetUp() => _rig = new ClaimantRig("claimant.barnaby");

    private Unit Mate(float east, float north = 0f)
    {
        Unit u = _rig.Friend(east, north);
        u.Role = UnitRole.Claimant;
        return u;
    }

    [Test]
    public void The_nearest_friend_comes_along_as_far_and_both_are_shielded()
    {
        Unit second = Mate(-2f), first = Mate(0f, 1.5f), levy = _rig.Friend(1.1f), foe = _rig.Foe(-1f, -1f);
        foe.Role = UnitRole.Claimant;
        first.Facing = new Vec2(-1f, 0f);
        _rig.Cast(Over, V(0, 5));
        _rig.Run(20);
        Assert.That(_rig.Me.Position.Y, Is.EqualTo(V(0, 5).Y).Within(0.05f));
        Assert.That(first.Position.Y, Is.EqualTo(V(0, 6.5f).Y).Within(0.05f));
        Assert.That((second.Position, foe.Position), Is.EqualTo((V(-2f), V(-1f, -1f))), "an enemy is nearer, and stays");
        Assert.That(first.Facing.Y, Is.EqualTo(1f).Within(1e-4f), "looking where they go");
        Assert.That(levy.Position.Y, Is.LessThan(V(0, 2f).Y));
        Assert.That((_rig.Me.Shields.Total > 0f, first.Shields.Total > 0f, second.Shields.Total), Is.EqualTo((true, true, 0f)));
    }

    [Test]
    public void Alone_he_goes_alone()
    {
        Unit far = Mate(-3.5f);
        _rig.Cast(Over, V(5));
        _rig.Run(20);
        Assert.That(_rig.Me.Position.X, Is.EqualTo(V(5).X).Within(0.05f));
        Assert.That(far.Position, Is.EqualTo(V(-3.5f)));
    }

    [Test]
    public void Who_cannot_move_or_is_casting_stays()
    {
        Unit held = Mate(1.2f, 1f), busy = Mate(-1.2f, 1f);
        held.Statuses.Add(StatusKind.Root, default, _rig.Me.Id, _rig.World.Tick, 90, 0f);
        typeof(CastState).GetMethod("Start", ClaimantRig.Any)!.Invoke(busy.Casting, new object[] { 0, busy.Position, V(0), UnitId.None, 90L });
        (Vec2 a, Vec2 b) = (held.Position, busy.Position);
        _rig.Cast(Over, V(0, -5));
        _rig.Run(3);
        Assert.That((held.Displacement.IsActive, busy.Displacement.IsActive, _rig.Me.Displacement.IsActive), Is.EqualTo((false, false, true)));
        Assert.That((held.Position, busy.Position), Is.EqualTo((a, b)));
    }

    [Test]
    public void Who_is_on_his_way_already_goes_it_and_the_next_comes_along()
    {
        Unit away = Mate(0f, 1.2f), next = Mate(-2f);
        away.Displacement.Start(DisplacementKind.Dash, new Vec2(1f, 0f), 4f, 1f);
        _rig.Cast(Over, V(0, -5));
        _rig.Run(20);
        Assert.That(away.Position.X, Is.EqualTo(V(1f).X).Within(0.05f));
        Assert.That(away.Position.Y, Is.EqualTo(V(0, 1.2f).Y).Within(0.05f));
        Assert.That(next.Position.Y, Is.EqualTo(V(0, -5f).Y).Within(0.05f));
    }

    [Test]
    public void Aimed_at_his_own_feet_he_goes_the_way_he_looks()
    {
        _rig.Cast(Over, _rig.Me.Position);
        _rig.Run(20);
        Assert.That(Vec2.Distance(_rig.Me.Position, V(0)), Is.EqualTo(5f).Within(0.05f));
    }

    [Test]
    public void Held_while_he_calls_them_aboard_nobody_leaves()
    {
        Unit mate = Mate(1.5f, 1f);
        _rig.Cast(All, V(0, 8));
        _rig.Run(4);
        _rig.Me.Statuses.Add(StatusKind.Root, default, _rig.Me.Id, _rig.World.Tick, 60, 0f);
        _rig.Run(20);
        Assert.That((_rig.Me.Position, mate.Position), Is.EqualTo((V(0), V(1.5f, 1f))));
    }

    [Test]
    public void Rooted_he_does_not_cast_off()
    {
        _rig.Me.Statuses.Add(StatusKind.Root, default, _rig.Me.Id, _rig.World.Tick, 90, 0f);
        _rig.Cast(Over, V(5));
        _rig.Run(10);
        Assert.That(_rig.Me.Position, Is.EqualTo(V(0)));
        Assert.That(_rig.Me.Abilities[Over].ReadyAtTick, Is.Zero);
    }

    [Test]
    public void Everyone_aboard_takes_all_who_are_near_and_strikes_what_is_in_the_way()
    {
        Unit[] mates = { Mate(1.5f, 1f), Mate(-1.5f, 1f), Mate(-3f, -2f), Mate(3f, -2f) };
        Unit foe = _rig.Foe(0f, 7f);
        float[] from = mates.Select(m => m.Position.Y).ToArray();
        _rig.Cast(All, V(0, 8));
        _rig.Run(45);
        for (int i = 0; i < mates.Length; i++) Assert.That(mates[i].Position.Y, Is.GreaterThan(from[i] + 6f), i.ToString());
        Assert.That((foe.Health < 5000f, mates.All(m => m.Shields.Total > 0f)), Is.EqualTo((true, true)));
    }
}
