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
    private static readonly string[] Blades = { "kesh", "linnet", "ilse", "gawen", "grael" }, Candles = { "quill", "vesper", "ysolt", "lambert", "blaise" };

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
        Assert.That(Advise("brakka"), Does.StartWith("iron_sabatons kings_portion quarrymans_yoke dungeon_plate royal_shroud"));
        Assert.That((Why("iron_sabatons"), Why("dungeon_plate"), Why("royal_shroud")), Is.EqualTo((AdviceReason.Physical, AdviceReason.Physical, AdviceReason.Suits)));
        Assert.That(_advice.PhysicalShare, Is.GreaterThan(0.95f));
        Assert.That(Advise("ilse"), Does.Contain("dungeon_plate").And.Not.Contain("royal_shroud"), "the one guard a Marksman has room for");

        Foes(Candles);
        Assert.That(Advise("brakka"), Does.StartWith("shrouded_boots kings_portion quarrymans_yoke royal_shroud dungeon_plate"));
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
        Assert.That(Advise("brakka", 1, "royal_shroud").Split(' ')[3], Is.EqualTo("royal_shroud"), "of the two, the one it has stands first");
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
        Assert.That(Advise("ilse"), Does.StartWith("courier_greaves regicide surgeons_needle butchers_cleaver twin_stilettos dungeon_plate"), "in the place of the last of its own");
        Assert.That((Why("surgeons_needle"), Why("butchers_cleaver")), Is.EqualTo((AdviceReason.Falls, AdviceReason.Suits)));
        Assert.That(Advise("quill").Split(' ')[2], Is.EqualTo("guttering_candle"), "whose blows are magic, the candle");
        Fallen(9, 4, 2);
        Assert.That(Advise("ilse"), Does.Not.Contain("surgeons_needle"), "no more in need of it");
        Assert.That(Advise("ilse", 1, "surgeons_needle"), Does.Contain("surgeons_needle"), "one that has it keeps it");
        Assert.That(Advise("ilse", 9, "courier_greaves", "regicide", "surgeons_needle", "notched_axe", "broken_oath", "twin_stilettos"), Does.StartWith("courier_greaves regicide surgeons_needle notched_axe broken_oath twin_stilettos").Or.Contain("wrath_cordial").And.Not.Contain("dungeon_plate"), "six in its slots: there is nothing more to want");
        Fallen(1, 4, 2);
        Assert.That(Advise("brakka"), Does.StartWith("iron_sabatons kings_portion"), "a Tank has it early enough");
        Assert.That(Why("kings_portion"), Is.EqualTo(AdviceReason.Suits));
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
        Foes("brakka", "tobias", "grael", "mordaunt", "cuthbert");
        Assert.That(Advise("gawen", 4), Does.Not.Contain("gate_breaker"));
        Assert.That(_advice.Toughness, Is.InRange(30f, 60f));
        Assert.That(Advise("gawen", 18), Does.StartWith("courier_greaves regicide gate_breaker butchers_cleaver twin_stilettos"), "armor grows with the level");
        Assert.That(_advice.Toughness, Is.GreaterThan(90f));
        Assert.That(Advise("gawen", 18), Does.Not.Contain("notched_axe"));
        Assert.That(Why("gate_breaker"), Is.EqualTo(AdviceReason.Armored));

        for (int s = 1; s <= 5; s++) _muster.Hold(s, 0, Piece("royal_shroud"));
        Assert.That(Advise("quill", 12), Does.StartWith("vigil_boots lasting_taper pyre_scepter silver_snuffer paschal_candle"), "a share off their resist is worth more the more there is to let through");
        Assert.That(Why("silver_snuffer"), Is.EqualTo(AdviceReason.Warded));
        Assert.That(Advise("quill", 12, "vigil_boots", "lasting_taper", "pyre_scepter", "vigil_censer", "black_ledger", "choir_bell"), Does.Not.Contain("silver_snuffer"), "nothing it has goes for it");
        for (int s = 1; s <= 5; s++) _muster.Hold(s, 1, Piece("hollow_veil"));
        Assert.That(Advise("quill", 12), Does.StartWith("vigil_boots lasting_taper silver_snuffer"), "a taper that will grow brings it forward: without that only from 155");
        Assert.That(_advice.Toughness, Is.InRange(144f, 154f));
        for (int s = 1; s <= 5; s++) for (int r = 1; r < 4; r++) _muster.Hold(s, r, Piece("royal_shroud"));
        Assert.That(Advise("quill", 12), Does.StartWith("vigil_boots lasting_taper rendering_cauldron silver_snuffer pyre_scepter"), "sooner when they are as tough as that; and four shrouds are 1600 health");
        _muster.Hold(3, 4, Piece("royal_shroud"));
        Advise("quill", 12);
        Assert.That(_advice.Toughest, Is.EqualTo(3));

        Foes(Candles);
        Assert.That(Advise("gawen", 1, "gate_breaker"), Does.Contain("gate_breaker"), "it has it: nothing is bought beside it");
        Assert.That(Advise("brakka", 18), Does.Not.Contain("gate_breaker"), "a Tank does not live by its blows");
        Foes("brakka", "tobias", "grael", "mordaunt", "cuthbert");
        Assert.That(Advise("grael", 18), Does.Not.Contain("gate_breaker"), "nor a Fighter, with two blades");
    }

    [TestCase("ilse", "flensing_knife")]
    [TestCase("quill", "rendering_cauldron")]
    public void Against_much_bought_health_the_third_piece_takes_a_share_of_it_and_whoever_bought_most_is_named(string who, string piece)
    {
        Foes("kesh", "gawen", "grael");
        Assert.That(Advise(who), Does.Not.Contain(piece));
        Assert.That((_advice.Bulk, _advice.Thickest), Is.EqualTo((0f, -1)));
        _muster.Hold(1, 0, Piece("dungeon_plate"));
        _muster.Hold(2, 0, Piece("patchwork_hide"));
        _muster.Hold(2, 1, Piece("ruby_heart"));
        Advise(who);
        Assert.That((_advice.Bulk, _advice.Thickest), Is.EqualTo(((450f + 500f + 200f + 150f) / 3f, 2)), "what grows is half grown");
        Assert.That(Advise(who), Does.Not.Contain(piece), "not yet much");
        _muster.Hold(3, 0, Piece("ruby_heart"));
        Advise(who);
        Assert.That(_advice.Thickest, Is.EqualTo(2), "not the last who has some");
        _muster.Hold(3, 0, Piece("kings_portion"));
        _muster.Hold(3, 1, Piece("hollow_heart"));
        Assert.That(Advise(who).Split(' ')[2], Is.EqualTo(piece));
        Assert.That((Why(piece), _advice.Thickest), Is.EqualTo((AdviceReason.Bulky, 3)));
        Assert.That(_advice.Bulk, Is.EqualTo((1300f + 500f + 350f + 300f + 600f + 150f) / 3f).Within(0.1f));
        Assert.That(Advise(who, 9, piece).Split(' ').Count(p => p == piece), Is.EqualTo(1), "held, it is not bought beside it");
        Assert.That(Advise("brakka", 9), Does.Not.Contain("steelyard"), "a Tank is told of it, but its own come first");
        Assert.That(Advise("wren", 9), Does.Not.Contain("cauldron"));
        Advise("nobody");
        Assert.That((_advice.Bulk, _advice.Thickest), Is.EqualTo((0f, -1)));
    }

    private int Mate(string who, params string[] holds)
    {
        int seat = _muster.Add(new UnitId(_muster.Count + 20, 1), TeamId.Team1, "claimant." + who, 0, 0, 0);
        for (int i = 0; i < holds.Length; i++) _muster.Hold(seat, i, Piece(holds[i]));
        return seat;
    }

    [TestCase("ilse", "rusted_saw")]
    [TestCase("quill", "wormwood_censer")]
    [TestCase("brakka", "briar_mail")]
    [TestCase("perrin", "salt_and_vinegar")]
    public void Against_one_who_heals_the_third_piece_makes_it_less_and_the_healer_is_named(string who, string piece)
    {
        Foes("kesh", "gawen", "grael");
        Assert.That(Advise(who), Does.Not.Contain(piece));
        Assert.That((_advice.Mending, _advice.Mender), Is.EqualTo((0f, -1)));
        Foes("kesh", "gawen", "wren");
        Assert.That(Advise(who).Split(' ')[2], Is.EqualTo(piece));
        Assert.That((Why(piece), _advice.Mending, _advice.Mender, _advice.SecondMender), Is.EqualTo((AdviceReason.Heals, 1f, 3, -1)));
        Mate("hob", "iron_band", piece == "rusted_saw" ? "rusty_nail" : "rusted_saw");
        Assert.That(Advise(who), Does.Not.Contain(piece), "one of a side is enough");
        Assert.That(_advice.MateFesters, Is.True);
        string part = piece == "briar_mail" ? "thorn_collar" : "rusty_nail";
        Assert.That(Advise(who, 1, part), Does.Contain(piece), "but what it has begun it ends");
        Assert.That(Advise(who, 1, piece), Does.Contain(piece));
    }

    [Test]
    public void How_much_they_heal_is_by_who_they_are_what_they_hold_and_how_well_they_do()
    {
        Foes("kesh", "lenore", "sorrel");
        Advise("ilse");
        Assert.That((_advice.Mending, _advice.Mender, _advice.SecondMender), Is.EqualTo((2f, 2, 3)));
        _muster.Hold(1, 0, Piece("banked_hearth"));
        Advise("ilse");
        Assert.That(_advice.Mending, Is.EqualTo(2f + 2500f / 4000f).Within(1e-4f));
        Assert.That((_advice.Mender, _advice.SecondMender), Is.EqualTo((2, 3)));
        _muster.Hold(3, 0, Piece("butchers_cleaver"));
        Advise("ilse");
        Assert.That((_advice.Mender, _advice.SecondMender), Is.EqualTo((3, 2)));
        _muster.Clear();
        _muster.Add(new UnitId(1, 1), TeamId.Team1, "claimant.sorrel", 5, 0, 0);
        _muster.Add(new UnitId(2, 1), TeamId.Team2, "claimant.agnes", 4, 0, 0);
        Advise("ilse");
        Assert.That((_advice.Mending, _advice.Mender), Is.EqualTo((1.6f, 1)), "her own side's are none of it, and one ahead heals more");
        Assert.That((_advice.MateFesters, _advice.FoeFesters), Is.EqualTo((false, -1)));
        _muster.Hold(0, 0, Piece("rusted_saw"));
        _muster.Hold(1, 0, Piece("thorn_collar"));
        Advise("ilse");
        Assert.That((_advice.MateFesters, _advice.FoeFesters), Is.EqualTo((false, 1)), "what one holds oneself is no mate's");
    }

    [Test]
    public void A_Tank_wears_no_thorns_against_magic()
    {
        Foes("quill", "vesper", "sorrel", "ysolt");
        Assert.That(Advise("brakka"), Does.Contain("salt_and_vinegar").And.Not.Contain("briar_mail"));
    }

    [Test]
    public void One_who_goes_another_way_is_advised_on_that_way()
    {
        Foes(Blades);
        string[] own = Advise("ilse").Split(' ');
        Assert.That(own, Does.Not.Contain("hangmans_tally").And.Not.Contain("broken_oath"));
        string[] other = Advise("ilse", 1, "hangmans_tally").Split(' ');
        Assert.That(other, Does.Contain("hangmans_tally"));
        Assert.That(other.Except(own), Is.EqualTo(new[] { "hangmans_tally" }), "it takes one place");
        Assert.That(own.Except(other), Is.EqualTo(new[] { "notched_axe" }), "that of the last of its own");
        Assert.That(Why("hangmans_tally"), Is.EqualTo(AdviceReason.Chosen));
        Assert.That(Advise("brakka", 1, "leech_jar"), Does.Contain("bloodletters_basin"), "a jar goes into something");
        Assert.That(Advise("brakka", 1, "leech_jar"), Does.StartWith("bloodletters_basin"), "and that comes first");
        Assert.That(Advise("quill", 1, "courier_greaves", "iron_band", "ember_shard"), Does.StartWith("courier_greaves lasting_taper pyre_scepter paschal_candle crimson_chalice"), "boots and parts change nothing");
        string six = "hangmans_tally broken_oath gate_breaker hollow_heart banked_hearth mourning_rosary";
        Assert.That(Advise("ilse", 18, six.Split(' ')).Split(' ').Take(6), Is.EquivalentTo(six.Split(' ')), "with six of its choice there is nothing more to want");
    }

    [Test]
    public void What_it_holds_against_healing_already_is_enough_and_it_keeps_its_guard()
    {
        Foes("kesh", "gawen", "wren");
        Assert.That(Advise("ilse"), Does.Contain("rusted_saw").And.Not.Contain("notched_axe"), "in the place of the last of its own");
        Assert.That(Advise("mordaunt", 1, "broken_oath"), Does.Contain("rusted_saw").And.Contain("royal_shroud").And.Not.Contain("notched_axe"), "even where a guard comes after it");
        Assert.That(Advise("ilse", 1, "salt_and_vinegar"), Does.Contain("salt_and_vinegar").And.Not.Contain("rusted_saw"));
        Foes(Blades);
        Assert.That(Advise("quill", 1, "thorn_collar"), Does.Not.Contain("wormwood_censer"), "a collar begins no censer");
    }

    [TestCase("kesh", "moor_lantern")]
    [TestCase("quill", "boar_spear")]
    [TestCase("brakka", "boar_spear")]
    public void A_hunter_keeps_the_piece_of_the_hunt_it_has(string who, string piece)
    {
        Foes(Blades);
        _role = ClaimantRole.Jungle;
        string own = Advise(who).Split(' ')[0];
        Assert.That(Advise(who, 1, piece).Split(' '), Has.Exactly(1).EqualTo(piece).And.None.EqualTo(own), "no other is sold to it");
        Assert.That(Advise(who, 1, "skinning_knife"), Does.StartWith(own), "a knife is only a beginning");
    }

    /// <summary>A cheap part binds to nothing, and one that goes into something advised asks for nothing else.</summary>
    [TestCaseSource(nameof(Everyone))]
    public void Parts_that_fit_or_bind_to_nothing_change_nothing(string who)
    {
        Foes(Blades);
        string[] own = Advise(who).Split(' ');
        for (int i = 0; i < Regalia.Count; i++)
        {
            RegaliaDefinition piece = Regalia[i];
            if (piece.IsOneOfItsKind || piece.Cost == 0) continue;
            if (piece.Kind != RegaliaKind.Part && !own.Any(o => Array.IndexOf(Piece(o).Components, piece) >= 0)) continue;
            Assert.That(Advise(who, 1, piece.Id.Substring("regalia.".Length)).Split(' '), Is.EquivalentTo(own), piece.Id);
        }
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
