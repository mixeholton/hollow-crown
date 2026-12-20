using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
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
    /// SIMULATE_NETWORK), so latency and loss asked of it do nothing and lossy-link tests need their own proxy. If
    /// a new package version turns it on, this fails, and the server's --latency and --loss can use it again.
    /// </summary>
    [Test]
    public void LiteNetLib_as_packaged_simulates_neither_latency_nor_loss()
    {
        var (server, transport) = Listen();
        using (transport)
        using (var one = new UdpPlayer(server.Wire, TeamId.Team1, 0, transport.Port))
        {
            UdpPlayer[] players = { one };
            Assert.That(Until(() => one.Session.State == ClientState.Joined, transport, players), Is.True);
            transport.Simulate(300, 300, 50);
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < 100; i++) one.Session.SendInput();
            Assert.That(Until(() => Accepted(server, TeamId.Team1) == 100, transport, players), Is.True, "none lost");
            Assert.That(clock.ElapsedMilliseconds, Is.LessThan(300), "none delayed");
        }
    }
}
