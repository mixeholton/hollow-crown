using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Harness;
using Program = HollowCrown.Harness.Program;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>A recorded match looked at again.</summary>
public class FilmTests
{
    private const double Tick = 1.0 / SimInfo.TicksPerSecond;
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    /// <summary>Two minutes, one against one.</summary>
    private static Replay _short = null!;

    [OneTimeSetUp]
    public void RecordOnce() => _short = ReplayCommands.Record(Content, new SoakOptions { TeamSize = 1, MaxMinutes = 2 }, "");

    /// <summary>Frames of one tick each, and what the newest snapshot was after every one.</summary>
    private static void Play(Film film, int ticks, Action<Snapshot>? each = null)
    {
        for (int i = 0; i < ticks; i++)
        {
            film.Advance(Tick / film.Rate + 1e-9);
            each?.Invoke(film.Session.Latest!);
        }
    }

    /// <summary>The whole tape is there.</summary>
    private static Film Of(Replay replay, TeamId team = TeamId.Team1, int pick = 0)
    {
        var tape = new Tape(Content, replay);
        while (tape.Take()) { }
        return new Film(tape, team, pick);
    }

    private static Snapshot Seen(MatchSession session, TeamId team)
    {
        var s = new Snapshot();
        s.Capture(session.World, team, Wire);
        return s;
    }

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void One_sees_again_exactly_what_ones_side_saw(TeamId team)
    {
        var film = Of(_short, team, 0);
        Assert.That((film.Session.State, film.Session.Team, film.Session.Pick, film.Session.Claimant), Is.EqualTo((ClientState.Joined, team, 0, film.Tape.Claimant(team, 0).Id)));
        Assert.That((film.Tick, film.Tape.End, film.TeamSize, film.Session.Latest), Is.EqualTo((0L, 3600L, 1, (Snapshot?)null)));
        var run = new ReplayRun(Content, _short);
        Play(film, 3600, latest =>
        {
            run.Step();
            Assert.That(latest.Tick, Is.EqualTo((uint)run.World.Tick));
            if (run.World.Tick % 7 == 0 || run.World.Tick > 3590) Assert.That(latest.ContentEquals(Seen(run.Session, team)), Is.True, $"tick {latest.Tick}");
        });
        Assert.That((film.IsAtEnd, film.Tick, film.Tape.StraysAt, run.EndsAsRecorded), Is.EqualTo((true, 3600L, -1L, true)));
        Assert.That((film.Session.Stats.Deltas > 3500, film.Session.Stats.SnapshotsDropped), Is.EqualTo((true, 0)));
    }

    [Test]
    public void What_a_player_saw_in_a_match_is_what_the_film_of_it_shows()
    {
        var loop = new Loopback();
        loop.Server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, new ServerOptions());
        ClientSession player = loop.Join(TeamId.Team2, 0);
        loop.Pump();
        var saw = new List<Snapshot>();
        for (int i = 0; i < 900; i++)
        {
            if (i % 40 == 5) player.Queue(global::HollowCrown.Sim.Commands.Command.Move(player.Claimant, new global::HollowCrown.Sim.Core.Vec2(40 + i / 20f, 60)));
            player.SendInput();
            loop.Pump();
            loop.Server.Tick();
            loop.Pump();
            var kept = new Snapshot();
            kept.Capture(loop.Server.World, TeamId.Team2, Wire);
            Assert.That(player.Latest!.ContentEquals(kept), Is.True);
            saw.Add(kept);
        }
        var film = Of(loop.Server.FinishReplay(), TeamId.Team2, 0);
        int at = 0;
        Play(film, 900, latest => Assert.That(latest.ContentEquals(saw[at++]), Is.True, $"tick {latest.Tick}"));
    }

    [Test]
    public void It_can_be_stopped_and_run_slower_and_faster()
    {
        var film = Of(_short);
        for (int i = 0; i < 30; i++) film.Advance(Tick + 1e-9);
        Assert.That((film.Tick, film.Rate, film.IsPaused), Is.EqualTo((30L, 1f, false)));
        Assert.That(film.Now, Is.EqualTo(1).Within(1e-6));

        film.Pause(true);
        for (int i = 0; i < 30; i++) film.Advance(Tick);
        Assert.That((film.Tick, film.IsPaused), Is.EqualTo((30L, true)));
        Assert.That(film.Now, Is.EqualTo(1).Within(1e-6), "the picture stands still too");
        film.Pause(false);

        Assert.That((film.Faster(1), film.Rate), Is.EqualTo((true, 2f)));
        for (int i = 0; i < 30; i++) film.Advance(Tick + 1e-9);
        Assert.That(film.Tick, Is.EqualTo(90L));
        Assert.That((film.Faster(1), film.Faster(1), film.Faster(1), film.Rate), Is.EqualTo((true, true, false, 8f)));
        film.Advance(Tick + 1e-9);
        Assert.That((film.Tick, film.Session.LatestTick), Is.EqualTo((98L, 98u)));
        Assert.That((film.Faster(-9), film.Faster(-1), film.Rate), Is.EqualTo((true, false, 0.5f)));
        for (int i = 0; i < 20; i++) film.Advance(Tick + 1e-9);
        Assert.That(film.Tick, Is.EqualTo(108L));

        film.Faster(1);
        film.Advance(60);
        Assert.That(film.Tick, Is.InRange(115L, 116L), "a frame that hung is not made up for");
        (long at, double now) = (film.Tick, film.Now);
        film.Advance(-5);
        Assert.That((film.Tick, film.Now), Is.EqualTo((at, now)));
    }

    [Test]
    public void One_can_go_to_any_moment_forward_and_back()
    {
        Film film = Of(_short, TeamId.Team2);
        Play(film, 50);
        ClientSession before = film.Session;
        double now = film.Now;
        var run = new ReplayRun(Content, _short);
        while (run.World.Tick < 2000) run.Step();
        Snapshot then = Seen(run.Session, TeamId.Team2);

        film.Go(2000);
        Assert.That((film.Tick, film.Shown, film.IsWaiting, film.Session != before, film.Now), Is.EqualTo((2000L, 2000L, false, true, now)));
        Assert.That((film.Session.Team, film.Session.State, film.Session.LatestTick, film.Session.Stats.SnapshotsDropped), Is.EqualTo((TeamId.Team2, ClientState.Joined, 2000u, 0)));
        Assert.That(film.Session.Latest!.ContentEquals(then), Is.True);
        film.Go(700);
        Assert.That(film.Session.LatestTick, Is.EqualTo(700u));
        Play(film, 1300);
        Assert.That(film.Session.Latest!.ContentEquals(then), Is.True);

        foreach (int tick in new[] { 1, 2, Tape.WholeEvery, Tape.WholeEvery + 1, Tape.WholeEvery + 2 })
        {
            film.Go(tick);
            Assert.That((film.Tick, film.Session.LatestTick, film.Session.Stats.FullSnapshots, film.Session.Stats.Deltas), Is.EqualTo(((long)tick, (uint)tick, 1, (tick - 1) % Tape.WholeEvery)));
        }
        film.Go(-4);
        Assert.That(film.Tick, Is.EqualTo(1L));
        film.Go(long.MaxValue);
        Assert.That((film.Tick, film.IsAtEnd, film.Tape.StraysAt), Is.EqualTo((3600L, true, -1L)));
    }

    [Test]
    public void It_waits_for_a_moment_that_is_not_on_the_tape_yet()
    {
        var tape = new Tape(Content, _short);
        var film = new Film(tape);
        film.Advance(0.2);
        Assert.That((film.Tick, film.Now, film.IsAtEnd), Is.EqualTo((0L, 0.0, false)), "nothing there: the picture's time stands too");
        for (int i = 0; i < 3; i++) tape.Take();
        film.Advance(0.2);
        Assert.That(film.Tick, Is.EqualTo(3L));
        ClientSession before = film.Session;
        film.Go(100);
        film.Advance(0.2);
        Assert.That((film.IsWaiting, film.Shown, film.Tick, film.Session), Is.EqualTo((true, 100L, 3L, before)));
        film.Go(2);
        Assert.That((film.IsWaiting, film.Tick), Is.EqualTo((false, 2L)), "it may be called off");
        film.Go(100);
        while (tape.Ready < 99) tape.Take();
        film.Advance(0.2);
        Assert.That(film.IsWaiting, Is.True);
        tape.Take();
        film.Advance(0.2);
        Assert.That((film.IsWaiting, film.Tick, film.Session.LatestTick), Is.EqualTo((false, 100L, 100u)));
    }

    [Test]
    public void The_tape_is_made_beside_the_game_and_can_be_left_in_the_middle()
    {
        using (var tape = new Tape(Content, _short))
        {
            tape.Start();
            Assert.Throws<InvalidOperationException>(() => tape.Start());
            var film = new Film(tape, TeamId.Team2);
            film.Go(3600);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (film.IsWaiting && clock.Elapsed.TotalSeconds < 60)
            {
                film.Advance(Tick);
                System.Threading.Thread.Sleep(1);
            }
            Assert.That((film.Tick, film.IsAtEnd, tape.Fault, tape.StraysAt), Is.EqualTo((3600L, true, (Exception?)null, -1L)));
            Film whole = Of(_short, TeamId.Team2);
            whole.Go(3600);
            Assert.That(film.Session.Latest!.ContentEquals(whole.Session.Latest!), Is.True);
        }
        var left = new Tape(Content, _short);
        left.Start();
        left.Dispose();
        long at = left.Ready;
        System.Threading.Thread.Sleep(20);
        Assert.That((left.Ready, at < 3600), Is.EqualTo((at, true)));
        Assert.Throws<ArgumentOutOfRangeException>(() => left.Read(TeamId.Team1, at + 1, new byte[Tape.MaxMessage]));
        Assert.Throws<ArgumentOutOfRangeException>(() => left.Read(TeamId.Team1, 0, new byte[Tape.MaxMessage]));
    }

    [Test]
    public void A_jump_while_it_stands_shows_that_moment_and_it_stands_there()
    {
        var film = Of(_short);
        Play(film, 10);
        film.Pause(true);
        film.Go(400);
        for (int i = 0; i < 5; i++) film.Advance(Tick);
        Assert.That((film.Tick, film.Session.LatestTick, film.IsPaused), Is.EqualTo((400L, 400u, true)));
        ClientSession there = film.Session;
        film.Go(400);
        Assert.That((film.IsWaiting, film.Session == there), Is.EqualTo((false, true)), "it is there already");
    }

    [Test]
    public void At_the_end_the_picture_goes_on_until_all_of_it_is_shown_even_when_it_was_stopped()
    {
        var film = Of(_short);
        film.Go(3600);
        film.Faster(3);
        film.Pause(true);
        double now = film.Now;
        film.Advance(0.1);
        Assert.That((film.IsAtEnd, film.Tick), Is.EqualTo((true, 3600L)));
        Assert.That(film.Now, Is.EqualTo(now + 0.1).Within(1e-9));
    }

    [Test]
    public void One_can_look_over_anothers_shoulder_at_the_same_moment()
    {
        Replay three = ReplayCommands.Record(Content, new SoakOptions { TeamSize = 3, MaxMinutes = 0.5 }, "");
        var film = Of(three, TeamId.Team1, 2);
        Assert.That(film.Watch(TeamId.Team1, 1), Is.SameAs(film.Session), "before anything has happened");
        Assert.That(film.Session.Latest, Is.Null);
        Play(film, 100);
        ClientSession there = film.Watch(TeamId.Team2, 2);
        Assert.That((there, there.Team, there.Pick, there.Claimant, there.LatestTick, film.Tick),
            Is.EqualTo((film.Session, TeamId.Team2, 2, film.Tape.Claimant(TeamId.Team2, 2).Id, 100u, 100L)));
        Assert.That(film.Tape.Claimant(TeamId.Team2, 2).Archetype, Is.EqualTo(three.Team2[2]));
        Play(film, 5, latest => Assert.That(latest.Team, Is.EqualTo(TeamId.Team2)));

        film.Watch(TeamId.Team1, 0);
        film.Go(300);
        Assert.That((film.Session.Team, film.Session.Pick, film.Session.LatestTick), Is.EqualTo((TeamId.Team1, 0, 300u)));
        Assert.Throws<ArgumentOutOfRangeException>(() => film.Watch(TeamId.Neutral, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => film.Watch(TeamId.Team1, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => film.Watch(TeamId.Team1, -1));
    }

    [Test]
    public void It_says_from_when_on_it_is_another_match()
    {
        var other = new Replay
        {
            ContentFingerprint = _short.ContentFingerprint, Seed = _short.Seed, Team1 = _short.Team1, Team2 = _short.Team2,
            CheckpointTicks = _short.CheckpointTicks, EndTick = _short.EndTick, Result = _short.Result, FinalHash = _short.FinalHash,
        };
        other.Commands.AddRange(_short.Commands);
        other.Checkpoints.AddRange(_short.Checkpoints);
        other.Checkpoints[2] ^= 1;
        var film = Of(other);
        Play(film, 899);
        Assert.That((film.Tape.StraysAt, film.Tick), Is.EqualTo((900L, 899L)));
    }

    [Test]
    public void A_match_that_ends_sooner_than_its_file_says_ends_there()
    {
        using FileStream file = File.OpenRead(Path.Combine(Path.GetDirectoryName(Program.FindContent())!, "replays", "golden", "1v1_medium.hcr"));
        Replay whole = Replay.Read(file);
        long end = whole.EndTick;
        whole.EndTick += 500;
        Film film = Of(whole);
        Assert.That((film.Tape.End, film.Tape.Ready), Is.EqualTo((end, end)));
        film.Go(end + 100);
        Assert.That((film.IsWaiting, film.Tick, film.IsAtEnd, film.Session.IsOver), Is.EqualTo((false, end, true, true)));
    }

    [Test]
    public void One_that_this_game_cannot_play_is_refused_with_a_reason()
    {
        Replay Like(Action<Replay> change)
        {
            var r = new Replay { ContentFingerprint = Content.Fingerprint, Seed = 1, Team1 = _short.Team1, Team2 = _short.Team2, EndTick = 10 };
            change(r);
            return r;
        }
        Assert.DoesNotThrow(() => Of(Like(_ => { })));
        Assert.That(Assert.Throws<InvalidDataException>(() => Of(Like(r => r.ContentFingerprint++)))!.Message, Is.EqualTo("It was played with another version of the game"));
        Assert.That(Assert.Throws<InvalidDataException>(() => Of(Like(r => r.EndTick = 0)))!.Message, Is.EqualTo("Nothing happened in it"));
        Assert.That(Assert.Throws<InvalidDataException>(() => Of(Like(r => r.EndTick = Tape.LongestMatch + 1)))!.Message, Is.EqualTo("It is damaged"));
        Assert.That(Assert.Throws<InvalidDataException>(() => Of(Like(r => r.Team1 = ["claimant.nobody"])))!.Message, Is.EqualTo("It is damaged"));
        Assert.That(Assert.Throws<InvalidDataException>(() => Of(Like(r => r.Team2 = [])))!.Message, Is.EqualTo("It is damaged"));
    }

    [Test]
    public void Whoever_draws_a_match_draws_a_film_and_sends_and_predicts_nothing()
    {
        var film = Of(_short);
        var link = new ClientLink(Content, film.Session, watches: true);
        int drawn = 0;
        for (int i = 0; i < 900; i++)
        {
            film.Advance(1 / 60.0);
            if (link.Frame(film.Now)) drawn++;
        }
        Assert.That((drawn > 880, link.InputsSent, link.Own.Id.IsNone, link.LatestTick), Is.EqualTo((true, 0, true, (uint)film.Tick)));
        Assert.That(link.LatestTick - link.RenderTick, Is.EqualTo(3).Within(1.1), "a tenth of a second behind, as in a match");
        var scene = new UnitScene(new UnitLooks(Content, Wire));
        scene.Update(link.Interpolator, link.Own);
        Assert.That(Enumerable.Range(0, scene.Count).Any(i => scene[i].Id == film.Session.Claimant), Is.True, "the one looked at is among those drawn");
        double at = link.RenderTick;
        film.Pause(true);
        film.Advance(1);
        link.Frame(film.Now);
        Assert.That(link.RenderTick, Is.EqualTo(at));
    }
}
