using System;
using System.IO;
using System.Linq;
using HollowCrown.Harness;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Replays;

/// <summary>Replays and golden-replay checking (docs/BLUEPRINT.md §4 and §10).</summary>
public class ReplayTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    /// <summary>Three minutes of Medium 1v1: Levies meet, bots fight, buy and level up.</summary>
    private static Replay _short = null!;

    [OneTimeSetUp]
    public void RecordOnce() =>
        _short = ReplayCommands.Record(Content, new SoakOptions { TeamSize = 1, MaxMinutes = 3 }, "--size 1 --minutes 3");

    private static Replay RoundTrip(Replay replay)
    {
        using var stream = new MemoryStream();
        replay.Write(stream);
        stream.Position = 0;
        return Replay.Read(stream);
    }

    private static Replay Copy(Replay r, Func<ReplayCommand, ReplayCommand>? change = null)
    {
        Replay c = RoundTrip(r);
        if (change == null) return c;
        for (int i = 0; i < c.Commands.Count; i++) c.Commands[i] = change(c.Commands[i]);
        return c;
    }

    // ---------------- The file ----------------

    [Test]
    public void The_head_alone_says_who_played_how_long_and_how_it_ended()
    {
        using var stream = new MemoryStream();
        _short.Write(stream);
        stream.Position = 0;
        Replay head = Replay.ReadHead(stream);
        Assert.That((head.ContentFingerprint, head.Seed, head.EndTick, head.Result, head.FinalHash), Is.EqualTo((_short.ContentFingerprint, _short.Seed, _short.EndTick, _short.Result, _short.FinalHash)));
        Assert.That((head.Team1, head.Team2, head.Commands.Count, head.Checkpoints.Count), Is.EqualTo((_short.Team1, _short.Team2, 0, 0)));
    }

    [Test]
    public void A_file_with_a_crowd_of_names_is_refused_before_there_is_room_made_for_them()
    {
        var crowd = new Replay { Team1 = new string[65], Team2 = new[] { "b" }, EndTick = 1 };
        Array.Fill(crowd.Team1, "a");
        using var stream = new MemoryStream();
        crowd.Write(stream);
        stream.Position = 0;
        Assert.That(Assert.Throws<InvalidDataException>(() => Replay.Read(stream))!.Message, Is.EqualTo("too many names"));
    }

    [Test]
    public void A_replay_reads_back_exactly_as_it_was_written()
    {
        var replay = new Replay
        {
            ContentFingerprint = 0xDEADBEEFCAFEF00DUL, Seed = 7, Team1 = new[] { "claimant.vesper" }, Team2 = new[] { "claimant.quill" },
            Note = "--size 1 ünïcode", CheckpointTicks = 45, EndTick = 123456, Result = MatchResult.Team2Won, FinalHash = 42,
        };
        replay.Commands.Add(new ReplayCommand(1, Command.Move(new UnitId(3, 1), new Vec2(12.345f, -0.5f))));
        replay.Commands.Add(new ReplayCommand(1, Command.Cast(new UnitId(300, 70000), 3, new Vec2(float.Epsilon, 1e30f), new UnitId(9, 2))));
        replay.Commands.Add(new ReplayCommand(90000, Command.Buy(new UnitId(0, 1), 11)));
        replay.Commands.Add(new ReplayCommand(90001, Command.Attack(new UnitId(1, 1), new UnitId(2, 5))));
        replay.Checkpoints.AddRange(new[] { 1UL, ulong.MaxValue, 0UL });

        Replay back = RoundTrip(replay);

        Assert.That((back.ContentFingerprint, back.Seed, back.Note, back.CheckpointTicks, back.EndTick, back.Result, back.FinalHash),
            Is.EqualTo((replay.ContentFingerprint, 7UL, replay.Note, 45, 123456L, MatchResult.Team2Won, 42UL)));
        Assert.That(back.Team1, Is.EqualTo(replay.Team1));
        Assert.That(back.Team2, Is.EqualTo(replay.Team2));
        Assert.That(back.Checkpoints, Is.EqualTo(replay.Checkpoints));
        Assert.That(back.Commands, Has.Count.EqualTo(4));
        for (int i = 0; i < 4; i++)
        {
            Command a = replay.Commands[i].Command, b = back.Commands[i].Command;
            Assert.That(back.Commands[i].Tick, Is.EqualTo(replay.Commands[i].Tick));
            Assert.That((b.Type, b.Unit, b.Point, b.Target, b.Slot), Is.EqualTo((a.Type, a.Unit, a.Point, a.Target, a.Slot)), $"command {i}");
        }
    }

    /// <summary>Format 1 knew nothing of bodies: the same file without the byte that names one is an order for all.</summary>
    [Test]
    public void An_order_keeps_its_body_and_the_format_before_bodies_is_read()
    {
        byte[] Written(int body)
        {
            var replay = new Replay { Team1 = new[] { "claimant.odo" }, Team2 = new[] { "claimant.quill" } };
            replay.Commands.Add(new ReplayCommand(7, Command.Move(new UnitId(3, 1), new Vec2(12f, 5f), body)));
            replay.Commands.Add(new ReplayCommand(9, Command.Buy(new UnitId(3, 1), 11)));
            using var s = new MemoryStream();
            replay.Write(s);
            return Unzip(s.ToArray());
        }
        byte[] first = Written(1), second = Written(2);
        Replay back = Replay.Read(new MemoryStream(Zip(second)));
        Assert.That((back.Commands[0].Command.Body, back.Commands[1].Command.Body), Is.EqualTo((2, 0)));

        int at = Enumerable.Range(0, first.Length).Single(i => first[i] != second[i]);
        byte[] old = second.Where((_, i) => i != at).ToArray();
        old[4] = 1;
        back = Replay.Read(new MemoryStream(Zip(old)));
        Assert.That((back.Commands.Count, back.Commands[0].Command.Body, back.Commands[0].Command.Point, back.Commands[1].Command.Slot), Is.EqualTo((2, 0, new Vec2(12f, 5f), 11)));
        old[4] = 0;
        Assert.Throws<InvalidDataException>(() => Replay.Read(new MemoryStream(Zip(old))));
    }

    [Test]
    public void Commands_out_of_tick_order_are_refused_when_writing()
    {
        var replay = new Replay();
        replay.Commands.Add(new ReplayCommand(5, Command.Stop(new UnitId(0, 1))));
        replay.Commands.Add(new ReplayCommand(4, Command.Stop(new UnitId(0, 1))));
        Assert.Throws<InvalidOperationException>(() => replay.Write(new MemoryStream()));
    }

    [TestCase("not gzip")]
    [TestCase("wrong magic")]
    [TestCase("wrong version")]
    [TestCase("cut short")]
    public void Anything_but_a_whole_replay_of_this_format_is_refused(string damage)
    {
        byte[] good;
        using (var s = new MemoryStream()) { _short.Write(s); good = s.ToArray(); }
        byte[] raw = Unzip(good);
        byte[] bad = damage switch
        {
            "not gzip" => new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 },
            "wrong magic" => Zip(raw.Select((b, i) => i == 0 ? (byte)'X' : b).ToArray()),
            "wrong version" => Zip(raw.Select((b, i) => i == 4 ? (byte)(Replay.FormatVersion + 1) : b).ToArray()),
            _ => Zip(raw.Take(raw.Length - 5).ToArray()),
        };
        Assert.Throws<InvalidDataException>(() => Replay.Read(new MemoryStream(bad)));
    }

    private static byte[] Unzip(byte[] gz)
    {
        using var input = new System.IO.Compression.GZipStream(new MemoryStream(gz), System.IO.Compression.CompressionMode.Decompress);
        using var output = new MemoryStream();
        input.CopyTo(output);
        return output.ToArray();
    }

    private static byte[] Zip(byte[] raw)
    {
        using var output = new MemoryStream();
        using (var gz = new System.IO.Compression.GZipStream(output, System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true)) gz.Write(raw, 0, raw.Length);
        return output.ToArray();
    }

    // ---------------- Recording ----------------

    [Test]
    public void A_recording_keeps_the_setup_every_command_and_a_hash_every_ten_seconds()
    {
        Assert.That(_short.EndTick, Is.EqualTo(3 * 60 * SimInfo.TicksPerSecond));
        Assert.That(_short.Result, Is.EqualTo(MatchResult.Ongoing));
        Assert.That(_short.Checkpoints, Has.Count.EqualTo(18));
        Assert.That(_short.Checkpoints.Distinct().Count(), Is.EqualTo(18), "the state moves on");
        Assert.That(_short.Team1, Is.EqualTo(MatchConfig.Standard(1).Team1));
        Assert.That(_short.ContentFingerprint, Is.EqualTo(Content.Fingerprint));
        Assert.That(_short.Note, Is.EqualTo("--size 1 --minutes 3"));
        Assert.That(_short.Commands.Select(c => c.Command.Type).Distinct(), Is.SupersetOf(new[] { CommandType.Move, CommandType.Buy, CommandType.LevelUp }));
        Assert.That(_short.Commands.Zip(_short.Commands.Skip(1), (a, b) => a.Tick <= b.Tick).All(x => x), Is.True);
        Assert.That(_short.Commands.All(c => c.Tick >= 1 && c.Tick <= _short.EndTick), Is.True);
    }

    [Test]
    public void A_recorder_starts_on_the_first_tick_and_takes_nothing_after_it_is_finished()
    {
        MatchConfig config = MatchConfig.Standard(1);
        MatchSession session = MatchFactory.Create(Content, config);
        session.Match.Step();
        Assert.Throws<ArgumentException>(() => new ReplayRecorder(session, Content, config));

        MatchSession fresh = MatchFactory.Create(Content, config);
        var recorder = new ReplayRecorder(fresh, Content, config);
        recorder.Step();
        recorder.Finish();
        Assert.Throws<InvalidOperationException>(() => recorder.Step());
    }

    // ---------------- Checking ----------------

    [Test]
    public void Played_back_without_its_bots_a_recording_matches_checkpoint_for_checkpoint()
    {
        ReplayCheck check = ReplayPlayer.Check(Content, Copy(_short));
        Assert.That(check.Matches, Is.True, check.Summary);
        Assert.That(check.Summary, Is.EqualTo("matches (3:00, Ongoing)"));
        Assert.That(check.ContentChanged, Is.False);
    }

    [Test]
    public void One_changed_command_is_found_at_the_first_checkpoint_after_it()
    {
        // Buy another piece with the first purchase after the first minute: gold and inventory differ for good. (A
        // changed move can wash out: bots re-send rally points, and the walk back lands on the same spot exactly.)
        long minute = 60 * SimInfo.TicksPerSecond;
        int index = _short.Commands.FindIndex(c => c.Tick > minute && c.Command.Type == CommandType.Buy);
        Assume.That(index, Is.GreaterThanOrEqualTo(0), "the bots shop after the first minute");
        long changedAt = _short.Commands[index].Tick;
        Replay tampered = Copy(_short);
        Command buy = tampered.Commands[index].Command;
        tampered.Commands[index] = new ReplayCommand(changedAt, Command.Buy(buy.Unit, buy.Slot == 0 ? 1 : 0));

        ReplayCheck check = ReplayPlayer.Check(Content, tampered);

        Assert.That(check.Matches, Is.False);
        long firstCheckpointAfter = (changedAt / _short.CheckpointTicks + 1) * _short.CheckpointTicks;
        Assert.That(check.FirstDifferentCheckpoint, Is.EqualTo(firstCheckpointAfter));
        Assert.That(check.Summary, Does.StartWith("went another way by"));
    }

    [Test]
    public void A_different_ending_is_reported_even_when_every_checkpoint_matched()
    {
        Replay longer = Copy(_short);
        longer.EndTick += 5; // as if it had run five more ticks
        ReplayCheck check = ReplayPlayer.Check(Content, longer);
        Assert.That(check.Matches, Is.False);
        Assert.That(check.FirstDifferentCheckpoint, Is.EqualTo(-1));

        Replay other = Copy(_short);
        other.FinalHash ^= 1;
        Assert.That(ReplayPlayer.Check(Content, other).Summary, Is.EqualTo("same checkpoints, different final state"));
    }

    [Test]
    public void One_that_fails_when_played_says_when_and_how()
    {
        Replay bad = Copy(_short);
        bad.CheckpointTicks = 0; // no replay in a file has that: it fails in the first tick
        ReplayCheck check = ReplayPlayer.Check(Content, bad);
        Assert.That((check.Matches, check.EndTick), Is.EqualTo((false, 1L)));
        Assert.That(check.Summary, Does.StartWith("fails at 0:00 (tick 1): System.DivideByZeroException"));

        var first = new ReplayRun(Content, Copy(_short));
        first.Step();
        (bad.EndTick, bad.Result, bad.FinalHash) = (1, first.World.Result, new StateHasher().Hash(first.World));
        Assert.That(ReplayPlayer.Check(Content, bad).Matches, Is.False, "as one that is kept: it failed where its recording ends");
    }

    [Test]
    public void Played_against_changed_content_a_replay_says_so()
    {
        GameContent early = TeamBrainTests.EarlyCrown(); // the crown at 40 s instead of 20 minutes
        Assert.That(early.Fingerprint, Is.Not.EqualTo(Content.Fingerprint));

        ReplayCheck check = ReplayPlayer.Check(early, Copy(_short));

        Assert.That(check.ContentChanged, Is.True);
        Assert.That(check.Matches, Is.False);
        Assert.That(check.Summary, Does.StartWith("content changed since recording; went another way by 0:40"));
    }

    // ---------------- Content fingerprint ----------------

    [Test]
    public void The_content_fingerprint_is_the_same_for_the_same_files_and_moves_with_one_character()
    {
        GameContent again = GameContent.Load(MatchFactoryTests.Read);
        Assert.That(again.Fingerprint, Is.EqualTo(Content.Fingerprint));
        Assert.That(again.Fingerprint, Is.Not.EqualTo(Fingerprints.Empty));

        GameContent spaced = GameContent.Load(path => path.EndsWith("economy.json", StringComparison.Ordinal) ? MatchFactoryTests.Read(path) + " " : MatchFactoryTests.Read(path));
        Assert.That(spaced.Fingerprint, Is.Not.EqualTo(Content.Fingerprint), "even a trailing space");

        Assert.That(Fingerprints.Add(Fingerprints.Add(Fingerprints.Empty, "ab"), "c"),
            Is.Not.EqualTo(Fingerprints.Add(Fingerprints.Add(Fingerprints.Empty, "a"), "bc")), "pieces are kept apart");
    }

    // ---------------- The harness ----------------

    [Test]
    public void Record_keeps_its_options_in_the_note_but_not_the_output_file_or_content_folder()
    {
        var (options, output, content, note) = ReplayCommands.ParseRecord(
            "replay record --size 5 --out x.hcr --bots hard --content /c --vs easy --minutes 2".Split(' '));
        Assert.That((options.TeamSize, options.Team1Bots, options.Team2Bots, options.MaxMinutes), Is.EqualTo((5, "hard", "easy", 2.0)));
        Assert.That((output, content, note), Is.EqualTo(("x.hcr", "/c", "--size 5 --bots hard --vs easy --minutes 2")));
    }

    [TestCase("replay")]
    [TestCase("replay play x.hcr")]
    [TestCase("replay record --size 1")]
    [TestCase("replay record --out")]
    [TestCase("replay check")]
    [TestCase("replay check --fast x.hcr")]
    public void A_bad_replay_command_line_is_refused(string line) =>
        Assert.That(Program.Main(line.Split(' ')), Is.EqualTo(2));

    [Test]
    public void Rerecord_makes_the_same_replay_again_from_its_note_and_check_passes_then_fails_on_a_changed_file()
    {
        string dir = Path.Combine(Path.GetTempPath(), "hc-replay-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string file = Path.Combine(dir, "short.hcr");
            string content = Path.GetDirectoryName(Path.GetDirectoryName(MatchFactoryTestsPath()))!;
            using (FileStream s = File.Create(file)) Copy(_short).Write(s);

            Assert.That(Program.Main(new[] { "replay", "rerecord", file, "--content", content }), Is.EqualTo(0));
            Replay again;
            using (FileStream s = File.OpenRead(file)) again = Replay.Read(s);
            Assert.That((again.FinalHash, again.EndTick, again.Commands.Count), Is.EqualTo((_short.FinalHash, _short.EndTick, _short.Commands.Count)));
            Assert.That(Program.Main(new[] { "replay", "check", file, "--content", content }), Is.EqualTo(0));

            Replay changed = Copy(_short);
            changed.FinalHash ^= 1;
            using (FileStream s = File.Create(file)) changed.Write(s);
            Assert.That(Program.Main(new[] { "replay", "check", file, "--content", content }), Is.EqualTo(1));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    /// <summary>A file inside the repository's content folder (its parent's parent is the folder).</summary>
    private static string MatchFactoryTestsPath() => Path.Combine(Program.FindContent(), "maps", "hollow_court.json");
}
