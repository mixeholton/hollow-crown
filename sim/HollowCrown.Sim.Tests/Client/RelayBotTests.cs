using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Harness;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Bots that play as network clients: every command crosses the wire (docs/BLUEPRINT.md §3).</summary>
public class RelayBotTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    /// <summary>A server with no bots of its own, a client in every seat, and relay bots playing them.</summary>
    private sealed class RelayedMatch
    {
        public readonly MatchServer Server;
        public readonly Loopback Loop = new Loopback();
        public readonly List<ClientSession> Sessions = new List<ClientSession>();
        public readonly RelayBots Bots;

        public RelayedMatch(int size, ulong seed, BotProfile? profile = null)
        {
            MatchConfig config = MatchConfig.Standard(size, seed);
            Server = new MatchServer(Content, config, Loop, new ServerOptions { Bots = null });
            Loop.Server = Server;
            foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
                for (int pick = 0; pick < size; pick++) Sessions.Add(Loop.Join(team, pick));
            Loop.Pump();
            Bots = new RelayBots(Server.World, BotMatch.Utilities(Server.Session, Content, config, profile), Sessions);
        }

        public void Tick()
        {
            Bots.Think();
            Loop.Pump();
            Server.Tick();
            Loop.Pump();
        }

        public void Run(long ticks)
        {
            for (long t = 0; t < ticks && !Server.IsOver; t++) Tick();
        }

        public PeerStats Stats(ClientSession s)
        {
            Assert.That(Server.TryGetStats(Loop.PeerOf(s), out PeerStats st), Is.True);
            return st;
        }
    }

    private static void AssertEveryCommandArrived(RelayedMatch m)
    {
        Assert.That(m.Sessions.All(s => s.State == ClientState.Joined), Is.True);
        Assert.That(m.Bots.Issued, Is.GreaterThan(0));
        Assert.That((m.Bots.Unsent, m.Bots.Relayed), Is.EqualTo((0L, m.Bots.Issued)), "every command went to its Claimant's session");
        Assert.That(m.Bots.Overflowed, Is.Zero);
        foreach (ClientSession s in m.Sessions)
        {
            PeerStats st = m.Stats(s);
            Assert.That((st.InputsRefused, st.CommandsDropped), Is.EqualTo((0, 0)), $"{s.Team} {s.Pick}");
            Assert.That(st.InputsAccepted, Is.EqualTo(s.Stats.InputsSent));
            Assert.That(s.Stats.SnapshotsDropped + s.Stats.Refused, Is.Zero);
        }
        Assert.That(m.Server.Recording!.Commands.Count, Is.EqualTo(m.Bots.Relayed), "the server took and recorded every one");
        Assert.That(m.Server.World.Commands.Dropped, Is.Zero);
    }

    [Test]
    public void Relay_bots_play_five_minutes_of_a_3v3_entirely_through_their_sessions()
    {
        var m = new RelayedMatch(size: 3, seed: 5);
        m.Run(5 * 60 * 30);
        AssertEveryCommandArrived(m);
        Assert.That(m.Bots.Issued, Is.GreaterThan(1000), "they played: moving, attacking, casting, buying");
        var kinds = m.Server.Recording!.Commands.Select(c => c.Command.Type).Distinct().ToList();
        Assert.That(kinds, Is.SupersetOf(new[] { CommandType.Move, CommandType.Cast, CommandType.Buy, CommandType.LevelUp }));
        foreach (ClientSession s in m.Sessions)
        {
            var seen = new Snapshot();
            seen.Capture(m.Server.World, s.Team, m.Server.Wire);
            Assert.That(s.Latest!.ContentEquals(seen), Is.True, "each client holds its team's view");
        }
        Assert.That(m.Server.World.Units.TryGet(m.Sessions[0].Claimant, out Unit? one) && one.Stats.Level > 1, Is.True, "and gained levels");
    }

    [Test]
    public void A_command_for_a_Claimant_whose_session_is_offline_is_counted_not_sent()
    {
        var m = new RelayedMatch(size: 1, seed: 5);
        m.Loop.Leave(m.Sessions[1]);
        m.Run(600);
        Assert.That(m.Bots.Unsent, Is.Zero);
        Assert.That(m.Bots.Offline, Is.GreaterThan(0), "the Team 2 bot still thinks; nobody carries its commands");
        Assert.That(m.Bots.Relayed + m.Bots.Offline, Is.EqualTo(m.Bots.Issued));
        UnitId theirs = m.Server.Session.Team2[0].Id;
        Assert.That(m.Server.Recording!.Commands.Where(c => c.Command.Unit == theirs).Select(c => c.Command.Type), Is.EqualTo(new[] { CommandType.Stop }),
            "only the server's stop when its client left");
        Assert.That(m.Server.Recording.Commands.Count, Is.EqualTo(m.Bots.Relayed + m.Server.OwnCommands));
    }

    [Test]
    public void A_command_that_would_not_fit_the_sessions_next_input_is_counted_not_sent()
    {
        var m = new RelayedMatch(size: 1, seed: 5);
        ClientSession crowded = m.Sessions[0];
        for (int t = 0; t < 600; t++)
        {
            while (crowded.Queue(Command.Stop(UnitId.None))) { } // a full input before the bots think
            m.Tick();
        }
        Assert.That(m.Bots.Unsent, Is.GreaterThan(0));
        Assert.That(m.Bots.Relayed + m.Bots.Unsent, Is.EqualTo(m.Bots.Issued));
        Assert.That(m.Server.Recording!.Commands.Count(c => c.Command.Type != CommandType.Stop), Is.EqualTo(m.Bots.Relayed),
            "only the other bot's commands got through");
    }

    [Test, Category(BotMatchTests.FullMatch)]
    public void A_whole_5v5_played_by_relay_bots_reaches_a_winner_and_replays_exactly()
    {
        var m = new RelayedMatch(size: 5, seed: 4);
        m.Run(60L * 60 * 30);
        Assert.That(m.Server.IsOver, Is.True, "a Throne fell within an hour");
        AssertEveryCommandArrived(m);
        Replay replay = m.Server.FinishReplay();
        ReplayCheck check = ReplayPlayer.Check(Content, replay);
        Assert.That(check.Matches, Is.True, check.Summary);
        long bytes = m.Sessions.Sum(s => s.Stats.BytesReceived);
        TestContext.Out.WriteLine($"{m.Server.World.Result} at {m.Server.World.Tick / 1800.0:F1} min; {m.Bots.Relayed} commands relayed; " +
            $"{bytes / (m.Server.World.Tick / 30.0) / m.Sessions.Count / 1000:F1} kB/s per client on average");
    }

    [Test]
    public void Ten_relay_clients_over_udp_have_every_input_and_command_taken()
    {
        MatchConfig config = MatchConfig.Standard(5, 6);
        var transport = new LiteNetTransport(maxConnections: 12);
        var server = new MatchServer(Content, config, transport, new ServerOptions { Bots = null });
        transport.Start(server, port: 0);
        var links = new List<LiteNetClientTransport>();
        var sessions = new List<ClientSession>();
        try
        {
            foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
                for (int pick = 0; pick < 5; pick++)
                {
                    var link = new LiteNetClientTransport();
                    var session = new ClientSession(server.Wire, link, team, pick);
                    link.Connect(session, "127.0.0.1", transport.Port);
                    links.Add(link);
                    sessions.Add(session);
                }
            void Poll(int ms)
            {
                var clock = Stopwatch.StartNew();
                do
                {
                    transport.Poll();
                    foreach (var l in links) l.Poll();
                    if (clock.ElapsedMilliseconds >= ms) break;
                    Thread.Sleep(1);
                } while (true);
            }
            bool Until(Func<bool> done)
            {
                var clock = Stopwatch.StartNew();
                while (clock.ElapsedMilliseconds < 5000)
                {
                    Poll(0);
                    if (done()) return true;
                    Thread.Sleep(1);
                }
                return false;
            }
            Assert.That(Until(() => sessions.All(s => s.State == ClientState.Joined)), Is.True, "all ten joined");
            var bots = new RelayBots(server.World, BotMatch.Utilities(server.Session, Content, config), sessions);
            for (int t = 0; t < 900; t++)
            {
                bots.Think();
                Poll(1);
                server.Tick();
            }
            int Accepted(ClientSession s) => server.TryGetStats(server.PeerAt(s.Team, s.Pick), out PeerStats st) ? st.InputsAccepted : -1;
            Assert.That(Until(() => sessions.All(s => Accepted(s) == s.Stats.InputsSent)), Is.True, "every input arrived");
            server.Tick();
            Assert.That(Until(() => sessions.All(s => s.LatestTick == (uint)server.World.Tick)), Is.True, "every client caught up");
            Assert.That((bots.Unsent, bots.Overflowed, bots.Relayed), Is.EqualTo((0L, 0L, bots.Issued)));
            Assert.That(bots.Relayed, Is.GreaterThan(30));
            Assert.That(server.Recording!.Commands.Count, Is.EqualTo(bots.Relayed));
            foreach (ClientSession s in sessions)
            {
                server.TryGetStats(server.PeerAt(s.Team, s.Pick), out PeerStats st);
                Assert.That((st.InputsRefused, st.CommandsDropped, s.Stats.Refused), Is.EqualTo((0, 0, 0)));
            }
            TestContext.Out.WriteLine($"{bots.Relayed} commands over UDP in 900 ticks; client 0: {sessions[0].Stats.FullSnapshots} full, " +
                $"{sessions[0].Stats.Deltas} deltas, {sessions[0].Stats.SnapshotsDropped} dropped");
        }
        finally
        {
            foreach (var l in links) l.Dispose();
            transport.Dispose();
        }
    }
}
