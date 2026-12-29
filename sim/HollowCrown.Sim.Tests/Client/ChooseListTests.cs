using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Whom the page to choose on shows, and in what order.</summary>
public class ChooseListTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);

    private ChoosePage _page = null!;
    private ChooseList List => _page.List;

    [SetUp]
    public void SetUp() => _page = new ChoosePage(Content, Wire);

    private IEnumerable<ChooseEntry> Shown => Enumerable.Range(0, List.Count).Select(i => _page[List[i]]);
    private string Names => string.Join(" ", Shown.Select(e => e.Name));
    private void Ask(params string[] names)
    {
        foreach (string name in names) List.Toggle(Enumerable.Range(0, List.Filters.Count).Single(i => List.Filters[i].Name == name));
    }

    private void Type(string text)
    {
        foreach (char c in text) List.Type(c);
    }

    private static int GroupOf(ChooseEntry e, ChooseSort sort) => sort switch
    {
        ChooseSort.Role => (int)e.Definition.Role,
        ChooseSort.Race => (int)e.Definition.Races[0],
        ChooseSort.Size => (int)e.Size,
        ChooseSort.Difficulty => (int)e.Definition.Difficulty,
        _ => 0,
    };

    [Test]
    public void Every_order_shows_everybody_once_in_groups_that_follow_one_another([Values] ChooseSort sort)
    {
        List.Order(sort);
        Assert.That(Enumerable.Range(0, List.Count).Select(i => List[i]), Is.EquivalentTo(Enumerable.Range(0, _page.Count)));
        ChooseEntry[] shown = Shown.ToArray();
        int at = 0, before = -1;
        foreach (ChooseGroup group in List.Groups)
        {
            Assert.That(group.Start, Is.EqualTo(at));
            int[] keys = shown.Skip(at).Take(group.Count).Select(e => GroupOf(e, sort)).Distinct().ToArray();
            Assert.That(keys, Has.Length.EqualTo(1));
            Assert.That(keys[0], Is.GreaterThan(before));
            if (sort == ChooseSort.Size) Assert.That(shown.Skip(at).Take(group.Count).Select(e => e.Definition.Size), Is.Ordered);
            else Assert.That(shown.Skip(at).Take(group.Count).Select(e => e.Name), Is.Ordered.Using<string>(string.CompareOrdinal));
            Assert.That(group.Head.Length > 0 && group.Words.EndsWith('.'), Is.EqualTo(sort != ChooseSort.Name), group.Head);
            (at, before) = (at + group.Count, keys[0]);
        }
        Assert.That((at, List.Sort, List.IsNarrowed, List.Says), Is.EqualTo((_page.Count, sort, false, _page.Count + " Claimants")));
    }

    [Test]
    public void Of_one_kind_any_will_do_and_every_kind_has_to_be_met()
    {
        Ask("Support");
        Assert.That(List.Count, Is.EqualTo(12));
        Ask("Easy");
        Assert.That(Names, Is.EqualTo("Agnes Beatrice Mabel Sorrel"));
        Assert.That((List.IsNarrowed, List.Says, List.Groups.Count), Is.EqualTo((true, $"4 of {_page.Count}", 1)));
        Ask("Solo");
        Assert.That(Names, Is.EqualTo("Bram Hob Ingram Tobias Wat Agnes Beatrice Mabel Sorrel"));
        Ask("Small");
        Assert.That(Names, Is.EqualTo("Mabel"));
        Ask("Giant");
        Assert.That((List.Count, List.Groups.Count, List.Says), Is.EqualTo((0, 0, "Nobody is like that")));
        Ask("Small", "Easy", "Support", "Solo");
        Assert.That(Names, Is.EqualTo("Brakka Ingram Odo and Fen Tobias Wilmot Ursel"));
        Ask("Giant");
        Assert.That((List.Count, List.IsNarrowed), Is.EqualTo((_page.Count, false)), "asked for no longer");
    }

    [Test]
    public void Who_is_of_two_races_is_found_under_both()
    {
        Ask("Human");
        Assert.That(Names, Does.Contain("Tamsin").And.Contain("Tobias").And.Contain("Osric").And.Not.Contain("Lambert").And.Not.Contain("Griselda"));
        Ask("Human", "Dwarf");
        Assert.That(Names, Is.EqualTo("Odo and Fen Aldous Gerta Lambert Tamsin"));
    }

    [TestCase("nell", "Nell")]
    [TestCase("NELL", "Nell")]
    [TestCase("poach", "Nell")]
    [TestCase("oacher", "")]
    [TestCase("lady vesper", "Lady Vesper")]
    [TestCase("vesper lady", "Lady Vesper")]
    [TestCase("queens", "Sorrel")]
    [TestCase("knife", "Rafe")]
    [TestCase("easy healer", "Agnes Beatrice Mabel Sorrel")]
    [TestCase("hunter dwarf", "")]
    [TestCase("giant tank", "Brakka Ingram Tobias Wilmot")]
    [TestCase("beastfolk", "Tibb Alard Barnaby Capel")]
    [TestCase("goblin", "The Duke Mags Fitch")]
    [TestCase("half", "")]
    public void Typing_finds_by_name_title_craft_race_and_all_that_can_be_asked_for(string typed, string found)
    {
        Type(typed);
        Assert.That(Names, Is.EqualTo(found));
    }

    [Test]
    public void Only_letters_and_single_gaps_are_taken_and_can_be_erased()
    {
        Type(" \b\r\t1$n  e'l\u001bl");
        Assert.That(List.Search, Is.EqualTo("n ell"));
        for (int i = 0; i < 3; i++) List.Erase();
        Assert.That(List.Search, Is.EqualTo("n "));
        Type(new string('x', 60));
        Assert.That(List.Search, Has.Length.EqualTo(ChooseList.LongestSearch));
        for (int i = 0; i < 40; i++) List.Erase();
        Assert.That((List.Search, List.Count, List.IsNarrowed), Is.EqualTo(("", _page.Count, false)));
    }

    [Test]
    public void Clearing_shows_everybody_again_in_the_same_order()
    {
        List.Order(ChooseSort.Difficulty);
        Ask("Middle", "Hard");
        Type("mage");
        List.Clear();
        Assert.That((List.Count, List.Search, List.Sort, List.Filters.Any(f => f.On)), Is.EqualTo((_page.Count, "", ChooseSort.Difficulty, false)));
        int version = List.Version;
        List.Clear();
        List.Erase();
        List.Order(ChooseSort.Difficulty);
        Assert.That(List.Version, Is.EqualTo(version), "nothing changed, nothing to draw");
    }

    [Test]
    public void Whatever_changes_is_counted_and_a_search_alone_can_be_taken_back()
    {
        var seen = new List<int> { List.Version };
        foreach (Action change in new Action[] { () => List.Type('w'), () => List.Toggle(0), () => List.Order(ChooseSort.Name), List.Erase, List.Clear })
        {
            change();
            seen.Add(List.Version);
        }
        Assert.That(seen, Is.Ordered.And.Unique);
        List.Type('w');
        Assert.That(List.IsNarrowed, Is.True, "by what was typed alone");
        List.Clear();
        Assert.That((List.IsNarrowed, List.Count), Is.EqualTo((false, _page.Count)));
    }

    [Test]
    public void Whatever_can_be_asked_for_somebody_is_and_no_two_are_called_the_same()
    {
        Assert.That(List.Filters.Select(f => f.Name), Is.Unique);
        Assert.That(List.Filters.Select(f => f.Trait), Is.Ordered);
        foreach (ChooseTrait trait in Enum.GetValues<ChooseTrait>()) Assert.That(List.Filters.Count(f => f.Trait == trait), Is.GreaterThanOrEqualTo(3), trait.ToString());
        for (int i = 0; i < List.Filters.Count; i++)
        {
            List.Toggle(i);
            Assert.That(List.Count, Is.InRange(1, _page.Count - 1), List.Filters[i].Name);
            for (int shown = 0; shown < _page.Count; shown++) Assert.That(List.Has(shown), Is.EqualTo(Shown.Contains(_page[shown])));
            List.Toggle(i);
        }
    }

    [Test]
    public void One_line_says_race_size_and_how_hard_they_are()
    {
        string Of(string name) => Shown.Single(e => e.Definition.Id == "claimant." + name).About;
        Assert.That((Of("tobias"), Of("griselda"), Of("quill")), Is.EqualTo(("Half giant, half human. Large. Easy to play.", "Made. Small. Takes some practice.", "Human. Hard to play.")));
        Assert.That(Shown.Select(e => e.Size).Distinct().Count(), Is.EqualTo(3));
    }
}
