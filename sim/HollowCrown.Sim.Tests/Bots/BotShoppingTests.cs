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
        int at = BotShopping.Next(Held(held), gold, build.Split(' ').Select(id => Regalia.Get("regalia." + id)).ToArray());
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
        Assert.That(Next(99999, build, full), Is.Null, "gold makes no room");
    }

    [TestCaseSource(nameof(Everyone))]
    public void Every_Claimant_has_a_build_of_six_that_suits_it_and_a_purse_that_fills_ends_with_all_of_it(ClaimantDefinition claimant)
    {
        IReadOnlyList<RegaliaDefinition> build = Regalia.BuildFor(claimant.Strengths);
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
            int next = BotShopping.Next(held, gold, build);
            if (next < 0) continue;
            int price = Shop.PriceFor(held, Regalia[next], out int used);
            Assert.That(price, Is.LessThanOrEqualTo(gold));
            Assert.That(Shop.MayHold(held, Regalia[next], used), Is.True);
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
    public void In_a_match_bots_hold_only_what_is_in_their_build()
    {
        MatchConfig config = Lineups.Draw(5, 11);
        MatchSession s = MatchFactory.Create(Content, config);
        IBot[] bots = BotMatch.Utilities(s, Content, config);
        BotMatch.Run(s, bots, 12 * 60 * SimInfo.TicksPerSecond);
        int wholes = 0;
        foreach (var (unit, id) in s.Team1.Zip(config.Team1).Concat(s.Team2.Zip(config.Team2)))
        {
            RegaliaDefinition[] wanted = Regalia.BuildFor(Content.Claimants.Get(id).Strengths).ToArray();
            var parts = new HashSet<RegaliaDefinition>(wanted);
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
