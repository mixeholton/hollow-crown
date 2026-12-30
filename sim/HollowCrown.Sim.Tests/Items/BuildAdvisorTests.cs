using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Items;

/// <summary>What is best for a Claimant in this match: its own build, bent to the enemies.</summary>
public class BuildAdvisorTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly RegaliaCatalogue Regalia = Content.Regalia;
    private static readonly BuildAdvisor Advisor = new BuildAdvisor(Regalia, Content.Claimants);
    private static readonly string[] Blades = { "kesh", "linnet", "ilse", "gawen", "grael" }, Candles = { "quill", "vesper", "ysolt", "sorrel", "blaise" };

    private readonly Muster _muster = new Muster();
    private readonly BuildAdvice _advice = new BuildAdvice();
    private ClaimantRole _role;

    [SetUp]
    public void SetUp() => _role = ClaimantRole.Solo;

    private static RegaliaDefinition Piece(string id) => Regalia.Get("regalia." + id);

    private void Foes(params string[] foes)
    {
        _muster.Clear();
        _muster.Add(new UnitId(1, 1), TeamId.Team1, "claimant.me", 0, 0, 0); // seat 0: the one advised
        for (int i = 0; i < foes.Length; i++) _muster.Add(new UnitId(i + 2, 1), TeamId.Team2, "claimant." + foes[i], 0, 0, 0);
    }

    private string Advise(string who, int level = 1, params string[] held)
    {
        var slots = new RegaliaDefinition?[Inventory.Slots];
        for (int i = 0; i < held.Length; i++) slots[i] = Piece(held[i]);
        Advisor.Advise("claimant." + who, _role, new UnitId(1, 1), TeamId.Team1, level, slots, _muster, _advice);
        return string.Join(" ", _advice.Select(p => p.Id.Substring("regalia.".Length)));
    }

    private AdviceReason Why(string piece) => _advice.Reason(_advice.PlaceOf(Piece(piece)));

    [TestCase("kesh", "boar_spear")]
    [TestCase("mordaunt", "boar_spear")]
    [TestCase("quill", "moor_lantern")]
    [TestCase("brakka", "wolf_mantle")]
    [TestCase("wren", "moor_lantern")]
    public void A_hunter_begins_with_its_piece_of_the_hunt_in_the_place_of_the_last(string who, string piece)
    {
        Foes("quill", "grael");
        string[] lane = Advise(who).Split(' ');
        _role = ClaimantRole.Jungle;
        string[] hunt = Advise(who).Split(' ');
        Assert.That((hunt[0], Why(piece), hunt.Length), Is.EqualTo((piece, AdviceReason.Hunts, lane.Length)));
        Assert.That(hunt.Skip(1).Except(lane), Is.Empty, "the rest are the build's own");
        Assert.That(lane, Has.None.EqualTo(piece));
        Assert.That(Regalia.Get("regalia." + hunt[^1]).Kind, Is.EqualTo(Regalia.Get("regalia." + lane[^1]).Kind), "the draught stays the last");
    }

    [TestCase("kesh", 1f, 1f)]
    [TestCase("gawen", 1f, 1f)]
    [TestCase("grael", 1f, 1f)]
    [TestCase("mordaunt", 0.7f, 0.9f)]
    [TestCase("brakka", 0.5f, 0.75f)]
    [TestCase("quill", 0.1f, 0.3f)]
    [TestCase("vesper", 0.1f, 0.3f)]
    [TestCase("ysolt", 0.1f, 0.3f)]
    public void What_a_Claimant_deals_is_read_from_its_abilities(string who, float least, float most) =>
        Assert.That(Advisor.PhysicalShare("claimant." + who), Is.InRange(least, most));

    [Test]
    public void The_guard_is_the_one_against_what_they_deal_and_says_so()
    {
        Foes(Blades);
        Assert.That(Advise("brakka"), Does.StartWith("iron_sabatons hollow_heart dungeon_plate royal_shroud"));
        Assert.That((Why("iron_sabatons"), Why("dungeon_plate"), Why("royal_shroud")), Is.EqualTo((AdviceReason.Physical, AdviceReason.Physical, AdviceReason.Suits)));
        Assert.That(_advice.PhysicalShare, Is.GreaterThan(0.95f));
        Assert.That(Advise("ilse"), Does.Contain("dungeon_plate").And.Not.Contain("royal_shroud"), "the one guard a Marksman has room for");

        Foes(Candles);
        Assert.That(Advise("brakka"), Does.StartWith("shrouded_boots hollow_heart royal_shroud dungeon_plate"));
        Assert.That((Why("shrouded_boots"), Why("royal_shroud"), Why("dungeon_plate")), Is.EqualTo((AdviceReason.Magic, AdviceReason.Magic, AdviceReason.Suits)));
        Assert.That(Advise("ilse"), Does.Contain("royal_shroud").And.Not.Contain("dungeon_plate"));
        Assert.That(_advice[0], Is.SameAs(Piece("courier_greaves")), "a Marksman's boots are for attacking");
    }

    [Test]
    public void The_one_who_is_ahead_weighs_more_and_is_named_and_so_does_what_they_have_bought()
    {
        Foes("kesh", "quill");
        Advise("ilse");
        float even = _advice.PhysicalShare;
        Assert.That(even, Is.InRange(0.5f, 0.7f));
        _muster.Clear();
        _muster.Add(new UnitId(1, 1), TeamId.Team1, "claimant.ilse", 9, 0, 0);
        _muster.Add(new UnitId(2, 1), TeamId.Team2, "claimant.kesh", 0, 5, 0);
        int quill = _muster.Add(new UnitId(3, 1), TeamId.Team2, "claimant.quill", 8, 0, 0);
        Assert.That(Advise("ilse"), Does.Contain("royal_shroud"));
        Assert.That((_advice.PhysicalShare < 0.45f, _advice.Loudest), Is.EqualTo((true, quill)));
        float fed = _advice.PhysicalShare;
        _muster.Hold(quill, 0, Piece("pyre_scepter"));
        Advise("ilse");
        Assert.That(_advice.PhysicalShare, Is.LessThan(fed));
        _muster.Hold(quill, 0, Piece("regicide"));
        Advise("ilse");
        Assert.That(_advice.PhysicalShare, Is.GreaterThan(fed), "blades count for the other side");
    }

    [Test]
    public void What_it_has_begun_it_ends_whatever_they_deal()
    {
        Foes(Blades);
        Assert.That(Advise("ilse", 1, "royal_shroud"), Does.Contain("royal_shroud").And.Not.Contain("dungeon_plate"));
        Assert.That(Advise("ilse", 1, "wraith_cowl"), Does.Contain("royal_shroud"), "a cowl goes into nothing else");
        Assert.That(Advise("ilse", 1, "hollow_veil"), Does.Contain("dungeon_plate"), "a veil may go into boots");
        Assert.That(Advise("brakka", 1, "shrouded_boots"), Does.StartWith("shrouded_boots"));
        Assert.That(Advise("brakka", 1, "pilgrim_boots"), Does.StartWith("iron_sabatons"));
        Assert.That(Advise("ilse", 1, "vigil_boots"), Does.StartWith("vigil_boots"), "it will not have a player buy boots twice");
        Assert.That(Advise("brakka", 1, "royal_shroud").Split(' ')[2], Is.EqualTo("royal_shroud"), "of the two, the one it has stands first");
    }

    [Test]
    public void One_that_keeps_falling_is_told_to_stay_alive_first()
    {
        void Fallen(int kills, int deaths, int assists)
        {
            _muster.Clear();
            _muster.Add(new UnitId(1, 1), TeamId.Team1, "claimant.ilse", kills, deaths, assists);
            foreach (string foe in Blades) _muster.Add(new UnitId(_muster.Count + 2, 1), TeamId.Team2, "claimant." + foe, 0, 0, 0);
        }
        Fallen(1, 3, 0);
        Assert.That(Advise("ilse").Split(' ')[5], Is.EqualTo("dungeon_plate"), "three times is no habit");
        Fallen(2, 4, 2);
        Assert.That(Advise("ilse").Split(' ')[5], Is.EqualTo("dungeon_plate"), "it pays its way");
        Fallen(1, 4, 2);
        Assert.That(Advise("ilse"), Does.StartWith("courier_greaves regicide surgeons_needle notched_axe twin_stilettos dungeon_plate"), "in the place of the last of its own");
        Assert.That((Why("surgeons_needle"), Why("notched_axe")), Is.EqualTo((AdviceReason.Falls, AdviceReason.Suits)));
        Assert.That(Advise("quill").Split(' ')[2], Is.EqualTo("guttering_candle"), "whose blows are magic, the candle");
        Fallen(9, 4, 2);
        Assert.That(Advise("ilse"), Does.Not.Contain("surgeons_needle"), "no more in need of it");
        Assert.That(Advise("ilse", 1, "surgeons_needle"), Does.StartWith("courier_greaves regicide surgeons_needle"), "one that has it keeps it");
        Assert.That(Advise("ilse", 9, "courier_greaves", "regicide", "surgeons_needle", "notched_axe", "broken_oath", "twin_stilettos"), Does.Not.Contain("surgeons_needle"), "every other of its own in hand: its guard may take that place");
        Fallen(1, 4, 2);
        Assert.That(Advise("brakka"), Does.StartWith("iron_sabatons hollow_heart"), "a Tank has it early enough");
        Assert.That(Why("hollow_heart"), Is.EqualTo(AdviceReason.Suits));
        Assert.That(Advise("grael"), Does.Not.Contain("surgeons_needle"), "two pieces of guard are enough: they only come sooner");
        _role = ClaimantRole.Jungle;
        Assert.That(Advise("kesh", 9), Does.Contain("surgeons_needle"));
        Fallen(9, 4, 2);
        string[] hunt = Advise("kesh", 9).Split(' ');
        Fallen(1, 4, 2);
        Assert.That(Advise("kesh", 9, hunt.Skip(1).Take(5).ToArray()), Does.Contain(hunt[0]), "never in the place of what one hunts with");
    }

    [Test]
    public void When_they_are_tough_a_piercing_piece_takes_the_place_of_the_last_of_its_own()
    {
        Foes("brakka", "tobias", "grael", "mordaunt", "wren");
        Assert.That(Advise("gawen", 4), Does.Not.Contain("gate_breaker"));
        Assert.That(_advice.Toughness, Is.InRange(30f, 60f));
        Assert.That(Advise("gawen", 18), Does.StartWith("courier_greaves regicide gate_breaker notched_axe twin_stilettos"), "armor grows with the level");
        Assert.That(_advice.Toughness, Is.GreaterThan(90f));
        Assert.That(Advise("gawen", 18), Does.Not.Contain("broken_oath"));
        Assert.That(Why("gate_breaker"), Is.EqualTo(AdviceReason.Armored));

        for (int s = 1; s <= 5; s++) _muster.Hold(s, 0, Piece("royal_shroud"));
        Assert.That(Advise("quill", 12), Does.StartWith("vigil_boots lasting_taper pyre_scepter silver_snuffer vigil_censer"), "a share off their resist is worth more the more there is to let through");
        Assert.That(Why("silver_snuffer"), Is.EqualTo(AdviceReason.Warded));
        Assert.That(Advise("quill", 12, "vigil_boots", "lasting_taper", "pyre_scepter", "vigil_censer", "black_ledger", "choir_bell"), Does.Not.Contain("silver_snuffer"), "nothing it has goes for it");
        for (int s = 1; s <= 5; s++) _muster.Hold(s, 1, Piece("hollow_veil"));
        Assert.That(Advise("quill", 12), Does.StartWith("vigil_boots lasting_taper silver_snuffer"), "a taper that will grow brings it forward: without that only from 155");
        Assert.That(_advice.Toughness, Is.InRange(144f, 154f));
        for (int s = 1; s <= 5; s++) for (int r = 1; r < 4; r++) _muster.Hold(s, r, Piece("royal_shroud"));
        Assert.That(Advise("quill", 12), Does.StartWith("vigil_boots lasting_taper silver_snuffer pyre_scepter"), "sooner when they are as tough as that");
        _muster.Hold(3, 4, Piece("royal_shroud"));
        Advise("quill", 12);
        Assert.That(_advice.Toughest, Is.EqualTo(3));

        Foes(Candles);
        Assert.That(Advise("gawen", 1, "gate_breaker"), Does.Contain("gate_breaker"), "it has it: nothing is bought beside it");
        Assert.That(Advise("brakka", 18), Does.Not.Contain("gate_breaker"), "a Tank does not live by its blows");
        Foes("brakka", "tobias", "grael", "mordaunt", "wren");
        Assert.That(Advise("grael", 18), Does.Not.Contain("gate_breaker"), "nor a Fighter, with two blades");
    }

    public static IEnumerable<string> Everyone() => Enumerable.Range(0, Content.Claimants.Count).Select(i => Content.Claimants[i].Id.Substring("claimant.".Length));

    /// <summary>Whatever the match is like: six pieces that may be held together and a draught, and following the advice step by step never turns it round.</summary>
    [TestCaseSource(nameof(Everyone))]
    public void The_advice_can_always_be_followed_to_its_end(string who)
    {
        var random = new Random(5);
        string[] all = Everyone().ToArray();
        for (int round = 0; round < 60; round++)
        {
            _muster.Clear();
            _muster.Add(new UnitId(1, 1), TeamId.Team1, "claimant." + who, random.Next(6), random.Next(9), random.Next(6));
            for (int i = 0; i < 5; i++) _muster.Add(new UnitId(i + 2, 1), TeamId.Team2, "claimant." + all[random.Next(all.Length)], random.Next(9), 0, 0);
            var held = new RegaliaDefinition?[Inventory.Slots];
            int gold = 0, spent = 0, level = 1, steps = 0;
            while (steps++ < 2_000)
            {
                gold += 60;
                level = Math.Min(18, 1 + steps / 15);
                if (steps % 50 == 0) _muster.Hold(1 + random.Next(5), random.Next(Inventory.Slots), Regalia[random.Next(Regalia.Count - 3)]);
                Advisor.Advise("claimant." + who, _role, new UnitId(1, 1), TeamId.Team1, level, held, _muster, _advice);
                Assert.That(_advice.Count, Is.EqualTo(BuildAdvice.Most));
                Assert.That(_advice.Distinct().Count(), Is.EqualTo(BuildAdvice.Most));
                Assert.That((_advice.Count(p => p.Kind == RegaliaKind.Boots), _advice[6].Kind), Is.EqualTo((1, RegaliaKind.Draught)));
                if (_advice.Take(6).All(p => held.Contains(p))) break;
                int next = BotShopping.Next(Regalia, held, gold, 1, 0, _advice);
                if (next < 0) continue;
                Deal deal = Deal.For(Regalia, held, Regalia[next], 1, 0);
                Assert.That(deal.Refusal, Is.EqualTo(ShopRefusal.None));
                int gone = deal.UsedSlots | (deal.HandedIn < 0 ? 0 : 1 << deal.HandedIn), slot = Shop.SlotFor(held, gone);
                for (int s = 0; s < held.Length; s++) if ((gone & 1 << s) != 0) held[s] = null;
                held[slot] = Regalia[next];
                gold -= deal.Price;
                spent += deal.Price;
            }
            Assert.That(steps, Is.LessThan(2_000), "it ends");
            Assert.That(spent, Is.LessThan(_advice.Take(6).Sum(p => p.Cost) * 1.12f), "and little was bought in vain");
        }
    }

    [Test]
    public void Who_is_unknown_gets_no_advice_and_advising_allocates_nothing()
    {
        Foes(Blades);
        Assert.That(Advise("nobody"), Is.Empty);
        Assert.That(_advice.Count, Is.Zero);
        var held = new RegaliaDefinition?[Inventory.Slots];
        for (int i = 0; i < 50; i++) Advisor.Advise("claimant.quill", ClaimantRole.Jungle, new UnitId(1, 1), TeamId.Team1, 9, held, _muster, _advice);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 500; i++) Advisor.Advise("claimant.quill", ClaimantRole.Jungle, new UnitId(1, 1), TeamId.Team1, 9, held, _muster, _advice);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        _muster.Clear();
        Assert.That(Advise("ilse").Split(' '), Has.Length.EqualTo(7), "alone it gets its own build");
        Assert.That((_advice.PhysicalShare, _advice.Loudest, _advice.Toughest), Is.EqualTo((0.5f, -1, -1)));
    }

    [Test]
    public void The_other_side_knows_of_ones_Regalia_only_what_it_last_saw()
    {
        MatchSession s = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        Unit me = s.Team1[0], foe = s.Team2[0];
        void Step(int ticks) { for (int t = 0; t < ticks; t++) s.Match.Step(); }
        Step(5);
        Assert.That(s.World.Shop!.TryBuy(s.World, me, Piece("iron_band").Index), Is.True);
        Step(30);
        var muster = new Muster();
        muster.Update(s.World);
        int seat = muster.SeatOf(me.Id);
        Assert.That((muster.Count, muster.Claimant(seat), muster.Team(seat), muster.Regalia(seat, 0)), Is.EqualTo((2, me.Archetype, TeamId.Team1, (RegaliaDefinition?)null)));
        ulong hash = new StateHasher().Hash(s.World);
        foe.Position = me.Position + new Vec2(4f, 0f);
        Step(7);
        muster.Update(s.World);
        Assert.That(muster.Regalia(seat, 0), Is.SameAs(Piece("iron_band")));
        Assert.That(new StateHasher().Hash(s.World), Is.Not.EqualTo(hash));
        foe.Position = foe.RespawnPoint;
        Step(7);
        Assert.That(s.World.Shop.TrySell(me, 0), Is.True);
        Step(30);
        muster.Update(s.World);
        Assert.That(muster.Regalia(seat, 0), Is.SameAs(Piece("iron_band")), "gone, but who could know");
        Assert.That(muster.SeatOf(new UnitId(77, 1)), Is.EqualTo(-1));
    }

    [Test]
    public void Answers_that_are_none_are_told_all_at_once()
    {
        const string json = """
        { "schema": 2, "shop": { "range": 9, "sellRefund": 0.7 },
          "regalia": [ { "id": "a", "kind": "guard", "cost": 100, "stats": { "armor": 1 } }, { "id": "b", "kind": "boots", "cost": 100, "stats": { "resist": 1 } } ],
          "answers": { "armor": "a", "resist": "a", "armorBoots": "a", "resistBoots": "b", "armorPierce": "zz", "hum": "a" } }
        """;
        string all = string.Join("\n", Assert.Throws<HollowCrown.Sim.Data.ContentException>(() => RegaliaCatalogue.Load(json))!.Errors);
        foreach (string said in new[] { "resist: 'a' is no answer", "armorBoots: 'a' is no answer", "armorPierce: no regalia 'zz'", "resistPierce", "hum" }) Assert.That(all, Does.Contain(said));
        Assert.That(all, Does.Not.Contain("armor: ").And.Not.Contain("resistBoots:"));
    }
}
