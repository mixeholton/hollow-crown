using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>The match server over an in-memory transport (docs/BLUEPRINT.md §3).</summary>
public class MatchServerTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    /// <summary>Keeps every message the server sends, as a copy, with its channel.</summary>
    internal sealed class MemoryTransport : IServerTransport
    {
        public int Unreliable { get; set; } = 1200;
        public int MaxUnreliableBytes(int peer) => Unreliable;
        public readonly List<(int Peer, byte[] Data, bool Reliable)> Sent = new List<(int, byte[], bool)>();
        public readonly List<(int Peer, byte[]? Data)> Dropped = new List<(int, byte[]?)>();

        public void Send(int peer, byte[] data, int count, bool reliable) => Sent.Add((peer, data.AsSpan(0, count).ToArray(), reliable));

        public void Disconnect(int peer, byte[]? data, int count) => Dropped.Add((peer, data?.AsSpan(0, count).ToArray()));
    }

    /// <summary>A client the test drives by hand: says hello, reads what the server sent it, sends inputs.</summary>
    internal sealed class TestClient
    {
        private readonly MatchServer _server;
        private readonly MemoryTransport _transport;
        private readonly ClientInput _input = new ClientInput();
        private readonly byte[] _buffer = new byte[ClientInput.MaxBytes];
        private int _read;

        public TestClient(MatchServer server, MemoryTransport transport, int peer)
        {
            _server = server;
            _transport = transport;
            Peer = peer;
        }

        public int Peer { get; }
        public SnapshotHistory History { get; } = new SnapshotHistory();
        public Welcome? Welcome { get; private set; }
        public uint Newest { get; private set; }
        public ushort Sequence { get; set; }
        public int Snapshots, Deltas, Undecoded;
        public readonly List<bool> Channels = new List<bool>();

        public void Hello(TeamId team, int pick, ulong? fingerprint = null, uint version = Protocol.Version, ulong token = 0, uint session = 0)
        {
            _server.OnConnected(Peer);
            var hello = new Hello
            {
                Team = team, Pick = pick, Fingerprint = fingerprint ?? _server.Wire.Fingerprint, Version = version, Token = token, Session = session,
            };
            var w = new BitWriter(_buffer);
            hello.Write(w);
            _server.OnReceived(Peer, _buffer, w.ByteCount);
            Pump();
        }

        /// <summary>After the test empties the transport's list: read it from the start again.</summary>
        public void Rewind() => _read = 0;

        /// <summary>Reads every message sent to this client since the last call.</summary>
        public void Pump()
        {
            for (; _read < _transport.Sent.Count; _read++)
            {
                var (peer, data, reliable) = _transport.Sent[_read];
                if (peer != Peer) continue;
                switch ((MessageType)data[0])
                {
                    case MessageType.Welcome:
                        var welcome = new Welcome();
                        Assert.That(welcome.TryRead(new BitReader(data, data.Length)), Is.True);
                        Welcome = welcome;
                        break;
                    case MessageType.Snapshot:
                    case MessageType.Delta:
                        Channels.Add(reliable);
                        if ((MessageType)data[0] == MessageType.Delta) Deltas++;
                        else Snapshots++;
                        if (History.TryReceive(data, data.Length, _server.Wire, out Snapshot? s)) Newest = Math.Max(Newest, s!.Tick);
                        else Undecoded++;
                        break;
                    case MessageType.MatchReport:
                    case MessageType.Recording:
                        break;
                    default:
                        Assert.Fail($"unexpected message type {data[0]}");
                        break;
                }
            }
        }

        /// <summary>
        /// Sends an input acknowledging the newest snapshot it has, with the commands as the next frame if there are
        /// any (a frame per message: this link loses nothing, so nothing needs sending again).
        /// </summary>
        public void Send(params Command[] commands)
        {
            if (commands.Length > 0) Sequence++;
            SendAs(Sequence, Newest, commands);
        }

        /// <summary>One frame numbered <paramref name="sequence"/> holding <paramref name="commands"/> (none: no frame).</summary>
        public void SendAs(ushort sequence, uint acked, params Command[] commands) =>
            SendFrames(sequence, acked, commands.Length == 0 ? Array.Empty<Command[]>() : new[] { commands });

        /// <summary>Consecutive frames ending at <paramref name="last"/>.</summary>
        public void SendFrames(ushort last, uint acked, params Command[][] frames)
        {
            _input.Clear();
            foreach (Command[] frame in frames)
            {
                Assert.That(_input.BeginFrame(), Is.True);
                foreach (Command c in frame) Assert.That(_input.TryAdd(in c), Is.True);
            }
            _input.Sequence = last;
            _input.AckedSnapshotTick = acked;
            var w = new BitWriter(_buffer);
            _input.Write(w);
            _server.OnReceived(Peer, _buffer, w.ByteCount);
        }
    }

    private static (MatchServer Server, MemoryTransport Transport) Start(int size = 1, ServerOptions? options = null, ulong seed = 3)
    {
        var transport = new MemoryTransport();
        var server = new MatchServer(Content, MatchConfig.Standard(size, seed), transport, options ?? new ServerOptions { Bots = null });
        return (server, transport);
    }

    private static int CommandsFor(MatchServer server, UnitId unit, long fromTick) =>
        server.Recording!.Commands.Count(c => c.Tick > fromTick && c.Command.Unit == unit);

    // ---------------- Joining ----------------

    [Test]
    public void A_hello_gets_its_seat_and_the_Claimant_it_plays()
    {
        var (server, transport) = Start(size: 3);
        var client = new TestClient(server, transport, peer: 7);
        client.Hello(TeamId.Team2, pick: 1);
        Assert.That(client.Welcome, Is.Not.Null);
        Assert.That(client.Welcome!.Claimant, Is.EqualTo(server.Session.Team2[1].Id));
        Assert.That((client.Welcome.Team, client.Welcome.Pick, client.Welcome.Tick), Is.EqualTo((TeamId.Team2, 1, 0u)));
        Assert.That(server.PeerAt(TeamId.Team2, 1), Is.EqualTo(7));
        Assert.That(server.PeerAt(TeamId.Team1, 1), Is.EqualTo(-1));
        Assert.That(transport.Sent.Single().Reliable, Is.True, "the welcome goes reliable");
    }

    private static RefusalReason RefusedFor(MatchServer server, MemoryTransport transport, int peer, Action hello)
    {
        int dropped = transport.Dropped.Count;
        hello();
        Assert.That(transport.Dropped.Count, Is.EqualTo(dropped + 1), "refused and disconnected");
        var (who, data) = transport.Dropped[^1];
        Assert.That(who, Is.EqualTo(peer));
        var refusal = new Refusal();
        Assert.That(refusal.TryRead(new BitReader(data!, data!.Length)), Is.True);
        Assert.That(server.TryGetStats(peer, out _), Is.False, "the connection is forgotten");
        return refusal.Reason;
    }

    [Test]
    public void A_wrong_version_other_content_a_seat_that_does_not_exist_or_is_taken_are_refused()
    {
        var (server, transport) = Start(size: 1);
        new TestClient(server, transport, 1).Hello(TeamId.Team1, 0);
        Assert.That(RefusedFor(server, transport, 2, () => new TestClient(server, transport, 2).Hello(TeamId.Team2, 0, version: Protocol.Version + 1)),
            Is.EqualTo(RefusalReason.Version));
        Assert.That(RefusedFor(server, transport, 3, () => new TestClient(server, transport, 3).Hello(TeamId.Team2, 0, fingerprint: server.Wire.Fingerprint ^ 1)),
            Is.EqualTo(RefusalReason.Content));
        Assert.That(RefusedFor(server, transport, 4, () => new TestClient(server, transport, 4).Hello(TeamId.Team2, 1)),
            Is.EqualTo(RefusalReason.NoSuchSeat), "a 1v1 has one seat a side");
        Assert.That(RefusedFor(server, transport, 5, () => new TestClient(server, transport, 5).Hello(TeamId.Team1, 0)),
            Is.EqualTo(RefusalReason.SeatTaken));
        Assert.That(RefusedFor(server, transport, 6, () =>
        {
            server.OnConnected(6);
            server.OnReceived(6, new byte[] { (byte)MessageType.Hello, 0xFF }, 2);
        }), Is.EqualTo(RefusalReason.Malformed));
        Assert.That(server.PeerAt(TeamId.Team1, 0), Is.EqualTo(1));
        Assert.That(server.PeerAt(TeamId.Team2, 0), Is.EqualTo(-1));
        new TestClient(server, transport, 8).Hello(TeamId.Team2, 0);
        Assert.That(server.PeerAt(TeamId.Team2, 0), Is.EqualTo(8), "the refused hellos held nothing");
    }

    [Test]
    public void Inputs_before_the_welcome_and_bytes_from_strangers_do_nothing()
    {
        var (server, transport) = Start();
        var client = new TestClient(server, transport, 1);
        server.OnConnected(1);
        client.Send(Command.Move(server.Session.Team1[0].Id, new Vec2(50, 50)));
        server.OnReceived(99, new byte[] { 1, 2, 3 }, 3); // never connected
        server.OnReceived(1, Array.Empty<byte>(), 0);
        server.Tick();
        Assert.That(server.TryGetStats(1, out PeerStats stats) && stats.InputsRefused == 1, Is.True);
        Assert.That(server.Refused, Is.EqualTo(3));
        Assert.That(server.World.Commands.Count, Is.Zero);
        Assert.That(CommandsFor(server, server.Session.Team1[0].Id, 0), Is.Zero);
    }

    // ---------------- Inputs ----------------

    [Test]
    public void A_client_steers_its_own_Claimant_whatever_unit_its_commands_name()
    {
        var (server, transport) = Start();
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        Unit mine = server.Session.Team1[0], theirs = server.Session.Team2[0];
        Vec2 start = mine.Position;
        Vec2 target = start + new Vec2(6, 0);
        client.Send(Command.Move(theirs.Id, target)); // names the enemy: the wire carries no unit
        for (int i = 0; i < 60; i++) server.Tick();
        Assert.That(mine.Position.X, Is.GreaterThan(start.X + 3), "my Claimant walked");
        Assert.That(CommandsFor(server, theirs.Id, 0), Is.Zero);
        Assert.That(CommandsFor(server, mine.Id, 0), Is.EqualTo(1));
    }

    [Test]
    public void Each_frame_is_applied_once_in_order_and_a_skipped_frame_refuses_the_message()
    {
        var (server, transport) = Start();
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        UnitId me = server.Session.Team1[0].Id;
        Command stop = Command.Stop(me), recall = Command.Recall(me), claim = Command.Claim(me);
        client.SendFrames(2, 0, new[] { stop }, new[] { recall }); // frames 1 and 2
        client.SendFrames(3, 0, new[] { recall }, new[] { claim }); // 2 again (a resend), then 3
        client.SendFrames(3, 0, new[] { claim }); // 3 again, alone (a late copy)
        client.SendFrames(1, 0, new[] { stop }); // 1 again, very late
        client.SendFrames(5, 0, new[] { stop }); // 5 without 4: a frame skipped for good
        client.SendAs(0, 0); // no frames: an acknowledgement only
        server.TryGetStats(1, out PeerStats stats);
        Assert.That((stats.InputsAccepted, stats.InputsRefused), Is.EqualTo((5, 1)));
        Assert.That((stats.FramesApplied, stats.FramesRepeated), Is.EqualTo((3, 3)));
        server.Tick();
        var types = server.Recording!.Commands.Where(c => c.Command.Unit == me).Select(c => c.Command.Type).ToArray();
        Assert.That(types, Is.EqualTo(new[] { CommandType.Stop, CommandType.Recall, CommandType.Claim }), "each once, in order");
    }

    [Test]
    public void Frame_numbers_wrap_at_65536()
    {
        var (server, transport) = Start(options: new ServerOptions { Bots = null, MaxCommandsPerTick = ClientInput.MaxFrames });
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        UnitId me = server.Session.Team1[0].Id;
        Command[][] sixteen = Enumerable.Repeat(new[] { Command.Stop(me) }, ClientInput.MaxFrames).ToArray();
        int frames = 0;
        // 65,536 frames, 16 a tick, the allowance exactly: frame 65,536 is frame 0 again, after 65,535.
        for (int t = 0; t < 4096; t++)
        {
            frames += ClientInput.MaxFrames;
            client.SendFrames((ushort)frames, 0, sixteen);
            server.Tick();
        }
        client.SendFrames(1, 0, new[] { Command.Recall(me) }); // 65,537: after the wrap
        server.TryGetStats(1, out PeerStats stats);
        Assert.That((stats.FramesApplied, stats.FramesRepeated, stats.InputsRefused), Is.EqualTo((65_537, 0, 0)));
        client.SendFrames(65_535, 0, new[] { Command.Recall(me) }); // from before the wrap: old
        server.TryGetStats(1, out stats);
        Assert.That((stats.FramesApplied, stats.FramesRepeated), Is.EqualTo((65_537, 1)));
    }

    [Test]
    public void A_frame_past_the_ticks_allowance_waits_for_a_later_tick_and_none_is_lost()
    {
        var (server, transport) = Start(options: new ServerOptions { Bots = null, MaxCommandsPerTick = 4 });
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        UnitId me = server.Session.Team1[0].Id;
        Command[] ten = Enumerable.Repeat(Command.Stop(me), 10).ToArray();
        Command[] one = { Command.Recall(me) };
        client.SendFrames(2, 0, ten, one); // 10 goes (the tick's first frame), then the allowance is spent
        server.TryGetStats(1, out PeerStats stats);
        Assert.That((stats.FramesApplied, stats.FramesDeferred), Is.EqualTo((1, 1)));
        client.SendFrames(2, 0, ten, one); // the client sends again: still this tick
        server.Tick();
        client.SendFrames(2, 0, ten, one); // a new tick, a new allowance
        server.Tick();
        server.TryGetStats(1, out stats);
        Assert.That((stats.FramesApplied, stats.FramesRepeated, stats.FramesDeferred, stats.CommandsDropped), Is.EqualTo((2, 2, 2, 0)));
        Assert.That(CommandsFor(server, me, 0), Is.EqualTo(11), "nothing dropped: frame 2 waited a tick");
    }

    [Test]
    public void Once_a_frame_waits_every_later_frame_waits_too_even_one_that_would_fit()
    {
        var (server, transport) = Start(options: new ServerOptions { Bots = null, MaxCommandsPerTick = 4 });
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        UnitId me = server.Session.Team1[0].Id;
        Command[] three = Enumerable.Repeat(Command.Stop(me), 3).ToArray();
        Command[] two = { Command.Recall(me), Command.Recall(me) };
        Command[] one = { Command.Claim(me) };
        client.SendFrames(3, 0, three, two, one); // 3 goes; 2 more would be 5; the 1 would fit, but must not pass the 2
        server.TryGetStats(1, out PeerStats stats);
        Assert.That((stats.FramesApplied, stats.FramesDeferred), Is.EqualTo((1, 2)));
        server.Tick();
        client.SendFrames(3, 0, three, two, one);
        server.Tick();
        server.TryGetStats(1, out stats);
        Assert.That((stats.FramesApplied, stats.FramesRepeated, stats.InputsRefused), Is.EqualTo((3, 1, 0)));
        var types = server.Recording!.Commands.Where(c => c.Command.Unit == me).Select(c => c.Command.Type).ToArray();
        Assert.That(types, Is.EqualTo(new[] { CommandType.Stop, CommandType.Stop, CommandType.Stop, CommandType.Recall, CommandType.Recall, CommandType.Claim }));
    }

    // ---------------- Snapshots ----------------

    [Test]
    public void A_new_client_gets_a_full_snapshot_now_and_then_and_deltas_once_it_acknowledges()
    {
        var (server, transport) = Start();
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        for (int i = 0; i < 20; i++)
        {
            server.Tick();
            client.Pump();
        }
        Assert.That((client.Snapshots, client.Deltas), Is.EqualTo((2, 0)), "ticks 1 and 16, nothing acknowledged");
        Assert.That(client.Channels.All(reliable => reliable), Is.True, "full snapshots go reliable");

        for (int i = 0; i < 30; i++)
        {
            client.Send();
            server.Tick();
            client.Pump();
        }
        Assert.That(client.Snapshots, Is.EqualTo(2));
        Assert.That(client.Deltas, Is.EqualTo(30));
        Assert.That(client.Undecoded, Is.Zero);
        Assert.That(client.Channels.Skip(2).Any(reliable => reliable), Is.False, "deltas go unreliable");
        Assert.That(client.Newest, Is.EqualTo((uint)server.World.Tick));
        var server1 = new Snapshot();
        server1.Capture(server.World, TeamId.Team1, server.Wire);
        Assert.That(client.History.TryGet(client.Newest, out Snapshot got) && got.ContentEquals(server1), Is.True,
            "the client has exactly what the server sees for Team 1");
        Assert.That(got.Team, Is.EqualTo(TeamId.Team1));
    }

    [Test]
    public void The_snapshot_of_the_last_tick_goes_reliable_so_every_client_learns_the_match_is_over()
    {
        var (server, transport) = Start();
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        for (int i = 0; i < 10; i++)
        {
            client.Pump();
            client.Send();
            server.Tick();
        }
        // Bring Team 2's Throne down: its Orchard Bulwarks first (outermost in) and its guards, then the Throne.
        for (int tier = 1; tier <= 4; tier++)
            foreach (Unit u in server.World.Units)
                if (tier == 4 && u.Brain.Kind == BrainKind.Knight && u.Team == TeamId.Team2 || u.Brain.Kind == BrainKind.Bulwark && u.Team == TeamId.Team2 && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier)
                {
                    server.World.Combat.Deal(null, u, Sim.Combat.DamageType.True, 1e7f);
                    client.Pump();
                    client.Send();
                    server.Tick();
                }
        Unit throne = null!;
        foreach (Unit u in server.World.Units)
            if (u.Brain.Kind == BrainKind.Throne && u.Team == TeamId.Team2) throne = u;
        server.World.Combat.Deal(null, throne, Sim.Combat.DamageType.True, 1e7f);
        client.Pump();
        client.Send();
        server.OnConnected(77); // somebody who has said nothing and has no seat: gets nothing
        transport.Sent.Clear();
        client.Rewind();
        Assert.That(server.Tick(), Is.False, "that tick ends it");
        Assert.That(server.World.Result, Is.EqualTo(MatchResult.Team1Won));
        Assert.That(transport.Sent, Has.Count.EqualTo(3), "the snapshot, and after it the report and the recording");
        Assert.That((transport.Sent[1].Item2[0], transport.Sent[1].Item3), Is.EqualTo(((byte)MessageType.MatchReport, true)));
        Assert.That((transport.Sent[2].Item2[0], transport.Sent[2].Item3), Is.EqualTo(((byte)MessageType.Recording, true)));
        var (_, last, reliable) = transport.Sent[0];
        Assert.That((MessageType)last[0], Is.EqualTo(MessageType.Delta), "acknowledged, so a delta");
        Assert.That(reliable, Is.True, "but reliable: a lost last snapshot would never be followed by another");
        client.Pump();
        Assert.That(client.Newest, Is.EqualTo((uint)server.World.Tick));
    }

    [Test]
    public void A_delta_too_big_for_one_datagram_goes_reliable()
    {
        var (server, transport) = Start();
        transport.Unreliable = 4;
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        server.Tick();
        client.Pump();
        for (int i = 0; i < 5; i++)
        {
            client.Send();
            server.Tick();
            client.Pump();
        }
        Assert.That(client.Deltas, Is.EqualTo(5));
        Assert.That(client.Channels.All(reliable => reliable), Is.True);
        server.TryGetStats(1, out PeerStats stats);
        Assert.That((stats.Reliable, stats.FullSnapshots, stats.Deltas), Is.EqualTo((6, 1, 5)));
        Assert.That(stats.BytesSent, Is.EqualTo(transport.Sent.Where(m => m.Peer == 1).Sum(m => (long)m.Data.Length)));
    }

    [Test]
    public void An_acknowledgement_never_moves_back_or_past_the_tick_sent()
    {
        var (server, transport) = Start();
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        server.Tick();
        client.Pump();
        client.SendAs(1, acked: 1_000_000); // a tick not yet played
        for (int i = 0; i < 10; i++) server.Tick();
        client.Pump();
        Assert.That(client.Deltas, Is.Zero, "the false acknowledgement was ignored");
        client.SendAs(2, acked: 1);
        server.Tick();
        client.Pump();
        Assert.That(client.Deltas, Is.EqualTo(1));
        client.SendAs(3, acked: 0); // backwards: ignored
        server.Tick();
        client.Pump();
        Assert.That(client.Deltas, Is.EqualTo(2));
        Assert.That(client.Undecoded, Is.Zero);
    }

    [Test]
    public void Each_team_is_sent_its_own_view()
    {
        var (server, transport) = Start();
        var one = new TestClient(server, transport, 1);
        var two = new TestClient(server, transport, 2);
        one.Hello(TeamId.Team1, 0);
        two.Hello(TeamId.Team2, 0);
        server.Tick();
        one.Pump();
        two.Pump();
        Assert.That(one.History.TryGet(1, out Snapshot a) && a.Team == TeamId.Team1, Is.True);
        Assert.That(two.History.TryGet(1, out Snapshot b) && b.Team == TeamId.Team2, Is.True);
        Assert.That(a.PrivateCount, Is.EqualTo(1));
        Assert.That(a[a.Private(0).View].Id, Is.EqualTo(server.Session.Team1[0].Id), "Team 1's private block is its own Claimant's");
        Assert.That(b[b.Private(0).View].Id, Is.EqualTo(server.Session.Team2[0].Id));
    }

    // ---------------- Bots and seats ----------------

    [Test]
    public void Bots_play_the_seats_nobody_holds_and_a_left_seat_waits_out_the_grace_before_its_bot_plays()
    {
        var (server, transport) = Start(options: new ServerOptions { ReconnectGraceTicks = 30 });
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        UnitId mine = server.Session.Team1[0].Id, theirs = server.Session.Team2[0].Id;
        Assert.That(server.Driver!.Brain(TeamId.Team1).IsHeld(mine), Is.True, "the team brain leaves a person's Claimant out");
        Assert.That(server.Driver.Brain(TeamId.Team2).IsHeld(theirs), Is.False);
        for (int i = 0; i < 300; i++) server.Tick();
        Assert.That(CommandsFor(server, mine, 0), Is.Zero, "a held seat's bot stays quiet");
        Assert.That(CommandsFor(server, theirs, 0), Is.GreaterThan(0), "the empty seat is played");

        server.OnDisconnected(1);
        Assert.That((server.PeerAt(TeamId.Team1, 0), server.IsAwaited(TeamId.Team1, 0)), Is.EqualTo((-1, true)));
        long left = server.World.Tick;
        for (int i = 0; i < 30; i++) server.Tick();
        var waiting = server.Recording!.Commands.Where(c => c.Tick > left && c.Command.Unit == mine).ToList();
        Assert.That(waiting.Select(c => (c.Tick, c.Command.Type)), Is.EqualTo(new[] { (left + 1, CommandType.Stop) }),
            "the Claimant stopped where it was and stood: the bot waited");
        Assert.That((server.IsAwaited(TeamId.Team1, 0), server.Driver.Brain(TeamId.Team1).IsHeld(mine)), Is.EqualTo((true, true)));
        server.Tick();
        Assert.That((server.IsAwaited(TeamId.Team1, 0), server.Driver.Brain(TeamId.Team1).IsHeld(mine)), Is.EqualTo((false, false)),
            "30 ticks on, the team brain plans with it again");
        for (int i = 0; i < 300; i++) server.Tick();
        Assert.That(CommandsFor(server, mine, left), Is.GreaterThan(1), "and the bot plays it");

        var again = new TestClient(server, transport, 2);
        again.Hello(TeamId.Team1, 0, token: client.Welcome!.Token);
        Assert.That(server.Driver.Brain(TeamId.Team1).IsHeld(mine), Is.True, "the token takes it back from the bot");
        Assert.That((again.Welcome!.Claimant, again.Welcome.Token), Is.EqualTo((mine, client.Welcome.Token)));
        Assert.That(again.Welcome.Tick, Is.EqualTo((uint)server.World.Tick));
    }

    [Test]
    public void With_no_grace_the_bot_plays_at_once_and_a_negative_grace_is_refused()
    {
        var (server, transport) = Start(size: 3, options: new ServerOptions { ReconnectGraceTicks = 0 });
        new TestClient(server, transport, 1).Hello(TeamId.Team2, 1);
        new TestClient(server, transport, 2).Hello(TeamId.Team2, 2);
        UnitId mine = server.Session.Team2[1].Id;
        server.OnDisconnected(1);
        Assert.That((server.IsAwaited(TeamId.Team2, 1), server.Driver!.Brain(TeamId.Team2).IsHeld(mine)), Is.EqualTo((false, false)));
        Assert.That(server.Driver.Brain(TeamId.Team2).IsHeld(server.Session.Team2[2].Id), Is.True, "only that seat");
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MatchServer(Content, MatchConfig.Standard(1, 3), new MemoryTransport(), new ServerOptions { ReconnectGraceTicks = -1 }));
    }

    [Test]
    public void A_match_that_waits_begins_when_enough_players_are_in_and_their_gold_and_skill_point_are_theirs()
    {
        var (server, transport) = Start(size: 3, options: new ServerOptions { WaitForPlayers = 2 });
        var first = new TestClient(server, transport, 1);
        first.Hello(TeamId.Team1, 1);
        for (int i = 0; i < 100; i++) Assert.That(server.Tick(), Is.True);
        first.Pump();
        Assert.That((server.World.Tick, server.IsWaiting, server.Players, first.Snapshots), Is.EqualTo((0L, true, 1, 0)));
        Assert.That(server.Recording!.Commands, Is.Empty, "the bots wait too");

        // An order sent meanwhile is left with the client, which sends it again; it goes with the first ticks.
        UnitId mine = server.Session.Team1[1].Id;
        first.Send(Command.LevelUp(mine, 0));
        Assert.That(first.Welcome!.LastFrame, Is.Zero);
        Assert.That(server.SeatStats(TeamId.Team1, 1).FramesApplied, Is.Zero);
        Assert.That(server.SeatStats(TeamId.Team1, 1).FramesDeferred, Is.EqualTo(1));

        var second = new TestClient(server, transport, 2);
        second.Hello(TeamId.Team2, 2);
        Assert.That((server.IsWaiting, server.Players), Is.EqualTo((false, 2)));
        server.Tick();
        first.Pump();
        second.Pump();
        Assert.That((server.World.Tick, first.Newest, second.Newest), Is.EqualTo((1L, 1u, 1u)), "the first snapshot is the first tick's");
        first.SendAs(first.Sequence, first.Newest, Command.LevelUp(mine, 0));
        for (int i = 0; i < 60; i++) server.Tick();
        Assert.That(server.SeatStats(TeamId.Team1, 1).FramesApplied, Is.EqualTo(1), "sent again, taken once");
        var played = server.Recording.Commands.Select(c => c.Command.Unit).Distinct().ToList();
        foreach (Unit u in server.Session.Team1.Concat(server.Session.Team2))
        {
            bool person = u.Id == mine || u.Id == server.Session.Team2[2].Id;
            Assert.That(server.Recording.Commands.Any(c => c.Command.Unit == u.Id && c.Command.Type == CommandType.Buy), Is.EqualTo(!person), $"{u.Id} shops");
            Assert.That(played.Contains(u.Id), Is.EqualTo(!person || u.Id == mine));
        }

        // Begun, it waits for nobody.
        server.OnDisconnected(1);
        server.OnDisconnected(2);
        long tick = server.World.Tick;
        server.Tick();
        Assert.That((server.IsWaiting, server.Players, server.World.Tick), Is.EqualTo((false, 0, tick + 1)));
    }

    [Test]
    public void A_seat_left_while_the_match_waits_is_free_for_its_holder_or_another()
    {
        var (server, transport) = Start(options: new ServerOptions { WaitForPlayers = 2 });
        var first = new TestClient(server, transport, 1);
        first.Hello(TeamId.Team1, 0);
        server.OnDisconnected(1);
        Assert.That((server.Players, server.OwnCommands), Is.EqualTo((0, 0)), "nothing to stop");
        var back = new TestClient(server, transport, 2);
        back.Hello(TeamId.Team1, 0, token: first.Welcome!.Token);
        Assert.That(back.Welcome!.Token, Is.EqualTo(first.Welcome.Token), "its holder comes back with the token");
        var other = new TestClient(server, transport, 3);
        other.Hello(TeamId.Team1, 0);
        Assert.That((other.Welcome, server.Players), Is.EqualTo(((Welcome?)null, 1)), "a seat held is taken");

        // The holder again, on a new connection before the old one timed out: one player, not two.
        var again = new TestClient(server, transport, 4);
        again.Hello(TeamId.Team1, 0, token: first.Welcome.Token);
        Assert.That((server.Players, server.IsWaiting, server.PeerAt(TeamId.Team1, 0)), Is.EqualTo((1, true, 4)));

        server.OnDisconnected(4);
        var late = new TestClient(server, transport, 5);
        late.Hello(TeamId.Team1, 0);
        Assert.That(late.Welcome, Is.Not.Null, "left, anyone takes it");
        Assert.That(late.Welcome!.Token, Is.Not.EqualTo(first.Welcome.Token));
        var gone = new TestClient(server, transport, 6);
        gone.Hello(TeamId.Team1, 0, token: first.Welcome.Token);
        Assert.That(gone.Welcome, Is.Null, "and the old token is worth nothing");
        server.OnDisconnected(5);
        gone = new TestClient(server, transport, 9);
        gone.Hello(TeamId.Team1, 0, token: first.Welcome.Token);
        Assert.That(gone.Welcome, Is.Null, "even on the seat left again");
        new TestClient(server, transport, 10).Hello(TeamId.Team1, 0, token: late.Welcome.Token);
        Assert.That(server.PeerAt(TeamId.Team1, 0), Is.EqualTo(10));

        // Once begun, a seat left is its holder's as ever.
        new TestClient(server, transport, 7).Hello(TeamId.Team2, 0);
        server.Tick();
        server.OnDisconnected(10);
        var stranger = new TestClient(server, transport, 8);
        stranger.Hello(TeamId.Team1, 0);
        Assert.That(stranger.Welcome, Is.Null);
    }

    [Test]
    public void A_match_cannot_wait_for_more_players_than_it_seats()
    {
        foreach (int wait in new[] { -1, 3 })
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new MatchServer(Content, MatchConfig.Standard(1, 3), new MemoryTransport(), new ServerOptions { WaitForPlayers = wait }));
        Assert.That(Start(options: new ServerOptions { WaitForPlayers = 2 }).Server.IsWaiting, Is.True);
    }

    [Test]
    public void A_seat_left_before_the_first_tick_waits_out_its_grace_too()
    {
        var (server, transport) = Start(size: 3, options: new ServerOptions { ReconnectGraceTicks = 2 });
        new TestClient(server, transport, 1).Hello(TeamId.Team2, 2);
        UnitId mine = server.Session.Team2[2].Id;
        server.OnDisconnected(1); // at tick 0
        Assert.That(server.IsAwaited(TeamId.Team2, 2), Is.True);
        server.Tick();
        server.Tick();
        Assert.That((server.IsAwaited(TeamId.Team2, 2), server.Driver!.Brain(TeamId.Team2).IsHeld(mine)), Is.EqualTo((true, true)));
        server.Tick();
        Assert.That((server.IsAwaited(TeamId.Team2, 2), server.Driver.Brain(TeamId.Team2).IsHeld(mine)), Is.EqualTo((false, false)));
    }

    [Test]
    public void Coming_back_with_the_token_gives_the_same_seat_a_full_snapshot_at_once_and_frames_that_go_on()
    {
        var (server, transport) = Start();
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team1, 0);
        UnitId me = server.Session.Team1[0].Id;
        Assert.That(client.Welcome!.LastFrame, Is.Zero, "a first join");
        for (int t = 0; t < 40; t++)
        {
            server.Tick();
            client.Pump();
            client.Send(t < 3 ? new[] { Command.Stop(me) } : Array.Empty<Command>());
        }
        Assert.That(client.Deltas, Is.GreaterThan(30));
        server.OnDisconnected(1);
        for (int t = 0; t < 10; t++) server.Tick();

        var back = new TestClient(server, transport, 2);
        back.Hello(TeamId.Team1, 0, token: client.Welcome.Token);
        Assert.That((back.Welcome!.Claimant, back.Welcome.LastFrame, server.PeerAt(TeamId.Team1, 0), server.IsAwaited(TeamId.Team1, 0)),
            Is.EqualTo((me, (ushort)3, 2, false)));
        server.Tick();
        back.Pump();
        Assert.That((back.Snapshots, back.Deltas, back.Channels[0], back.Newest), Is.EqualTo((1, 0, true, (uint)server.World.Tick)),
            "a full snapshot on the first tick back, reliable");
        back.Sequence = back.Welcome.LastFrame;
        long before = server.World.Tick;
        back.Send(Command.Recall(me)); // frame 4
        back.SendAs(1, back.Newest, Command.Claim(me)); // a client numbering from 1 again: seen as an old frame
        server.Tick();
        back.Pump();
        Assert.That(server.TryGetStats(2, out PeerStats stats), Is.True);
        Assert.That((stats.FramesApplied, stats.FramesRepeated, stats.InputsRefused), Is.EqualTo((1, 1, 0)));
        Assert.That(server.Recording!.Commands.Where(c => c.Tick > before && c.Command.Unit == me).Select(c => c.Command.Type),
            Is.EqualTo(new[] { CommandType.Recall }));
        Assert.That((back.Snapshots, back.Deltas), Is.EqualTo((1, 1)), "the full one acknowledged: deltas again");
    }

    [Test]
    public void A_seat_once_claimed_takes_only_its_own_token_and_every_seat_has_its_own()
    {
        var (server, transport) = Start(size: 3);
        var one = new TestClient(server, transport, 1);
        one.Hello(TeamId.Team1, 0);
        var two = new TestClient(server, transport, 2);
        two.Hello(TeamId.Team1, 1);
        var three = new TestClient(server, transport, 3);
        three.Hello(TeamId.Team2, 0);
        ulong[] tokens = { one.Welcome!.Token, two.Welcome!.Token, three.Welcome!.Token };
        Assert.That(tokens, Is.Unique.And.All.Not.Zero);
        server.OnDisconnected(1);
        Assert.That(RefusedFor(server, transport, 4, () => new TestClient(server, transport, 4).Hello(TeamId.Team1, 0)),
            Is.EqualTo(RefusalReason.SeatTaken), "no token: the seat waits for its holder");
        Assert.That(RefusedFor(server, transport, 5, () => new TestClient(server, transport, 5).Hello(TeamId.Team1, 0, token: tokens[1])),
            Is.EqualTo(RefusalReason.SeatTaken), "another seat's token");
        Assert.That(RefusedFor(server, transport, 6, () => new TestClient(server, transport, 6).Hello(TeamId.Team1, 0, token: tokens[0] ^ 1)),
            Is.EqualTo(RefusalReason.SeatTaken));
        Assert.That(RefusedFor(server, transport, 7, () => new TestClient(server, transport, 7).Hello(TeamId.Team2, 1, token: tokens[0])),
            Is.EqualTo(RefusalReason.SeatTaken), "a token for a seat never claimed");
        Assert.That((server.PeerAt(TeamId.Team1, 0), server.IsAwaited(TeamId.Team1, 0)), Is.EqualTo((-1, true)), "the refusals changed nothing");
        new TestClient(server, transport, 8).Hello(TeamId.Team1, 0, token: tokens[0]);
        Assert.That(server.PeerAt(TeamId.Team1, 0), Is.EqualTo(8));
    }

    [Test]
    public void The_welcome_says_whether_the_seats_frames_are_this_sessions_and_seat_stats_add_up_over_connections()
    {
        var (server, transport) = Start();
        UnitId me = server.Session.Team1[0].Id;
        var a = new TestClient(server, transport, 1);
        a.Hello(TeamId.Team1, 0, session: 7);
        Assert.That(a.Welcome!.Resumes, Is.False, "a first join resumes nothing, whatever its id");
        a.Send(Command.Stop(me));
        a.Send(Command.Recall(me));
        server.OnDisconnected(1);

        var again = new TestClient(server, transport, 2);
        again.Hello(TeamId.Team1, 0, token: a.Welcome.Token, session: 7);
        Assert.That((again.Welcome!.Resumes, again.Welcome.LastFrame), Is.EqualTo((true, (ushort)2)), "the same session: frames 1 and 2 were its own");
        again.Sequence = 2;
        again.Send(Command.Claim(me));

        var other = new TestClient(server, transport, 3);
        other.Hello(TeamId.Team1, 0, token: a.Welcome.Token, session: 8); // replaces connection 2
        Assert.That((other.Welcome!.Resumes, other.Welcome.LastFrame), Is.EqualTo((false, (ushort)3)), "another session: those frames are not its");
        other.Sequence = 3;
        other.Send(Command.Stop(me));
        var back = new TestClient(server, transport, 4);
        back.Hello(TeamId.Team1, 0, token: a.Welcome.Token, session: 7);
        Assert.That(back.Welcome!.Resumes, Is.False, "session 8 played the seat since: frame 4 was not session 7's");

        PeerStats seat = server.SeatStats(TeamId.Team1, 0);
        Assert.That((seat.InputsAccepted, seat.FramesApplied), Is.EqualTo((4, 4)), "over four connections, three of them gone");
        Assert.That(server.TryGetStats(4, out PeerStats now) && now.FramesApplied == 0, Is.True, "the connection's own start from nothing");
        Assert.That(server.SeatStats(TeamId.Team2, 0).InputsAccepted, Is.Zero);
        var zero = new TestClient(server, transport, 5);
        zero.Hello(TeamId.Team2, 0, session: 0);
        Assert.That(zero.Welcome!.Resumes, Is.False, "a seat never played holds nobody's frames, not even session 0's");
        server.OnDisconnected(4);
        Assert.That(server.SeatStats(TeamId.Team1, 0).FramesApplied, Is.EqualTo(4), "kept with nobody in the seat");
        Assert.That(server.OwnCommands, Is.EqualTo(2), "a stop for each drop, none for the replaced connection");
    }

    [Test]
    public void Seat_stats_add_every_count()
    {
        var a = new PeerStats { BytesSent = 1, FullSnapshots = 2, Deltas = 3, Reliable = 4, InputsAccepted = 5, InputsRefused = 6, FramesApplied = 7, FramesRepeated = 8, FramesDeferred = 9, CommandsDropped = 10 };
        PeerStats b = a + a;
        Assert.That(new long[] { b.BytesSent, b.FullSnapshots, b.Deltas, b.Reliable, b.InputsAccepted, b.InputsRefused, b.FramesApplied, b.FramesRepeated, b.FramesDeferred, b.CommandsDropped },
            Is.EqualTo(new long[] { 2, 4, 6, 8, 10, 12, 14, 16, 18, 20 }));
    }

    [Test]
    public void The_token_replaces_a_connection_not_yet_timed_out_and_the_stale_one_is_told_and_forgotten()
    {
        var (server, transport) = Start();
        var old = new TestClient(server, transport, 1);
        old.Hello(TeamId.Team1, 0);
        UnitId me = server.Session.Team1[0].Id;
        old.Send(Command.Stop(me));
        server.Tick();
        var fresh = new TestClient(server, transport, 2);
        fresh.Hello(TeamId.Team1, 0, token: old.Welcome!.Token);
        var (who, data) = transport.Dropped.Single();
        var refusal = new Refusal();
        Assert.That((who, refusal.TryRead(new BitReader(data!, data!.Length)), refusal.Reason), Is.EqualTo((1, true, RefusalReason.Replaced)));
        Assert.That((server.PeerAt(TeamId.Team1, 0), server.TryGetStats(1, out _), fresh.Welcome!.LastFrame), Is.EqualTo((2, false, (ushort)1)));
        int refused = server.Refused;
        old.Send(Command.Recall(me));
        Assert.That(server.Refused, Is.EqualTo(refused + 1), "the stale connection's inputs count for nothing");
        server.OnDisconnected(1); // its time-out, later
        Assert.That((server.PeerAt(TeamId.Team1, 0), server.IsAwaited(TeamId.Team1, 0)), Is.EqualTo((2, false)));
        server.Tick();
        Assert.That(server.Recording!.Commands.Where(c => c.Command.Unit == me).Select(c => c.Command.Type), Is.EqualTo(new[] { CommandType.Stop }),
            "no stop for the stale one's leaving, and its recall went nowhere");
    }

    [Test]
    public void The_servers_recording_replays_exactly_with_a_client_playing()
    {
        var (server, transport) = Start(options: new ServerOptions());
        var client = new TestClient(server, transport, 1);
        client.Hello(TeamId.Team2, 0);
        Unit me = server.Session.Team2[0];
        var rng = new Pcg32(5, 1);
        for (int i = 0; i < 3 * 1800; i++)
        {
            client.Pump();
            if (i % 10 == 0) client.Send(Command.Move(me.Id, me.Position + new Vec2(rng.NextFloat() * 8 - 4, rng.NextFloat() * 8 - 4)));
            else client.Send();
            server.Tick();
        }
        Replay replay = server.FinishReplay();
        Assert.That(replay.Commands.Count(c => c.Command.Unit == me.Id), Is.EqualTo(540));
        ReplayCheck check = ReplayPlayer.Check(Content, replay);
        Assert.That(check.Matches, Is.True, check.Summary);
        Assert.That(client.Undecoded, Is.Zero);
    }

    // ---------------- Cost ----------------

    [Test]
    public void A_tick_with_clients_allocates_nothing_once_warm()
    {
        var transport = new CountingTransport();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), transport, new ServerOptions { Bots = null, RecordReplay = false });
        var hello = new byte[Hello.MaxBytes];
        var input = new byte[ClientInput.MaxBytes];
        var w = new BitWriter(hello);
        new Hello { Team = TeamId.Team1, Pick = 0, Fingerprint = server.Wire.Fingerprint }.Write(w);
        server.OnConnected(1);
        server.OnReceived(1, hello, w.ByteCount);
        var message = new ClientInput();
        var iw = new BitWriter(input);
        UnitId me = server.Session.Team1[0].Id;
        void Tick(int i)
        {
            message.Clear();
            message.TryAdd(Command.Stop(me));
            message.Sequence = (ushort)i;
            message.AckedSnapshotTick = (uint)server.World.Tick;
            iw.Reset();
            message.Write(iw);
            server.OnReceived(1, input, iw.ByteCount);
            server.Tick();
        }
        for (int i = 1; i < 40; i++) Tick(i);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 40; i < 140; i++) Tick(i);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        Assert.That(transport.Messages, Is.GreaterThan(100));
    }

    private sealed class CountingTransport : IServerTransport
    {
        public int MaxUnreliableBytes(int peer) => 1200;
        public int Messages;
        public void Send(int peer, byte[] data, int count, bool reliable) => Messages++;
        public void Disconnect(int peer, byte[]? data, int count) { }
    }
}
