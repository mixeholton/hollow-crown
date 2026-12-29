using System;
using System.IO;
using HollowCrown.Client;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>That the game's files are read before they are needed, and that nothing goes wrong when they cannot be.</summary>
public class ReadAheadTests
{
    private string _folder = null!;

    [SetUp]
    public void SetUp() => Directory.CreateDirectory(_folder = Path.Combine(Path.GetTempPath(), "hc-ahead-" + Guid.NewGuid().ToString("N")));

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void Every_file_of_the_folder_is_read_to_its_end()
    {
        File.WriteAllBytes(Path.Combine(_folder, "large"), new byte[(2 << 20) + 5]);
        File.WriteAllBytes(Path.Combine(_folder, "small"), new byte[7]);
        File.WriteAllBytes(Path.Combine(_folder, "empty"), Array.Empty<byte>());
        Directory.CreateDirectory(Path.Combine(_folder, "below"));
        File.WriteAllBytes(Path.Combine(_folder, "below", "other"), new byte[100]);
        ReadAhead ahead = ReadAhead.Begin(_folder);
        Assert.That(ahead.Wait(10_000), Is.True);
        Assert.That((ahead.Files, ahead.Bytes, ahead.Done), Is.EqualTo((3, (2L << 20) + 12, true)));
    }

    /// <summary>Unity holds its files open, and reads them meanwhile.</summary>
    [Test]
    public void One_that_is_open_elsewhere_is_read_and_one_that_is_locked_is_left_out()
    {
        string open = Path.Combine(_folder, "a"), locked = Path.Combine(_folder, "b"), last = Path.Combine(_folder, "c");
        foreach (string file in new[] { open, locked, last }) File.WriteAllBytes(file, new byte[10]);
        using var held = new FileStream(open, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);
        using var alone = new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        ReadAhead ahead = ReadAhead.Begin(_folder);
        Assert.That(ahead.Wait(10_000), Is.True);
        Assert.That((ahead.Files, ahead.Bytes), Is.EqualTo((2, 20L)));
    }

    [Test]
    public void No_such_folder_is_nothing_to_read()
    {
        ReadAhead ahead = ReadAhead.Begin(Path.Combine(_folder, "gone"));
        Assert.That((ahead.Wait(10_000), ahead.Files, ahead.Bytes), Is.EqualTo((true, 0, 0L)));
        Assert.Throws<ArgumentNullException>(() => ReadAhead.Begin(null!));
    }
}
