using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>"Make search bars: choose character, items and maybe more" (the owner, 2026-12-30): the shop's.</summary>
public class ShopSearchTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly OwnShop Shop = new OwnHud(Content, new WireContent(Content)).Shop;
    private ShopSearch _find = null!;

    [SetUp]
    public void Begin() => _find = new ShopSearch(Shop);

    private string[] Found(string typed)
    {
        _find.Open();
        foreach (char c in typed) _find.Type(c);
        return Enumerable.Range(0, Shop.Count).Where(_find.Shows).Select(i => Shop[i].Definition.Id).ToArray();
    }

    private static string[] All(System.Func<RegaliaDefinition, bool> which) => Enumerable.Range(0, Shop.Count).Select(i => Shop[i].Definition).Where(which).Select(d => d.Id).ToArray();

    [Test]
    public void Every_piece_is_found_by_its_name()
    {
        for (int i = 0; i < Shop.Count; i++)
            Assert.That(Found(HudText.Name(Shop[i].Definition.Id).Substring(0, System.Math.Min(SearchLine.Longest, HudText.Name(Shop[i].Definition.Id).Length))), Does.Contain(Shop[i].Definition.Id));
        Assert.That(Found("flens"), Is.EqualTo(new[] { "regalia.flensing_knife" }));
        Assert.That((_find.Count, _find.Says), Is.EqualTo((1, $"1 of {Shop.Count} pieces")));
    }

    [TestCase("life steal", RegaliaUse.LifeSteal)]
    [TestCase("lifesteal", RegaliaUse.LifeSteal)]
    [TestCase("healthstealing", RegaliaUse.LifeSteal)]
    [TestCase("antiheal", RegaliaUse.AntiHealing)]
    [TestCase("Anti health", RegaliaUse.AntiHealth)]
    public void And_by_what_it_is_for_in_the_players_own_words(string typed, RegaliaUse use) =>
        Assert.That(Found(typed), Is.SupersetOf(All(d => (RegaliaUses.Of(d) & use) != 0)).And.Not.Empty.And.Length.LessThan(20));

    [Test]
    public void What_it_gives_finds_it_too_and_two_words_must_both_fit()
    {
        Assert.That(Found("mana"), Is.Not.Empty.And.Length.LessThan(Shop.Count / 2));
        Assert.That(Found("cooldown"), Is.EquivalentTo(All(d => d.FlatStats.Concat(d.PercentStats).Contains(Sim.Stats.StatId.AbilityHaste))));
        Assert.That(Found("boots"), Is.SupersetOf(All(d => d.Kind == RegaliaKind.Boots)));
        Assert.That(Found("armor mana"), Is.EquivalentTo(Found("armor").Intersect(Found("mana"))));
        Assert.That(Found("xyz"), Is.Empty);
        Assert.That(_find.Says, Is.EqualTo("No piece is like that"));
    }

    [Test]
    public void It_hears_only_while_it_is_open_and_a_press_begins_it_anew()
    {
        _find.Type('a');
        Assert.That((_find.Line.Text, _find.Count, _find.Says, _find.IsOpen), Is.EqualTo(("", Shop.Count, "", false)));
        Found("flen");
        _find.Erase();
        Assert.That((_find.Line.Text, _find.IsOpen), Is.EqualTo(("fle", true)));
        int version = _find.Version;
        _find.Type('3');
        Assert.That(_find.Version, Is.EqualTo(version), "nothing to draw anew");
        _find.Close(clear: false);
        _find.Type('n');
        _find.Erase();
        Assert.That((_find.Line.Text, _find.IsOpen, _find.Count), Is.EqualTo(("fle", false, 1)), "what was found stands");
        Assert.That(_find.Version, Is.GreaterThan(version));
        _find.Open();
        Assert.That((_find.Line.Text, _find.Count), Is.EqualTo(("", Shop.Count)));
        Found("flen");
        _find.Close(clear: true);
        Assert.That((_find.Line.Text, _find.Count), Is.EqualTo(("", Shop.Count)));
    }
}
