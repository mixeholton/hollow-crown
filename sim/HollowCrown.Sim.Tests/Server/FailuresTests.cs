using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Client;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>What the server keeps of a match that failed (M10): the error, and the match to play again up to it.</summary>
public class FailuresTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private const int Most = global::HollowCrown.Server.Failures.Most;
    private const uint Protocol = global::HollowCrown.Net.Protocol.Version;
    private readonly List<string> _said = new List<string>();
    private string _folder = "";

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "failures-" + Guid.NewGuid().ToString("N"));
        _said.Clear();
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private Failures Failures() => new(_folder, _said.Add, () => new DateTime(2026, 12, 27, 10, 0, 0));

    private string[] Kept(string pattern) => Directory.Exists(_folder) ? Directory.GetFiles(_folder, pattern) : Array.Empty<string>();

    /// <summary>Plays as it should until a tick, and then cannot think any more.</summary>
    private sealed class Tired : IBot
    {
        private readonly IBot _bot;
        public Tired(IBot bot) => _bot = bot;
        public UnitId Unit => _bot.Unit;
        public int ReactionTicks => _bot.ReactionTicks;

        public void Think(BotContext context)
        {
            if (context.Tick >= 300) throw new InvalidOperationException("thought badly");
            _bot.Think(context);
        }
    }

    private static MatchServer Match(bool recorded = true) => new(Content, MatchConfig.Standard(1, 5), new Loopback(), new ServerOptions
    {
        Bots = (unit, seat, phase) => new Tired(new UtilityBot(unit, seat, phase, BotProfile.For(BotTier.Medium))), RecordReplay = recorded,
    });

    private static Exception Fail(MatchServer match) => Assert.Throws<InvalidOperationException>(() =>
    {
        for (int i = 0; i < 400; i++) match.Tick();
    })!;

    [Test]
    public void The_error_and_the_match_until_then_are_kept()
    {
        MatchServer match = Match();
        Failures().Keep("WXKPT", Fail(match), match);
        string text = File.ReadAllText(Kept("failed_2026-12-27_100000_WXKPT.txt").Single());
        Assert.That(text, Does.StartWith($"match WXKPT failed in tick {match.World.Tick}\nprotocol {Protocol}\n\nSystem.InvalidOperationException: thought badly").And.Contain("Tired.Think"));
        using FileStream stream = File.OpenRead(Kept("failed_2026-12-27_100000_WXKPT.hcr").Single());
        Replay replay = Replay.Read(stream);
        ReplayCheck check = ReplayPlayer.Check(Content, replay);
        Assert.That((check.Matches, check.EndTick, replay.Commands.Count > 0), Is.EqualTo((true, match.World.Tick, true)), check.Summary);
        Assert.That(_said.Single(), Does.StartWith("failure kept: ").And.EndsWith("_WXKPT.txt and .hcr"));
    }

    [Test]
    public void One_without_a_recording_or_before_its_match_leaves_the_error()
    {
        MatchServer match = Match(recorded: false);
        Failures().Keep("match", Fail(match), match);
        Failures().Keep("BCDFG", new InvalidOperationException("made badly"), null);
        Assert.That((Kept("*.txt").Length, Kept("*.hcr").Length), Is.EqualTo((2, 0)));
        Assert.That(File.ReadAllText(Kept("*BCDFG.txt").Single()), Does.StartWith("match BCDFG failed before it began\n").And.Contain("made badly"));
        Assert.That(_said, Has.All.EndsWith(".txt"));
    }

    [Test]
    public void A_folder_that_is_full_or_no_folder_is_said_and_harms_nothing()
    {
        for (int i = 0; i <= Most; i++) Failures().Keep("room-" + i, new InvalidOperationException(), null);
        Assert.That((Kept("*.txt").Length, _said[^1]), Is.EqualTo((Most, $"failure not kept: {_folder} has {Most} already")));
        Directory.Delete(_folder, true);
        File.WriteAllText(_folder, "a file where the folder should be");
        try
        {
            Failures().Keep("room", new InvalidOperationException(), null);
            Assert.That(_said[^1], Does.StartWith("failure not kept: "));
        }
        finally
        {
            File.Delete(_folder);
        }
    }

    [Test]
    public void The_command_line_says_where()
    {
        Assert.That((Program.Parse(Array.Empty<string>()).Reports, Program.Parse(new[] { "--lobby", "2", "--reports", "there" }).Reports), Is.EqualTo(("reports", "there")));
    }
}
