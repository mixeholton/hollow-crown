using System;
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
      { "id": "t.third", "targeting": { "type": "Self" }, "body": 2, "castTime": 0.5, "together": true, "cooldown": 1, "effects": [ { "type": "Heal", "amount": 100, "affects": "Allies", "area": { "shape": "Circle", "radius": 9 } } ] },
      { "id": "t.friend", "targeting": { "type": "Unit", "range": 5, "filter": "Ally" }, "cooldown": 1, "effects": [ { "type": "Heal", "amount": 100, "affects": "Allies" } ] }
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
    [TestCase("""{ "first": "A", "share": 1, "reach": 15, "others": [ { "id": "body.b", "name": "B", "radius": 0.5 } ] }""", "reach must be")]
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

    // ---------------- A health of its own each ----------------

    private const string Apart = """{ "first": "One", "share": 0.5, "reach": 8, "health": 0.8, "others": [ { "id": "body.two", "name": "Two", "radius": 0.4, "health": 0.6 }, { "id": "body.three", "name": "Three", "radius": 0.3, "health": 0.5 } ] }""";

    private void SetApart(Func<string, string>? change = null)
    {
        string json = Json(Apart);
        _rig = new ClaimantRig(Load(change == null ? json : change(json)).Get("claimant.three"));
        (_one, _two, _three) = (_rig.Me, _rig.Me.BodyAt(1)!, _rig.Me.BodyAt(2)!);
    }

    private float[] Healths => new[] { _one.Health, _two.Health, _three.Health };

    [Test]
    public void With_a_health_each_a_blow_is_the_struck_ones_alone_and_mana_stays_shared()
    {
        SetApart();
        Assert.That(Healths, Is.EqualTo(new[] { 800f, 600f, 500f }));
        Assert.That((_two.MaxHealth, _two.HasOwnHealth, _two.Stats), Is.EqualTo((600f, true, _one.Stats)));
        Hurt(_two, 100);
        _two.Shields.Add(default, 50f, 9999);
        Hurt(_two, 60);
        Hurt(_three, 20);
        Assert.That(Healths, Is.EqualTo(new[] { 800f, 490f, 480f }));
        Assert.That((_one.Shields.Total, _three.Shields.Total), Is.EqualTo((0f, 0f)));
        _two.AddResource(-30f);
        Assert.That(_one.Resource, Is.EqualTo(70f));
    }

    [Test]
    public void With_a_health_each_whichever_falls_all_fall_once_and_rise_whole()
    {
        SetApart();
        Unit foe = _rig.Foe(2);
        _rig.World.Combat.Deal(foe, _three, DamageType.True, 600f);
        Assert.That(new[] { _one, _two, _three }.Select(u => (u.IsDead, u.Health, u.Killer)), Is.All.EqualTo((true, 0f, foe.Id)));
        Assert.That(_rig.World.Combat.Deal(foe, _one, DamageType.True, 600f).Killed, Is.False, "it has fallen already");
        _rig.Run(2);
        Assert.That(_one.RespawnAtTick, Is.GreaterThan(_rig.World.Tick));
        for (long at = _one.RespawnAtTick; _rig.World.Tick < at + 1;) _rig.Run(1);
        Assert.That(new[] { _one, _two, _three }.Select(u => u.IsDead), Is.All.False);
        Assert.That(Healths, Is.EqualTo(new[] { 800f, 600f, 500f }));
    }

    [Test]
    public void With_a_health_each_a_healing_of_all_heals_each_and_none_beyond_its_own_most()
    {
        SetApart();
        foreach (Unit u in new[] { _one, _two }) Hurt(u, 300);
        Hurt(_three, 40);
        _rig.Cast(2, _one.Position);
        _rig.Run(30);
        Assert.That(Healths, Is.EqualTo(new[] { 600f, 400f, 500f }));
    }

    [Test]
    public void With_a_health_each_growth_and_mending_fill_each_by_its_share()
    {
        SetApart(json => json.Replace("\"maxHealth\": [1000, 0]", "\"maxHealth\": [1000, 100], \"healthRegen\": [30, 0]"));
        Hurt(_two, 200);
        float before = _one.Stats.Get(StatId.MaxHealth), low = _two.MaxHealth - 200f;
        EconomySystem.GrantExperience(_one, Progression.ExperienceForNextLevel(_one.Stats.Level));
        float gained = _one.Stats.Get(StatId.MaxHealth) - before;
        Assert.That(gained, Is.GreaterThan(50f));
        Assert.That(Healths, Is.EqualTo(new[] { _one.MaxHealth, low + 0.6f * gained, _three.MaxHealth }).Within(0.01f));
        var economy = new EconomySystem();
        for (int i = 0; i < SimInfo.TicksPerSecond; i++) economy.Tick(_rig.World);
        Assert.That(Healths, Is.EqualTo(new[] { _one.MaxHealth, low + 0.6f * (gained + 30f), _three.MaxHealth }).Within(0.05f));
    }

    [Test]
    public void With_a_health_each_a_lost_buff_cuts_each_to_its_own_most()
    {
        SetApart();
        Hurt(_two, 200);
        _one.AddTimedModifier(new StatModifier(StatId.MaxHealth, ModifierKind.Flat, -100f, _rig.World.NewModifierSource()), _one.Id, _rig.World.Tick, 30);
        Assert.That(Healths, Is.EqualTo(new[] { 720f, 400f, 450f }).Within(0.01f));
    }

    [Test]
    public void What_mends_only_whom_it_reaches_leaves_the_others_as_they_are()
    {
        SetApart();
        foreach (Unit u in new[] { _one, _two, _three }) Hurt(u, 300);
        (_one.Position, _two.Position, _three.Position) = (V(12f), V(13f), V(0f));
        _rig.Cast(2, _one.Position);
        _rig.Run(17);
        Assert.That(Healths, Is.EqualTo(new[] { 500f, 300f, 300f }), "a circle round Three, the others too far off");
        SetApart(json => json.Replace("\"t.first\"", "\"t.friend\""));
        Unit friend = _rig.Friend(2f);
        foreach (Unit u in new[] { _one, _two, _three, friend }) Hurt(u, 300);
        float before = friend.Health;
        _rig.Cast(0, friend);
        _rig.Run(5);
        Assert.That((friend.Health - before, _one.Health, _two.Health, _three.Health), Is.EqualTo((100f, 500f, 300f, 200f)), "a gift to a friend is none to oneself");
    }

    [Test]
    public void One_health_together_grows_and_mends_once()
    {
        _rig = new ClaimantRig(Load(Json().Replace("\"maxHealth\": [1000, 0]", "\"maxHealth\": [1000, 100], \"healthRegen\": [30, 0]")).Get("claimant.three"));
        Unit one = _rig.Me;
        Hurt(one, 500);
        float before = one.Stats.Get(StatId.MaxHealth), low = one.Health;
        EconomySystem.GrantExperience(one, Progression.ExperienceForNextLevel(one.Stats.Level));
        float gained = one.Stats.Get(StatId.MaxHealth) - before;
        var economy = new EconomySystem();
        for (int i = 0; i < SimInfo.TicksPerSecond; i++) economy.Tick(_rig.World);
        Assert.That(one.Health, Is.EqualTo(low + gained + 30f).Within(0.05f));
        Assert.That(one.BodyAt(2)!.HasOwnHealth, Is.False);
    }

    [Test]
    public void Whoever_gets_the_place_of_a_body_has_nothing_of_it()
    {
        SetApart();
        _rig.World.Units.Despawn(_three.Id);
        Unit next = _rig.Foe(2f);
        Assert.That(next, Is.SameAs(_three), "the same place in the pool");
        Assert.That((next.HasOwnHealth, next.HealthShare, next.MaxHealth), Is.EqualTo((false, 1f, next.Stats.Get(StatId.MaxHealth))));
    }

    private const string Alike = """{ "first": "A", "share": 1, "reach": 5, "health": 1, "likeness": { "blows": 0.5, "hurts": 2 }, "others": [ { "id": "body.b", "name": "B", "radius": 0.5, "health": 1 } ] }""";

    [TestCase("\"blows\": 0.5", "\"blows\": 1.1", "blows must be")]
    [TestCase("\"blows\": 0.5", "\"blows\": -0.1", "blows must be")]
    [TestCase("\"hurts\": 2", "\"hurts\": 0.9", "hurts must be")]
    [TestCase("\"share\": 1", "\"share\": 0.9", "share and health are 1")]
    [TestCase("\"health\": 1, \"likeness\"", "\"health\": 0.9, \"likeness\"", "share and health are 1")]
    [TestCase("\"radius\": 0.5, \"health\": 1", "\"radius\": 0.5, \"health\": 0.9", "health is 1")]
    [TestCase("\"radius\": 0.5", "\"radius\": 0.4", "as large as whom")]
    [TestCase("\"radius\": 0.5", "\"radius\": 0.5, \"size\": 1.1", "as large as whom")]
    [TestCase("\"hurts\": 2", "\"hurts\": 2, \"lasts\": 3", "lasts")]
    public void A_likeness_that_could_be_told_or_makes_no_sense_is_refused(string was, string now, string error)
    {
        Assert.That(Load(Json(Alike, "\"t.first\"")).Get("claimant.three").Bodies!.Likeness!.Hurts, Is.EqualTo(2f));
        string changed = Alike.Replace(was, now);
        Assert.That(changed, Is.Not.EqualTo(Alike));
        Assert.That(string.Join("\n", Assert.Throws<ContentException>(() => Load(Json(changed, "\"t.first\"")))!.Errors), Does.Contain(error));
    }

    [Test]
    public void No_ability_is_a_likeness_s_own() =>
        Assert.That(string.Join("\n", Assert.Throws<ContentException>(() => Load(Json(Alike, "\"t.second\"")))!.Errors), Does.Contain("is cast by a likeness"));

    [TestCase("""{ "type": "Likeness", "count": 0, "duration": 3 }""", "count must be 1 to 2")]
    [TestCase("""{ "type": "Likeness", "count": 3, "duration": 3 }""", "count must be 1 to 2")]
    [TestCase("""{ "type": "Likeness", "duration": 0 }""", "duration must be positive")]
    [TestCase("""{ "type": "Trade" }""", "costs nothing", ", \"secret\": true, \"cost\": 5")]
    [TestCase("""{ "type": "Trade" }""", "takes no time", ", \"secret\": true, \"castTime\": 0.1")]
    public void An_ability_that_would_give_her_away_is_refused(string effect, string error, string more = "")
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        string json = $$"""{ "schema": 1, "abilities": [ { "id": "t.x", "targeting": { "type": "Self" }, "cooldown": 1{{more}}, "effects": [ {{effect}} ] } ] }""";
        Assert.That(string.Join("\n", Assert.Throws<ContentException>(() => AbilityLibrary.Load(json, registry))!.Errors), Does.Contain(error));
    }

    [TestCase("\"health\": 0.8,", "")]
    [TestCase("\"health\": 0.6", "\"size\": 1")]
    [TestCase("\"health\": 0.6", "\"health\": 1.2")]
    [TestCase("\"health\": 0.8", "\"health\": -0.8")]
    [TestCase("\"health\": 0.8", "\"health\": 1.8")]
    public void A_health_is_said_for_every_body_or_for_none(string was, string now) =>
        Assert.That(() => Load(Json(Apart.Replace(was, now))), Throws.TypeOf<ContentException>().With.Message.Contains("health"));
}
