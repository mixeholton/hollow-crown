using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Likenesses piece by piece: all that goes over in the exchange, whom it is that others are after, and what is told of it.</summary>
public class LikenessStateTests
{
    private const int Likeness = 0, Spatter = 1, OtherOne = 2, Gallery = 3;
    private static readonly WireContent Wire = new WireContent(MatchFactoryTests.Content());
    private ClaimantRig _rig = null!;
    private Unit _me = null!, _one = null!, _foe = null!;

    /// <summary>She and a likeness, each going by the other's id.</summary>
    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig("claimant.sidony");
        _foe = _rig.Foe(6, sight: 25);
        _foe.Role = UnitRole.Claimant;
        _rig.Run(6);
        (_me, _one) = (_rig.Me, _rig.Me.BodyAt(1)!);
        CallSwapped();
        _rig.Run(3);
        Assert.That((_me.Guise, _one.Guise), Is.EqualTo((_one.Id, _me.Id)));
    }

    private void CallSwapped()
    {
        do Likenesses.Call(_rig.World, _me, 1, 600); while (_me.Guise != _me.BodyAt(1)!.Id || _me.BodyAt(1)!.IsAway);
    }

    private static object? Do(object on, string method, params object[] with) => on.GetType().GetMethod(method, Any)!.Invoke(on, with);
    private static void Set(object on, string property, object? to) => on.GetType().GetProperty(property, Any)!.SetValue(on, to);
    private static T Get<T>(object on, string field) => (T)on.GetType().GetField(field, Any)!.GetValue(on)!;

    private Snapshot Told(TeamId team)
    {
        var s = new Snapshot();
        s.Capture(_rig.World, team, Wire);
        return s;
    }

    [Test]
    public void In_the_exchange_all_that_shows_goes_over()
    {
        Set(_me, "Act", MethodAct("Cast", Spatter, 5L, 9L));
        Set(_one, "Act", MethodAct("Attack", 7L, 4L));
        (_me.Order, _one.Order) = (UnitOrder.MoveTo(V(3)), UnitOrder.MoveTo(V(4)));
        Set(_me, "AfterCast", UnitOrder.MoveTo(V(5)));
        Set(_one, "AfterCast", UnitOrder.MoveTo(V(6)));
        (_me.Facing, _one.Facing) = (new Vec2(1f, 0f), new Vec2(0f, 1f));
        Set(_me, "VisibleMask", (byte)3);
        Set(_one, "VisibleMask", (byte)1);
        Set(_me, "SeenSinceTick", 11L);
        Set(_one, "SeenSinceTick", 12L);
        static object[] All(Unit u) => new object[]
        {
            u.Position, u.Facing, Get<float>(u, "_health"), Get<object>(u, "_shields"), u.Order.Point, u.AfterCast.Point, u.Casting, (u.Act.Kind, u.Act.BeganAtTick), u.AutoAttack, u.Displacement,
            u.Path, u.VisibleMask, u.SeenSinceTick, u.Guise,
        };
        _rig.World.Combat.Deal(null, _me, DamageType.True, 100f);
        object[] hers = All(_me), its = All(_one);
        for (int i = 0; i < hers.Length; i++) Assert.That(hers[i], Is.Not.EqualTo(its[i]), $"the test tells them apart by the {i}th");
        typeof(Unit).GetMethod("TradePlaces", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { _me, _one });
        Assert.That((All(_me), All(_one)), Is.EqualTo((its, hers)));
        Assert.That((_me.IsLikeness, _one.IsLikeness), Is.EqualTo((false, true)));
    }

    private static UnitAct MethodAct(string kind, params object[] with) => (UnitAct)typeof(UnitAct).GetMethod(kind, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, with)!;

    [Test]
    public void One_that_comes_has_her_shield_and_her_next_blow_and_walks_beside_her()
    {
        _me.Shields.Add(default, 80f, _rig.World.Tick + 600);
        Set(_me.AutoAttack, "CooldownLeft", 0.7f);
        _me.Order = UnitOrder.MoveTo(V(12, 3));
        Likenesses.Call(_rig.World, _me, 1, 600);
        Unit came = _me.BodyAt(2)!;
        Assert.That(came.IsAway, Is.False);
        Assert.That((Get<ShieldList>(came, "_shields").Total, came.AutoAttack.CooldownLeft), Is.EqualTo((80f, 0.7f)));
        Assert.That(Vec2.Distance(came.Order.Point - _me.Order.Point, came.Position - _me.Position), Is.LessThan(0.01f), "each to a place of its own");
        Assert.That(came.Order.Point, Is.Not.EqualTo(_me.Order.Point));
    }

    /// <summary>Everything of a foe's that is about one of them, when the ids are dealt out anew and when she trades.</summary>
    [TestCase(false)]
    [TestCase(true)]
    public void Whoever_was_after_the_one_is_after_what_he_takes_for_it(bool trades)
    {
        UnitId shown = _me.Guise;
        Set(_foe, "AfterCast", UnitOrder.AttackUnit(_me.Id));
        Set(_foe, "HeldCast", new HeldCast(UnitOrder.CastAbility(1, V(0), _me.Id), 99, true));
        Do(_foe.Casting, "Start", 1, _foe.Position, V(0), _me.Id, 50L);
        Set(_foe, "LastAttacker", _me.Id);
        Set(_foe.Brain, "HeatedBy", _me.Id);
        Do(_foe.Brain.Struck, "Note", _me.Id, 5L);
        Unit friend = _rig.Friend(3);
        friend.Order = UnitOrder.AttackMoveTo(V(1), _me.Id);
        _rig.World.Projectiles.SpawnHoming(_foe, _me, 6f, DamageType.True, 50f);
        _rig.World.Projectiles.SpawnHoming(friend, _me, 6f, DamageType.True, 50f);
        if (trades) typeof(Likenesses).GetMethod("Trade", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { _rig.World, _me, _one });
        else while (_me.Guise == shown) Likenesses.Call(_rig.World, _me, 1, 600);
        UnitId now = _me.Guise == shown ? _me.Id : _one.Guise == shown ? _one.Id : _me.BodyAt(2)!.Id;
        Assert.That(now, Is.Not.EqualTo(_me.Id), "somebody else goes by it");
        Assert.That(new[] { _foe.AfterCast.Target, _foe.HeldCast.Order.Target, _foe.Casting.Target, _foe.LastAttacker, _foe.Brain.HeatedBy, _foe.Brain.Struck.Who(0) }, Is.All.EqualTo(now));
        Assert.That((_foe.HeldCast.UntilTick, _foe.HeldCast.IsOvertaken), Is.EqualTo((99L, true)));
        Assert.That(friend.Order.Target, Is.EqualTo(_me.Id), "her own know her");
        foreach (Projectile shot in _rig.World.Projectiles) Assert.That(shot.Target, Is.EqualTo(shot.Team == _foe.Team ? now : _me.Id));
    }

    [Test]
    public void One_that_is_casting_yet_is_not_begun_again()
    {
        _one.Order = UnitOrder.CastAbility(Gallery, V(0), UnitId.None);
        Do(_one.Casting, "Start", Gallery, _one.Position, V(0), UnitId.None, 40L);
        _rig.Cast(Spatter, V(6));
        _rig.Run(2);
        Assert.That((_me.Casting.IsActive, _me.Casting.Slot, _one.Casting.Slot), Is.EqualTo((true, Spatter, Gallery)));
    }

    /// <summary>Which slot a shot or a ground has is told; in turn, hers would come before theirs.</summary>
    [Test]
    public void The_slots_of_shots_and_grounds_do_not_tell_whose_was_first()
    {
        int shots = 0, grounds = 0;
        const int times = 200;
        for (int i = 0; i < times; i++)
        {
            var slots = new Dictionary<UnitId, int>();
            foreach (Unit by in new[] { _me, _one }) _rig.World.Projectiles.SpawnHoming(by, _foe, 100f, DamageType.True, 1f);
            foreach (Projectile p in _rig.World.Projectiles) slots[p.Source] = p.Slot;
            if (slots[_me.Id] < slots[_one.Id]) shots++;
            foreach (Unit by in new[] { _me, _one }) _rig.World.Areas.Spawn(by, V(0, 20), 1f, Sim.Abilities.Affects.Enemies, 1, _rig.World.Tick, 0, 1, 1, Array.Empty<Sim.Abilities.IEffect>());
            foreach (Sim.Areas.GroundArea a in _rig.World.Areas) slots[a.Source] = a.Slot;
            if (slots[_me.Id] < slots[_one.Id]) grounds++;
            _rig.Run(4);
            Assert.That((_rig.World.Projectiles.Count, _rig.World.Areas.Count), Is.EqualTo((0, 0)));
        }
        Assert.That((shots, grounds), Is.EqualTo((times / 2, times / 2)).Using<(int A, int B)>((x, y) => Math.Abs(x.A - y.A) < 40 && Math.Abs(x.B - y.B) < 40));
    }

    [Test]
    public void A_ground_is_told_by_the_name_she_went_by_when_she_laid_it()
    {
        UnitId then = _me.Guise;
        _rig.World.Areas.Spawn(_me, V(1), 2f, Sim.Abilities.Affects.Enemies, 1, _rig.World.Tick, 60, 1, 90, Array.Empty<Sim.Abilities.IEffect>());
        Assert.That((Told(TeamId.Team2).Area(0).Source, Told(TeamId.Team1).Area(0).Source), Is.EqualTo((then, _me.Id)));
        _rig.Cast(OtherOne, V(0));
        _rig.Run(1);
        Assert.That(_me.Guise, Is.Not.EqualTo(then));
        Assert.That((Told(TeamId.Team2).Area(0).Source, Told(TeamId.Team1).Area(0).Source), Is.EqualTo((then, _me.Id)));
    }

    [Test]
    public void What_a_foe_did_to_both_at_once_is_told_in_the_order_of_the_ids()
    {
        foreach (Unit on in new[] { _me, _one }) _rig.World.Combat.Deal(_foe, on, DamageType.True, 10f);
        Snapshot s = Told(TeamId.Team2);
        Assert.That(Enumerable.Range(0, s.StrikeCount).Select(i => s.Strike(i).Target), Is.EqualTo(new[] { _me.Id, _one.Id }));
        Assert.That(s.Strike(0).Amount, Is.GreaterThan(s.Strike(1).Amount), "the likeness goes by her id, and takes twice as much");
    }

    [Test]
    public void Marks_are_told_by_the_ids_and_in_their_order()
    {
        Set(_foe, "TetherLimit", 5);
        Set(_foe, "TetherTicks", 60L);
        for (int i = 0; i < 2; i++) Do(_me, "AddTether", _foe, _rig.World.Tick);
        Do(_one, "AddTether", _foe, _rig.World.Tick);
        static (UnitId, int)[] Threads(Snapshot s) => Enumerable.Range(0, s.MarkCount).Select(i => s.Mark(i)).Where(m => m.Kind == MarkKind.Threads).Select(m => (m.Unit, m.Amount)).ToArray();
        Assert.That(Threads(Told(TeamId.Team2)), Is.EqualTo(new[] { (_me.Id, 1), (_one.Id, 2) }));
        Assert.That(Threads(Told(TeamId.Team1)), Is.EqualTo(new[] { (_me.Id, 2), (_one.Id, 1) }));

        _rig.Land("godwin.shackle", _me, _foe);
        static UnitId Keeper(Snapshot s) => Enumerable.Range(0, s.MarkCount).Select(i => s.Mark(i)).Single(m => m.Kind == MarkKind.Chained).Other;
        Assert.That((Keeper(Told(TeamId.Team2)), Keeper(Told(TeamId.Team1))), Is.EqualTo((_me.Guise, _me.Id)));
    }

    [Test]
    public void A_cast_that_waits_is_meant_for_the_one_he_sees()
    {
        _foe.Statuses.Add(StatusKind.Stun, default, UnitId.None, _rig.World.Tick, 60, 0f);
        Sim.Claimants.ClaimantDefinition grael = ClaimantCatalogueTests.Roster().Get("claimant.grael");
        Unit caster = Sim.Claimants.ClaimantSetup.Spawn(_rig.World, grael, TeamId.Team2, V(5, 2));
        caster.Abilities.Learn(0);
        caster.Statuses.Add(StatusKind.Stun, default, UnitId.None, _rig.World.Tick, 60, 0f);
        _rig.Order(Command.Cast(caster.Id, 0, V(0), _me.Id));
        _rig.Run(1);
        Assert.That((caster.HeldCast.IsActive, caster.HeldCast.Order.Target), Is.EqualTo((true, _one.Id)));
    }

    [Test]
    public void One_that_is_away_takes_no_orders()
    {
        Unit away = _me.BodyAt(2)!;
        Assert.That(away.IsAway, Is.True);
        away.Order = UnitOrder.None;
        _rig.Order(Command.Move(_me.Id, V(10)));
        _rig.Run(1);
        Assert.That((_me.Order.Type, _one.Order.Type, away.Order.Type), Is.EqualTo((OrderType.Move, OrderType.Move, OrderType.None)));
    }

    [Test]
    public void When_she_is_back_none_of_them_falls_again()
    {
        _rig.World.Combat.Deal(null, _me, DamageType.True, 99999f);
        _rig.Run(2);
        int fallen = _rig.World.Fallen.Count;
        Assert.That((_me.IsDead, fallen), Is.EqualTo((true, 1)), "the one that was there");
        for (int i = 0; i < 90 * 30 && _me.IsDead; i++) _rig.Run(1);
        _rig.Run(5);
        Assert.That((_me.IsDead, _one.DeathProcessed, _rig.World.Fallen.Count), Is.EqualTo((false, true, fallen)));
    }

    /// <summary>With both keys she calls them when a fight has begun, and not only when somebody stands in the paint.</summary>
    [Test]
    public void A_bot_calls_them_from_as_far_as_a_fight_goes()
    {
        var abilities = ClaimantCatalogueTests.Abilities();
        Assert.That((BotSkills.SelfReach(abilities.Get("sidony.self_portrait"), 1), BotSkills.SelfReach(abilities.Get("sidony.full_gallery"), 1)), Is.EqualTo((6f, 6f)));
    }

    /// <summary>One against one in a true match, for what only that has: a crown, Bulwarks, the count.</summary>
    [Test]
    public void The_crown_the_Bulwarks_and_the_count_in_a_match()
    {
        MatchConfig config = MatchConfig.Standard(1, 5);
        (config.Team1, config.Team2) = (new[] { "claimant.sidony" }, new[] { "claimant.grael" });
        MatchSession session = MatchFactory.Create(MatchFactoryTests.Content(), config);
        World world = session.World;
        Unit her = session.Team1[0], its = her.BodyAt(1)!, foe = session.Team2[0];
        (her.Position, foe.Position) = (new Vec2(100f, 64f), new Vec2(104f, 64f));
        do Likenesses.Call(world, her, 1, 900); while (her.Guise != its.Id || its.IsAway);
        for (int i = 0; i < 3; i++) session.Match.Step();
        Snapshot Seen(TeamId team)
        {
            var s = new Snapshot();
            s.Capture(world, team, Wire);
            return s;
        }

        Set(world.Crown!, "Status", global::HollowCrown.Sim.Objectives.CrownStatus.Carried);
        Set(world.Crown!, "Carrier", her.Id);
        Assert.That((Seen(TeamId.Team2).CrownCarrier, Seen(TeamId.Team1).CrownCarrier), Is.EqualTo((her.Guise, her.Id)));
        Set(world.Crown!, "Status", global::HollowCrown.Sim.Objectives.CrownStatus.Absent);
        Set(world.Crown!, "Carrier", UnitId.None);

        Unit bulwark = null!;
        foreach (Unit u in world.Units) if (u.Brain.Kind == BrainKind.Bulwark && u.Team == TeamId.Team2) bulwark = u;
        bulwark.Order = UnitOrder.AttackUnit(its.Id);
        Assert.That(Seen(TeamId.Team1).Private(0).AimedAtBy, Is.EqualTo(UnitId.None), "it shoots at a likeness: let it");
        bulwark.Order = UnitOrder.AttackUnit(her.Id);
        Assert.That(Seen(TeamId.Team1).Private(0).AimedAtBy, Is.EqualTo(bulwark.Id));
        bulwark.Order = UnitOrder.None;

        int hurts = world.Combat.Hurts.Count;
        world.Combat.Deal(foe, its, DamageType.True, 20f);
        Assert.That((world.Combat.Hurts.Count, world.Tally[foe.Seat].ToClaimants, world.Tally[her.Seat].Taken), Is.EqualTo((hurts, 0f, 0f)));
        world.Combat.Deal(null, her, DamageType.True, 1e6f);
        session.Match.Step();
        Assert.That((world.Score.Deaths(her.Seat), world.Score.Kills(foe.Seat)), Is.EqualTo((1, 0)), "he never touched her");
    }
}
