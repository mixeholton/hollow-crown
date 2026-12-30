using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Items;

/// <summary>The other ways to go on beside the best (the owner's wish of 2026-12-30: advice in different builds, judged by the enemies).</summary>
public class ChoiceAdvisorTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly RegaliaCatalogue Regalia = Content.Regalia;
    private static readonly BuildAdvisor Advisor = new BuildAdvisor(Regalia, Content.Claimants);

    private readonly Muster _muster = new Muster();
    private readonly BuildAdvice _advice = new BuildAdvice();
    private readonly ChoiceAdvisor _choices = new ChoiceAdvisor(Regalia);
    private int _goal;

    private static RegaliaDefinition Piece(string id) => Regalia.Get("regalia." + id);

    private void Against(int deaths, params string[] foes)
    {
        _muster.Clear();
        _muster.Add(new UnitId(1, 1), TeamId.Team1, "claimant.me", 9, deaths, 0);
        for (int i = 0; i < foes.Length; i++) _muster.Add(new UnitId(i + 2, 1), TeamId.Team2, "claimant." + foes[i], 0, 0, 0);
    }

    /// <summary>"Festers rusted_saw, Guards dungeon_plate"</summary>
    private string Choose(string who, int level, params string[] held)
    {
        var slots = new RegaliaDefinition?[Inventory.Slots];
        for (int i = 0; i < held.Length; i++) slots[i] = Piece(held[i]);
        Advisor.Advise("claimant." + who, ClaimantRole.Solo, new UnitId(1, 1), TeamId.Team1, level, slots, _muster, _advice);
        _goal = -1;
        for (int i = 0; i < _advice.Count && _goal < 0; i++) if (!slots.Contains(_advice[i])) _goal = i;
        _choices.Choose(_advice, _goal, level, _muster.Deaths(0), slots);
        return string.Join(", ", Enumerable.Range(0, _choices.Count).Select(i => $"{_choices[i].Way} {_choices[i].Piece.Id.Substring("regalia.".Length)}"));
    }

    [Test]
    public void The_two_ways_this_match_asks_for_most_beside_the_best()
    {
        Against(0, "kesh", "gawen", "grael");
        Assert.That(Choose("ilse", 1, "courier_greaves"), Is.EqualTo("Guards dungeon_plate, Grows hangmans_tally"), "all of theirs is physical, and there is time to grow");
        Assert.That(_advice[_goal], Is.SameAs(Piece("regicide")));
        Assert.That(Choose("ilse", 9, "courier_greaves"), Is.EqualTo("Guards dungeon_plate, Steals butchers_cleaver"), "too late to grow");
        Against(0, "quill", "vesper", "ysolt");
        Assert.That(Choose("ilse", 9, "courier_greaves"), Does.StartWith("Guards royal_shroud"));
    }

    [Test]
    public void Their_healing_comes_before_all_else_when_a_mate_has_not_seen_to_it()
    {
        Against(0, "kesh", "gawen", "wren");
        Assert.That(Choose("ilse", 5, "courier_greaves"), Does.StartWith("Festers rusted_saw"));
        Assert.That(Choose("quill", 5, "vigil_boots"), Does.StartWith("Festers wormwood_censer"));
        Assert.That(Choose("brakka", 5, "iron_sabatons"), Does.StartWith("Festers briar_mail"));
        _muster.Hold(_muster.Add(new UnitId(9, 1), TeamId.Team1, "claimant.hob", 0, 0, 0), 0, Piece("rusty_nail"));
        Assert.That(Choose("ilse", 5, "courier_greaves"), Does.Not.Contain("Festers"));
    }

    [Test]
    public void Who_makes_our_healing_less_makes_stealing_worth_less()
    {
        Against(0, "kesh", "gawen", "grael");
        Assert.That(Choose("ilse", 9, "courier_greaves"), Does.Contain("Steals"));
        _muster.Hold(1, 0, Piece("rusty_nail"));
        Assert.That(Choose("ilse", 9, "courier_greaves"), Does.Not.Contain("Steals"));
        Assert.That(Choose("brakka", 12, "iron_sabatons", "dungeon_plate", "royal_shroud"), Is.EqualTo("Strikes quarrymans_yoke"), "and where nothing else is worth it one way is enough");
    }

    [Test]
    public void One_who_falls_is_offered_what_saves_and_against_the_tough_what_pierces()
    {
        Against(3, "kesh", "quill");
        Assert.That(Choose("ilse", 9, "courier_greaves"), Does.Not.Contain("Saves"));
        Against(8, "kesh", "quill");
        Assert.That(Choose("ilse", 9, "courier_greaves"), Does.Contain("Saves surgeons_needle"));
        Against(0, "brakka", "tobias");
        Assert.That(Choose("ilse", 9, "courier_greaves"), Does.Contain("Pierces gate_breaker"));
        Assert.That(Choose("brakka", 18, "iron_sabatons"), Does.Not.Contain("Pierces"), "a Tank does not live by its blows");
    }

    [Test]
    public void Against_much_bought_health_what_takes_a_share_of_it_is_offered()
    {
        Against(0, "kesh", "gawen", "grael");
        Assert.That(Choose("brakka", 9, "iron_sabatons"), Does.Not.Contain("Bites"));
        for (int s = 1; s <= 3; s++) for (int k = 0; k < 2; k++) _muster.Hold(s, k, Piece(k == 0 ? "kings_portion" : "dungeon_plate"));
        Assert.That(Choose("brakka", 9, "iron_sabatons"), Does.StartWith("Bites steelyard"));
        Assert.That(Choose("ilse", 9, "courier_greaves", "regicide"), Does.Not.Contain("Bites"), "it is the next as it is");
        Assert.That(_advice[_goal], Is.SameAs(Piece("flensing_knife")));
        Assert.That(Choose("wren", 9, "vigil_boots"), Does.Not.Contain("Bites"), "who mends does not live by its blows");
    }

    [Test]
    public void Nothing_held_is_offered_and_no_way_twice_that_is_no_more_for_two()
    {
        Against(0, "kesh", "gawen", "grael");
        Assert.That(Choose("ilse", 9, "courier_greaves", "dungeon_plate"), Does.StartWith("Guards royal_shroud").Or.Contain("Guards royal_shroud"));
        Assert.That(Choose("ilse", 9, "courier_greaves", "butchers_cleaver"), Does.Not.Contain("Steals"));
        Assert.That(Choose("ilse", 9, "courier_greaves", "leech_jar"), Does.Contain("Steals butchers_cleaver"), "a jar is only a beginning");
        Assert.That(Choose("ilse", 1, "courier_greaves", "hangmans_tally"), Does.Contain("Grows notched_axe"), "the next that grows");
    }

    [Test]
    public void With_all_six_in_its_slots_or_nobody_to_advise_there_is_nothing_to_choose()
    {
        Against(0, "kesh", "gawen");
        string[] six = "courier_greaves regicide butchers_cleaver twin_stilettos notched_axe dungeon_plate".Split(' ');
        Assert.That(Choose("ilse", 18, six), Is.Empty);
        Assert.That(_advice[_goal].Kind, Is.EqualTo(RegaliaKind.Draught));
        Assert.That(Choose("nobody", 1), Is.Empty);
        Choose("ilse", 1);
        Assert.That(_choices.Count, Is.EqualTo(2));
        Assert.That(() => _choices[2], Throws.InstanceOf<ArgumentOutOfRangeException>());
        _choices.Clear();
        Assert.That(_choices.Count, Is.Zero);
    }

    public static IEnumerable<string> Everyone() => Enumerable.Range(0, Content.Claimants.Count).Select(i => Content.Claimants[i].Id.Substring("claimant.".Length));

    /// <summary>Whatever the match and whatever is held: other pieces than the best, going other ways, none held; and nothing is allocated.</summary>
    [TestCaseSource(nameof(Everyone))]
    public void What_is_offered_is_always_another_piece_and_another_way(string who)
    {
        var random = new Random(9);
        string[] all = Everyone().ToArray();
        int offered = 0;
        for (int round = 0; round < 200; round++)
        {
            Against(random.Next(9), Enumerable.Range(0, 5).Select(_ => all[random.Next(all.Length)]).ToArray());
            string[] held = Enumerable.Range(0, random.Next(5)).Select(_ => Regalia[random.Next(Regalia.Count - 5)].Id.Substring(8)).Distinct().ToArray();
            Choose(who, 1 + random.Next(18), held);
            offered += _choices.Count;
            var pieces = Enumerable.Range(0, _choices.Count).Select(i => _choices[i]).ToList();
            foreach (AdviceChoice c in pieces)
            {
                Assert.That((c.Piece != _advice[_goal], RegaliaWays.Goes(_advice[_goal], c.Way), RegaliaWays.Goes(c.Piece, c.Way)), Is.EqualTo((true, false, true)), $"{c.Way} {c.Piece.Id} beside {_advice[_goal].Id}");
                Assert.That(held, Does.Not.Contain(c.Piece.Id.Substring(8)));
            }
            Assert.That(pieces.Select(c => c.Way).Distinct().Count() + pieces.Select(c => c.Piece).Distinct().Count(), Is.EqualTo(2 * pieces.Count), string.Join(" ", pieces.Select(c => c.Piece.Id)));
        }
        Assert.That(offered, Is.GreaterThan(300), "nearly always two");
        var slots = new RegaliaDefinition?[Inventory.Slots];
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) _choices.Choose(_advice, 0, 3, 2, slots);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }
}
