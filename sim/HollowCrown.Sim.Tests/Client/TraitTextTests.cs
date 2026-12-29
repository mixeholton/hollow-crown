using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using HollowCrown.Client;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The small picture on the level's ring: whoever has a passive has one, and nobody else.</summary>
public class TraitTextTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();

    private static IEnumerable<string> Everybody() => Enumerable.Range(0, Content.Claimants.Count).Select(i => Content.Claimants[i].Id);

    /// <summary>As the content has it, not as the code read it: a new passive nobody wrote a text for is found here.</summary>
    private static bool HasPassive(string id)
    {
        using JsonDocument json = JsonDocument.Parse(File.ReadAllText(Claimants.ClaimantCatalogueTests.ContentPath("content/claimants/claimants.json")));
        return json.RootElement.GetProperty("claimants").EnumerateArray().Single(c => c.GetProperty("id").GetString() == id).EnumerateObject().Any(p => p.Name is "passive" or "pairs" or "bodies");
    }

    [TestCaseSource(nameof(Everybody))]
    public void Whoever_has_a_passive_has_a_picture_a_name_and_words_for_it(string id)
    {
        ClaimantDefinition who = Content.Claimants.Get(id);
        string picture = TraitText.PictureOf(who), name = TraitText.Name(who), words = TraitText.Words(who);
        if (!HasPassive(id))
        {
            Assert.That((picture, name, words), Is.EqualTo(("", "", "")));
            return;
        }
        Assert.That(Picture.Of(picture), Is.Not.Null, picture);
        Assert.That(who.Abilities.Concat(who.Pairs).Select(a => a.Id), Has.No.Member(picture), "one of those beside it");
        Assert.That(name, Does.Match("^[A-Z][a-z]+( [a-z]+){0,3}$"));
        Assert.That(words, Does.Match(@"^[A-Z0-9][^\n]+\.$"));
        Assert.That(StatsText.Nature(who).ToLowerInvariant(), Does.EndWith((name + ": " + words).ToLowerInvariant()), "nothing is lost");
    }

    [Test]
    public void No_two_have_the_same()
    {
        var with = Everybody().Select(Content.Claimants.Get).Where(c => TraitText.PictureOf(c).Length > 0).ToList();
        Assert.That(with, Has.Count.EqualTo(33));
        Assert.That(with.Count(c => c.HasPairs), Is.EqualTo(2), "that is the same for whoever has it");
        with.RemoveAt(with.FindLastIndex(c => c.HasPairs));
        Assert.That(with.Select(TraitText.PictureOf), Is.Unique);
        Assert.That(with.Select(TraitText.Name), Is.Unique);
    }

    [Test]
    public void No_picture_is_left_over()
    {
        FieldInfo pages = typeof(PictureBook).GetField("Traits", BindingFlags.Static | BindingFlags.NonPublic)!;
        var drawn = ((IDictionary)pages.GetValue(null)!).Keys.Cast<string>();
        Assert.That(drawn, Is.EquivalentTo(Everybody().Select(id => TraitText.PictureOf(Content.Claimants.Get(id))).Where(p => p.StartsWith("trait.")).Distinct()));
    }

    [TestCase("claimant.gawen", "trait.long_shot", "Long shot", "Attacks hit 6% harder for each metre beyond 3, up to 24%.")]
    [TestCase("claimant.wat", "wat.third_blow", "The third blow", "Every third blow on the same enemy is heavy: it takes 12 (12 + 2.5% max health) physical damage and is stunned for 0.4 s. The count is lost with another enemy, or after 4 s.")]
    [TestCase("claimant.ingram", "trait.post", "The watch", "Every 0.8 s you hold your ground, enemies hurt you 4% less, up to 20%. More than 2 m from where you took post it begins anew.")]
    [TestCase("claimant.tibb", "trait.round", "The round", "An attack on somebody else than the last one brings your first three abilities 0.8 s nearer. After 4 s without an attack anybody will do.")]
    [TestCase("claimant.alard", "trait.tide", "The tide", "It turns every 6 s. At the flood your attacks reach 1.25 m further, at the ebb you attack 20% faster, and 1% more for each level.")]
    [TestCase("claimant.gerta", "trait.pairs", "Two in one", "Each of your first three abilities takes two presses. The same key twice makes that key's own; two different keys, in either order, make a third. What two make together is as good as the two of them: its rank lies halfway between theirs, rounded down.")]
    [TestCase("claimant.brakka", "", "", "")]
    public void It_is_taken_apart_at_its_name(string id, string picture, string name, string words)
    {
        ClaimantDefinition who = Content.Claimants.Get(id);
        Assert.That((TraitText.PictureOf(who), TraitText.Name(who), TraitText.Words(who)), Is.EqualTo((picture, name, words)));
    }
}
