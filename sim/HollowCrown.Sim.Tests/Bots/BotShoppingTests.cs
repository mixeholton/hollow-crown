using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>What bots buy: for their Claimant, part by part, and to the end.</summary>
public class BotShoppingTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static RegaliaCatalogue Regalia => Content.Regalia;

    private static IEnumerable<ClaimantDefinition> Everyone() => Enumerable.Range(0, Content.Claimants.Count).Select(i => Content.Claimants[i]);

    private static RegaliaDefinition?[] Held(params string[] ids)
    {
        var held = new RegaliaDefinition?[Inventory.Slots];
        for (int i = 0; i < ids.Length; i++) held[i] = Regalia.Get("regalia." + ids[i]);
        return held;
    }

    private static string? Next(int gold, string build, params string[] held)
    {
        int at = BotShopping.Next(Regalia, Held(held), gold, 1, 0, build.Split(' ').Select(id => Regalia.Get("regalia." + id)).ToArray());
        return at < 0 ? null : Regalia[at].Id.Substring("regalia.".Length);
    }

    [Test]
    public void It_buys_the_next_whole_when_it_can_else_the_dearest_part_it_can_else_nothing()
    {
        const string build = "regicide hollow_heart";
        Assert.That(Next(2900, build), Is.EqualTo("regicide"));
        Assert.That(Next(2899, build), Is.EqualTo("kingsbane"), "the dearest part");
        Assert.That(Next(1299, build), Is.EqualTo("iron_band"));
        Assert.That(Next(399, build), Is.EqualTo("quick_gauntlet"), "a part of the part");
        Assert.That(Next(299, build), Is.Null, "it saves");
        Assert.That(Next(600, build, "iron_band", "quick_gauntlet"), Is.EqualTo("kingsbane"), "1300 less what it holds");
        Assert.That(Next(599, build, "iron_band", "quick_gauntlet"), Is.EqualTo("iron_band"), "it needs two of each");
        Assert.That(Next(1600, build, "kingsbane"), Is.EqualTo("regicide"));
        Assert.That(Next(1599, build, "regicide"), Is.EqualTo("ruby_heart"), "on to the next");
        Assert.That(Next(99999, build, "regicide", "hollow_heart"), Is.Null, "it has all it wants");
    }

    [Test]
    public void With_no_slot_free_it_waits_for_what_makes_room()
    {
        string[] full = { "regicide", "notched_axe", "twin_stilettos", "broken_oath", "courier_greaves", "ruby_heart" };
        const string build = "regicide notched_axe twin_stilettos broken_oath courier_greaves hollow_heart";
        Assert.That(Next(2099, build, full), Is.Null, "a second heart has nowhere to go");
        Assert.That(Next(2100, build, full), Is.EqualTo("hollow_heart"), "the heart it holds goes into it");
        full[5] = "hourglass";
        Assert.That(Next(2255, build, full), Is.EqualTo("hollow_heart"), "what is no part of the build is handed in");
        Assert.That(Next(2254, build, full), Is.Null, "but for no part");
        full[5] = "kingsbane";
        Assert.That(Next(99999, "regicide notched_axe twin_stilettos broken_oath courier_greaves kingsbane hollow_heart", full), Is.Null, "never what it wants itself");
    }

    [Test]
    public void With_all_of_it_it_drinks_when_it_may()
    {
        RegaliaDefinition[] build = { Regalia.Get("regalia.regicide"), Regalia.Get("regalia.wrath_cordial") };
        int Drinks(int gold, int level, long left, params string[] held) => BotShopping.Next(Regalia, Held(held), gold, level, left, build);
        Assert.That(Drinks(500, 9, 0, "regicide"), Is.EqualTo(build[1].Index));
        Assert.That(Drinks(499, 9, 0, "regicide"), Is.EqualTo(-1));
        Assert.That(Drinks(9999, 8, 0, "regicide"), Is.EqualTo(-1), "too young");
        Assert.That(Drinks(9999, 18, Deal.DrinkAgainTicks + 1, "regicide"), Is.EqualTo(-1), "still under one");
        Assert.That(Drinks(9999, 18, Deal.DrinkAgainTicks, "regicide"), Is.EqualTo(build[1].Index));
        Assert.That(Drinks(500, 18, 0), Is.EqualTo(Regalia.Get("regalia.iron_band").Index), "first what stays");
    }

    /// <summary>Lambert holds people and hurts them with magic, in that order: he buys what makes the magic hurt.</summary>
    [Test]
    public void To_hold_people_is_bought_for_only_by_those_who_are_good_at_nothing_else()
    {
        string First(string id) => Regalia.BuildFor(Content.Claimants.Get("claimant." + id).Strengths)[1].Id;
        Assert.That((First("lambert"), First("quill"), First("perrin")), Is.EqualTo(("regalia.lasting_taper", "regalia.lasting_taper", "regalia.choir_bell")));
        Assert.That(Regalia.BuildFor(new[] { ClaimantStrength.Control, ClaimantStrength.Scout }), Is.SameAs(Regalia.BuildFor(new[] { ClaimantStrength.Control })));
        Assert.That(Regalia.BuildFor(new[] { ClaimantStrength.Scout }), Is.Empty);
    }

    [TestCaseSource(nameof(Everyone))]
    public void Every_Claimant_has_a_build_of_six_that_suits_it_and_a_purse_that_fills_ends_with_all_of_it(ClaimantDefinition claimant)
    {
        IReadOnlyList<RegaliaDefinition> build = Regalia.BuildFor(claimant.Strengths);
        Assert.That(build[^1].Kind, Is.EqualTo(RegaliaKind.Draught), "and what to drink when it has them");
        build = build.Take(build.Count - 1).ToArray();
        Assert.That(build.Count, Is.EqualTo(Inventory.Slots));
        Assert.That(build.Count(p => p.Kind == RegaliaKind.Boots), Is.EqualTo(1));
        Assert.That(build.Select(p => p.Kind), Has.None.EqualTo(RegaliaKind.Part));
        Assert.That(build.Any(p => p.Grows != GrowsWith.Nothing), Is.True, "something that grows");
        bool byPower = claimant.Abilities.Where(a => a != null).Sum(a => Uses(a!.Id, "abilityPower") - Uses(a.Id, "attackDamage")) > 0;
        if (claimant.Strengths[0] != ClaimantStrength.Tank)
            Assert.That(build.Count(p => p.FlatStats.Contains(byPower ? StatId.AttackDamage : StatId.AbilityPower)), Is.Zero, "nothing its abilities have no use for");

        var held = new RegaliaDefinition?[Inventory.Slots];
        int gold = 0, spent = 0;
        for (int i = 0; i < 1000 && !build.All(p => held.Contains(p)); i++)
        {
            gold += 37;
            int next = BotShopping.Next(Regalia, held, gold, 1, 0, build);
            if (next < 0) continue;
            Deal deal = Deal.For(Regalia, held, Regalia[next], 1, 0);
            (int price, int used) = (deal.Price, deal.UsedSlots);
            Assert.That(price, Is.LessThanOrEqualTo(gold));
            Assert.That((deal.Refusal, deal.HandedIn), Is.EqualTo((ShopRefusal.None, -1)));
            int slot = Shop.SlotFor(held, used);
            for (int s = 0; s < held.Length; s++) if ((used & 1 << s) != 0) held[s] = null;
            held[slot] = Regalia[next];
            gold -= price;
            spent += price;
        }
        Assert.That(held, Is.EquivalentTo(build));
        Assert.That(spent, Is.EqualTo(build.Sum(p => p.Cost)), "every part it bought went into something");
    }

    private static readonly string Abilities = MatchFactoryTests.Read("abilities/claimants.json");

    private static int Uses(string ability, string stat)
    {
        int from = Abilities.IndexOf($"\"id\": \"{ability}\"", System.StringComparison.Ordinal), to = Abilities.IndexOf("\"id\": ", from + 5, System.StringComparison.Ordinal);
        string text = to < 0 ? Abilities.Substring(from) : Abilities.Substring(from, to - from);
        return text.Contains($"\"{stat}\"") ? 1 : 0;
    }

    [Test]
    public void In_a_match_bots_hold_only_what_they_may_be_advised()
    {
        MatchConfig config = Lineups.Draw(5, 11);
        MatchSession s = MatchFactory.Create(Content, config);
        IBot[] bots = BotMatch.Utilities(s, Content, config);
        BotMatch.Run(s, bots, 14 * 60 * SimInfo.TicksPerSecond);
        int wholes = 0;
        foreach (var (unit, id) in s.Team1.Zip(config.Team1).Concat(s.Team2.Zip(config.Team2)))
        {
            RegaliaAnswers a = Regalia.Answers;
            var parts = new HashSet<RegaliaDefinition>(Regalia.BuildFor(Content.Claimants.Get(id).Strengths)) { a.Armor!, a.Resist!, a.ArmorBoots!, a.ResistBoots!, a.ArmorPierce!, a.ResistPierce!, a.SavesBlade!, a.SavesCandle! };
            foreach (Buyer buyer in Enum.GetValues<Buyer>()) parts.UnionWith(Regalia.Ways.For(AdviceWay.Festers, buyer));
            if (unit.Calling == ClaimantRole.Jungle) parts.Add(Regalia.HuntFor(Content.Claimants.Get(id).Strengths)!);
            for (int i = 0; i < 3; i++) parts.UnionWith(parts.SelectMany(p => p.Components).ToArray());
            for (int slot = 0; slot < Inventory.Slots; slot++)
                if (unit.Regalia[slot] is RegaliaDefinition piece)
                {
                    Assert.That(parts, Does.Contain(piece), $"{id} holds {piece.Id}");
                    if (piece.Kind != RegaliaKind.Part) wholes++;
                }
        }
        Assert.That(wholes, Is.GreaterThanOrEqualTo(10));
    }
}
