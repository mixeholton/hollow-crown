using System;
using System.IO;
using System.Linq;
using HollowCrown.Client;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The list of what others made, and their licences a sheet at a time.</summary>
public class CreditsPageTests
{
    private string _folder = "";

    [SetUp]
    public void SetUp() => Directory.CreateDirectory(_folder = Path.Combine(Path.GetTempPath(), "credits-" + Guid.NewGuid().ToString("N")));

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private void Put(string file, string name, int lines, string end = "\n") =>
        File.WriteAllText(Path.Combine(_folder, file), string.Join(end, new[] { name, "Does " + name, "Licence of " + name, "" }.Concat(Enumerable.Range(1, lines).Select(i => $"{name} {i}"))) + end);

    [Test]
    public void The_files_are_the_list_in_their_order()
    {
        Put("02-b.txt", "B", 3);
        Put("01-a.txt", "A", 2, "\r\n");
        File.WriteAllText(Path.Combine(_folder, "notes.md"), "not a licence");
        var page = new CreditsPage(_folder);
        Assert.That((page.Count, page.Message, page.Chosen), Is.EqualTo((2, "", 0)));
        Assert.That((page[0].Name, page[0].Does, page[0].Licence, page[1].Name), Is.EqualTo(("A", "Does A", "Licence of A", "B")));
        Assert.That(page[0].Text, Is.EqualTo(new[] { "A 1", "A 2" }));
        Assert.That((page.Text, page.Sheets, page.MayOn, page.MayBack), Is.EqualTo(("A 1\nA 2", 1, false, false)));
    }

    [Test]
    public void A_long_licence_is_turned_over_to_its_end_and_back()
    {
        Put("01.txt", "A", 2 * CreditsPage.Lines + 1);
        Put("02.txt", "B", CreditsPage.Lines);
        var page = new CreditsPage(_folder);
        Assert.That((page.Sheets, page.MayBack, page.MayOn), Is.EqualTo((3, false, true)));
        Assert.That(page.Text, Does.StartWith("A 1\n").And.EndsWith($"A {CreditsPage.Lines}"));
        int before = page.Version;
        page.Back();
        Assert.That((page.Sheet, page.Version), Is.EqualTo((0, before)));
        page.On();
        Assert.That(page.Version, Is.Not.EqualTo(before));
        Assert.That(page.Text, Does.StartWith($"A {CreditsPage.Lines + 1}\n").And.EndsWith($"A {2 * CreditsPage.Lines}"));
        page.On();
        page.On();
        Assert.That((page.Sheet, page.Text, page.MayOn, page.MayBack), Is.EqualTo((2, $"A {2 * CreditsPage.Lines + 1}", false, true)));
        page.Back();
        page.Back();
        Assert.That((page.Sheet, page.MayBack), Is.EqualTo((0, false)));
        page.On();

        before = page.Version;
        page.Choose(1);
        Assert.That((page.Chosen, page.Sheet, page.Sheets, page.Version != before), Is.EqualTo((1, 0, 1, true)), "a full sheet is one, and a new licence starts at its start");
        foreach (int nowhere in new[] { -1, 2 }) page.Choose(nowhere);
        Assert.That((page.Chosen, page.Version), Is.EqualTo((1, before + 1)));
    }

    [Test]
    public void A_folder_that_is_gone_empty_or_damaged_is_said_and_harms_nothing()
    {
        void Nothing(CreditsPage page)
        {
            page.Choose(0);
            page.On();
            page.Back();
            Assert.That((page.Count, page.Sheets, page.Text, page.Version), Is.EqualTo((0, 0, "", 0)));
            Assert.That(page.Message, Does.Contain("\"licences\"").And.Contain("Get the game anew"));
        }
        Nothing(new CreditsPage(Path.Combine(_folder, "none")));
        Nothing(new CreditsPage(_folder));
        Put("01.txt", "A", 1);
        File.WriteAllText(Path.Combine(_folder, "02.txt"), "cut off");
        Nothing(new CreditsPage(_folder));
    }

    [TestCase("a\nb\nc\n\n")]
    [TestCase("\nb\nc\n\nx")]
    [TestCase("a\n\nc\n\nx")]
    [TestCase("a\nb\n\n\nx")]
    [TestCase("a\nb\nc\nd\nx")]
    public void A_licence_without_its_head_or_its_text_is_none(string file) =>
        Assert.Throws<InvalidDataException>(() => Credit.Read(file));

    [Test]
    public void A_licence_of_one_line_will_do() => Assert.That(Credit.Read("a\nb\nc\n\nx").Text, Is.EqualTo(new[] { "x" }));
}
