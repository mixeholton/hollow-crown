using System;
using System.Linq;
using System.Reflection;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Items;

/// <summary>Life steal, what makes healing less, and what grows with duels (the owner's wish of 2026-12-30).</summary>
public class StealingTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private const int Second = SimInfo.TicksPerSecond;
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    private MatchSession _s = null!;
    private Unit _me = null!, _foe = null!;

    [SetUp]
    public void SetUp() => Play("grael", "quill");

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

    /// <summary>Held and worn, as bought.</summary>
    private void Hold(Unit who, int slot, string id)
    {
        ModifierSource source = _s.World.NewModifierSource();
        typeof(Inventory).GetMethod("Put", Any)!.Invoke(who.Regalia, new object[] { slot, Piece(id), source, _s.World.Tick });
        RegaliaGrowth.Wear(who, Piece(id), source, 0);
        for (int b = 0; b < Unit.MaxBodies; b++) if (who.BodyAt(b) is Unit body) Set(body, body.MaxHealth);
    }

    private static void Set(Unit u, float health) => typeof(Unit).GetProperty(nameof(Unit.Health))!.GetSetMethod(true)!.Invoke(u, new object[] { health });
    private void Hurt(Unit u, float left) => Set(u, u.MaxHealth * left);

    private void Run(double seconds)
    {
        for (int t = 0; t < (int)Math.Round(seconds * Second); t++) _s.Match.Step();
    }

    private float Deal(Unit source, Unit target, float amount, string ability = "") => _s.World.Combat.Deal(source, target, DamageType.True, amount, ability).HealthLost;

    // ---------------------------------------------------------------- life steal

    [TestCase("butchers_cleaver", 0.12f, 0f)]
    [TestCase("crimson_chalice", 0f, 0.12f)]
    [TestCase("bloodletters_basin", 0.1f, 0.1f)]
    public void A_piece_that_steals_gives_a_share_of_what_is_taken_back(string piece, float attack, float ability)
    {
        Hold(_me, 0, piece);
        Hurt(_me, 0.5f);
        float before = _me.Health;
        Deal(_me, _foe, 100f);
        Assert.That(_me.Health - before, Is.EqualTo(100f * attack).Within(0.01f), "an attack");
        before = _me.Health;
        Deal(_me, _foe, 100f, "grael.anything");
        Assert.That(_me.Health - before, Is.EqualTo(100f * ability).Within(0.01f), "an ability");
    }

    [Test]
    public void Two_that_steal_steal_together_but_only_blood_and_from_the_living_not_from_walls()
    {
        Hold(_me, 0, "butchers_cleaver");
        Hold(_me, 1, "leech_jar");
        Hurt(_me, 0.5f);
        float before = _me.Health;
        Deal(_me, _foe, 100f);
        Assert.That(_me.Health - before, Is.EqualTo(17f).Within(0.01f));
        _foe.Shields.Add(_s.World.NewModifierSource(), 60f, _s.World.Tick + 300);
        before = _me.Health;
        Deal(_me, _foe, 100f);
        Assert.That(_me.Health - before, Is.EqualTo(0.17f * 40f).Within(0.01f), "a shield has no blood");
        Unit wall = null!;
        foreach (Unit u in _s.World.Units) if (u.Role == UnitRole.Structure && u.Team == TeamId.Team2 && !u.IsInvulnerable) wall = u;
        before = _me.Health;
        Assert.That(Deal(_me, wall, 100f), Is.GreaterThan(0f));
        Assert.That(_me.Health, Is.EqualTo(before));
        Hurt(_foe, 0.01f);
        float left = _foe.Health;
        Deal(_me, _foe, 1000f);
        Assert.That(_me.Health - before, Is.EqualTo(0.17f * left).Within(0.01f), "no more than there was to take");
    }

    [Test]
    public void What_it_steals_comes_on_top_of_what_a_bloodletter_takes_by_herself()
    {
        Play("lenore", "quill");
        Hold(_me, 0, "butchers_cleaver");
        Hurt(_me, 0.5f);
        float before = _me.Health;
        Deal(_me, _foe, 100f);
        Assert.That(_me.Health - before, Is.EqualTo(100f * (_me.Leech + 0.12f)).Within(0.01f));
    }

    // ---------------------------------------------------------------- against healing

    [TestCase("rusty_nail")]
    [TestCase("rusted_saw")]
    [TestCase("wormwood_censer")]
    [TestCase("salt_and_vinegar")]
    public void Whoever_it_harms_is_healed_less_for_three_seconds(string piece)
    {
        Hold(_me, 0, piece);
        Hurt(_foe, 0.3f);
        Assert.That(_s.World.Combat.Heal(_foe, _foe, 50f), Is.EqualTo(50f).Within(0.01f), "not before");
        Deal(_me, _foe, 1f, "grael.anything");
        Assert.That((_foe.Fester.IsActive, _foe.Fester.Until), Is.EqualTo((true, _s.World.Tick + 90)));
        Assert.That(_s.World.Combat.Heal(_foe, _foe, 50f), Is.EqualTo(30f).Within(0.01f));
        Run(1);
        Deal(_me, _foe, 1f);
        Run(2.9);
        Assert.That(_foe.Fester.IsActive, Is.True, "anew with every harm");
        Run(0.2);
        Assert.That(_foe.Fester.IsActive, Is.False);
        Assert.That(_s.World.Combat.Heal(_foe, _foe, 50f), Is.EqualTo(50f).Within(0.01f));
        Assert.That(_me.Fester.IsActive, Is.False, "never its own");
    }

    [Test]
    public void It_makes_every_kind_of_healing_less_the_mending_and_the_rally_too()
    {
        _foe.Stats.SetBase(StatId.HealthRegen, 30f);
        Hold(_foe, 0, "last_ember");
        Hurt(_foe, 0.5f);
        float before = _foe.Health;
        Run(1);
        float whole = _foe.Health - before;
        Hold(_me, 0, "rusty_nail");
        Hurt(_foe, 0.5f);
        Deal(_me, _foe, 1f);
        before = _foe.Health;
        Run(1);
        Assert.That(_foe.Health - before, Is.EqualTo(0.6f * whole).Within(0.05f), "what mends it by itself");
        _foe.Stats.SetBase(StatId.HealthRegen, 0f);
        Run(4);
        Hurt(_foe, 0.2f);
        Deal(_me, _foe, 1f);
        before = _foe.Health;
        Run(2);
        Assert.That((_foe.Health - before) / _foe.MaxHealth, Is.EqualTo(0.6f * 0.15f).Within(0.003f), "half a rally");
    }

    [TestCase("thorn_collar")]
    [TestCase("briar_mail")]
    public void One_that_festers_back_does_it_to_whoever_strikes_with_an_attack(string piece)
    {
        Hold(_me, 0, piece);
        Deal(_foe, _me, 1f, "quill.anything");
        Assert.That(_foe.Fester.IsActive, Is.False, "an ability does not touch the thorns");
        Deal(_me, _foe, 1f);
        Assert.That(_foe.Fester.IsActive, Is.False, "nor do they reach out");
        Deal(_foe, _me, 1f);
        Assert.That((_foe.Fester.Share, _me.Fester.Share), Is.EqualTo((0.4f, 0f)));
    }

    [Test]
    public void It_is_over_with_death_and_counts_for_nobody_but_Claimants()
    {
        Hold(_me, 0, "rusty_nail");
        Deal(_me, _foe, 1f);
        Deal(_me, _foe, 100000f);
        Assert.That(_foe.IsDead, Is.True);
        _s.Match.Step();
        Assert.That(_foe.Fester.IsActive, Is.False);
        Unit levy = Levy();
        Deal(_me, levy, 1f);
        Assert.That(levy.Fester.IsActive, Is.False);
        Hold(_me, 1, "briar_mail");
        Deal(levy, _me, 1f);
        Assert.That(levy.Fester.IsActive, Is.False);
    }

    private Unit Levy()
    {
        for (int t = 0; t < 90 * Second; t++)
        {
            foreach (Unit u in _s.World.Units) if (u.Brain.Kind == BrainKind.Levy && u.Team == TeamId.Team2) return u;
            _s.Match.Step();
        }
        throw new InvalidOperationException("no Levy came");
    }

    [Test]
    public void The_worse_of_two_counts_until_the_later_is_over()
    {
        var fester = new FesterState();
        void Catch(float share, long until) => typeof(FesterState).GetMethod("Catch", Any)!.Invoke(fester, new object[] { share, until });
        void Pass(long tick) => typeof(FesterState).GetMethod("Pass", Any)!.Invoke(fester, new object[] { tick });
        Catch(0.4f, 100);
        Catch(0.2f, 120);
        Assert.That((fester.Share, fester.Until, fester.Left), Is.EqualTo((0.4f, 120L, 0.6f)));
        Catch(0.5f, 110);
        Assert.That((fester.Share, fester.Until), Is.EqualTo((0.5f, 120L)));
        Pass(119);
        Assert.That(fester.IsActive, Is.True);
        Pass(120);
        Assert.That((fester.IsActive, fester.Until, fester.Left), Is.EqualTo((false, 0L, 1f)));
    }

    [Test]
    public void All_the_bodies_of_one_heal_less_together()
    {
        Play("quill", "odo");
        Hold(_me, 0, "rusty_nail");
        Unit fen = _foe.BodyAt(1)!;
        Hurt(_foe, 0.5f);
        Hurt(fen, 0.5f);
        Deal(_me, fen, 1f);
        Assert.That((_foe.Fester.Share, fen.Fester.Share), Is.EqualTo((0.4f, 0.4f)));
        Assert.That((_s.World.Combat.Heal(_foe, _foe, 50f), _s.World.Combat.Heal(_foe, fen, 50f)), Is.EqualTo((30f, 30f)).Using<(float, float)>((a, b) => MathF.Abs(a.Item1 - b.Item1) + MathF.Abs(a.Item2 - b.Item2) < 0.01f));
    }

    // ---------------------------------------------------------------- duels

    [Test]
    public void A_hide_grows_with_every_duel_given_or_taken_once_in_eight_seconds()
    {
        Hold(_me, 0, "patchwork_hide");
        float health = _me.MaxHealth;
        Deal(_foe, _me, 1f, "quill.anything");
        Assert.That((_me.Regalia.Grown(0), _me.MaxHealth), Is.EqualTo((1, health + 10f)));
        Deal(_me, _foe, 1f);
        Deal(_foe, _me, 1f);
        Run(7.9);
        Deal(_me, _foe, 1f);
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(1), "not so soon again");
        Run(0.2);
        Deal(_me, _foe, 1f);
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(2));
        Assert.That(_foe.Regalia.DuelReadyAt, Is.Zero, "who holds nothing of the kind has no clock");
        Run(8.1);
        Deal(_me, Levy(), 1f);
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(2), "a Levy is no duel");
    }

    [Test]
    public void It_is_all_part_of_the_state()
    {
        long Hash() => (long)new StateHasher().Hash(_s.World);
        Hold(_me, 0, "rusty_nail");
        Hold(_me, 1, "patchwork_hide");
        long before = Hash();
        typeof(FesterState).GetMethod("Catch", Any)!.Invoke(_foe.Fester, new object[] { 0.4f, 100L });
        long festers = Hash();
        typeof(FesterState).GetMethod("Catch", Any)!.Invoke(_foe.Fester, new object[] { 0.4f, 101L });
        long longer = Hash();
        typeof(FesterState).GetMethod("Catch", Any)!.Invoke(_foe.Fester, new object[] { 0.5f, 101L });
        long worse = Hash();
        typeof(Inventory).GetProperty("DuelReadyAt")!.GetSetMethod(true)!.Invoke(_me.Regalia, new object[] { 7L });
        Assert.That(new[] { before, festers, longer, worse, Hash() }, Is.Unique);
    }

    // ---------------------------------------------------------------- content

    [TestCase("\"kind\": \"blade\", \"festers\": 0.7", "festers and festersBack are shares")]
    [TestCase("\"kind\": \"guard\", \"festersBack\": -0.1", "festers and festersBack are shares")]
    [TestCase("\"kind\": \"draught\", \"lastsSeconds\": 9, \"festers\": 0.4", "only what is held in a slot rests, rallies, festers, bites or has brawn")]
    [TestCase("\"kind\": \"draught\", \"lastsSeconds\": 9, \"festersBack\": 0.4", "only what is held in a slot rests, rallies, festers, bites or has brawn")]
    public void Content_that_festers_wrongly_is_refused(string rest, string error)
    {
        string json = "{ \"schema\": 2, \"shop\": { \"range\": 5, \"sellRefund\": 0.5 }, \"regalia\": [ { \"id\": \"a\", \"cost\": 100, \"stats\": { \"armor\": 1 }, " + rest + " } ] }";
        Assert.That(Assert.Throws<ContentException>(() => RegaliaCatalogue.Load(json))!.Errors, Has.Some.Contain(error));
    }

    [Test]
    public void There_is_a_way_to_steal_to_fester_and_to_grow_for_every_buyer()
    {
        foreach (AdviceWay way in new[] { AdviceWay.Strikes, AdviceWay.Festers, AdviceWay.Steals, AdviceWay.Grows, AdviceWay.Saves })
            foreach (Buyer buyer in Enum.GetValues<Buyer>())
            {
                Assert.That(Content.Regalia.Ways.For(way, buyer), Is.Not.Empty, $"{way} for {buyer}");
                foreach (RegaliaDefinition piece in Content.Regalia.Ways.For(way, buyer)) Assert.That(piece.Cost, Is.GreaterThanOrEqualTo(2000), piece.Id);
            }
    }

    private static string WithWays(string ways) => "{ \"schema\": 2, \"shop\": { \"range\": 5, \"sellRefund\": 0.5 }, \"regalia\": [ { \"id\": \"a\", \"kind\": \"part\", \"cost\": 100, \"stats\": { \"armor\": 1 } }, { \"id\": \"b\", \"kind\": \"aid\", \"cost\": 200, \"buildsFrom\": [\"a\"], \"festers\": 0.4 } ], \"ways\": { " + ways + " } }";

    [TestCase("\"wanders\": { \"blade\": [\"b\"] }", "\"wanders\" is no way")]
    [TestCase("\"guards\": { \"blade\": [\"b\"] }", "\"guards\" is no way")]
    [TestCase("\"pierces\": { \"blade\": [\"b\"] }", "\"pierces\" is no way")]
    [TestCase("\"festers\": { \"cook\": [\"b\"] }", "\"cook\" is no buyer")]
    [TestCase("\"festers\": { \"blade\": [\"c\"] }", "no regalia 'c'")]
    [TestCase("\"festers\": { \"blade\": [\"a\"] }", "'a' does not go that way")]
    [TestCase("\"steals\": { \"blade\": [\"b\"] }", "'b' does not go that way")]
    public void A_way_that_leads_nowhere_is_refused(string ways, string error) =>
        Assert.That(Assert.Throws<ContentException>(() => RegaliaCatalogue.Load(WithWays(ways)))!.Errors, Has.Some.Contain(error));

    [Test]
    public void A_good_way_is_read() =>
        Assert.That(RegaliaCatalogue.Load(WithWays("\"festers\": { \"blade\": [\"b\"] }")).Ways.For(AdviceWay.Festers, Buyer.Blade).Single().Id, Is.EqualTo("b"));

    [TestCase("butchers_cleaver", RegaliaUse.Damage | RegaliaUse.Health | RegaliaUse.LifeSteal)]
    [TestCase("hangmans_tally", RegaliaUse.Damage | RegaliaUse.Haste | RegaliaUse.Grows)]
    [TestCase("briar_mail", RegaliaUse.Armor | RegaliaUse.Health | RegaliaUse.Healing | RegaliaUse.AntiHealing)]
    [TestCase("wormwood_censer", RegaliaUse.Power | RegaliaUse.Haste | RegaliaUse.Mana | RegaliaUse.AntiHealing)]
    [TestCase("last_ember", RegaliaUse.Armor | RegaliaUse.Resist | RegaliaUse.Health | RegaliaUse.Healing)]
    [TestCase("twin_stilettos", RegaliaUse.Damage | RegaliaUse.AttackSpeed | RegaliaUse.Speed)]
    [TestCase("gate_breaker", RegaliaUse.Damage | RegaliaUse.Pierce)]
    [TestCase("banked_hearth", RegaliaUse.Health | RegaliaUse.Healing)]
    [TestCase("watch_candle", RegaliaUse.None)]
    public void A_piece_is_for_all_it_gives(string piece, RegaliaUse uses) => Assert.That(RegaliaUses.Of(Piece(piece)), Is.EqualTo(uses));

    [Test]
    public void Every_use_has_pieces_enough_to_choose_from()
    {
        foreach (RegaliaUse use in Enum.GetValues<RegaliaUse>().Where(u => u != RegaliaUse.None))
        {
            int n = Enumerable.Range(0, Content.Regalia.Count).Count(i => (RegaliaUses.Of(Content.Regalia[i]) & use) != 0);
            Assert.That(n, Is.GreaterThanOrEqualTo(2), $"{use}: {n}");
        }
        Assert.That(Enum.GetValues<RegaliaUse>().Length - 1, Is.EqualTo(RegaliaUses.Count));
    }
}
