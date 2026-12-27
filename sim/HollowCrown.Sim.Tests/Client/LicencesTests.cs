using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HollowCrown.Client;
using NUnit.Framework;
using Found = System.Text.RegularExpressions.Match;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>
/// The licences that go out with the game (licences/, gathered by tools/licences.py): that they are whole, fit their
/// page, and are those of what the game is made with now. When one of these fails after an upgrade, run the script again.
/// </summary>
public class LicencesTests
{
    private static string Root(string relative) => Claimants.ClaimantCatalogueTests.ContentPath(relative);

    private static CreditsPage Page() => new(Path.GetDirectoryName(Root("licences/01-alegreya-sans.txt"))!);

    private static Credit Of(string name)
    {
        CreditsPage page = Page();
        return Enumerable.Range(0, page.Count).Select(i => page[i]).Single(c => c.Name == name);
    }

    private static string Plain(string text) => Regex.Replace(text, @"\s+", " ").Trim();

    private static string Text(Credit credit) => Plain(string.Join("\n", credit.Text));

    [Test]
    public void All_have_room_on_the_page()
    {
        CreditsPage page = Page();
        Assert.That(page.Count, Is.InRange(1, CreditsPage.Rows), page.Message);
        for (int i = 0; i < page.Count; i++)
        {
            Assert.That(page[i].Name, Has.Length.LessThanOrEqualTo(36));
            Assert.That(page[i].Text.Where(line => line.Length > CreditsPage.Widest || line.Contains('\t')), Is.Empty, page[i].Name);
            Assert.That(Text(page[i]), Does.Match("(?i)copyright|©"), page[i].Name + " names who made it");
        }
    }

    [TestCase("Alegreya Sans", "unity/Assets/HollowCrown/Fonts/OFL.txt")]
    [TestCase("LiteNetLib", "unity/Packages/com.revenantx.litenetlib/LICENSE.md")]
    public void What_we_keep_ourselves_has_its_whole_licence(string name, string file) =>
        Assert.That(Text(Of(name)), Is.EqualTo(Plain(File.ReadAllText(Root(file)))));

    [Test]
    public void Every_package_our_own_projects_ship_is_named()
    {
        CreditsPage page = Page();
        var names = new HashSet<string>(Enumerable.Range(0, page.Count).Select(i => page[i].Name));
        foreach (string project in new[] { "Sim", "Net", "Client", "Server" })
            foreach (Found package in Regex.Matches(File.ReadAllText(Root($"sim/HollowCrown.{project}/HollowCrown.{project}.csproj")), "PackageReference Include=\"([^\"]+)\""))
                Assert.That(names, Does.Contain(package.Groups[1].Value), project);
    }

    [Test]
    public void They_were_gathered_from_the_engine_the_game_is_built_with()
    {
        string text = Text(Of("Unity"));
        string engine = Regex.Match(File.ReadAllText(Root("unity/ProjectSettings/ProjectVersion.txt")), @"m_EditorVersion: (\S+)").Groups[1].Value;
        Assert.That(text, Does.Contain($"Unity {engine}"));
        string manifest = File.ReadAllText(Root("unity/Packages/manifest.json"));
        foreach (Found package in Regex.Matches(manifest, "\"(com\\.unity\\.(?!ide\\.|modules\\.|test-framework)[^\"]+)\": \"([^\"]+)\""))
            Assert.That(text, Does.Contain($"{package.Groups[1].Value} {package.Groups[2].Value}"));
    }
}
