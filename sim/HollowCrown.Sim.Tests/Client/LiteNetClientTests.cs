using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using LiteNetLib;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Client sessions over LiteNetLib against the real server, on the loopback interface.</summary>
public class LiteNetClientTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private sealed class UdpPlayer : IDisposable
    {
        public readonly LiteNetClientTransport Transport = new LiteNetClientTransport();
        public readonly ClientSession Session;

        public UdpPlayer(WireContent wire, TeamId team, int pick, int port)
        {
            Session = new ClientSession(wire, Transport, team, pick);
            Transport.Connect(Session, "127.0.0.1", port);
        }

        public void Dispose() => Transport.Dispose();
    }

    private static (MatchServer Server, LiteNetTransport Transport) Listen(int size = 1)
    {
        var transport = new LiteNetTransport(maxConnections: 2 * size + 2);
        var server = new MatchServer(Content, MatchConfig.Standard(size, 3), transport, new ServerOptions { Bots = null });
        transport.Start(server, port: 0);
        return (server, transport);
    }

    /// <summary>To a server on this computer the client listens to nobody else, and no firewall asks; to any other it must.</summary>
    [Test]
    public void Only_for_a_server_on_this_computer_it_keeps_to_this_computer()
    {
        Assert.That(ListensAt(IPAddress.Loopback), Is.EqualTo(IPAddress.Loopback));
        IPAddress? other = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up).SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a) && !a.ToString().StartsWith("169.254."));
        if (other != null) Assert.That(ListensAt(other), Is.EqualTo(IPAddress.Any));
    }

    /// <summary>Where a client's socket listens that knocks at this address.</summary>
    private static IPAddress ListensAt(IPAddress server)
    {
        using var door = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { ReceiveTimeout = 5000 };
        door.Bind(new IPEndPoint(server, 0));
        using var transport = new LiteNetClientTransport();
        transport.Connect(new ClientSession(new WireContent(Content), transport, TeamId.Team1, 0), server.ToString(), ((IPEndPoint)door.LocalEndPoint!).Port);
        EndPoint from = new IPEndPoint(IPAddress.Any, 0);
        door.ReceiveFrom(new byte[2048], ref from);
        int port = ((IPEndPoint)from).Port;
        return IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners().First(l => l.Port == port && l.AddressFamily == AddressFamily.InterNetwork).Address;
    }

    /// <summary>Polls every end until <paramref name="done"/> or <paramref name="ms"/> pass.</summary>
    private static bool Until(Func<bool> done, LiteNetTransport server, UdpPlayer[] players, int ms = 3000)
    {
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < ms)
        {
            server.Poll();
            foreach (UdpPlayer p in players) p.Transport.Poll();
            if (done()) return true;
            Thread.Sleep(1);
        }
        return false;
    }

    private static int Accepted(MatchServer server, TeamId team) =>
        server.TryGetStats(server.PeerAt(team, 0), out PeerStats s) ? s.InputsAccepted : -1;

    [Test]
    public void Two_sessions_join_over_udp_and_hold_exactly_what_the_server_sees()
    {
        var (server, transport) = Listen();
        using (transport)
        using (var one = new UdpPlayer(server.Wire, TeamId.Team1, 0, transport.Port))
        using (var two = new UdpPlayer(server.Wire, TeamId.Team2, 0, transport.Port))
        {
            UdpPlayer[] both = { one, two };
            Assert.That(Until(() => one.Session.State == ClientState.Joined && two.Session.State == ClientState.Joined, transport, both), Is.True, "joined");
            Assert.That(one.Session.Claimant, Is.EqualTo(server.Session.Team1[0].Id));
            Vec2 start = server.Session.Team1[0].Position;
            one.Session.Queue(Command.Move(UnitId.None, start + new Vec2(4, 0)));
            for (int t = 0; t < 90; t++)
            {
                one.Session.SendInput();
                two.Session.SendInput();
                Assert.That(Until(() => Accepted(server, TeamId.Team1) == t + 1 && Accepted(server, TeamId.Team2) == t + 1, transport, both), Is.True, $"inputs {t}");
                server.Tick();
                uint tick = (uint)server.World.Tick;
                Assert.That(Until(() => one.Session.LatestTick == tick && two.Session.LatestTick == tick, transport, both), Is.True, $"snapshots {tick}");
            }
            var seen = new Snapshot();
            seen.Capture(server.World, TeamId.Team1, server.Wire);
            Assert.That(one.Session.Latest!.ContentEquals(seen), Is.True);
            seen.Capture(server.World, TeamId.Team2, server.Wire);
            Assert.That(two.Session.Latest!.ContentEquals(seen), Is.True);
            Assert.That(one.Session.Stats.Deltas, Is.GreaterThan(80));
            Assert.That((one.Session.Stats.Refused, one.Session.Stats.SnapshotsDropped), Is.EqualTo((0, 0)));
            var move = server.Recording!.Commands.Find(c => c.Command.Unit == one.Session.Claimant);
            Assert.That((move.Tick, move.Command.Point), Is.EqualTo((1L, start + new Vec2(4, 0))));

            int peer = server.PeerAt(TeamId.Team1, 0);
            Assert.That(transport.TryGetWire(peer, out WireStats wire), Is.True);
            server.TryGetStats(peer, out PeerStats payload);
            Assert.That(wire.BytesSent, Is.GreaterThan(payload.BytesSent), "the library's headers and acknowledgements on top of our bytes");
            Assert.That(wire.BytesReceived, Is.GreaterThan(payload.BytesReceived));
            Assert.That(wire.BytesReceived, Is.LessThan(wire.BytesSent), "inputs up weigh less than snapshots down");
            Assert.That(wire.PacketsSent, Is.GreaterThanOrEqualTo(91), "the welcome and 90 snapshots at least");
            Assert.That(wire.WithIpHeaders, Is.EqualTo((wire.BytesSent + 28 * wire.PacketsSent, wire.BytesReceived + 28 * wire.PacketsReceived)));
            Assert.That(transport.TryGetWire(9999, out _), Is.False);
            var log = new BandwidthLog(server, transport);
            Assert.That(log.Report(), Has.Count.EqualTo(2).And.All.Contains("; its connection on the wire ").And.All.Contains(" resent"));
            Assert.That(log.Final().Skip(1), Has.All.Contains("; its connection on the wire "));
            TestContext.Out.WriteLine(string.Join("\n", log.Final()));

            one.Transport.Disconnect();
            Assert.That(Until(() => one.Session.State == ClientState.Disconnected && server.PeerAt(TeamId.Team1, 0) == -1, transport, both),
                Is.True, "a hang-up ends the session and frees the seat");
        }
    }

    /// <summary>A long match's recording is some 90 KB, in many pieces; this one is longer, over a link that loses a tenth.</summary>
    [Test]
    public void The_recording_comes_over_udp_whole_even_over_a_bad_link()
    {
        var (server, transport) = Listen();
        using (transport)
        using (var proxy = new LinkProxy(new IPEndPoint(IPAddress.Loopback, transport.Port), 0, 20, 40, 10, seed: 5))
        using (var one = new UdpPlayer(server.Wire, TeamId.Team1, 0, proxy.Port))
        {
            UdpPlayer[] all = { one };
            Assert.That(Until(() => one.Session.State == ClientState.Joined, transport, all), Is.True);
            server.Tick();
            var random = new Random(8);
            for (int i = 0; i < 20_000; i++) // clicks that a longer match would have had
                server.Recording!.Commands.Add(new global::HollowCrown.Sim.Replays.ReplayCommand(1, Command.Move(one.Session.Claimant, new Vec2(random.NextSingle(), random.NextSingle()))));
            for (int tier = 1; tier <= 5; tier++)
            {
                foreach (Unit u in server.World.Units)
                    if (u.Team == TeamId.Team2 && (tier == 5 ? u.Brain.Kind == BrainKind.Throne : tier == 4 && u.Brain.Kind == BrainKind.Knight || u.Brain.Kind == BrainKind.Bulwark && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier))
                        server.World.Combat.Deal(null, u, global::HollowCrown.Sim.Combat.DamageType.True, 1e7f);
                server.Tick();
            }
            Assert.That(Until(() => one.Session.Recording != null, transport, all, 20_000), Is.True);
            Assert.That((one.Session.Latest!.Result, one.Session.Report!.Result), Is.EqualTo((MatchResult.Team1Won, MatchResult.Team1Won)), "the last snapshot came first, and the report");
            Assert.That(one.Session.Recording!, Has.Length.GreaterThan(120_000));
            Assert.That(global::HollowCrown.Sim.Replays.Replay.Read(new System.IO.MemoryStream(one.Session.Recording!)).Commands, Has.Count.EqualTo(server.Recording!.Commands.Count));
            Assert.That(proxy.Stats.ToClientsDropped, Is.GreaterThan(5));
        }
    }

    [Test]
    public void A_refused_session_learns_why_over_udp()
    {
        var (server, transport) = Listen();
        using (transport)
        using (var one = new UdpPlayer(server.Wire, TeamId.Team1, 0, transport.Port))
        {
            Assert.That(Until(() => one.Session.State == ClientState.Joined, transport, new[] { one }), Is.True);
            using var two = new UdpPlayer(server.Wire, TeamId.Team1, 0, transport.Port);
            Assert.That(Until(() => two.Session.State == ClientState.Refused, transport, new[] { one, two }), Is.True);
            Assert.That(two.Session.Refusal, Is.EqualTo(RefusalReason.SeatTaken));
            Assert.That(one.Session.State, Is.EqualTo(ClientState.Joined));
        }
    }

    /// <summary>
    /// A canary: the LiteNetLib NuGet build leaves its link simulation out (it is compiled only with DEBUG or
    /// SIMULATE_NETWORK), so latency and loss asked of it do nothing, and bad links go through
    /// <see cref="LinkProxy"/>. If a new package version turns it on, this fails: worth knowing either way.
    /// </summary>
    [Test]
    public void LiteNetLib_as_packaged_simulates_neither_latency_nor_loss()
    {
        var serverListener = new EventBasedNetListener();
        var server = new NetManager(serverListener)
        {
            SimulatePacketLoss = true, SimulationPacketLossChance = 50,
            SimulateLatency = true, SimulationMinLatency = 300, SimulationMaxLatency = 300,
        };
        var client = new NetManager(new EventBasedNetListener());
        int got = 0;
        serverListener.ConnectionRequestEvent += r => r.AcceptIfKey("k");
        serverListener.NetworkReceiveEvent += (p, r, c, m) =>
        {
            got++;
            r.Recycle();
        };
        try
        {
            server.Start(0);
            client.Start();
            NetPeer peer = client.Connect("127.0.0.1", server.LocalPort, "k");
            var clock = Stopwatch.StartNew();
            while (peer.ConnectionState != ConnectionState.Connected && clock.ElapsedMilliseconds < 3000) Pump(server, client);
            Assert.That(peer.ConnectionState, Is.EqualTo(ConnectionState.Connected));
            clock.Restart();
            for (int i = 0; i < 100; i++) peer.Send(new byte[] { 1, 2, 3 }, DeliveryMethod.Unreliable);
            while (got < 100 && clock.ElapsedMilliseconds < 2000) Pump(server, client);
            Assert.That(got, Is.EqualTo(100), "none lost");
            Assert.That(clock.ElapsedMilliseconds, Is.LessThan(300), "none delayed");
        }
        finally
        {
            client.Stop();
            server.Stop();
        }
    }

    private static void Pump(NetManager a, NetManager b)
    {
        a.PollEvents();
        b.PollEvents();
        Thread.Sleep(1);
    }

    [Test]
    public void Over_udp_a_session_comes_back_after_a_hang_up_and_after_losing_its_socket_and_no_order_is_lost()
    {
        var (server, transport) = Listen();
        using (transport)
        using (var proxy = new LinkProxy(new IPEndPoint(IPAddress.Loopback, transport.Port), 0, 5, 15, 10, seed: 6))
        using (var one = new UdpPlayer(server.Wire, TeamId.Team1, 0, proxy.Port))
        {
            UdpPlayer[] players = { one };
            ClientSession s = one.Session;
            Assert.That(Until(() => s.State == ClientState.Joined, transport, players), Is.True);
            Unit mine = server.Session.Team1[0];
            var ordered = new System.Collections.Generic.List<CommandType>();
            void Play(int ticks)
            {
                for (int t = 0; t < ticks; t++)
                {
                    if (t % 3 == 0 && s.State == ClientState.Joined)
                    {
                        CommandType type = t % 2 == 0 ? CommandType.Stop : CommandType.Recall;
                        s.Queue(type == CommandType.Stop ? Command.Stop(UnitId.None) : Command.Recall(UnitId.None));
                        ordered.Add(type);
                    }
                    s.SendInput();
                    Until(() => false, transport, players, ms: 10);
                    server.Tick();
                }
            }
            Play(60);

            one.Transport.Disconnect();
            Assert.That(Until(() => s.State == ClientState.Disconnected && server.IsAwaited(TeamId.Team1, 0), transport, players), Is.True,
                "a hang-up: both ends know at once, and the seat waits");
            ordered.Add(CommandType.Stop); // the server's
            Assert.That(one.Transport.Reconnect(), Is.True);
            Assert.That(Until(() => s.State == ClientState.Joined, transport, players), Is.True, "back on the same socket");
            Play(60);

            int peer = server.PeerAt(TeamId.Team1, 0);
            Assert.That(one.Transport.Reconnect(abrupt: true), Is.True, "the network changed: a new socket, the old one silent");
            Assert.That(s.State, Is.EqualTo(ClientState.Connecting));
            Assert.That(Until(() => s.State == ClientState.Joined, transport, players), Is.True, "back from a new socket");
            Assert.That(new BandwidthLog(server, transport).Final().Single(l => l.Contains("Team1 pick 0")), Does.Not.Contain("on the wire"),
                "joined this very tick: no rate yet");
            Assert.That((server.PeerAt(TeamId.Team1, 0) != peer, server.TryGetStats(peer, out _)), Is.EqualTo((true, false)),
                "the token replaced the old connection before it timed out");
            Play(60);
            // The wire rate is over the connection's own life, not the match's: so never below its payload rate.
            server.TryGetStats(server.PeerAt(TeamId.Team1, 0), out PeerStats third);
            double payloadDown = third.BytesSent / ((server.World.Tick - server.JoinedAt(TeamId.Team1, 0)) / 30.0) / 1000;
            string line = new BandwidthLog(server, transport).Final().Single(l => l.Contains("Team1 pick 0"));
            string wireDown = line.Substring(line.IndexOf("on the wire ") + 12).Split(' ')[0];
            Assert.That(double.Parse(wireDown, System.Globalization.CultureInfo.InvariantCulture), Is.GreaterThanOrEqualTo(Math.Floor(payloadDown * 10) / 10), line);

            proxy.SetConditions(0, 0, 0);
            for (int i = 0; i < 60 && s.AcknowledgedFrame != s.Sequence; i++)
            {
                s.SendInput();
                Until(() => false, transport, players, ms: 33);
                server.Tick();
            }
            PeerStats seat = server.SeatStats(TeamId.Team1, 0);
            Assert.That((s.Stats.Reconnects, s.Stats.FramesLost, seat.FramesApplied, seat.InputsRefused),
                Is.EqualTo((2, 0, s.Stats.Frames, 0)), "every frame once, across three connections");
            Assert.That(server.Recording!.Commands.Where(c => c.Command.Unit == mine.Id).Select(c => c.Command.Type), Is.EqualTo(ordered));
            // A rejoin need not start with a full snapshot: the team's history is shared, so when the client's first
            // input (naming a snapshot it still holds) beats the server's next tick, deltas go on from it.
            Assert.That(s.Stats.FullSnapshots, Is.GreaterThanOrEqualTo(1), "a full snapshot at least to start");
            Assert.That(server.Refused, Is.Zero);
        }
    }

    [Test]
    public void The_transport_comes_back_only_for_a_session_it_connected_that_can()
    {
        using var transport = new LiteNetClientTransport();
        Assert.Throws<InvalidOperationException>(() => transport.Reconnect());
        var session = new ClientSession(new WireContent(Content), transport, TeamId.Team1, 0);
        transport.Connect(session, "127.0.0.1", 9); // nobody listens
        Assert.That(transport.Reconnect(), Is.False, "still connecting");
        Assert.That((transport.Reconnect(abrupt: true), session.State), Is.EqualTo((false, ClientState.Disconnected)),
            "never welcomed: dropping it ends it, with no token to come back with");
    }

    [Test]
    public void Kept_a_connection_that_ends_is_made_again_and_one_that_never_was_is_tried_every_second()
    {
        var transport = new LiteNetTransport(maxConnections: 1);
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), transport, new ServerOptions { Bots = null });
        transport.Start(server, port: 0);
        using (transport)
        using (var one = new UdpPlayer(server.Wire, TeamId.Team1, 0, transport.Port))
        {
            double now = 100;
            UdpPlayer[] players = { one };
            Assert.That(Until(() => one.Session.State == ClientState.Joined, transport, players), Is.True);
            ulong token = one.Session.Token;
            one.Transport.Keep(now);
            Assert.That(one.Session.State, Is.EqualTo(ClientState.Joined), "nothing to do while it stands");

            one.Transport.Disconnect();
            Assert.That(Until(() => one.Session.State == ClientState.Disconnected && transport.Connections == 0, transport, players), Is.True);
            one.Transport.Keep(now);
            Assert.That(one.Session.State, Is.EqualTo(ClientState.Connecting), "at once");
            Assert.That(Until(() => one.Session.State == ClientState.Joined, transport, players), Is.True);
            Assert.That((one.Session.Token, one.Session.Stats.Reconnects), Is.EqualTo((token, 1)));

            // The server takes one connection: the next is told that it is full, and stays away.
            using (var two = new UdpPlayer(server.Wire, TeamId.Team2, 0, transport.Port))
            {
                Assert.That(Until(() => two.Session.State == ClientState.Refused, transport, [one, two]), Is.True);
                Assert.That(two.Session.Refusal, Is.EqualTo(RefusalReason.ServerFull));
            }
            one.Transport.Disconnect();
            Assert.That(Until(() => transport.Connections == 0, transport, players), Is.True);

            using var early = new UdpPlayer(server.Wire, TeamId.Team2, 0, port: 0); // nobody is there
            early.Session.OnDisconnected(null, 0);
            Assert.That(early.Session.Unanswered, Is.True);
            early.Transport.Keep(now);
            Assert.That(early.Session.State, Is.EqualTo(ClientState.Connecting));
            early.Session.OnDisconnected(null, 0);
            early.Transport.Keep(now + 0.9 * LiteNetClientTransport.RetrySeconds);
            Assert.That(early.Session.State, Is.EqualTo(ClientState.Disconnected), "not sooner than every second");
            early.Transport.Keep(now + LiteNetClientTransport.RetrySeconds);
            Assert.That((early.Session.State, early.Session.Stats.Reconnects), Is.EqualTo((ClientState.Connecting, 0)));
        }
    }

    [Test]
    public void A_name_is_looked_up_while_the_game_goes_on_and_asked_for_again_until_it_is_found()
    {
        var (server, transport) = Listen();
        var asked = new List<TaskCompletionSource<IPAddress[]>>();
        using (transport)
        using (var client = new LiteNetClientTransport(name =>
        {
            Assert.That(name, Is.EqualTo("a.server"));
            asked.Add(new TaskCompletionSource<IPAddress[]>());
            return asked[^1].Task;
        }))
        {
            var session = new ClientSession(server.Wire, client, TeamId.Team1, 0);
            client.Connect(session, "a.server", transport.Port);
            client.Poll();
            Assert.That((session.State, asked.Count), Is.EqualTo((ClientState.Connecting, 1)), "it waits, and nobody waits for it");
            asked[0].SetException(new SocketException((int)SocketError.HostNotFound));
            client.Poll();
            Assert.That((session.State, session.Trouble), Is.EqualTo((ClientState.Disconnected, ConnectTrouble.NoAddress)));
            client.Keep(1);
            Assert.That((session.State, asked.Count), Is.EqualTo((ClientState.Connecting, 2)));
            asked[1].SetResult([]);
            client.Poll();
            Assert.That((session.State, session.Trouble), Is.EqualTo((ClientState.Disconnected, ConnectTrouble.NoAddress)), "a name without an address");
            client.Keep(2);
            Assert.That(client.Reconnect(abrupt: true), Is.False);
            asked[2].SetResult([IPAddress.Loopback]);
            client.Poll();
            Assert.That((session.State, session.Trouble), Is.EqualTo((ClientState.Disconnected, ConnectTrouble.NoAddress)), "given up before the answer came");
            client.Keep(3);
            asked[3].SetResult([IPAddress.IPv6None, IPAddress.Loopback, IPAddress.IPv6None]);
            Assert.That(Until(() => { client.Poll(); return session.State == ClientState.Joined; }, transport, []), Is.True, "the address of the older kind, which every network has");
            Assert.That(session.Trouble, Is.EqualTo(ConnectTrouble.None));
            client.Disconnect();
            Assert.That(Until(() => { client.Poll(); return session.State == ClientState.Disconnected; }, transport, []), Is.True);
            Assert.That(Until(() => transport.Connections == 0, transport, []), Is.True);
            Assert.That(Until(() => { client.Poll(); return transport.Connections > 0; }, transport, [], ms: 200), Is.False, "the answer counts once");
            client.Keep(4);
            Assert.That((session.State, asked.Count), Is.EqualTo((ClientState.Connecting, 4)), "coming back needs no name server");
        }
    }

    [Test]
    public void What_is_no_name_is_not_found_and_no_fault()
    {
        using var client = new LiteNetClientTransport(name => throw new ArgumentException("too long"));
        var session = new ClientSession(new WireContent(Content), client, TeamId.Team1, 0);
        client.Connect(session, "x", 1);
        Assert.That((session.State, session.Trouble), Is.EqualTo((ClientState.Disconnected, ConnectTrouble.NoAddress)));
        using var own = new LiteNetClientTransport();
        session = new ClientSession(new WireContent(Content), own, TeamId.Team1, 0);
        own.Connect(session, "localhost", 9);
        Assert.That(session.State, Is.EqualTo(ClientState.Connecting));

        var asked = new TaskCompletionSource<IPAddress[]>();
        var closed = new LiteNetClientTransport(name => asked.Task);
        session = new ClientSession(new WireContent(Content), closed, TeamId.Team1, 0);
        closed.Connect(session, "x", 1);
        closed.Dispose();
        asked.SetResult([]);
        closed.Poll();
        Assert.That(session.State, Is.EqualTo(ClientState.Connecting), "an answer after the end is nobody's");
    }

    [Test]
    public void Kept_a_session_refused_or_whose_match_is_over_is_left_alone()
    {
        var (server, transport) = Listen();
        using (transport)
        using (var one = new UdpPlayer(server.Wire, TeamId.Team1, 0, transport.Port))
        using (var taken = new UdpPlayer(server.Wire, TeamId.Team1, 0, transport.Port))
        {
            UdpPlayer[] players = { one, taken };
            Assert.That(Until(() => one.Session.State == ClientState.Joined && taken.Session.State == ClientState.Refused, transport, players)
                || (one.Session.State == ClientState.Refused && taken.Session.State == ClientState.Joined), Is.True);
            UdpPlayer inside = one.Session.State == ClientState.Joined ? one : taken, outside = inside == one ? taken : one;
            outside.Transport.Keep(5);
            Assert.That(outside.Session.State, Is.EqualTo(ClientState.Refused));

            for (int tier = 1; tier <= 5; tier++) // 4: the Throne's guards
            {
                foreach (Unit u in server.World.Units)
                    if (u.Team == TeamId.Team2 && (tier == 5
                            ? u.Brain.Kind == BrainKind.Throne
                            : tier == 4 && u.Brain.Kind == BrainKind.Knight || u.Brain.Kind == BrainKind.Bulwark && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier))
                        server.World.Combat.Deal(null, u, Sim.Combat.DamageType.True, 1e7f);
                server.Tick();
            }
            Assert.That(Until(() => inside.Session.IsOver, transport, players), Is.True);
            inside.Transport.Disconnect();
            Assert.That(Until(() => inside.Session.State == ClientState.Disconnected, transport, players), Is.True);
            inside.Transport.Keep(5);
            Assert.That(inside.Session.State, Is.EqualTo(ClientState.Disconnected));
        }
        using var idle = new LiteNetClientTransport();
        Assert.DoesNotThrow(() => idle.Keep(0), "never connected");
    }

    [Test]
    public void Over_a_slow_lossy_link_every_order_arrives_once_in_order_and_the_session_keeps_up()
    {
        var (server, transport) = Listen();
        using (transport)
        using (var proxy = new LinkProxy(new IPEndPoint(IPAddress.Loopback, transport.Port), 0, 20, 40, 10, seed: 3))
        using (var one = new UdpPlayer(server.Wire, TeamId.Team1, 0, proxy.Port))
        {
            UdpPlayer[] players = { one };
            Assert.That(Until(() => one.Session.State == ClientState.Joined, transport, players), Is.True, "joined through the proxy");
            Unit mine = server.Session.Team1[0];
            Vec2 start = mine.Position;
            var ordered = new System.Collections.Generic.List<Vec2>();
            var clock = Stopwatch.StartNew();
            int laggedBy = 0;
            for (int t = 0; t < 300; t++)
            {
                // 30 Hz, as a client plays: one input and one server tick each 33 ms, an order every other tick.
                if (t % 2 == 0)
                {
                    Vec2 to = start + new Vec2(t % 13, 0);
                    Assert.That(one.Session.Queue(Command.Move(UnitId.None, to)), Is.True);
                    ordered.Add(to);
                }
                one.Session.SendInput();
                Until(() => clock.ElapsedMilliseconds >= (t + 1) * 33L, transport, players);
                server.Tick();
                laggedBy = Math.Max(laggedBy, (int)((uint)server.World.Tick - one.Session.LatestTick));
            }
            proxy.SetConditions(0, 0, 0);
            // What was lost goes again with the next input, until a snapshot says it was taken.
            for (int i = 0; i < 60 && one.Session.AcknowledgedFrame != one.Session.Sequence; i++)
            {
                one.Session.SendInput();
                Until(() => false, transport, players, ms: 33);
                server.Tick();
            }
            Assert.That((one.Session.Sequence, one.Session.AcknowledgedFrame, one.Session.Unacknowledged), Is.EqualTo(((ushort)150, (ushort)150, 0)));
            server.TryGetStats(server.PeerAt(TeamId.Team1, 0), out PeerStats stats);
            Assert.That((stats.FramesApplied, stats.InputsRefused, stats.CommandsDropped), Is.EqualTo((150, 0, 0)), "each order once, none out of order");
            Assert.That(stats.FramesRepeated, Is.GreaterThan(0), "orders went again while unacknowledged");
            Assert.That(stats.InputsAccepted, Is.LessThan(one.Session.Stats.InputsSent), "and some messages were lost");
            var recorded = server.Recording!.Commands.Where(c => c.Command.Unit == mine.Id).Select(c => c.Command.Point).ToList();
            Assert.That(recorded, Is.EqualTo(ordered), "in the order given");
            server.Tick();
            Assert.That(Until(() => one.Session.LatestTick == (uint)server.World.Tick, transport, players), Is.True, "level again on a clean link");
            LinkStats link = proxy.Stats;
            Assert.That(link.ToServerDropped, Is.GreaterThan(0), "the link did lose datagrams");
            Assert.That(link.ToClientsDropped, Is.GreaterThan(0));
            Assert.That(laggedBy, Is.GreaterThanOrEqualTo(2), "and was slow");
            Assert.That(laggedBy, Is.LessThan(SnapshotHistory.DefaultCapacity), "never so far behind that a delta lost its baseline");
            TestContext.Out.WriteLine($"lagged by up to {laggedBy} ticks; {one.Session.Stats.FullSnapshots} full, {one.Session.Stats.Deltas} deltas, " +
                $"{one.Session.Stats.SnapshotsDropped} dropped; {stats.FramesRepeated} repeats skipped; " +
                $"link {link.ToServer}/{link.ToServerDropped} up, {link.ToClients}/{link.ToClientsDropped} down");
        }
    }
}
