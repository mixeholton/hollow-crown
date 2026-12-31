using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Client;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>Before the match: seats, choices, the clock, and handing everybody over.</summary>
public class ChoosingTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);

    private static int Of(string name) => Wire.ArchetypeIndex("claimant." + name);

    private static string Played(MatchServer match, ClientSession by) =>
        match.Session.Team1.Concat(match.Session.Team2).Single(u => u.Id == by.Claimant).Archetype;

    private static (Loopback, ChoosingServer) Open(int size = 5, int wait = 1, int seconds = 0)
    {
        var loop = new Loopback();
        var server = new ChoosingServer(Content, loop, new ChoosingOptions { TeamSize = size, Seed = 9, WaitForPlayers = wait, Seconds = seconds });
        loop.First = server;
        return (loop, server);
    }

    private static MatchServer Begin(Loopback loop, ChoosingServer choosing)
    {
        var match = new MatchServer(Content, choosing.Config(), loop, new ServerOptions { Bots = null });
        (loop.Server, loop.First) = (match, null);
        choosing.HandOver(match);
        loop.Pump();
        return match;
    }

    [Test]
    public void One_alone_chooses_says_so_and_plays_them()
    {
        var (loop, server) = Open();
        ClientSession me = loop.Join(TeamId.Team1, 3, Wire);
        loop.Pump();
        Assert.That((me.State, server.Players, server.IsDone), Is.EqualTo((ClientState.Choosing, 1, false)));
        Assert.That((me.Choosing.TeamSize, me.Choosing.Seconds, me.Choosing[TeamId.Team1, 3].Held, me.Choosing[TeamId.Team1, 2].Held), Is.EqualTo((5, -1, true, false)));
        Assert.That(me.Choose(Of("nell"), ready: false), Is.True);
        loop.Pump();
        Assert.That((me.Choosing[TeamId.Team1, 3].Claimant, me.Choosing[TeamId.Team1, 3].Ready, server.IsDone), Is.EqualTo((Of("nell"), false, false)));
        me.Choose(Of("nell"), ready: true);
        loop.Pump();
        Assert.That(server.IsDone, Is.True);
        Assert.That(server.Config().Team1[3], Is.EqualTo("claimant.nell"));

        MatchServer match = Begin(loop, server);
        Assert.That((me.State, me.Token != 0, match.Players, match.Refused), Is.EqualTo((ClientState.Joined, true, 1, 0)));
        Assert.That(Played(match, me), Is.EqualTo("claimant.nell"));
        match.Tick();
        loop.Pump();
        Assert.That(me.Latest, Is.Not.Null);
        Assert.That(me.Choose(Of("vesper"), ready: true), Is.False, "too late");
    }

    [Test]
    public void The_first_to_choose_somebody_has_them_and_all_see_it()
    {
        var (loop, server) = Open(wait: 2);
        ClientSession one = loop.Join(TeamId.Team1, 0, Wire), two = loop.Join(TeamId.Team2, 0, Wire);
        loop.Pump();
        one.Choose(Of("vesper"), ready: true);
        loop.Pump();
        two.Choose(Of("vesper"), ready: true);
        loop.Pump();
        foreach (ClientSession s in new[] { one, two })
            Assert.That((s.Choosing[TeamId.Team1, 0].Claimant, s.Choosing[TeamId.Team2, 0].Claimant), Is.EqualTo((Of("vesper"), 0)));
        Assert.That(server.IsDone, Is.False);
        one.Choose(Of("quill"), ready: false); // lets her go, and is not ready any more
        loop.Pump();
        two.Choose(Of("vesper"), ready: true);
        loop.Pump();
        Assert.That((server.IsDone, two.Choosing[TeamId.Team2, 0].Claimant), Is.EqualTo((false, Of("vesper"))));
        one.Choose(Of("quill"), ready: true);
        loop.Pump();
        MatchConfig config = server.Config();
        Assert.That((server.IsDone, config.Team1[0], config.Team2[0]), Is.EqualTo((true, "claimant.quill", "claimant.vesper")));
        Begin(loop, server);
        Assert.That((one.State, two.State), Is.EqualTo((ClientState.Joined, ClientState.Joined)));
    }

    [Test]
    public void Ready_alone_waits_for_those_who_are_to_come()
    {
        var (loop, server) = Open(wait: 2);
        ClientSession one = loop.Join(TeamId.Team1, 0, Wire);
        loop.Pump();
        one.Choose(Of("rook"), ready: true);
        loop.Pump();
        Assert.That(server.IsDone, Is.False);
        ClientSession two = loop.Join(TeamId.Team1, 1, Wire);
        loop.Pump();
        Assert.That((server.IsDone, two.Choosing[TeamId.Team1, 0].Claimant, two.Choosing[TeamId.Team1, 0].Ready), Is.EqualTo((false, Of("rook"), true)), "who comes late hears all of it");
        two.Choose(Of("wren"), ready: true);
        loop.Pump();
        Assert.That(server.IsDone, Is.True);
    }

    [Test]
    public void The_clock_runs_once_all_are_there_and_then_somebody_is_drawn_for_who_did_not_choose()
    {
        var (loop, server) = Open(wait: 2, seconds: 60);
        ClientSession one = loop.Join(TeamId.Team1, 0, Wire);
        loop.Pump();
        server.Step(50);
        loop.Pump();
        Assert.That(one.Choosing.Seconds, Is.EqualTo(-1));
        ClientSession two = loop.Join(TeamId.Team2, 4, Wire);
        loop.Pump();
        server.Step(10.5);
        loop.Pump();
        Assert.That((one.Choosing.Seconds, two.Choosing.Seconds), Is.EqualTo((50, 50)));
        loop.Leave(two);
        server.Step(5);
        loop.Pump();
        Assert.That((one.Choosing.Seconds, one.Choosing[TeamId.Team2, 4].Held), Is.EqualTo((-1, false)), "it starts anew");
        two = loop.Join(TeamId.Team2, 4, Wire);
        loop.Pump();
        two.Choose(Of("pell"), ready: false);
        loop.Pump();
        server.Step(59.5);
        Assert.That(server.IsDone, Is.False);
        server.Step(0.6);
        Assert.That(server.IsDone, Is.True);
        MatchConfig config = server.Config();
        Assert.That(config.Team2[4], Is.EqualTo("claimant.pell"), "whom one leaned to counts");
        Begin(loop, server);
        Assert.That((one.State, two.State), Is.EqualTo((ClientState.Joined, ClientState.Joined)));
    }

    [Test]
    public void Without_a_clock_time_does_nothing()
    {
        var (loop, server) = Open();
        ClientSession me = loop.Join(TeamId.Team1, 0, Wire);
        loop.Pump();
        int version = me.ChoosingVersion;
        server.Step(1e6);
        loop.Pump();
        Assert.That((server.IsDone, me.ChoosingVersion), Is.EqualTo((false, version)));
    }

    [Test]
    public void Whoever_drops_comes_back_and_leans_to_the_same_again()
    {
        var (loop, server) = Open();
        ClientSession me = loop.Join(TeamId.Team1, 0, Wire);
        loop.Pump();
        me.Choose(Of("maud"), ready: false);
        loop.Pump();
        loop.Leave(me);
        Assert.That((server.Players, me.State, me.Unanswered), Is.EqualTo((0, ClientState.Disconnected, false)));
        Assert.That(me.Retry(), Is.True);
        loop.Pump();
        Assert.That((me.State, server.Players, me.Choosing[TeamId.Team1, 0].Claimant), Is.EqualTo((ClientState.Choosing, 1, Of("maud"))));
    }

    [Test]
    public void One_who_leaves_leaves_the_others_to_begin()
    {
        var (loop, server) = Open();
        ClientSession one = loop.Join(TeamId.Team1, 0, Wire), two = loop.Join(TeamId.Team1, 1, Wire);
        loop.Pump();
        one.Choose(Of("maud"), ready: true);
        loop.Pump();
        Assert.That(server.IsDone, Is.False);
        loop.Leave(two);
        Assert.That(server.IsDone, Is.True);
    }

    [Test]
    public void One_may_change_to_a_free_seat_and_takes_ones_choice_along()
    {
        var (loop, server) = Open();
        ClientSession one = loop.Join(TeamId.Team1, 0, Wire), two = loop.Join(TeamId.Team1, 1, Wire);
        loop.Pump();
        one.Choose(Of("maud"), ready: true);
        loop.Pump();
        Assert.That(one.Move(TeamId.Team2, 4), Is.True);
        loop.Pump();
        Assert.That((one.Team, one.Pick, two.Team, two.Pick), Is.EqualTo((TeamId.Team2, 4, TeamId.Team1, 1)));
        Assert.That((two.Choosing[TeamId.Team1, 0].Held, two.Choosing[TeamId.Team2, 4].Claimant, two.Choosing[TeamId.Team2, 4].Ready), Is.EqualTo((false, Of("maud"), true)));
        two.Move(TeamId.Team2, 4); // somebody sits there
        loop.Pump();
        Assert.That((two.Team, two.Pick, server.Players, server.Refused), Is.EqualTo((TeamId.Team1, 1, 2, 0)));
        two.Move(TeamId.Team1, 1); // and there one sits oneself
        loop.Pump();
        Assert.That((two.Team, two.Pick, two.Choosing[TeamId.Team1, 1].Held), Is.EqualTo((TeamId.Team1, 1, true)));
        Assert.That((one.Move(TeamId.Team1, 5), one.Move(TeamId.Team1, -1)), Is.EqualTo((false, false)), "no such seat");
        two.Choose(Of("rook"), ready: true);
        loop.Pump();
        Assert.That(server.IsDone, Is.True);
        one.Move(TeamId.Team1, 0); // too late: the line-ups are made
        two.Choose(Of("nell"), ready: false);
        loop.Pump();
        MatchServer match = Begin(loop, server);
        Assert.That((one.State, Played(match, one), match.Session.Team2[4].Id == one.Claimant, Played(match, two)), Is.EqualTo((ClientState.Joined, "claimant.maud", true, "claimant.rook")));
        Assert.That(one.Move(TeamId.Team1, 0), Is.False);
    }

    [Test]
    public void The_same_are_turned_away_as_by_the_match()
    {
        var (loop, server) = Open(size: 1);
        ClientSession first = loop.Join(TeamId.Team1, 0, Wire);
        loop.Pump();
        ClientSession second = loop.Join(TeamId.Team1, 0, Wire), past = loop.Join(TeamId.Team2, 1, Wire);
        loop.Pump();
        Assert.That((second.Refusal, past.Refusal), Is.EqualTo((RefusalReason.SeatTaken, RefusalReason.NoSuchSeat)));
        // With the token of a match gone by, as the game started again brings along: it forgets it and asks anew.
        ClientSession old = loop.Join(TeamId.Team2, 0, Wire, token: 77);
        loop.Pump();
        Assert.That((old.State, old.Token), Is.EqualTo((ClientState.Disconnected, 0ul)));
        old.Retry();
        loop.Pump();
        Assert.That((old.State, first.State, server.Players), Is.EqualTo((ClientState.Choosing, ClientState.Choosing, 2)));
    }

    [Test]
    public void Another_version_or_content_is_told_so()
    {
        foreach (var (hello, reason) in new[]
                 {
                     (new Hello { Version = Protocol.Version + 1, Fingerprint = Wire.Fingerprint }, RefusalReason.Version),
                     (new Hello { Fingerprint = Wire.Fingerprint + 1 }, RefusalReason.Content),
                 })
        {
            var transport = new Ear();
            var server = new ChoosingServer(Content, transport, new ChoosingOptions());
            server.OnConnected(1);
            Say(server, w => hello.Write(w));
            var refusal = new Refusal();
            Assert.That(refusal.TryRead(new BitReader(transport.Farewell!, transport.Farewell!.Length)), Is.True);
            Assert.That((refusal.Reason, server.Players), Is.EqualTo((reason, 0)));
        }
    }

    [Test]
    public void Nonsense_is_counted_and_changes_nothing()
    {
        var transport = new Ear();
        var server = new ChoosingServer(Content, transport, new ChoosingOptions());
        server.OnConnected(1);
        Say(server, w => new Choice { Claimant = Of("rook"), Ready = true }.Write(w)); // no seat yet
        Assert.That((server.Refused, server.IsDone), Is.EqualTo((1, false)));
        Say(server, w => new Hello { Fingerprint = Wire.Fingerprint }.Write(w));
        Say(server, w => new Hello { Fingerprint = Wire.Fingerprint }.Write(w)); // again
        Say(server, w => new Choice { Claimant = 0, Ready = true }.Write(w));
        Say(server, w => new Choice { Claimant = Wire.ArchetypeIndex(Content.Monsters.MonsterIds.First()), Ready = true }.Write(w));
        server.OnReceived(1, new byte[] { (byte)MessageType.Choice }, 1);
        server.OnReceived(1, new byte[] { (byte)MessageType.SeatWish }, 1);
        server.OnReceived(1, new byte[] { 200, 1, 2 }, 3);
        server.OnReceived(1, new byte[2], 5);
        server.OnReceived(44, new byte[2], 2);
        Assert.That((server.Refused, server.Players, server.IsDone), Is.EqualTo((9, 1, false)));
        server.OnDisconnected(44);
        Assert.That(server.Config().Team1, Has.Count.EqualTo(5));
    }

    [Test]
    public void A_seat_there_is_not_in_so_small_a_match_is_nonsense_too()
    {
        var server = new ChoosingServer(Content, new Ear(), new ChoosingOptions { TeamSize = 1 });
        server.OnConnected(1);
        Say(server, w => new Hello { Fingerprint = Wire.Fingerprint }.Write(w));
        Say(server, w => new SeatWish { Team = TeamId.Team2, Pick = 1 }.Write(w));
        Assert.That((server.Refused, server.Players), Is.EqualTo((1, 1)));
    }

    [Test]
    public void Options_that_cannot_be_are_refused()
    {
        foreach (ChoosingOptions o in new[]
                 {
                     new ChoosingOptions { TeamSize = 2 }, new ChoosingOptions { WaitForPlayers = 0 }, new ChoosingOptions { TeamSize = 1, WaitForPlayers = 3 },
                     new ChoosingOptions { Seconds = -1 }, new ChoosingOptions { Seconds = Choosing.MostSeconds + 1 },
                 })
            Assert.Throws<ArgumentOutOfRangeException>(() => new ChoosingServer(Content, new Ear(), o));
    }

    [Test]
    public void The_messages_come_back_as_they_went_and_fit()
    {
        var sent = new Choosing();
        sent.Reset(5);
        sent.Seconds = Choosing.MostSeconds;
        (sent.Room, sent.Team, sent.Pick, sent.Bots) = (RoomCode.Last, TeamId.Team2, 4, BotTier.Hard);
        for (int i = 0; i < 5; i++)
        {
            sent[TeamId.Team1, i] = new ChoosingSeat { Held = true, Claimant = Wire.ArchetypeCount - 1 - i, Ready = i % 2 == 0 };
            sent[TeamId.Team2, i] = new ChoosingSeat { Held = i == 1, Claimant = i, Ready = i == 3 };
        }
        var bytes = new byte[Choosing.MaxBytes];
        var w = new BitWriter(bytes);
        Assert.That(sent.Write(w), Is.True);
        var got = new Choosing();
        Assert.That(got.TryRead(new BitReader(bytes, w.ByteCount), Wire), Is.True);
        Assert.That((got.TeamSize, got.Seconds, got.Room, got.Team, got.Pick, got.Bots), Is.EqualTo((5, Choosing.MostSeconds, RoomCode.Last, TeamId.Team2, 4, BotTier.Hard)));
        foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
            for (int i = 0; i < 5; i++) Assert.That(got[team, i], Is.EqualTo(sent[team, i]));
        for (int count = 0; count < w.ByteCount; count++) Assert.That(new Choosing().TryRead(new BitReader(bytes, count), Wire), Is.False, $"cut to {count}");
        sent[TeamId.Team2, 4].Claimant = Wire.ArchetypeCount;
        w.Reset();
        sent.Write(w);
        Assert.That(got.TryRead(new BitReader(bytes, w.ByteCount), Wire), Is.False, "nobody has that number");
        Assert.That(got[TeamId.Team2, 4].Claimant, Is.EqualTo(4), "and what stood stands");

        var choice = new Choice();
        w.Reset();
        new Choice { Claimant = Of("nell"), Ready = true }.Write(w);
        Assert.That(w.ByteCount, Is.LessThanOrEqualTo(Choice.MaxBytes));
        Assert.That(choice.TryRead(new BitReader(bytes, w.ByteCount), Wire), Is.True);
        Assert.That((choice.Claimant, choice.Ready), Is.EqualTo((Of("nell"), true)));

        var wish = new SeatWish();
        w.Reset();
        new SeatWish { Team = TeamId.Team2, Pick = 4 }.Write(w);
        Assert.That(w.ByteCount, Is.LessThanOrEqualTo(SeatWish.MaxBytes));
        Assert.That(wish.TryRead(new BitReader(bytes, w.ByteCount)), Is.True);
        Assert.That((wish.Team, wish.Pick), Is.EqualTo((TeamId.Team2, 4)));
        Assert.That(new SeatWish().TryRead(new BitReader(bytes, 1)), Is.False);
    }

    [Test]
    public void Random_bytes_break_neither_end()
    {
        var random = new Random(4);
        var transport = new Ear();
        var server = new ChoosingServer(Content, transport, new ChoosingOptions());
        server.OnConnected(1);
        Say(server, w => new Hello { Fingerprint = Wire.Fingerprint }.Write(w));
        var loop = new Loopback { First = new ChoosingServer(Content, new Ear(), new ChoosingOptions()) };
        ClientSession session = loop.Join(TeamId.Team1, 0, Wire);
        session.OnConnected();
        for (int i = 0; i < 20_000; i++)
        {
            var bytes = new byte[1 + random.Next(40)];
            random.NextBytes(bytes);
            bytes[0] = (byte)(i % 3 == 0 ? MessageType.Choice : i % 3 == 1 ? MessageType.Choosing : MessageType.SeatWish);
            server.OnReceived(1, bytes, bytes.Length);
            session.OnReceived(bytes, bytes.Length);
        }
        Assert.That((server.Players, session.State == ClientState.Joined), Is.EqualTo((1, false)));
    }

    /// <summary>The whole way over UDP, as the server's program goes it.</summary>
    [Test]
    public void Over_the_network_they_choose_and_play_in_one_connection()
    {
        using var transport = new LiteNetTransport(4);
        var choosing = new ChoosingServer(Content, transport, new ChoosingOptions { TeamSize = 1, WaitForPlayers = 1 });
        transport.Start(choosing, 0);
        using var client = new LiteNetClientTransport();
        var session = new ClientSession(Wire, client, TeamId.Team2, 0);
        client.Connect(session, "127.0.0.1", transport.Port);
        void Until(Func<bool> done, Action? also = null)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!done())
            {
                Assert.That(clock.Elapsed.TotalSeconds, Is.LessThan(20));
                client.Poll();
                also?.Invoke();
                Thread.Sleep(1);
            }
        }
        using var enough = new CancellationTokenSource();
        bool? gathered = null;
        var gathering = new Thread(() => gathered = ServerHost.Gather(choosing, transport, enough.Token));
        gathering.Start();
        try
        {
            Until(() => session.State == ClientState.Choosing);
            session.Choose(Of("emeric"), true);
            Until(() => gathered != null);
        }
        finally
        {
            enough.Cancel();
            gathering.Join();
        }
        Assert.That(gathered, Is.True);
        var match = new MatchServer(Content, choosing.Config(), transport, new ServerOptions { Bots = null });
        transport.Serve(match);
        choosing.HandOver(match);
        Until(() => session.Latest != null, () =>
        {
            transport.Poll();
            match.Tick();
            session.SendInput();
        });
        Assert.That((Played(match, session), session.Stats.Reconnects), Is.EqualTo(("claimant.emeric", 0)));
    }

    [Test]
    public void A_gathering_can_be_called_off()
    {
        using var transport = new LiteNetTransport(4);
        var choosing = new ChoosingServer(Content, transport, new ChoosingOptions());
        transport.Start(choosing, 0);
        Assert.That(ServerHost.Gather(choosing, transport, new CancellationToken(true)), Is.False);
    }

    [Test]
    public void The_program_takes_seconds_or_picks_and_not_both()
    {
        Assert.That(Program.Parse(new[] { "--choose", "90" }).Choose, Is.EqualTo(90));
        Assert.That((Program.Parse(Array.Empty<string>()).Choose, Program.MatchOptions(Program.Parse(new[] { "--choose", "0", "--wait", "2" })).WaitForPlayers), Is.EqualTo((-1, 0)));
        Assert.Throws<ArgumentException>(() => Program.Parse(new[] { "--choose", "0", "--pick", "nell" }));
        Assert.Throws<ArgumentException>(() => Program.Parse(new[] { "--choose", "-1" }));
    }

    private static void Say(ChoosingServer server, Func<BitWriter, bool> write)
    {
        var bytes = new byte[64];
        var w = new BitWriter(bytes);
        write(w);
        server.OnReceived(1, bytes, w.ByteCount);
    }

    private sealed class Ear : IServerTransport
    {
        public byte[]? Farewell;
        public int MaxUnreliableBytes(int peer) => 1200;
        public void Send(int peer, byte[] data, int count, bool reliable) { }
        public void Disconnect(int peer, byte[]? data, int count) => Farewell = data.AsSpan(0, count).ToArray();
    }
}
