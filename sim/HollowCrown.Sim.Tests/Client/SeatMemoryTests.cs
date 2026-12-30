using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>A player whose game closed or crashed gets the seat back by starting it again (M7).</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class SeatMemoryTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "hc-seats-" + Guid.NewGuid().ToString("N"));

    [TearDown]
    public void Clean()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }

    private SeatMemory Memory(string host = "somewhere", int port = 7770, TeamId team = TeamId.Team1, int pick = 0) =>
        new SeatMemory(_folder, host, port, team, pick);

    private static (MatchServer Server, Loopback Loop) Start(ServerOptions? options = null)
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, options ?? new ServerOptions { Bots = null });
        loop.Server = server;
        return (server, loop);
    }

    /// <summary>The game started: the memory read, and a session with what it holds.</summary>
    private (SeatMemory Memory, ClientSession Session) Game(Loopback loop, TeamId team = TeamId.Team1)
    {
        SeatMemory memory = Memory(team: team);
        return (memory, loop.Join(team, 0, token: memory.Token));
    }

    [Test]
    public void The_token_is_written_when_the_seat_is_given_and_takes_it_back_in_the_next_game()
    {
        var (server, loop) = Start();
        var (memory, first) = Game(loop);
        memory.Keep(first);
        Assert.That((memory.Token, File.Exists(memory.File)), Is.EqualTo((0UL, false)), "nothing yet");
        loop.Pump();
        memory.Keep(first);
        Assert.That(first.Token, Is.Not.Zero);
        first.Queue(Command.Stop(UnitId.None));
        first.SendInput();
        loop.Pump();
        server.Tick();
        loop.Leave(first); // the game closed, and nobody told the memory

        var (after, second) = Game(loop);
        Assert.That(after.Token, Is.EqualTo(first.Token));
        Assert.That(second.HasJoined, Is.False);
        loop.Pump();
        Assert.That((second.State, second.Claimant, second.Token, second.HasJoined), Is.EqualTo((ClientState.Joined, first.Claimant, first.Token, true)));

        var (_, other) = Game(loop, TeamId.Team2);
        loop.Pump();
        Assert.That((other.State, other.Token != second.Token), Is.EqualTo((ClientState.Joined, true)), "another seat on the same computer has its own");
    }

    [Test]
    public void A_token_of_a_match_long_gone_is_forgotten_and_the_seat_asked_for_as_new()
    {
        var (_, old) = Start();
        var (memory, first) = Game(old);
        old.Pump();
        memory.Keep(first);

        var (server, loop) = Start();
        var (again, session) = Game(loop);
        var link = new ClientLink(Content, session);
        Assert.That(ClientNotice.Of(link, 0).Title, Is.EqualTo("Connecting"), "not yet known to be a seat to come back to");
        loop.Pump();
        Assert.That((session.State, session.Token, session.Unanswered), Is.EqualTo((ClientState.Disconnected, 0UL, false)), "refused, but not a word of it");
        Assert.That((ClientNotice.Of(link, 0).Title, ClientNotice.Of(link, 0).Detail), Is.EqualTo(("Connecting", "")));
        again.Keep(session);
        Assert.That(File.Exists(again.File), Is.False);
        Assert.That(session.Retry(), Is.True);
        loop.Pump();
        again.Keep(session);
        Assert.That((session.State, session.Claimant), Is.EqualTo((ClientState.Joined, server.Session.Team1[0].Id)));
        Assert.That(Memory().Token, Is.EqualTo(session.Token).And.Not.EqualTo(first.Token), "the new one is remembered");
    }

    [Test]
    public void With_an_old_token_and_the_seat_someone_elses_the_player_is_told_so_and_not_tried_for_ever()
    {
        var (_, loop) = Start();
        loop.Join(TeamId.Team1, 0);
        loop.Pump();
        ClientSession late = loop.Join(TeamId.Team1, 0, token: 12345);
        loop.Pump();
        Assert.That(late.Retry(), Is.True);
        loop.Pump();
        Assert.That((late.State, late.Refusal, late.Retry()), Is.EqualTo((ClientState.Refused, RefusalReason.SeatTaken, false)));
    }

    [Test]
    public void Refused_for_anything_else_or_once_in_the_match_the_token_stays()
    {
        var (_, loop) = Start();
        ClientSession beyond = loop.Join(TeamId.Team1, 4, token: 12345);
        loop.Pump();
        Assert.That((beyond.State, beyond.Refusal, beyond.Token), Is.EqualTo((ClientState.Refused, RefusalReason.NoSuchSeat, 12345UL)));

        ClientSession one = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        loop.Leave(one);
        Assert.That(one.Unanswered, Is.False, "it had its answer");
        (_, Loopback another) = Start(); // the server came up anew while the player was in the middle of the old match
        Assert.That(one.Reconnect(), Is.True);
        one.OnConnected();
        ulong token = one.Token;
        var bytes = new byte[8];
        var w = new BitWriter(bytes);
        new Refusal { Reason = RefusalReason.SeatTaken }.Write(w);
        one.OnDisconnected(bytes, w.ByteCount);
        Assert.That((one.State, one.Token), Is.EqualTo((ClientState.Refused, token)), "what is on the screen is no longer a match: not joined to the new one unasked");
        Assert.That(another.Sent, Is.Zero);
    }

    [Test]
    public void A_remembered_seat_on_a_server_that_does_not_answer_is_tried_on_with_the_token()
    {
        var (_, loop) = Start();
        ClientSession session = loop.Join(TeamId.Team1, 0, token: 12345);
        session.OnDisconnected(null, 0);
        Assert.That((session.State, session.Unanswered, session.Token), Is.EqualTo((ClientState.Disconnected, true, 12345UL)));
        var link = new ClientLink(Content, session);
        Assert.That(ClientNotice.Of(link, 0).Title, Is.EqualTo("Connecting"));
        Assert.That(ClientNotice.Of(link, 0).Detail, Does.StartWith("No answer"));
        Assert.That((session.Retry(), session.Reconnect()), Is.EqualTo((false, true)));
    }

    [Test]
    public void Once_the_match_is_over_the_token_is_forgotten()
    {
        var (server, loop) = Start();
        var (memory, session) = Game(loop);
        loop.Pump();
        server.Tick();
        loop.Pump();
        memory.Keep(session);
        Assert.That(File.Exists(memory.File), Is.True);
        for (int tier = 1; tier <= 5; tier++) // 4: the Throne's guards
        {
            foreach (Unit u in server.World.Units)
                if (u.Team == TeamId.Team2 && (tier == 5
                        ? u.Brain.Kind == BrainKind.Throne
                        : tier == 4 && u.Brain.Kind == BrainKind.Knight || u.Brain.Kind == BrainKind.Bulwark && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier))
                    server.World.Combat.Deal(null, u, Sim.Combat.DamageType.True, 1e7f);
            server.Tick();
            loop.Pump();
        }
        Assert.That(session.IsOver, Is.True);
        memory.Keep(session);
        Assert.That((File.Exists(memory.File), Memory().Token), Is.EqualTo((false, 0UL)));
    }

    [TestCase(RefusalReason.Closing, false)]
    [TestCase(RefusalReason.TooMany, true)]
    public void A_match_that_ended_with_its_server_is_forgotten_but_not_one_that_must_wait(RefusalReason reason, bool kept)
    {
        var (_, loop) = Start();
        var (memory, session) = Game(loop);
        loop.Pump();
        memory.Keep(session);
        Assert.That(File.Exists(memory.File), Is.True);
        var bytes = new byte[Refusal.MaxBytes];
        var w = new BitWriter(bytes);
        new Refusal { Reason = reason }.Write(w);
        session.OnDisconnected(bytes, w.ByteCount);
        memory.Keep(session);
        Assert.That((File.Exists(memory.File), Memory().Token != 0), Is.EqualTo((kept, kept)));
    }

    [Test]
    public void Only_the_same_host_port_and_seat_get_the_token_and_a_broken_file_is_none()
    {
        var (_, loop) = Start();
        var (memory, session) = Game(loop);
        loop.Pump();
        memory.Keep(session);
        Assert.That(Memory().Token, Is.EqualTo(session.Token));
        Assert.That((Memory(host: "elsewhere").Token, Memory(port: 7771).Token, Memory(team: TeamId.Team2).Token, Memory(pick: 1).Token),
            Is.EqualTo((0UL, 0UL, 0UL, 0UL)));
        foreach (string text in new[] { "", "somewhere", "somewhere\n", "somewhere\nhello", "somewhere\n12345678901234567", "somewhere\n1\n2" })
        {
            File.WriteAllText(memory.File, text);
            Assert.That(Memory().Token, Is.Zero, text);
        }
    }

    [Test]
    public void Where_nothing_can_be_written_the_game_goes_on_without_a_memory()
    {
        File.WriteAllText(_folder, "a file where the folder should be");
        try
        {
            var (_, loop) = Start();
            var (memory, session) = Game(loop);
            loop.Pump();
            Assert.DoesNotThrow(() => memory.Keep(session));
            Assert.That((session.State, Memory().Token), Is.EqualTo((ClientState.Joined, 0UL)));
        }
        finally
        {
            File.Delete(_folder);
        }
    }

    [Test]
    public void A_frame_without_news_touches_no_file_and_allocates_nothing()
    {
        var (_, loop) = Start();
        var (memory, session) = Game(loop);
        loop.Pump();
        memory.Keep(session);
        File.Delete(memory.File);
        memory.Keep(session);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) memory.Keep(session);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        Assert.That(File.Exists(memory.File), Is.False);
    }

    /// <summary>The first game crashes without a word over real UDP: the second is in at once, not after the first has timed out.</summary>
    [Test]
    public void Over_udp_a_game_started_again_after_a_crash_is_back_in_its_seat_at_once()
    {
        var transport = new LiteNetTransport(maxConnections: 4);
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), transport, new ServerOptions { Bots = null });
        transport.Start(server, port: 0);
        using (transport)
        using (var crashed = new LiteNetClientTransport())
        using (var started = new LiteNetClientTransport())
        {
            bool Until(LiteNetClientTransport client, SeatMemory memory, ClientSession session, Func<bool> done)
            {
                var clock = Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < 3000)
                {
                    server.Tick();
                    transport.Poll();
                    client.Poll();
                    memory.Keep(session);
                    client.Keep(clock.Elapsed.TotalSeconds);
                    if (done()) return true;
                    Thread.Sleep(1);
                }
                return false;
            }
            SeatMemory first = Memory(port: transport.Port);
            var one = new ClientSession(server.Wire, crashed, TeamId.Team1, 0, first.Token);
            crashed.Connect(one, "127.0.0.1", transport.Port);
            Assert.That(Until(crashed, first, one, () => one.State == ClientState.Joined), Is.True);
            // From here on nobody runs the first one; the server still has its connection.

            SeatMemory second = Memory(port: transport.Port);
            var two = new ClientSession(server.Wire, started, TeamId.Team1, 0, second.Token);
            started.Connect(two, "127.0.0.1", transport.Port);
            Assert.That(Until(started, second, two, () => two.State == ClientState.Joined && two.Latest != null), Is.True);
            Assert.That((two.Claimant, two.Token), Is.EqualTo((one.Claimant, one.Token)));

            // And one with a token of another match joins as new without being asked, on the same transport.
            started.Dispose();
            using var stale = new LiteNetClientTransport();
            SeatMemory third = Memory(port: transport.Port, team: TeamId.Team2);
            var three = new ClientSession(server.Wire, stale, TeamId.Team2, 0, 12345);
            stale.Connect(three, "127.0.0.1", transport.Port);
            Assert.That(Until(stale, third, three, () => three.State == ClientState.Joined), Is.True);
            Assert.That(Memory(port: transport.Port, team: TeamId.Team2).Token, Is.EqualTo(three.Token));
        }
    }
}
