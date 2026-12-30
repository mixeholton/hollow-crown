using System;
using System.Linq;
using System.Reflection;
using HollowCrown.Client;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Items;

/// <summary>Much health, what makes strength of it, and what works against it (the owner's wish of 2026-12-30).</summary>
public class BigHealthTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private const int Second = SimInfo.TicksPerSecond;
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private MatchSession _s = null!;
    private Unit _me = null!, _foe = null!;

    [SetUp]
    public void SetUp() => Play("brakka", "quill");

    private void Play(string who, string foe)
    {
        _s = MatchFactory.Create(Content, new MatchConfig { Team1 = new[] { "claimant." + who }, Team2 = new[] { "claimant." + foe } });
        (_me, _foe) = (_s.Team1[0], _s.Team2[0]);
        _s.Match.Step();
        foreach (Unit u in new[] { _me, _foe })
        {
            for (int b = 0; b < Unit.MaxBodies; b++) if (u.BodyAt(b) is Unit body) body.Position = new Vec2((u == _me ? 12f : 30f) + b, 77f);
            u.Stats.SetBase(StatId.HealthRegen, 0f);
        }
    }

    private static RegaliaDefinition Piece(string id) => Content.Regalia.Get("regalia." + id);
    private static void Set(Unit u, float health) => typeof(Unit).GetProperty(nameof(Unit.Health))!.GetSetMethod(true)!.Invoke(u, new object[] { health });
    private void Run(double seconds) { for (int t = 0; t < (int)Math.Round(seconds * Second); t++) _s.Match.Step(); }

    /// <summary>Held and worn, as bought.</summary>
    private void Hold(Unit who, int slot, string id)
    {
        ModifierSource source = _s.World.NewModifierSource();
        typeof(Inventory).GetMethod("Put", Any)!.Invoke(who.Regalia, new object[] { slot, Piece(id), source, _s.World.Tick });
        RegaliaGrowth.Wear(who, Piece(id), source, 0);
        for (int b = 0; b < Unit.MaxBodies; b++) if (who.BodyAt(b) is Unit body) Set(body, body.MaxHealth);
    }

    private float Deal(Unit source, Unit target, float amount, string ability = "", DamageType type = DamageType.True) => _s.World.Combat.Deal(source, target, type, amount, ability).HealthLost;
    private float Of(Unit u, StatId stat) => u.Stats.Get(stat);

    // ---------------------------------------------------------------- the King's Portion

    [Test]
    public void The_king_s_portion_comes_to_nearly_two_thousand_health_in_a_quarter_of_an_hour()
    {
        RegaliaDefinition piece = Piece("kings_portion");
        typeof(Unit).GetProperty(nameof(Unit.Experience))!.GetSetMethod(true)!.Invoke(_me, new object[] { 0f });
        HollowCrown.Sim.Economy.EconomySystem.GrantExperience(_me, HollowCrown.Sim.Economy.Progression.TotalExperienceFor(18));
        Hold(_me, 1, "dungeon_plate");
        float without = Of(_me, StatId.MaxHealth);
        Hold(_me, 0, "kings_portion");
        float first = Of(_me, StatId.MaxHealth) - without;
        Assert.That(first, Is.EqualTo(500f + 0.12f * (without + 500f)).Within(0.1f), "a share of all of it, its own too");
        Run(14 * 60 + 1);
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(piece.GrowsMost));
        Assert.That(Of(_me, StatId.MaxHealth) - without, Is.EqualTo(first + 14 * 50 * 1.12f).Within(0.1f).And.InRange(1500f, 2000f));
    }

    // ---------------------------------------------------------------- the Quarryman's Yoke

    [Test]
    public void The_yoke_makes_strength_of_health_wherever_it_comes_from()
    {
        float damage = Of(_me, StatId.AttackDamage), power = Of(_me, StatId.AbilityPower);
        Hold(_me, 0, "quarrymans_yoke");
        void Is_a_share(string because)
        {
            float gives = 0.015f * Of(_me, StatId.MaxHealth);
            Assert.That((Of(_me, StatId.AttackDamage) - damage, Of(_me, StatId.AbilityPower) - power), Is.EqualTo((gives, 2f * gives)).Using<(float, float)>((a, b) => Math.Abs(a.Item1 - b.Item1) + Math.Abs(a.Item2 - b.Item2) < 0.01f), because);
        }
        Is_a_share("its own too, at once");
        float before = Of(_me, StatId.AttackDamage);
        ModifierSource more = _s.World.NewModifierSource();
        _me.Stats.AddModifier(new StatModifier(StatId.MaxHealth, ModifierKind.Flat, 1000f, more));
        _s.Match.Step();
        Is_a_share("whatever gives it");
        Assert.That(Of(_me, StatId.AttackDamage) - before, Is.EqualTo(15f).Within(0.01f));
        _me.Stats.RemoveSource(more);
        _s.Match.Step();
        Is_a_share("and when it is gone");
        Assert.That(Of(_me, StatId.AttackDamage), Is.EqualTo(before).Within(0.01f));
        float health = _me.Health;
        Run(1);
        Assert.That(_me.Health, Is.EqualTo(health), "weighing takes none of it");
    }

    [Test]
    public void The_yoke_goes_with_all_it_gave_and_an_undone_sale_brings_it_back()
    {
        float damage = Of(_me, StatId.AttackDamage), power = Of(_me, StatId.AbilityPower);
        _me.Position = _s.World.Shop!.ShopOf(_me.Team);
        Hold(_me, 0, "quarrymans_yoke");
        Run(0.1);
        float with = Of(_me, StatId.AttackDamage);
        _s.World.Commands.Enqueue(Command.Sell(_me.Id, 0));
        _s.Match.Step();
        Assert.That((Of(_me, StatId.AttackDamage), Of(_me, StatId.AbilityPower)), Is.EqualTo((damage, power)));
        _s.World.Commands.Enqueue(Command.Undo(_me.Id));
        _s.Match.Step();
        _s.Match.Step();
        Assert.That(Of(_me, StatId.AttackDamage), Is.EqualTo(with).Within(0.01f));
    }

    [Test]
    public void One_that_grows_as_well_loses_nothing_by_being_weighed()
    {
        const string json = """{ "schema": 2, "shop": { "range": 5, "sellRefund": 0.5 }, "regalia": [ { "id": "a", "kind": "guard", "cost": 100, "brawn": 0.01, "stats": { "armor": 1 }, "grows": { "with": "falls", "most": 5, "stats": { "maxHealth": 100 } } } ] }""";
        RegaliaDefinition piece = RegaliaCatalogue.Load(json)[0];
        float health = Of(_me, StatId.MaxHealth), damage = Of(_me, StatId.AttackDamage);
        ModifierSource source = _s.World.NewModifierSource();
        typeof(Inventory).GetMethod("Put", Any)!.Invoke(_me.Regalia, new object[] { 0, piece, source, _s.World.Tick });
        RegaliaGrowth.Wear(_me, piece, source, 0);
        RegaliaGrowth.Count(_me, GrowsWith.Falls);
        RegaliaGrowth.Count(_me, GrowsWith.Falls);
        Run(0.1);
        Assert.That((Of(_me, StatId.MaxHealth), Of(_me, StatId.AttackDamage) - damage), Is.EqualTo((health + 200f, 0.01f * (health + 200f))).Using<(float, float)>((a, b) => Math.Abs(a.Item1 - b.Item1) + Math.Abs(a.Item2 - b.Item2) < 0.01f));
    }

    [Test]
    public void Weighing_allocates_nothing()
    {
        Hold(_me, 0, "quarrymans_yoke");
        MethodInfo tick = typeof(Brawn).GetMethod("Tick", BindingFlags.Static | BindingFlags.NonPublic)!;
        var weigh = (Action<Unit>)tick.CreateDelegate(typeof(Action<Unit>));
        weigh(_me);
        float health = _me.Stats.GetBase(StatId.MaxHealth);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) { _me.Stats.SetBase(StatId.MaxHealth, health + i % 2); weigh(_me); }
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    // ---------------------------------------------------------------- against much health

    [Test]
    public void The_flensing_knife_takes_a_share_of_max_health_with_every_attack()
    {
        Hold(_me, 0, "flensing_knife");
        float share = 0.03f * _foe.MaxHealth;
        for (int i = 0; i < 3; i++) Assert.That(Deal(_me, _foe, 10f), Is.EqualTo(10f + share).Within(0.01f), "of the whole, however little is left");
        Assert.That(Deal(_me, _foe, 10f, "brakka.anything"), Is.EqualTo(10f).Within(0.01f), "attacks only");
        Hold(_foe, 0, "kings_portion");
        Assert.That(Deal(_me, _foe, 10f), Is.EqualTo(10f + 0.03f * _foe.MaxHealth).Within(0.01f), "the more there is, the more it takes");
        Assert.That(0.03f * _foe.MaxHealth, Is.GreaterThan(share + 15f));
        Set(_foe, _foe.MaxHealth);
        float armor = CombatService.Mitigation(Of(_foe, StatId.Armor));
        Assert.That(armor, Is.LessThan(0.9f));
        Assert.That(Deal(_me, _foe, 10f, "", DamageType.Physical), Is.EqualTo((10f + 0.03f * _foe.MaxHealth) * armor).Within(0.05f), "armor keeps some of it off");
    }

    [Test]
    public void The_cauldron_bites_with_abilities_once_in_three_seconds_and_all_that_one_strikes_together()
    {
        _s = MatchFactory.Create(Content, new MatchConfig { Team1 = new[] { "claimant.quill", "claimant.wren", "claimant.ilse" }, Team2 = new[] { "claimant.brakka", "claimant.grael", "claimant.kesh" } });
        _s.Match.Step();
        (_me, _foe) = (_s.Team1[0], _s.Team2[0]);
        Unit other = _s.Team2[1];
        foreach (Unit u in new[] { _foe, other }) (u.Position, _) = (new Vec2(30f, 77f), 0);
        Hold(_me, 0, "rendering_cauldron");
        Assert.That(Deal(_me, _foe, 10f), Is.EqualTo(10f).Within(0.01f), "not with attacks");
        Assert.That(Deal(_me, _foe, 10f, "quill.blot"), Is.EqualTo(10f + 0.04f * _foe.MaxHealth).Within(0.01f));
        Assert.That(Deal(_me, other, 10f, "quill.blot"), Is.EqualTo(10f + 0.04f * other.MaxHealth).Within(0.01f), "in the same tick");
        Assert.That(_me.Regalia.BitesFrom(0), Is.EqualTo(_s.World.Tick + 90));
        for (int t = 0; t < 89; t++) _s.Match.Step();
        Assert.That(Deal(_me, _foe, 10f, "quill.blot"), Is.EqualTo(10f).Within(0.01f), "not yet");
        _s.Match.Step();
        Assert.That(Deal(_me, _foe, 10f, "quill.blot"), Is.EqualTo(10f + 0.04f * _foe.MaxHealth).Within(0.01f));
    }

    [Test]
    public void The_steelyard_weighs_one_attack_in_four_seconds()
    {
        Hold(_me, 0, "steelyard");
        Assert.That(Deal(_me, _foe, 1f, "brakka.anything"), Is.EqualTo(1f).Within(0.01f));
        Assert.That(Deal(_me, _foe, 1f), Is.EqualTo(1f + 0.06f * _foe.MaxHealth).Within(0.01f));
        _s.Match.Step();
        Assert.That(Deal(_me, _foe, 1f), Is.EqualTo(1f).Within(0.01f));
        Hold(_me, 1, "flensing_knife");
        Assert.That(Deal(_me, _foe, 1f), Is.EqualTo(1f + 0.03f * _foe.MaxHealth).Within(0.01f), "each by its own time");
        Hold(_me, 0, "steelyard");
        Assert.That(Deal(_me, _foe, 1f), Is.EqualTo(1f + 0.09f * _foe.MaxHealth).Within(0.01f), "both; a new one waits for nothing");
    }

    [Test]
    public void Of_a_monster_it_takes_little_and_of_a_levy_a_wall_or_a_friend_nothing_more()
    {
        Hold(_me, 0, "flensing_knife");
        Unit wall = null!;
        foreach (Unit u in _s.World.Units) if (u.Role == UnitRole.Structure && u.Team == TeamId.Team2 && !u.IsInvulnerable) wall = u;
        Hold(_me, 1, "steelyard");
        Assert.That(Deal(_me, wall, 10f), Is.EqualTo(10f).Within(0.01f));
        Assert.That(_me.Regalia.BitesFrom(1), Is.Zero, "nor is anything spent on it");
        while (_s.World.Tick < 120 * Second) _s.Match.Step();
        Unit levy = null!, small = null!, great = null!;
        foreach (Unit u in _s.World.Units)
        {
            if (u.Role == UnitRole.Expendable && u.Team == TeamId.Team2 && u.Brain.Kind == BrainKind.Levy) levy = u;
            if (u.Brain.Kind != BrainKind.Monster || u.IsDead) continue;
            if (small == null || u.MaxHealth < small.MaxHealth) small = u;
            if (great == null || u.MaxHealth > great.MaxHealth) great = u;
        }
        Assert.That(levy, Is.Not.Null);
        Assert.That(0.03f * great.MaxHealth, Is.GreaterThan(Biting.MostOfMonsters), "one it would take more of");
        Assert.That(0.06f * small.MaxHealth, Is.LessThan(Biting.MostOfMonsters), "and one of which it takes the whole share");
        Assert.That(Deal(_me, levy, 10f), Is.EqualTo(10f).Within(0.01f));
        Assert.That(Deal(_me, great, 10f), Is.EqualTo(10f + 2 * Biting.MostOfMonsters).Within(0.01f), "each no more than that");
        Assert.That(Deal(_me, small, 1f), Is.EqualTo(1f + 0.09f * small.MaxHealth).Within(0.01f));
        Assert.That(Deal(_foe, _me, 10f), Is.EqualTo(10f).Within(0.01f), "whoever holds none");
    }

    [Test]
    public void A_likeness_bites_nobody()
    {
        Play("sidony", "quill");
        Hold(_me, 0, "flensing_knife");
        Unit likeness = _me.BodyAt(1)!;
        Assert.That(likeness.IsLikeness, Is.True);
        MethodInfo of = typeof(Biting).GetMethod("Of", BindingFlags.Static | BindingFlags.NonPublic)!;
        Assert.That(of.Invoke(null, new object[] { likeness, _foe, true, _s.World.Tick }), Is.Zero);
        Assert.That(of.Invoke(null, new object[] { _me, _foe, true, _s.World.Tick }), Is.EqualTo(0.03f * _foe.MaxHealth).Within(0.01f));
        Assert.That(of.Invoke(null, new object[] { _me, _me, true, _s.World.Tick }), Is.Zero);
    }

    [Test]
    public void When_it_bit_is_part_of_the_state_and_goes_with_the_piece()
    {
        Hold(_me, 2, "steelyard");
        ulong before = new StateHasher().Hash(_s.World);
        Assert.That((bool)typeof(Inventory).GetMethod("Bite", Any)!.Invoke(_me.Regalia, new object[] { 2, 120L, _s.World.Tick })!, Is.True);
        Assert.That(new StateHasher().Hash(_s.World), Is.Not.EqualTo(before));
        typeof(Inventory).GetMethod("Take", Any)!.Invoke(_me.Regalia, new object[] { 2 });
        Assert.That(_me.Regalia.BitesFrom(2), Is.Zero);
    }

    // ---------------------------------------------------------------- content and words

    [TestCase("\"brawn\": 0.06", "brawn is a share of max health, up to 0.05")]
    [TestCase("\"brawn\": -0.01", "brawn is a share of max health, up to 0.05")]
    [TestCase("\"bites\": { \"share\": 0.03 }", "with")]
    [TestCase("\"bites\": { \"with\": \"nothing\", \"share\": 0.03 }", "with must say what it bites with")]
    [TestCase("\"bites\": { \"with\": \"attacks\", \"share\": 0.11 }", "share is one of max health, up to 0.1")]
    [TestCase("\"bites\": { \"with\": \"attacks\", \"share\": 0 }", "share is one of max health, up to 0.1")]
    [TestCase("\"bites\": { \"with\": \"attacks\", \"share\": 0.03, \"everySeconds\": -1 }", "everySeconds must be from 0 to 60")]
    [TestCase("\"bites\": { \"with\": \"attacks\", \"share\": 0.03, \"everySeconds\": 61 }", "everySeconds must be from 0 to 60")]
    [TestCase("\"bites\": { \"with\": \"attacks\", \"share\": 0.03, \"teeth\": 2 }", "teeth")]
    [TestCase("\"kind\": \"draught\", \"lastsSeconds\": 9, \"brawn\": 0.01", "only what is held in a slot")]
    [TestCase("\"kind\": \"draught\", \"lastsSeconds\": 9, \"bites\": { \"with\": \"both\", \"share\": 0.03 }", "only what is held in a slot")]
    public void Content_that_bites_wrongly_is_refused(string rest, string error)
    {
        string json = "{ \"schema\": 2, \"shop\": { \"range\": 5, \"sellRefund\": 0.5 }, \"regalia\": [ { \"id\": \"a\", \"cost\": 100, \"stats\": { \"armor\": 1 }, " + rest + " } ] }";
        Assert.That(Assert.Throws<ContentException>(() => RegaliaCatalogue.Load(json))!.Errors, Has.Some.Contain(error));
    }

    [TestCase("flensing_knife", "your attack takes 3% of its target's max health besides, of a monster at most 30")]
    [TestCase("rendering_cauldron", "once in 3 s your ability takes 4% of its target's max health besides, of a monster at most 30")]
    [TestCase("steelyard", "once in 4 s your attack takes 6% of its target's max health besides, of a monster at most 30")]
    [TestCase("quarrymans_yoke", "1.5% of your max health is attack damage, and 3% ability power")]
    [TestCase("kings_portion", "+12% max health")]
    public void The_shop_says_what_they_do(string piece, string line) => Assert.That(HudText.Stats(Piece(piece)).Split('\n'), Has.One.EqualTo(line));

    [Test]
    public void Each_stands_where_it_is_of_use()
    {
        string With(RegaliaUse use) => string.Join(" ", Enumerable.Range(0, Content.Regalia.Count).Select(i => Content.Regalia[i]).Where(p => (RegaliaUses.Of(p) & use) != 0).Select(p => p.Id.Substring(8)));
        Assert.That(With(RegaliaUse.AntiHealth), Is.EqualTo("flensing_knife rendering_cauldron steelyard"));
        Assert.That(With(RegaliaUse.Damage), Does.Contain("quarrymans_yoke"));
        Assert.That(With(RegaliaUse.Power), Does.Contain("quarrymans_yoke"));
        Assert.That((RegaliaWays.Goes(Piece("flensing_knife"), AdviceWay.Strikes), RegaliaWays.Goes(Piece("flensing_knife"), AdviceWay.Bites)), Is.EqualTo((false, true)), "a way of its own");
        Assert.That(ShopText.Use(RegaliaUse.AntiHealth), Is.EqualTo("Anti-health"));
        Assert.That(string.Join(" ", Enumerable.Range(0, Content.Regalia.Count).Select(i => Content.Regalia[i]).Where(ShopText.IsOnHealthShelf).Select(p => p.Id.Substring(8))),
            Is.EqualTo("flensing_knife rendering_cauldron kings_portion quarrymans_yoke steelyard"), "one shelf for all five, one line of it");
        Assert.That(HudText.Name("regalia.kings_portion") + HudText.Name("regalia.quarrymans_yoke"), Is.EqualTo("King's PortionQuarryman's Yoke"));
    }
}
