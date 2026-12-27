using System;
using System.IO;
using System.Linq;
using System.Reflection;
using HollowCrown.Client;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>What the game writes down of an error, and of a game that broke off (M10).</summary>
public class ReportsTests
{
    private const string Head = "Hollow Crown 1\nWindows, 16 GB", Home = @"C:\Users\somebody";
    private string _folder = "";
    private DateTime _now;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "reports-" + Guid.NewGuid().ToString("N"));
        _now = new DateTime(2026, 12, 27, 10, 0, 0);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private Reports Start() => new(_folder, Head, Home, () => _now);

    private string[] Kept(string kind = "") => Directory.GetFiles(_folder, "*_" + kind + "*.txt").OrderBy(f => f, StringComparer.Ordinal).ToArray();

    private int Running() => Directory.GetFiles(_folder, "running-*").Length;

    /// <summary>The game is gone without a word: the system lets go of its file, and nobody deletes it.</summary>
    private static void BreakOff(Reports game) =>
        ((FileStream)typeof(Reports).GetField("_held", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(game)!).Dispose();

    [Test]
    public void A_game_that_is_left_leaves_nothing()
    {
        using (Reports game = Start())
        {
            game.Note("in match");
            Assert.That((Running(), game.HasNew, game.Folder), Is.EqualTo((1, false, _folder)));
        }
        Assert.That((Running(), Kept().Length), Is.EqualTo((0, 0)));
        using Reports next = Start();
        Assert.That((Kept().Length, next.HasNew), Is.EqualTo((0, false)));
    }

    [Test]
    public void One_that_broke_off_is_told_of_at_the_next_start_with_what_it_did_last()
    {
        Reports game = Start();
        _now = _now.AddSeconds(125.4);
        game.Note("in match WXKPT\nand a line that is left out");
        BreakOff(game);
        using (Reports next = Start())
        {
            Assert.That((Running(), next.HasNew), Is.EqualTo((1, true)));
            string text = File.ReadAllText(Kept("broke-off").Single());
            Assert.That(text, Is.EqualTo("The game broke off, or was ended from outside.\nstarted 2026-12-27 10:00:00\n" + Head + "\n\n2:05 in match WXKPT\n"));
        }
        using Reports third = Start();
        Assert.That(Kept(), Has.Length.EqualTo(1), "it is told of once");
    }

    [Test]
    public void One_that_ran_long_keeps_its_start_and_its_end()
    {
        Reports game = Start();
        for (int i = 1; i <= 3 * Reports.Lines; i++) game.Note($"thing {i}.");
        game.Error("first", "");
        Assert.That(File.ReadAllText(Kept("error").Single()), Does.Contain($"Before it:\n0:00 thing {2 * Reports.Lines + 1}.\n").And.EndWith($"thing {3 * Reports.Lines}.\n"));
        BreakOff(game);
        using Reports next = Start();
        string text = File.ReadAllText(Kept("broke-off").Single());
        Assert.That(text, Does.Contain(Head + "\n\n...\n0:00 thing " + (2 * Reports.Lines + 2) + ".\n").And.EndWith($"thing {3 * Reports.Lines}.\n0:00 error: first\n").And.Not.Contain("thing 1."));
    }

    [Test]
    public void Another_copy_of_the_game_that_runs_is_left_alone()
    {
        using Reports one = Start();
        using (Start()) Assert.That((Running(), Kept().Length), Is.EqualTo((2, 0)));
        one.Note("still here");
        Assert.That(Running(), Is.EqualTo(1));
    }

    [Test]
    public void An_error_is_written_down_once_with_where_and_what_came_before()
    {
        using Reports game = Start();
        game.Where = () => "tick 900 as claimant.vesper";
        game.Note("in match");
        _now = _now.AddSeconds(61);
        game.Error("NullReferenceException: nothing", "A.B ()\nC.D ()\n");
        for (int i = 0; i < 1000; i++) game.Error("NullReferenceException: nothing", "A.B ()\nC.D ()\n");
        string file = Kept().Single();
        Assert.That(Path.GetFileName(file), Is.EqualTo("2026-12-27_100101_error.txt"));
        Assert.That(File.ReadAllText(file), Is.EqualTo("2026-12-27 10:01:01, 61 s after the start\n" + Head + "\ntick 900 as claimant.vesper\n\nNullReferenceException: nothing\nA.B ()\nC.D ()\n\nBefore it:\n0:00 in match\n"));

        game.Error("NullReferenceException: nothing", "E.F ()");
        Assert.That(Path.GetFileName(Kept()[0]), Is.EqualTo("2026-12-27_100101_error-2.txt").Or.EqualTo("2026-12-27_100101_error.txt"));
        Assert.That(Kept(), Has.Length.EqualTo(2), "another in the same second");
        Assert.That(File.ReadAllText(Kept("error-2").Single()), Does.EndWith("0:00 in match\n1:01 error: NullReferenceException: nothing\n"));
        for (int i = 0; i < 20; i++) game.Error("another " + i, "");
        Assert.That(Kept(), Has.Length.EqualTo(Reports.PerRun));
    }

    [Test]
    public void Where_the_game_is_may_be_broken_itself()
    {
        using Reports game = Start();
        game.Where = () => throw new InvalidOperationException("nobody knows");
        game.Error("first", "");
        Assert.That(File.ReadAllText(Kept().Single()), Does.Contain("not known: nobody knows").And.Contain("\nfirst\n"));
    }

    [Test]
    public void The_players_name_is_in_none_of_it()
    {
        Reports game = Start();
        game.Note(@"the match is kept in C:\Users\somebody\AppData\matches\1.hcr");
        game.Where = () => "c:/users/Somebody/here";
        game.Error(@"cannot read C:\Users\somebody\x", @"at C:\\Users\\somebody\\y");
        BreakOff(game);
        using Reports next = Start();
        Assert.That(Kept(), Has.Length.EqualTo(2));
        foreach (string file in Kept()) Assert.That(File.ReadAllText(file), Does.Not.Contain("somebody").IgnoreCase.And.Contain(@"~\AppData\matches\1.hcr"));
    }

    [Test]
    public void Only_the_newest_are_kept_and_those_looked_at_are_not_new()
    {
        for (int i = 0; i < Reports.Most + 3; i++)
        {
            using Reports game = Start();
            game.Error("error " + i, "");
            _now = _now.AddMinutes(1);
        }
        Assert.That((Kept().Length, Path.GetFileName(Kept()[0])), Is.EqualTo((Reports.Most, "2026-12-27_100300_error.txt")));
        using Reports last = Start();
        Assert.That(last.HasNew, Is.True);
        last.Look();
        Assert.That(last.HasNew, Is.False);
        last.Error("one more", "");
        Assert.That(last.HasNew, Is.True);
    }

    [Test]
    public void Without_a_place_to_write_the_game_goes_on()
    {
        File.WriteAllText(_folder, "a file where the folder should be");
        try
        {
            using Reports game = Start();
            game.Note("in match");
            game.Error("first", "");
            game.Look();
            Assert.That(game.HasNew, Is.False);
        }
        finally
        {
            File.Delete(_folder);
        }
    }
}
