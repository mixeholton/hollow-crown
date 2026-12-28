using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using HollowCrown.Client;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>How a name is written that is made from a content id.</summary>
public class HudNamesTests
{
    [TestCase("brakka.chisel_strike", "Chisel Strike")]
    [TestCase("spell.kings_brand", "King's Brand")]
    [TestCase("spell.headsmans_due", "Headsman's Due")]
    [TestCase("regalia.gaolers_mantle", "Gaoler's Mantle")]
    [TestCase("sorrel.dead_queens_garden", "Dead Queen's Garden")]
    [TestCase("monster.gaoler_of_rams", "Gaoler of Rams")]
    [TestCase("griselda.pull_the_strings", "Pull the Strings")]
    [TestCase("ambrose.call_it_in", "Call It In")]
    [TestCase("piers.three_on_a_string", "Three on a String")]
    [TestCase("rolf.on_the_hook", "On the Hook")]
    [TestCase("tamsin.a_whole_box", "A Whole Box")]
    [TestCase("lambert.the_clock_stops", "The Clock Stops")]
    [TestCase("vesper.lights_out", "Lights Out")]
    [TestCase("some.gaolers", "Gaolers")]
    [TestCase("bulwark", "Bulwark")]
    [TestCase("odd.__two__words_", "Two Words")]
    [TestCase("", "")]
    public void A_name_is_written_as_in_a_book(string id, string name) => Assert.That(HudText.Name(id), Is.EqualTo(name));

    /// <summary>
    /// A new piece or ability whose name says whom it belongs to must be told so in <see cref="HudText"/>: any word with an
    /// s at its end before another word has its apostrophe, or is known here to be no such word.
    /// </summary>
    [Test]
    public void No_name_in_the_game_lacks_its_apostrophe()
    {
        var plain = new HashSet<string> { "Lights" };
        var names = Ids().Select(HudText.Name).Distinct().OrderBy(n => n, System.StringComparer.Ordinal).ToList();
        TestContext.Out.WriteLine(string.Join(", ", names));
        Assert.That(names, Has.Count.GreaterThan(250));
        Assert.That(names.Count(n => n.Contains("'s ")), Is.GreaterThanOrEqualTo(10));
        foreach (string name in names)
        {
            string[] words = name.Split(' ');
            for (int i = 0; i < words.Length - 1; i++)
                Assert.That(!words[i].EndsWith('s') || words[i].EndsWith("'s") || plain.Contains(words[i]), Is.True, name);
        }
    }

    /// <summary>The recap of a death names abilities, and two of one name would tell nothing.</summary>
    [Test]
    public void No_two_abilities_or_pieces_share_a_name()
    {
        global::HollowCrown.Sim.Setup.GameContent content = Setup.MatchFactoryTests.Content();
        var ids = Enumerable.Range(0, content.Claimants.Count).SelectMany(i => content.Claimants[i].Abilities.Concat(content.Claimants[i].Pairs)).Select(a => a.Id)
            .Concat(Enumerable.Range(0, content.Spells.Count).Select(i => content.Spells[i].Id))
            .Concat(Enumerable.Range(0, content.Regalia.Count).Select(i => content.Regalia[i].Id)).ToList();
        Assert.That(ids, Has.Count.GreaterThan(240));
        Assert.That(ids.GroupBy(HudText.Name).Where(g => g.Count() > 1).Select(g => string.Join(" and ", g)), Is.Empty);
        Assert.That((HudText.Name("rafe.the_great_wheel"), HudText.Name("hugh.the_great_wheel")), Is.EqualTo(("Keen Edge", "The Great Wheel")));
    }

    private static IEnumerable<string> Ids()
    {
        string root = Claimants.ClaimantCatalogueTests.ContentPath("content");
        foreach (string file in Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(Path.GetDirectoryName(file)) == "maps") continue; // places on the map have no name on the screen
            using JsonDocument json = JsonDocument.Parse(File.ReadAllText(file));
            foreach (string id in In(json.RootElement).ToList()) yield return id;
        }
    }

    private static IEnumerable<string> In(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Array) return element.EnumerateArray().SelectMany(In);
        if (element.ValueKind != JsonValueKind.Object) return Enumerable.Empty<string>();
        return element.EnumerateObject().SelectMany(p => p.Name == "id" && p.Value.ValueKind == JsonValueKind.String ? new[] { p.Value.GetString()! } : In(p.Value));
    }
}
