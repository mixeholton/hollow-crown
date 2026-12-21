using System;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading;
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

            one.Transport.Disconnect();
            Assert.That(Until(() => one.Session.State == ClientState.Disconnected && server.PeerAt(TeamId.Team1, 0) == -1, transport, both),
                Is.True, "a hang-up ends the session and frees the seat");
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
