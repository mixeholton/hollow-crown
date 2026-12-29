using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using LiteNetLib;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>The server over real UDP on the loopback, its pacing and its command line (docs/BLUEPRINT.md §3).</summary>
public class LiteNetServerTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    /// <summary>A LiteNetLib client the test drives: connects, says hello, decodes what arrives, sends inputs.</summary>
    private sealed class UdpClient : IDisposable
    {
        private readonly EventBasedNetListener _listener = new EventBasedNetListener();
        private readonly NetManager _manager;
        private readonly WireContent _wire;
        private readonly ClientInput _input = new ClientInput();
        private readonly byte[] _buffer = new byte[256];
        private NetPeer? _peer;

        public UdpClient(WireContent wire)
        {
            _wire = wire;
            _manager = new NetManager(_listener) { AutoRecycle = true };
            _listener.PeerConnectedEvent += p => _peer = p;
            _listener.PeerDisconnectedEvent += (p, info) =>
            {
                Disconnected = info.Reason;
                if (info.AdditionalData.AvailableBytes > 0) Farewell = info.AdditionalData.GetRemainingBytes();
                _peer = null;
            };
            _listener.NetworkReceiveEvent += (p, reader, channel, method) =>
            {
                byte[] data = reader.GetRemainingBytes();
                switch ((MessageType)data[0])
                {
                    case MessageType.Welcome:
                        var welcome = new Welcome();
                        if (welcome.TryRead(new BitReader(data, data.Length))) Welcome = welcome;
                        break;
                    case MessageType.Snapshot:
                    case MessageType.Delta:
                        if ((MessageType)data[0] == MessageType.Delta) Deltas++;
                        else Snapshots++;
                        if (method == DeliveryMethod.ReliableOrdered) Reliable++;
                        if (History.TryReceive(data, data.Length, _wire, out Snapshot? s)) Newest = Math.Max(Newest, s!.Tick);
                        else Undecoded++;
                        break;
                }
            };
            _manager.Start();
        }

        public SnapshotHistory History { get; } = new SnapshotHistory();
        public Welcome? Welcome { get; private set; }
        public DisconnectReason? Disconnected { get; private set; }
        public byte[]? Farewell { get; private set; }
        public uint Newest { get; private set; }
        public int Snapshots, Deltas, Reliable, Undecoded;
        public bool Connected => _peer != null;
        private ushort _sequence;

        public void Connect(int port, string key) => _manager.Connect("127.0.0.1", port, key);

        public void Poll() => _manager.PollEvents();

        public void Hello(TeamId team, int pick, uint version = Protocol.Version)
        {
            var w = new BitWriter(_buffer);
            new Hello { Team = team, Pick = pick, Fingerprint = _wire.Fingerprint, Version = version }.Write(w);
            _peer!.Send(_buffer, 0, w.ByteCount, DeliveryMethod.ReliableOrdered);
        }

        public void Send(params Command[] commands)
        {
            _input.Clear();
            foreach (Command c in commands) _input.TryAdd(in c);
            _input.Sequence = ++_sequence;
            _input.AckedSnapshotTick = Newest;
            var w = new BitWriter(_buffer);
            _input.Write(w);
            _peer?.Send(_buffer, 0, w.ByteCount, DeliveryMethod.Sequenced);
        }

        public void Leave() => _manager.DisconnectAll();

        public void Dispose() => _manager.Stop();
    }

    /// <summary>Polls both ends until <paramref name="done"/> or two seconds pass.</summary>
    private static bool Until(Func<bool> done, LiteNetTransport server, params UdpClient[] clients)
    {
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 2000)
        {
            server.Poll();
            foreach (UdpClient c in clients) c.Poll();
            if (done()) return true;
            Thread.Sleep(1);
        }
        return false;
    }

    internal static (MatchServer Server, LiteNetTransport Transport) Listen(int size = 1, ServerOptions? options = null)
    {
        var transport = new LiteNetTransport(maxConnections: 2 * size + 2);
        var server = new MatchServer(Content, MatchConfig.Standard(size, 3), transport, options ?? new ServerOptions { Bots = null });
        transport.Start(server, port: 0);
        return (server, transport);
    }

    [Test]
    public void Two_clients_play_over_udp_and_end_with_exactly_what_the_server_sees()
    {
        var (server, transport) = Listen();
        using (transport)
        using (var one = new UdpClient(server.Wire))
        using (var two = new UdpClient(server.Wire))
        {
            one.Connect(transport.Port, LiteNetTransport.Key);
            two.Connect(transport.Port, LiteNetTransport.Key);
            Assert.That(Until(() => one.Connected && two.Connected && transport.Connections == 2, transport, one, two), Is.True, "connected");
            one.Hello(TeamId.Team1, 0);
            two.Hello(TeamId.Team2, 0);
            Assert.That(Until(() => one.Welcome != null && two.Welcome != null, transport, one, two), Is.True, "welcomed");
            Assert.That(one.Welcome!.Claimant, Is.EqualTo(server.Session.Team1[0].Id));

            Unit mine = server.Session.Team1[0];
            Vec2 start = mine.Position;
            int peerOne = server.PeerAt(TeamId.Team1, 0), peerTwo = server.PeerAt(TeamId.Team2, 0);
            int Accepted(int peer) => server.TryGetStats(peer, out PeerStats st) ? st.InputsAccepted : -1;
            for (int t = 0; t < 90; t++)
            {
                // Lockstep for the test: each tick waits for both inputs to arrive and both snapshots to come back.
                one.Send(t == 0 ? new[] { Command.Move(mine.Id, start + new Vec2(5, 0)) } : Array.Empty<Command>());
                two.Send();
                Assert.That(Until(() => Accepted(peerOne) == t + 1 && Accepted(peerTwo) == t + 1, transport, one, two), Is.True, $"inputs of tick {t}");
                server.Tick();
                uint tick = (uint)server.World.Tick;
                Assert.That(Until(() => one.Newest == tick && two.Newest == tick, transport, one, two), Is.True, $"snapshots of tick {tick}");
            }
            Assert.That(Until(() => one.Newest == (uint)server.World.Tick && two.Newest == (uint)server.World.Tick, transport, one, two), Is.True,
                "both clients have the last tick");
            ReplayCommand move = server.Recording!.Commands.Find(c => c.Command.Unit == mine.Id);
            Assert.That((move.Tick, move.Command.Type, move.Command.Point), Is.EqualTo((1L, CommandType.Move, start + new Vec2(5, 0))),
                "the move came over the wire and was applied on the first tick");
            Assert.That(mine.Position, Is.Not.EqualTo(start), "and the Claimant set off");
            Assert.That((one.Undecoded, two.Undecoded), Is.EqualTo((0, 0)));
            Assert.That(one.Deltas, Is.GreaterThan(60));
            Assert.That(one.Reliable, Is.EqualTo(one.Snapshots), "only full snapshots went reliable");
            var seen = new Snapshot();
            seen.Capture(server.World, TeamId.Team1, server.Wire);
            Assert.That(one.History.TryGet(one.Newest, out Snapshot got) && got.ContentEquals(seen), Is.True);
            seen.Capture(server.World, TeamId.Team2, server.Wire);
            Assert.That(two.History.TryGet(two.Newest, out got) && got.ContentEquals(seen), Is.True);

            one.Leave();
            Assert.That(Until(() => server.PeerAt(TeamId.Team1, 0) == -1, transport, one, two), Is.True, "leaving frees the seat");
            Assert.That(server.PeerAt(TeamId.Team2, 0), Is.Not.EqualTo(-1));
        }
    }

    [Test]
    public void A_client_without_the_key_never_reaches_the_server()
    {
        var (server, transport) = Listen();
        using (transport)
        using (var client = new UdpClient(server.Wire))
        {
            client.Connect(transport.Port, "some-other-game/1");
            Assert.That(Until(() => client.Disconnected != null, transport, client), Is.True);
            Assert.That(client.Disconnected, Is.EqualTo(DisconnectReason.ConnectionRejected));
            Assert.That(transport.Connections, Is.Zero);
            var refusal = new Refusal();
            Assert.That(refusal.TryRead(new BitReader(client.Farewell!, client.Farewell!.Length)), Is.True, "with a reason its player can be told");
            Assert.That(refusal.Reason, Is.EqualTo(RefusalReason.Version));
        }
    }

    [Test]
    public void Connections_past_the_limit_are_turned_away()
    {
        var transport = new LiteNetTransport(maxConnections: 1);
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), transport, new ServerOptions { Bots = null });
        transport.Start(server, port: 0);
        using (transport)
        using (var first = new UdpClient(server.Wire))
        using (var second = new UdpClient(server.Wire))
        {
            first.Connect(transport.Port, LiteNetTransport.Key);
            Assert.That(Until(() => first.Connected && transport.Connections == 1, transport, first), Is.True);
            second.Connect(transport.Port, LiteNetTransport.Key);
            Assert.That(Until(() => second.Disconnected != null, transport, first, second), Is.True);
            Assert.That(second.Disconnected, Is.EqualTo(DisconnectReason.ConnectionRejected));
            Assert.That(transport.Connections, Is.EqualTo(1));
            var refusal = new Refusal();
            Assert.That((refusal.TryRead(new BitReader(second.Farewell!, second.Farewell!.Length)), refusal.Reason), Is.EqualTo((true, RefusalReason.ServerFull)));
        }
    }

    [Test]
    public void A_refused_hello_ends_the_connection_with_the_reason()
    {
        var (server, transport) = Listen();
        using (transport)
        using (var client = new UdpClient(server.Wire))
        {
            client.Connect(transport.Port, LiteNetTransport.Key);
            Assert.That(Until(() => client.Connected, transport, client), Is.True);
            client.Hello(TeamId.Team1, 0, version: Protocol.Version + 1);
            Assert.That(Until(() => client.Disconnected != null, transport, client), Is.True);
            var refusal = new Refusal();
            Assert.That(client.Farewell, Is.Not.Null);
            Assert.That(refusal.TryRead(new BitReader(client.Farewell!, client.Farewell!.Length)), Is.True);
            Assert.That(refusal.Reason, Is.EqualTo(RefusalReason.Version));
            Assert.That(server.PeerAt(TeamId.Team1, 0), Is.EqualTo(-1));
        }
    }

    [Test]
    public void The_command_line_runs_a_match_and_writes_a_replay_that_checks()
    {
        string file = Path.Combine(Path.GetTempPath(), $"hollow-crown-server-{Guid.NewGuid():N}.hcr");
        try
        {
            Assert.That(Program.Main(new[] { "--size", "1", "--fast", "--ticks", "600", "--port", "0", "--replay", file }), Is.Zero);
            Replay replay;
            using (FileStream f = File.OpenRead(file)) replay = Replay.Read(f);
            Assert.That(replay.EndTick, Is.EqualTo(600));
            Assert.That(replay.Commands.Count, Is.GreaterThan(0), "bots played both seats");
            ReplayCheck check = ReplayPlayer.Check(Content, replay);
            Assert.That(check.Matches, Is.True, check.Summary);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Test]
    public void The_command_line_puts_a_bad_link_in_front_when_asked()
    {
        TextWriter before = Console.Out;
        var output = new StringWriter();
        Console.SetOut(output);
        int code;
        try
        {
            code = Program.Main(new[] { "--size", "1", "--fast", "--ticks", "300", "--port", "0", "--latency", "5-10", "--loss", "5" });
        }
        finally
        {
            Console.SetOut(before);
        }
        Assert.That(code, Is.Zero);
        Assert.That(output.ToString(), Does.Contain("through a link of 5-10 ms each way and 5% loss"));
        Assert.That(output.ToString(), Does.Contain("link: 0 clients"));
        Assert.That(output.ToString(), Does.Contain("bandwidth: no client held a seat"), "the summary, with or without clients");

        output = new StringWriter();
        Console.SetOut(output);
        try
        {
            code = Program.Main(new[] { "--size", "1", "--fast", "--ticks", "30", "--port", "0", "--loss", "5" });
        }
        finally
        {
            Console.SetOut(before);
        }
        Assert.That(code, Is.Zero);
        Assert.That(output.ToString(), Does.Contain("through a link of 0-0 ms each way and 5% loss"), "loss alone is a bad link too");
    }

    [Test]
    public void The_server_logs_bandwidth_every_so_many_ticks_and_never_with_zero()
    {
        var transport = new MatchServerTests.MemoryTransport();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), transport, new ServerOptions { Bots = null });
        var client = new MatchServerTests.TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        var log = new BandwidthLog(server);
        for (int t = 0; t < 60; t++) server.Tick();
        Assert.That(Program.StatsLines(log, 59, 60), Is.Empty, "not on the tick");
        Assert.That(Program.StatsLines(log, 60, 0), Is.Empty, "never");
        var lines = Program.StatsLines(log, 60, 60);
        Assert.That(lines, Has.Count.EqualTo(2));
        Assert.That((lines[0], lines[1]), Is.EqualTo(("2 s:", lines[1])));
        Assert.That(lines[1], Does.StartWith("  Team1 pick 0: down "));
        Assert.That(Program.StatsLines(log, 120, 60), Is.Empty, "nothing new since: no lines, no time stamp");
    }

    // ---------------- Pacing ----------------

    [Test]
    public void The_pacer_gives_30_ticks_a_second_and_drops_a_long_backlog()
    {
        var pacer = new Pacer(30, frequency: 1000, maxCatchUp: 5);
        Assert.That(pacer.Due(0), Is.EqualTo(1), "the first tick at once");
        Assert.That(pacer.Due(33), Is.Zero);
        Assert.That(pacer.UntilNext(33), Is.EqualTo(1));
        Assert.That(pacer.Due(34), Is.EqualTo(1));
        Assert.That(pacer.Due(100), Is.EqualTo(2), "ticks at 66.7 and 100 ms");
        Assert.That(pacer.Due(1000), Is.EqualTo(5), "27 due, at most 5 at once");
        Assert.That(pacer.Dropped, Is.EqualTo(22));
        Assert.That(pacer.Ticks + pacer.Dropped, Is.EqualTo(31), "a second holds ticks 0 to 30");
        Assert.That(pacer.Due(1000), Is.Zero);
        Assert.That(pacer.UntilNext(1000), Is.EqualTo(34), "tick 31 is due at 1033.3 ms");
        Assert.That(pacer.Due(1034), Is.EqualTo(1), "the clock goes on from where it is, not from the backlog");
        Assert.Throws<ArgumentOutOfRangeException>(() => pacer.Due(-1));
    }

    [Test]
    public void A_paced_host_keeps_close_to_30_ticks_a_second()
    {
        var (server, transport) = Listen();
        using (transport)
        {
            var host = new ServerHost(server, transport);
            var clock = Stopwatch.StartNew();
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(5)); // a broken tick limit must not hang the run
            host.Run(maxTicks: 30, paced: true, stop.Token, TimeSpan.Zero);
            Assert.That(server.World.Tick, Is.EqualTo(30));
            Assert.That(clock.Elapsed.TotalSeconds, Is.InRange(0.9, 1.6), "29 waits of a 30th of a second");
        }
    }

    [TestCase(true)]
    [TestCase(false)]
    public void A_host_that_waits_takes_its_first_tick_when_the_last_player_is_in_and_drops_none(bool paced)
    {
        var (server, transport) = Listen(options: new ServerOptions { WaitForPlayers = 1 });
        using (transport)
        {
            var host = new ServerHost(server, transport);
            var clock = Stopwatch.StartNew();
            double begun = 0;
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var player = new LiteNetClientTransport();
            var session = new ClientSession(server.Wire, player, TeamId.Team1, 0);
            var ticks = new List<long>();
            var playing = new Thread(() =>
            {
                Thread.Sleep(700);
                player.Connect(session, "127.0.0.1", transport.Port);
                while (!stop.IsCancellationRequested && session.State != ClientState.Joined)
                {
                    player.Poll();
                    Thread.Sleep(1);
                }
            });
            playing.Start();
            host.Run(maxTicks: 15, paced, stop.Token, TimeSpan.Zero, s =>
            {
                if (ticks.Count == 0) begun = clock.Elapsed.TotalSeconds;
                ticks.Add(s.World.Tick);
            });
            double took = clock.Elapsed.TotalSeconds - begun;
            playing.Join();
            Assert.That(begun, Is.InRange(0.7, 5), "not before the player");
            Assert.That(ticks, Is.EqualTo(Enumerable.Range(1, 15).Select(t => (long)t)), "called for ticks only");
            Assert.That(host.DroppedTicks, Is.Zero, "the wait is no backlog");
            if (paced) Assert.That(took, Is.InRange(0.4, 1.0), "at 30 a second from the first on");
        }
    }

    // ---------------- Command line ----------------

    [Test]
    public void The_server_tells_where_everybody_sits_as_the_game_takes_it()
    {
        MatchConfig config = MatchConfig.WithPicks(Content, 5, 1, new[] { "ysolt", "vesper" });
        string seats = Program.Seats(config);
        Assert.That(seats, Does.StartWith("seats: brakka 1-1, ").And.Contain(", vesper 1-3, ").And.Contain(", ysolt 2-3, "));
        string[] all = seats.Substring("seats: ".Length).Split(", ");
        Assert.That(all, Has.Length.EqualTo(10));
        foreach (string[] seat in all.Select(s => s.Split(' ')))
        {
            var game = LaunchOptions.Parse(new[] { "-hc-join", "here", "-hc-seat", seat[1] });
            Assert.That((game.Team == TeamId.Team1 ? config.Team1 : config.Team2)[game.Pick], Is.EqualTo("claimant." + seat[0]));
        }
    }

    [Test]
    public void The_command_line_reads_every_option_and_refuses_bad_ones()
    {
        Program.Options o = Program.Parse(Array.Empty<string>());
        Assert.That((o.Port, o.Size, o.Seed, o.Bots, o.Fast, o.Ticks, o.StatsEvery), Is.EqualTo((7770, 5, 1UL, true, false, 60L * 60 * 30, 60)));
        Assert.That(o.Picks, Is.Empty);
        Assert.That(Program.Parse(new[] { "--pick", "tobias,ysolt" }).Picks, Is.EqualTo(new[] { "tobias", "ysolt" }));
        o = Program.Parse(new[] { "--port", "9000", "--size", "3", "--seed", "42", "--no-bots", "--ticks", "100", "--fast",
            "--replay", "r.hcr", "--latency", "60-90", "--loss", "5", "--content", "c", "--stats-every", "0" });
        Assert.That((o.Port, o.Size, o.Seed, o.Bots, o.Ticks, o.Fast, o.Replay, o.MinLatency, o.MaxLatency, o.Loss, o.Content, o.StatsEvery),
            Is.EqualTo((9000, 3, 42UL, false, 100L, true, "r.hcr", 60, 90, 5, "c", 0)));
        ServerOptions match = Program.MatchOptions(o);
        Assert.That((match.WaitForPlayers, match.Bots), Is.EqualTo((0, (Sim.Bots.BotMatch.Factory?)null)));
        match = Program.MatchOptions(Program.Parse(new[] { "--wait", "2", "--size", "1" }));
        Assert.That(match.WaitForPlayers, Is.EqualTo(2));
        Assert.That(match.Bots, Is.Not.Null);
        foreach (string[] bad in new[]
        {
            new[] { "--size", "2" }, new[] { "--size" }, new[] { "--port", "70000" }, new[] { "--seed", "-1" },
            new[] { "--latency", "90-60" }, new[] { "--latency", "60" }, new[] { "--loss", "101" }, new[] { "--ticks", "0" }, new[] { "--what" },
            new[] { "--wait", "11" }, new[] { "--size", "1", "--wait", "3" }, new[] { "--wait", "3", "--size", "1" },
            new[] { "--stats-every", "3601" }, new[] { "--stats-every", "-1" }, new[] { "--bots", "dummy" }, new[] { "--bots" },
        })
            Assert.Throws<ArgumentException>(() => Program.Parse(bad), string.Join(" ", bad));
        Assert.That(Program.Main(new[] { "--size", "4" }), Is.EqualTo(2));
    }

    [Test]
    public void The_bots_are_as_good_as_asked()
    {
        MatchConfig config = MatchConfig.Standard(1, 1);
        MatchSession session = MatchFactory.Create(Content, config);
        BotTier Tier(params string[] args) =>
            BotMatch.Seat(session, Content, config, Program.MatchOptions(Program.Parse(args)).Bots!).Cast<UtilityBot>().Select(b => b.Profile.Tier).Distinct().Single();
        Assert.That((Tier(), Tier("--bots", "easy"), Tier("--bots", "medium"), Tier("--bots", "hard")), Is.EqualTo((BotTier.Medium, BotTier.Easy, BotTier.Medium, BotTier.Hard)));
    }

    /// <summary>Whoever started the server ends it by its input, and the match so far is kept.</summary>
    [TestCase("stop\n")]
    [TestCase("")]
    public void A_server_told_so_stops_with_its_input_and_keeps_the_replay(string input)
    {
        string file = Path.Combine(Path.GetTempPath(), "hc-stop-" + Guid.NewGuid().ToString("N") + ".hcr");
        TextReader before = Console.In;
        Console.SetIn(new StringReader(input));
        try
        {
            Task<int> server = Task.Run(() => Program.Main(new[] { "--port", "0", "--size", "1", "--wait", "1", "--stop-on-input", "--replay", file }));
            Assert.That(server.Wait(TimeSpan.FromSeconds(30)), Is.True, "still waiting for its player");
            Assert.That((server.Result, File.Exists(file)), Is.EqualTo((0, true)));
        }
        finally
        {
            Console.SetIn(before);
            File.Delete(file);
        }
    }
}
