using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Sidony, the Court Painter: her likenesses, and that the other side is told nothing by which to know them.</summary>
public class SidonyTests
{
    private const int Likeness = 0, Spatter = 1, OtherOne = 2, Gallery = 3;
    private static readonly WireContent Wire = new WireContent(MatchFactoryTests.Content());
    private ClaimantRig _rig = null!;
    private Unit _one = null!, _two = null!;

    [SetUp]
    public void SetUp() => (_rig, _one, _two) = New();

    private static (ClaimantRig, Unit, Unit) New()
    {
        var rig = new ClaimantRig("claimant.sidony");
        rig.Run(1);
        return (rig, rig.Me.BodyAt(1)!, rig.Me.BodyAt(2)!);
    }

    private static byte[] Told(ClaimantRig rig, TeamId team)
    {
        var writer = new BitWriter(new byte[1 << 16]);
        Assert.That(Taken(rig, team).Write(writer), Is.True);
        return writer.Buffer.Take(writer.ByteCount).ToArray();
    }

    private static Snapshot Taken(ClaimantRig rig, TeamId team)
    {
        var snapshot = new Snapshot();
        snapshot.Capture(rig.World, team, Wire);
        return snapshot;
    }

    private static List<UnitView> Views(ClaimantRig rig, TeamId team)
    {
        Snapshot s = Taken(rig, team);
        return Enumerable.Range(0, s.Count).Select(i => s[i]).ToList();
    }

    [Test]
    public void Until_she_calls_one_nobody_is_told_of_any()
    {
        _rig.Foe(5, sight: 20);
        _rig.Run(10);
        Assert.That((_one.IsAway, _two.IsAway, _one.IsDead, _rig.Me.IsDead), Is.EqualTo((true, true, true, false)));
        Assert.That((Views(_rig, TeamId.Team1).Count, Views(_rig, TeamId.Team2).Count), Is.EqualTo((2, 2)), "she and the foe");
    }

    /// <summary>What she holds that steals or festers is hers: a likeness lives by nothing it takes, and to strike one is to strike nobody.</summary>
    [Test]
    public void A_likeness_steals_nothing_and_neither_festers_nor_is_festered_back()
    {
        const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
        Unit foe = _rig.Foe(3, sight: 20);
        foe.Role = UnitRole.Claimant;
        void Hold(Unit who, int slot, string id) => typeof(global::HollowCrown.Sim.Items.Inventory).GetMethod("Put", any)!.Invoke(who.Regalia, new object[] { slot, MatchFactoryTests.Content().Regalia.Get("regalia." + id), _rig.World.NewModifierSource(), _rig.World.Tick });
        _rig.Cast(Likeness, V(0));
        _rig.Run(2);
        foreach (Unit body in new[] { _rig.Me, _one })
        {
            body.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.AttackSteal, 50f);
            body.Stats.SetBase(global::HollowCrown.Sim.Stats.StatId.HealthRegen, 0f);
        }
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 200f);
        _rig.World.Combat.Deal(null, _one, DamageType.True, 100f);
        (float hers, float its) = (_rig.Me.Health, _one.Health);
        _rig.World.Combat.Deal(_one, foe, DamageType.True, 40f);
        Assert.That((_rig.Me.Health, _one.Health), Is.EqualTo((hers, its)));
        _rig.World.Combat.Deal(_rig.Me, foe, DamageType.True, 40f);
        Assert.That(_rig.Me.Health, Is.EqualTo(hers + 20f).Within(0.01f));
        Hold(foe, 0, "briar_mail");
        Hold(foe, 1, "rusty_nail");
        _rig.World.Combat.Deal(_one, foe, DamageType.True, 1f);
        Assert.That(_rig.Me.Fester.IsActive, Is.False, "thorns touch only her");
        _rig.World.Combat.Deal(foe, _one, DamageType.True, 1f);
        Assert.That(_rig.Me.Fester.IsActive, Is.False, "it was not she");
        _rig.World.Combat.Deal(_rig.Me, foe, DamageType.True, 1f);
        Assert.That(_rig.Me.Fester.IsActive, Is.True);
    }

    [Test]
    public void One_steps_out_as_whole_as_she_is_and_is_gone_when_its_time_is_up()
    {
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 200f);
        _rig.Cast(Likeness, V(0));
        _rig.Run(2);
        Assert.That((_one.IsAway, _two.IsAway), Is.EqualTo((false, true)));
        Assert.That(_one.Health, Is.EqualTo(_rig.Me.Health).Within(1f));
        Assert.That(Vec2.Distance(_one.Position, _rig.Me.Position), Is.EqualTo(2f * Likenesses.Ring).Within(0.05f));
        _rig.Run(7 * 30 + 5);
        Assert.That(_one.IsAway, Is.True);
        Assert.That(_rig.Me.IsDead, Is.False);
    }

    /// <summary>The whole of it: in two matches alike but for the exchange, the other side's games are sent the same, byte for byte.</summary>
    [TestCase(0f)]
    [TestCase(150f)]
    public void The_other_side_is_sent_the_same_whether_she_trades_or_not(float hurt)
    {
        (ClaimantRig other, Unit one, _) = New();
        foreach (ClaimantRig rig in new[] { _rig, other })
        {
            rig.Foe(5, 6, sight: 25);
            rig.Run(6);
            rig.Cast(Likeness, V(0));
            rig.Run(3);
            if (hurt > 0f) rig.World.Combat.Deal(null, rig.Me, DamageType.True, hurt);
            rig.Order(Command.Move(rig.Me.Id, V(12, 3)));
            rig.Run(20);
        }
        Vec2 before = _rig.Me.Position;
        Vec2 there = _one.Position;
        _rig.Cast(OtherOne, V(12));
        for (int t = 0; t < 60; t++)
        {
            _rig.Run(1);
            other.Run(1);
            Assert.That(Told(_rig, TeamId.Team2), Is.EqualTo(Told(other, TeamId.Team2)), $"tick {t}");
            if (t == 0) Assert.That((Vec2.Distance(_rig.Me.Position, there) < 0.3f, Vec2.Distance(_one.Position, before) < 0.3f), Is.EqualTo((true, true)));
        }
        Assert.That(one.IsAway, Is.False);
        Assert.That(Told(_rig, TeamId.Team1), Is.Not.EqualTo(Told(other, TeamId.Team1)), "her own side is");
    }

    /// <summary>
    /// And in a fight. Her likenesses are made to strike as hard and to stand as much as she does, so that what is left to
    /// tell them apart by would be a fault: who strikes when, who turns, whose blow is broken off.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public void Nor_does_a_fight_show_it(bool struckAt)
    {
        ClaimantRig Fight()
        {
            global::HollowCrown.Sim.Claimants.ClaimantDefinition who = ClaimantCatalogueTests.Roster().Get("claimant.sidony");
            (who.Bodies!.Likeness!.Blows, who.Bodies.Likeness.Hurts) = (1f, 1f);
            var rig = new ClaimantRig(who);
            Unit foe = rig.Foe(5, 2, sight: 25);
            foe.Role = UnitRole.Claimant; // whose blows are told
            foe.Stats.SetBase(Sim.Stats.StatId.AttackDamage, 20);
            foe.Stats.SetBase(Sim.Stats.StatId.AttackSpeed, 1);
            foe.Stats.SetBase(Sim.Stats.StatId.AttackRange, 6);
            foe.AutoAttack.ProjectileSpeed = 8f;
            rig.Run(6);
            rig.Cast(Likeness, V(0));
            rig.Order(Command.Attack(rig.Me.Id, foe.Id));
            if (struckAt) rig.Order(Command.Attack(foe.Id, rig.Me.Id));
            rig.Run(34);
            return rig;
        }
        for (int wait = 0; wait < 30; wait += 3)
        {
            ClaimantRig a = Fight(), b = Fight();
            a.Run(wait);
            b.Run(wait);
            a.Cast(OtherOne, V(12));
            int shots = 0, strikes = 0, told = 0;
            for (int t = 0; t < 70; t++)
            {
                if (t == 20) foreach (ClaimantRig rig in new[] { a, b }) rig.Cast(Spatter, V(5, 2));
                a.Run(1);
                b.Run(1);
                Assert.That(Seen(a), Is.EqualTo(Seen(b)), $"{wait} ticks on, tick {t}");
                Snapshot foes = Taken(a, TeamId.Team2);
                (shots, strikes, told) = (Math.Max(shots, foes.ProjectileCount), Math.Max(strikes, foes.StrikeCount), Math.Max(told, foes.CastCount));
            }
            Assert.That((a.Me.Guise, a.Me.BodyAt(1)!.Guise), Is.EqualTo((b.Me.BodyAt(1)!.Guise, b.Me.Guise)), "she did trade");
            Assert.That((shots >= 2, strikes >= 1 == struckAt, told >= 2), Is.EqualTo((true, true, true)), "and there was something to see");
        }
    }

    /// <summary>All her foes are told of units, shots, blows and casts; the shots without their slots, which are drawn by lot.</summary>
    private static List<string> Seen(ClaimantRig rig)
    {
        Snapshot s = Taken(rig, TeamId.Team2);
        var shots = Enumerable.Range(0, s.ProjectileCount).Select(i => s.Projectile(i)).Select(p => { p.Slot = 0; return Say(p); }).OrderBy(t => t, StringComparer.Ordinal);
        return Enumerable.Range(0, s.Count).Select(i => Say(s[i])).Concat(shots).Concat(Enumerable.Range(0, s.StrikeCount).Select(i => Say(s.Strike(i))))
            .Concat(Enumerable.Range(0, s.CastCount).Select(i => Say(s.Cast(i)))).Concat(Enumerable.Range(0, s.MarkCount).Select(i => Say(s.Mark(i)))).ToList();
    }

    private static string Say(object view) => view.GetType().Name + " " + string.Join(" ", view.GetType().GetFields().Where(f => !f.IsStatic).Select(f => $"{f.Name}={f.GetValue(view)}"));

    [Test]
    public void To_her_foes_every_one_is_Sidony_to_her_friends_each_is_what_it_is()
    {
        _rig.Foe(5, sight: 25);
        _rig.Cast(Gallery, V(0));
        _rig.Run(20);
        int her = Wire.ArchetypeIndex("claimant.sidony");
        List<UnitView> foes = Views(_rig, TeamId.Team2).Where(v => v.Team == TeamId.Team1).ToList(), friends = Views(_rig, TeamId.Team1).Where(v => v.Team == TeamId.Team1).ToList();
        Assert.That(foes.Select(v => v.Archetype), Is.EqualTo(new[] { her, her, her }));
        Assert.That(friends.Count(v => v.Archetype == her), Is.EqualTo(1));
        Assert.That(foes.Select(v => v.Id.Index), Is.Ordered);
        Assert.That(friends.Single(v => v.Archetype == her).Id, Is.EqualTo(_rig.Me.Id));
        Assert.That(foes.Select(v => v.Id), Is.EquivalentTo(new[] { _rig.Me.Id, _one.Id, _two.Id }));
        foreach (string same in new[] { "health", "level" })
            Assert.That(foes.Select(v => same == "health" ? v.Health : v.Level).Distinct().Count(), Is.EqualTo(1), same);
    }

    /// <summary>Over many callings she goes by each of the ids, and stands on each side, about as often.</summary>
    [Test]
    public void Nobody_can_tell_from_the_id_or_the_place_who_she_is()
    {
        var ids = new int[3];
        int east = 0;
        for (int i = 0; i < 300; i++)
        {
            Likenesses.Call(_rig.World, _rig.Me, 2, 30);
            ids[_rig.Me.Guise == _rig.Me.Id ? 0 : _rig.Me.Guise == _one.Id ? 1 : 2]++;
            if (_rig.Me.Position.X > (_one.Position.X + _two.Position.X) / 2f) east++;
        }
        Assert.That(ids.Min(), Is.GreaterThan(70));
        Assert.That(east, Is.InRange(115, 185));
    }

    [Test]
    public void A_foe_who_was_after_her_is_after_what_he_took_for_her()
    {
        Unit foe = _rig.Foe(6, sight: 25);
        _rig.Run(6);
        UnitId shown = _rig.Me.Guise;
        _rig.Order(Command.Attack(foe.Id, shown));
        _rig.Run(1);
        Assert.That(foe.Order.Target, Is.EqualTo(_rig.Me.Id));
        _rig.Cast(Likeness, V(0));
        _rig.Run(2);
        Unit worn = _rig.Me.Guise == shown ? _rig.Me : _one;
        Assert.That(foe.Order.Target, Is.EqualTo(worn.Id));
        Assert.That(foe.OrderAsTold.Target, Is.EqualTo(shown), "his own game is told of no change");
        _rig.Cast(OtherOne, V(0));
        _rig.Run(1);
        Assert.That(foe.Order.Target, Is.EqualTo(worn == _rig.Me ? _one.Id : _rig.Me.Id));
        Assert.That(foe.OrderAsTold.Target, Is.EqualTo(shown));
    }

    [Test]
    public void A_foe_s_command_means_the_one_he_sees_under_the_id()
    {
        Unit foe = _rig.Foe(6, sight: 25);
        while (_rig.Me.Guise == _rig.Me.Id) Likenesses.Call(_rig.World, _rig.Me, 1, 300);
        _rig.Run(6);
        _rig.Order(Command.Attack(foe.Id, _rig.Me.Id));
        _rig.Run(1);
        Assert.That(foe.Order.Target, Is.EqualTo(_one.Id));
    }

    [Test]
    public void A_shot_on_its_way_goes_on_to_whom_it_was_seen_to_fly_at()
    {
        Unit foe = _rig.Foe(9, sight: 25);
        _rig.Cast(Likeness, V(0));
        _rig.Run(3);
        _rig.World.Projectiles.SpawnHoming(foe, _rig.Me, 6f, DamageType.True, 50f);
        _rig.Cast(OtherOne, V(0));
        float whole = _rig.Me.Health;
        _rig.Run(90);
        Assert.That(_one.Health, Is.LessThan(whole - 60f), "twice what she would have taken");
        Assert.That(_rig.Me.Health, Is.GreaterThanOrEqualTo(whole));
    }

    [Test]
    public void A_likeness_breaks_alone_and_nobody_earns_by_it()
    {
        Unit foe = _rig.Foe(6, sight: 25);
        _rig.Cast(Likeness, V(0));
        _rig.Run(2);
        Assert.That(_rig.World.Combat.Deal(foe, _one, DamageType.True, _one.Health / 2f + 1f).Killed, Is.False);
        _rig.Run(1);
        Assert.That((_one.IsAway, _rig.Me.IsDead, _rig.Me.Health == _rig.Me.MaxHealth), Is.EqualTo((true, false, true)));
        Assert.That((foe.Gold, _rig.Me.RespawnAtTick), Is.EqualTo((0, 0L)));
    }

    [Test]
    public void When_she_falls_they_are_gone_and_stay_away_when_she_is_back()
    {
        _rig.Cast(Gallery, V(0));
        _rig.Run(15);
        Assert.That((_one.IsAway, _two.IsAway), Is.EqualTo((false, false)));
        _rig.World.Combat.Deal(null, _rig.Me, DamageType.True, 99999f);
        Assert.That((_rig.Me.IsDead, _one.IsAway, _two.IsAway), Is.EqualTo((true, true, true)));
        for (int i = 0; i < 90 * 30 && _rig.Me.IsDead; i++) _rig.Run(1);
        _rig.Run(5);
        Assert.That((_rig.Me.IsDead, _one.IsAway, _one.IsDead), Is.EqualTo((false, true, true)));
    }

    [Test]
    public void They_throw_when_she_does_and_a_quarter_as_hard()
    {
        _rig.Cast(Likeness, V(0));
        _rig.Run(2);
        (_rig.Me.Position, _one.Position) = (V(0), V(0, 5));
        Unit mine = _rig.Foe(5), its = _rig.Foe(5, 5);
        foreach (Unit body in new[] { _rig.Me, _one }) body.Order = UnitOrder.None;
        float mana = _rig.Me.Resource;
        _rig.Cast(Spatter, V(500, 2.5f));
        _rig.Run(5);
        Assert.That((_rig.Me.Act.Kind, _one.Act.Kind, _one.Act.Slot), Is.EqualTo((UnitActKind.Cast, UnitActKind.Cast, Spatter)));
        _rig.Run(20);
        Assert.That(mine.Health, Is.LessThan(5000f));
        Assert.That((5000f - its.Health) / (5000f - mine.Health), Is.EqualTo(0.25f).Within(0.001f));
        Assert.That((_rig.Has(mine, StatusKind.Slow), _rig.Has(its, StatusKind.Slow)), Is.EqualTo((true, true)));
        Assert.That(mana - _rig.Me.Resource, Is.InRange(45f, 50f), "she pays once");
    }

    [Test]
    public void Her_foes_see_both_throw_at_one_tick_and_never_the_exchange()
    {
        Unit foe = _rig.Foe(0, 9, sight: 25);
        _rig.Cast(Likeness, V(0));
        _rig.Run(3);
        _rig.Cast(Spatter, V(8));
        _rig.Run(8);
        _rig.Cast(OtherOne, V(8));
        for (int t = 0; t < 12; t++)
        {
            _rig.Run(1);
            Snapshot s = Taken(_rig, TeamId.Team2), own = Taken(_rig, TeamId.Team1);
            var casts = Enumerable.Range(0, s.CastCount).Select(i => s.Cast(i)).ToList();
            int secret = Wire.AbilityIndex("sidony.the_other_one"), spatter = Wire.AbilityIndex("sidony.spatter");
            Assert.That(casts.Any(c => c.Ability == secret), Is.False);
            if (t == 0) Assert.That(Enumerable.Range(0, own.CastCount).Any(i => own.Cast(i).Ability == secret), Is.True, "her own side sees it");
            foreach (IGrouping<uint, CastView> at in casts.Where(c => c.Ability == spatter).GroupBy(c => c.Tick))
                Assert.That(at.Select(c => c.Source), Is.EqualTo(new[] { _rig.Me.Id, _one.Id }.OrderBy(i => i.Index)), $"tick {t}");
        }
        Assert.That(foe.IsDead, Is.False);
    }

    /// <summary>A friend's help in a circle is for her; what lands on a likeness alone is lost on it.</summary>
    [Test]
    public void What_changes_a_stat_goes_to_her_and_not_to_a_likeness()
    {
        _rig.Cast(Likeness, V(0));
        _rig.Run(2);
        foreach (var both in new[] { new List<Unit> { _one, _rig.Me }, new List<Unit> { _rig.Me, _one } })
        {
            global::HollowCrown.Sim.Abilities.EffectTargets.Once(both);
            Assert.That(both, Is.EqualTo(new[] { _rig.Me }));
        }
        float speed = _rig.Me.Stats.Get(Sim.Stats.StatId.MoveSpeed);
        Assert.That(_one.AddTimedModifier(new Sim.Stats.StatModifier(Sim.Stats.StatId.MoveSpeed, Sim.Stats.ModifierKind.PercentAdd, 0.5f, default), UnitId.None, _rig.World.Tick, 30), Is.False);
        Assert.That(_rig.Me.Stats.Get(Sim.Stats.StatId.MoveSpeed), Is.EqualTo(speed));
    }

    /// <summary>The nearest to where she points, of those that are there.</summary>
    [Test]
    public void With_two_there_she_is_the_one_she_points_at()
    {
        _rig.Cast(Gallery, V(0));
        _rig.Run(15);
        _rig.Me.Position = V(0);
        (_one.Position, _two.Position) = (V(6), V(-6));
        _rig.Cast(OtherOne, V(-5));
        _rig.Run(1);
        Assert.That((Vec2.Distance(_rig.Me.Position, V(-6)) < 0.3f, Vec2.Distance(_two.Position, V(0)) < 0.3f, Vec2.Distance(_one.Position, V(6)) < 0.3f), Is.EqualTo((true, true, true)));
    }

    [Test]
    public void Called_again_the_one_away_comes_first_and_then_the_one_that_would_fade_first()
    {
        Likenesses.Call(_rig.World, _rig.Me, 1, 100);
        Likenesses.Call(_rig.World, _rig.Me, 1, 50);
        Assert.That((_one.IsAway, _two.IsAway, _one.FadesAtTick > _two.FadesAtTick), Is.EqualTo((false, false, true)));
        Likenesses.Call(_rig.World, _rig.Me, 1, 200);
        Assert.That(_two.FadesAtTick, Is.GreaterThan(_one.FadesAtTick), "the second, whose time was nearly up");
    }

    [Test]
    public void The_exchange_needs_somebody_to_be()
    {
        _rig.Cast(OtherOne, V(3));
        _rig.Run(2);
        Assert.That(_rig.Me.Abilities[OtherOne].ReadyAtTick, Is.LessThanOrEqualTo(_rig.World.Tick), "nothing for nothing");
    }

    /// <summary>What clings to her stays hers: that is how a careful foe finds her.</summary>
    [Test]
    public void A_slow_stays_on_her()
    {
        _rig.Cast(Likeness, V(0));
        _rig.Run(2);
        _rig.Me.Statuses.Add(StatusKind.Slow, default, UnitId.None, _rig.World.Tick, 60, 0.3f);
        _rig.Cast(OtherOne, V(0));
        _rig.Run(1);
        Assert.That((_rig.Has(_rig.Me, StatusKind.Slow), _rig.Has(_one, StatusKind.Slow)), Is.EqualTo((true, false)));
    }

    [Test]
    public void One_left_too_far_behind_is_gone()
    {
        _rig.Cast(Likeness, V(0));
        _rig.Run(2);
        _rig.Me.Position = V(35);
        _rig.Run(2);
        Assert.That(_one.IsAway, Is.True);
    }

    [Test]
    public void The_hash_tells_who_she_is()
    {
        _rig.Cast(Likeness, V(0));
        _rig.Run(2);
        var hasher = new StateHasher();
        ulong before = hasher.Hash(_rig.World);
        UnitId guise = _one.Guise;
        void Set(string what, object to) => typeof(Unit).GetProperty(what, Any)!.SetValue(_one, to);
        Set(nameof(Unit.Guise), _two.Id);
        Assert.That(hasher.Hash(_rig.World), Is.Not.EqualTo(before));
        Set(nameof(Unit.Guise), guise);
        Assert.That(hasher.Hash(_rig.World), Is.EqualTo(before));
        Set(nameof(Unit.FadesAtTick), _one.FadesAtTick + 1);
        Assert.That(hasher.Hash(_rig.World), Is.Not.EqualTo(before));
    }
}
