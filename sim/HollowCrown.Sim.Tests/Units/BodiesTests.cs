using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Claimants;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Claimants.ClaimantRig;

namespace HollowCrown.Sim.Tests.Units;

/// <summary>Several bodies under one player: each walks and strikes by itself, and they live and die as one.</summary>
public class BodiesTests
{
    private const string Abilities = """
    { "schema": 1, "abilities": [
      { "id": "t.first", "targeting": { "type": "Self" }, "cooldown": 1, "effects": [ { "type": "Shield", "amount": 10, "duration": 9 } ] },
      { "id": "t.second", "targeting": { "type": "Point", "range": 3 }, "body": 1, "castTime": 0.5, "cooldown": 1, "effects": [ { "type": "Damage", "damageType": "True", "amount": 50, "area": { "shape": "Circle", "radius": 1 } } ] },
      { "id": "t.third", "targeting": { "type": "Self" }, "body": 2, "castTime": 0.5, "together": true, "cooldown": 1, "effects": [ { "type": "Heal", "amount": 100, "affects": "Allies", "area": { "shape": "Circle", "radius": 9 } } ] }
    ] }
    """;

    private static string Json(string bodies = """{ "first": "One", "share": 0.5, "reach": 8, "others": [ { "id": "body.two", "name": "Two", "radius": 0.4 }, { "id": "body.three", "name": "Three", "radius": 0.3, "size": 0.7 } ] }""", string abilities = "\"t.first\", \"t.second\", \"t.third\"", string rest = "") => $$"""
    { "schema": 1, "claimants": [ { "id": "claimant.three", "name": "Three", "role": "Solo", "strengths": ["Fighter"], "races": ["Human"], "difficulty": "Hard", "radius": 0.5, "sight": 10,
      "stats": { "maxHealth": [1000, 0], "maxResource": [100, 0], "attackDamage": [100, 0], "attackSpeed": [1, 0], "attackRange": [1.5, 0], "moveSpeed": [3, 0] },
      "abilities": [{{abilities}}], "bodies": {{bodies}} {{rest}} } ] }
    """;

    private static ClaimantCatalogue Load(string json)
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        return ClaimantCatalogue.Load(json, AbilityLibrary.Load(Abilities, registry));
    }

    private ClaimantRig _rig = null!;
    private Unit _one = null!, _two = null!, _three = null!;

    [SetUp]
    public void SetUp()
    {
        _rig = new ClaimantRig(Load(Json()).Get("claimant.three"));
        (_one, _two, _three) = (_rig.Me, _rig.Me.BodyAt(1)!, _rig.Me.BodyAt(2)!);
    }

    private void Hurt(Unit unit, float amount) => _rig.World.Combat.Deal(null, unit, DamageType.True, amount);

    [Test]
    public void They_are_one_person_of_three_bodies()
    {
        Assert.That(new[] { _one, _two, _three }.Select(u => (u.Body, u.BodyCount, u.IsPerson, u.IsOther, u.Role)), Is.EqualTo(new[]
        {
            (0, 3, true, false, UnitRole.Claimant), (1, 3, false, true, UnitRole.Claimant), (2, 3, false, true, UnitRole.Claimant),
        }));
        Assert.That(new[] { _one, _two, _three }.Select(u => u.Whole), Is.All.SameAs(_one));
        Assert.That((_two.BodyAt(0), _two.BodyAt(3), _three.Seat, _two.Archetype, _three.Radius), Is.EqualTo((_one, (Unit?)null, _one.Seat, "body.two", 0.3f)));
        Assert.That(Vec2.Distance(_two.Position, _three.Position), Is.EqualTo(2 * BodySystem.Beside).Within(0.01f), "one on each side");
    }

    [Test]
    public void What_strikes_one_has_struck_them_all_and_what_strikes_two_strikes_twice()
    {
        Hurt(_two, 100);
        Hurt(_three, 100);
        Assert.That(new[] { _one, _two, _three }.Select(u => u.Health), Is.All.EqualTo(800f));
        typeof(Unit).GetProperty(nameof(Unit.Gold))!.SetValue(_two, 70);
        _three.RestoreFullHealth();
        Assert.That((_one.Gold, _one.Health, _two.Stats, _two.Regalia), Is.EqualTo((70, 1000f, _one.Stats, _one.Regalia)));
    }

    [Test]
    public void A_root_is_of_the_one_body()
    {
        _rig.Land("wilmot.fallen_in", _rig.Foe(0, 20), _two);
        Assert.That(new[] { _one, _two, _three }.Select(u => u.CanMove(_rig.World.Tick)), Is.EqualTo(new[] { true, false, true }));
    }

    [Test]
    public void An_order_is_for_all_or_for_the_one_named()
    {
        _rig.Order(Command.Move(_one.Id, V(6), 2));
        _rig.Run(1);
        Assert.That(new[] { _one, _two, _three }.Select(u => u.Order.Type), Is.EqualTo(new[] { OrderType.None, OrderType.Move, OrderType.None }));
        _rig.Order(Command.Move(_one.Id, V(6), 3));
        _rig.Run(75);
        Assert.That((Vec2.Distance(_two.Position, V(6)) < 0.1f, Vec2.Distance(_three.Position, V(6)) < 0.8f, _one.Position), Is.EqualTo((true, true, V(0))));
        _rig.Order(Command.Move(_one.Id, V(3, 3)));
        _rig.Run(90);
        Assert.That(new[] { _one, _two, _three }.Select(u => Vec2.Distance(u.Position, V(3, 3))), Is.All.LessThan(1.5f));
        _one.Position = V(0);
        (_two.Position, _three.Position) = (V(0, 1), V(5));
        _rig.Order(Command.Move(_one.Id, V(3, 3)));
        _rig.Run(1);
        Assert.That(new[] { _one, _two, _three }.Select(u => Vec2.Distance(u.Order.Point, V(3, 3))), Is.EqualTo(new[] { 0f, 1f, BodySystem.Beside }).Within(0.01f), "each on its side");
        Assert.That(_three.Order.Point.X, Is.GreaterThan(V(4).X));
        _rig.Order(Command.Move(_one.Id, V(-4)));
        _rig.Run(5);
        _rig.Order(Command.Stop(_one.Id, 2));
        _rig.Run(1);
        Assert.That(new[] { _one, _two, _three }.Select(u => u.Order.Type), Is.EqualTo(new[] { OrderType.Move, OrderType.None, OrderType.Move }));
    }

    [Test]
    public void All_of_them_attack_and_each_blow_is_its_share()
    {
        Unit foe = _rig.Foe(3);
        _rig.Run(global::HollowCrown.Sim.Vision.VisionSystem.UpdateTicks);
        _rig.Order(Command.Attack(_one.Id, foe.Id, 2));
        for (int i = 0; i < 200 && foe.Health == 5000f; i++) _rig.Run(1);
        Assert.That(5000f - foe.Health, Is.EqualTo(50f).Within(0.01f), "one alone");
        _rig.Order(Command.Stop(_one.Id));
        _rig.Run(60);
        foe.RestoreFullHealth();
        _rig.Strike(foe);
        for (int i = 0; i < 200 && foe.Health == 5000f; i++) _rig.Run(1);
        Assert.That(5000f - foe.Health, Is.EqualTo(50f).Within(0.01f).Or.EqualTo(100f).Within(0.01f).Or.EqualTo(150f).Within(0.01f));
        _rig.Run(90);
        Assert.That(new[] { _one, _two, _three }.Select(u => u.Act.Kind), Is.All.EqualTo(UnitActKind.Attack));
    }

    [Test]
    public void No_order_for_a_body_that_is_not_there_nor_an_attack_on_oneself()
    {
        long before = _rig.World.Commands.Rejected;
        _rig.Order(Command.Attack(_one.Id, _two.Id));
        _rig.Order(Command.Move(_one.Id, V(3), 4));
        _rig.Order(Command.Move(_one.Id, V(3), -1));
        _rig.Order(Command.Move(_two.Id, V(3), 9));
        _rig.Run(1);
        Assert.That(_rig.World.Commands.Rejected - before, Is.EqualTo(4));
    }

    [Test]
    public void The_ability_says_which_of_them_casts_it_and_that_one_walks_into_reach()
    {
        Unit foe = _rig.Foe(6);
        _rig.Cast(1, V(6));
        _rig.Run(5);
        Assert.That((_one.Order.Type, _two.Order.Type), Is.EqualTo((OrderType.None, OrderType.Cast)));
        _rig.Run(90);
        Assert.That((foe.Health, _one.Position, Vec2.Distance(_two.Position, V(6)) <= 3.01f), Is.EqualTo((4950f, V(0), true)));
    }

    [Test]
    public void What_they_do_together_all_are_seen_to_do()
    {
        _rig.Cast(2, V(0));
        _rig.Run(3);
        Assert.That(new[] { _one, _two, _three }.Select(u => (u.Act.Kind, u.Act.Slot)), Is.All.EqualTo((UnitActKind.Cast, 2)));
        Assert.That(new[] { _one, _two, _three }.Select(u => u.Casting.IsActive), Is.EqualTo(new[] { false, false, true }), "and one casts it");
        Assert.That(new[] { _one, _two }.Select(u => Vec2.Distance(u.Facing, (_three.Position - u.Position).Normalized)), Is.All.LessThan(0.01f), "they look at it");
        _rig.Run(60);
        _rig.Cast(1, V(1));
        _rig.Run(3);
        _rig.Cast(2, V(0));
        _rig.Run(3);
        Assert.That(new[] { _one, _two, _three }.Select(u => (u.Act.Kind, u.Act.Slot)), Is.EqualTo(new[] { (UnitActKind.Cast, 2), (UnitActKind.Cast, 1), (UnitActKind.Cast, 2) }), "but who is busy goes on");
    }

    [Test]
    public void A_kindness_that_reaches_all_of_them_is_done_once()
    {
        Hurt(_one, 500);
        _rig.Cast(2, V(0));
        _rig.Run(30);
        Assert.That(_one.Health, Is.EqualTo(600f).Within(0.5f));
    }

    [Test]
    public void One_that_strays_too_far_comes_back_and_one_left_behind_is_brought()
    {
        _rig.Order(Command.Move(_one.Id, V(20), 2));
        float farthest = 0f;
        for (int i = 0; i < 300; i++)
        {
            _rig.Run(1);
            farthest = System.Math.Max(farthest, Vec2.Distance(_two.Position, _one.Position));
        }
        Assert.That((farthest <= 8.2f, Vec2.Distance(_two.Position, _one.Position)), Is.EqualTo((true, 8f * BodySystem.Back)).Using<(bool, float)>((a, b) => a.Item1 == b.Item1 && System.Math.Abs(a.Item2 - b.Item2) < 0.2f));
        _one.Position = V(-20);
        _rig.Run(1);
        Assert.That((Vec2.Distance(_two.Position, _one.Position) < 1.5f, _two.Order.Type), Is.EqualTo((true, OrderType.None)));
    }

    [Test]
    public void Who_is_too_far_away_ends_its_cast_before_it_comes_back()
    {
        _two.Position = V(10);
        _rig.Cast(1, V(11));
        _rig.Run(5);
        Assert.That((_two.Casting.IsActive, _two.Order.Type), Is.Not.EqualTo((true, OrderType.Move)));
        Assert.That(_two.Casting.IsActive, Is.True);
        _rig.Run(20);
        Assert.That((_two.Casting.IsActive, _two.Order.Type), Is.EqualTo((false, OrderType.Move)));
    }

    [Test]
    public void To_be_near_one_body_is_enough()
    {
        (_two.Position, _three.Position) = (V(4), V(0, 7));
        Assert.That(new[] { V(0, -1), V(4, 1), V(0, 6), V(-4) }.Select(at => _one.IsNear(at, 1.5f)), Is.EqualTo(new[] { true, true, true, false }));
    }

    [Test]
    public void What_one_does_and_suffers_is_told_of_the_person()
    {
        Unit foe = ClaimantSetup.Spawn(_rig.World, ClaimantCatalogueTests.Roster().Get("claimant.grael"), TeamId.Team2, V(5));
        _rig.World.Combat.Deal(foe, _two, DamageType.True, 5f);
        HurtLog log = _rig.World.Combat.Hurts;
        Assert.That(log[log.Count - 1].Target, Is.EqualTo(_one.Id));
        _rig.World.Combat.Deal(_three, foe, DamageType.True, 1e6f);
        Assert.That((foe.IsDead, foe.Killer), Is.EqualTo((true, _one.Id)));
        Assert.That(log[log.Count - 1].Source, Is.EqualTo("claimant.three"));
    }

    [Test]
    public void A_vow_binds_them_to_somebody_else()
    {
        Unit friend = _rig.Friend(4);
        friend.Role = UnitRole.Claimant;
        _rig.Run(1);
        _rig.Land("wren.vow", friend, _one);
        Assert.That(_one.Vow.Partner, Is.EqualTo(friend.Id), "not to another body of their own");
    }

    [Test]
    public void They_fall_together_and_rise_together()
    {
        _rig.Order(Command.Move(_one.Id, V(6), 2));
        _rig.Run(60);
        Hurt(_three, 5000);
        _rig.Run(1);
        Assert.That(new[] { _one, _two, _three }.Select(u => (u.IsDead, u.DeathProcessed, u.Order.Type)), Is.All.EqualTo((true, true, OrderType.None)));
        long at = _one.RespawnAtTick;
        Assert.That((_two.RespawnAtTick, at > _rig.World.Tick), Is.EqualTo((at, true)));
        while (_rig.World.Tick < at + 1) _rig.Run(1);
        Assert.That(new[] { _one, _two, _three }.Select(u => (u.IsDead, u.DeathProcessed, u.Health)), Is.All.EqualTo((false, false, 1000f)));
        Assert.That(new[] { _two, _three }.Select(u => Vec2.Distance(u.Position, _one.Position)), Is.All.LessThan(1.5f));
    }

    [Test]
    public void A_unit_that_takes_the_place_of_a_body_shares_nothing()
    {
        UnitPool units = _rig.World.Units;
        units.Despawn(_two.Id);
        Unit next = units.Spawn(TeamId.Team2, V(9), 0.5f);
        Assert.That(next, Is.SameAs(_two), "the same slot again");
        next.Stats.SetBase(StatId.MaxHealth, 7);
        next.RestoreFullHealth();
        Assert.That((next.Whole, next.Body, next.BodyCount, next.BlowShare, _one.Health, _one.Stats.Get(StatId.MaxHealth)), Is.EqualTo((next, 0, 1, 1f, 1000f, 1000f)));
        Assert.That((_one.BodyCount, _one.BodyAt(1)), Is.EqualTo((2, _three)));
    }

    [Test]
    public void The_hash_knows_the_bodies()
    {
        ulong before = new StateHasher().Hash(_rig.World);
        _three.Position += new Vec2(0.01f, 0);
        Assert.That(new StateHasher().Hash(_rig.World), Is.Not.EqualTo(before));
    }

    [TestCase("""{ "first": "A", "share": 0, "reach": 5, "others": [ { "id": "body.b", "name": "B", "radius": 0.5 } ] }""", "share must be")]
    [TestCase("""{ "first": "A", "share": 1.1, "reach": 5, "others": [ { "id": "body.b", "name": "B", "radius": 0.5 } ] }""", "share must be")]
    [TestCase("""{ "first": "A", "share": 1, "reach": 13, "others": [ { "id": "body.b", "name": "B", "radius": 0.5 } ] }""", "reach must be")]
    [TestCase("""{ "first": "A", "share": 1, "reach": 0, "others": [ { "id": "body.b", "name": "B", "radius": 0.5 } ] }""", "reach must be")]
    [TestCase("""{ "first": "A", "share": 1, "reach": 5, "others": [] }""", "others must be 1 to 2")]
    [TestCase("""{ "first": "A", "share": 1, "reach": 5, "others": [ { "id": "b", "name": "B", "radius": 0 } ] }""", "id must begin with")]
    [TestCase("""{ "first": "A", "share": 1, "reach": 5, "others": [ { "id": "body.b", "name": "B", "radius": 0 } ] }""", "radius must be positive")]
    [TestCase("""{ "first": "A", "share": 1, "reach": 5, "others": [ { "id": "body.b", "name": "B", "radius": 0.5, "size": 2 } ] }""", "size must be from")]
    [TestCase("""{ "first": "A", "share": 1, "reach": 5, "others": [ { "id": "body.b", "name": "B", "radius": 0.5 }, { "id": "body.b", "name": "C", "radius": 0.5 } ] }""", "duplicate body id 'body.b'")]
    [TestCase("""{ "first": "A", "share": 1, "reach": 5, "others": [ { "id": "body.b", "name": "B", "radius": 0.5 } ] }""", "t.third is cast by body 2, and there is none")]
    public void Bodies_that_make_no_sense_are_refused(string bodies, string error) =>
        Assert.That(string.Join("\n", Assert.Throws<ContentException>(() => Load(Json(bodies)))!.Errors), Does.Contain(error));

    [Test]
    public void Whoever_has_several_has_no_passive() =>
        Assert.That(string.Join("\n", Assert.Throws<ContentException>(() => Load(Json(rest: ", \"passive\": {\"type\": \"Roll\", \"most\": 10, \"perMetre\": 0.05, \"speed\": 0.01}")))!.Errors), Does.Contain("no passive"));
}
