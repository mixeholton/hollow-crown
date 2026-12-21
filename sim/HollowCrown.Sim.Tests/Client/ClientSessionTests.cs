using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The client end of a match (docs/BLUEPRINT.md §3), against the real server over an in-memory link.</summary>
public class ClientSessionTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private static (MatchServer Server, Loopback Loop) Start(int size = 1, ServerOptions? options = null)
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(size, 3), loop, options ?? new ServerOptions { Bots = null });
        loop.Server = server;
        return (server, loop);
    }

    /// <summary>One tick as a bot client plays it: inputs out, the server steps, snapshots back.</summary>
    private static void Tick(MatchServer server, Loopback loop, params ClientSession[] clients)
    {
        foreach (ClientSession c in clients) c.SendInput();
        loop.Pump();
        server.Tick();
        loop.Pump();
    }

    private static Snapshot Seen(MatchServer server, TeamId team)
    {
        var s = new Snapshot();
        s.Capture(server.World, team, server.Wire);
        return s;
    }

    /// <summary>A sink that keeps what a session sends, for the tests that need no server.</summary>
    private sealed class Sink : IClientTransport
    {
        public readonly List<(byte[] Data, bool Reliable)> Sent = new List<(byte[], bool)>();
        public void Send(byte[] data, int count, bool reliable) => Sent.Add((data.AsSpan(0, count).ToArray(), reliable));
    }

    // ---------------- Joining ----------------

    [Test]
    public void A_session_says_hello_when_connected_and_takes_its_seat()
    {
        var (server, loop) = Start(size: 3);
        server.Tick();
        ClientSession client = loop.Join(TeamId.Team2, pick: 1);
        Assert.That(client.State, Is.EqualTo(ClientState.Connecting));
        Assert.That(client.SendInput(), Is.False, "no inputs before the welcome");
        loop.Pump();
        Assert.That(client.State, Is.EqualTo(ClientState.Joined));
        Assert.That(client.Claimant, Is.EqualTo(server.Session.Team2[1].Id));
        Assert.That(client.JoinedAtTick, Is.EqualTo(1u));
        Assert.That(server.PeerAt(TeamId.Team2, 1), Is.EqualTo(loop.PeerOf(client)));
    }

    [Test]
    public void The_hello_carries_the_content_fingerprint_and_the_seat_and_goes_reliable()
    {
        var sink = new Sink();
        var wire = new WireContent(Content);
        var client = new ClientSession(wire, sink, TeamId.Team2, 4);
        client.OnConnected();
        client.OnConnected(); // a second connect event says nothing more
        Assert.That(client.State, Is.EqualTo(ClientState.Greeting));
        var (data, reliable) = sink.Sent.Single();
        var hello = new Hello();
        Assert.That(hello.TryRead(new BitReader(data, data.Length)), Is.True);
        Assert.That((hello.Version, hello.Fingerprint, hello.Team, hello.Pick), Is.EqualTo((Protocol.Version, wire.Fingerprint, TeamId.Team2, 4)));
        Assert.That(reliable, Is.True);
    }

    [Test]
    public void A_refusal_says_why_and_ends_the_session()
    {
        var (server, loop) = Start(size: 1);
        ClientSession first = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        ClientSession second = loop.Join(TeamId.Team1, 0);
        ClientSession third = loop.Join(TeamId.Team2, 1);
        loop.Pump();
        Assert.That(first.State, Is.EqualTo(ClientState.Joined));
        Assert.That((second.State, second.Refusal), Is.EqualTo((ClientState.Refused, RefusalReason.SeatTaken)));
        Assert.That((third.State, third.Refusal), Is.EqualTo((ClientState.Refused, RefusalReason.NoSuchSeat)));
        Assert.That(second.SendInput(), Is.False);
        Assert.That(server.PeerAt(TeamId.Team1, 0), Is.EqualTo(loop.PeerOf(first)));
        second.OnDisconnected(null, 0);
        Assert.That(second.State, Is.EqualTo(ClientState.Refused), "the reason stays");
    }

    [Test]
    public void A_hang_up_without_a_refusal_is_a_disconnect_and_a_garbled_farewell_is_counted()
    {
        var wire = new WireContent(Content);
        var plain = new ClientSession(wire, new Sink(), TeamId.Team1, 0);
        plain.OnConnected();
        plain.OnDisconnected(null, 0);
        Assert.That((plain.State, plain.Refusal), Is.EqualTo((ClientState.Disconnected, RefusalReason.None)));

        var garbled = new ClientSession(wire, new Sink(), TeamId.Team1, 0);
        garbled.OnConnected();
        garbled.OnDisconnected(new byte[] { (byte)MessageType.Refusal, 0xFF, 0xFF }, 3);
        Assert.That(garbled.State, Is.EqualTo(ClientState.Disconnected));
        Assert.That(garbled.Stats.Refused, Is.EqualTo(1));

        var other = new ClientSession(wire, new Sink(), TeamId.Team1, 0);
        other.OnDisconnected(new byte[] { 99 }, 1);
        Assert.That((other.State, other.Stats.Refused), Is.EqualTo((ClientState.Disconnected, 0)), "not a refusal: nothing to count");
    }

    [Test]
    public void A_welcome_for_another_seat_or_out_of_turn_and_snapshots_before_it_are_refused()
    {
        var wire = new WireContent(Content);
        var buffer = new byte[64];
        byte[] WelcomeFor(TeamId team, int pick)
        {
            var w = new BitWriter(buffer);
            new Welcome { Team = team, Pick = pick, Claimant = new UnitId(3, 1), Tick = 9, Token = 1 }.Write(w);
            return buffer.AsSpan(0, w.ByteCount).ToArray();
        }
        var client = new ClientSession(wire, new Sink(), TeamId.Team1, 2);
        byte[] right = WelcomeFor(TeamId.Team1, 2);
        client.OnReceived(right, right.Length); // before the hello went out
        Assert.That(client.State, Is.EqualTo(ClientState.Connecting));
        client.OnConnected();
        client.OnReceived(new byte[] { (byte)MessageType.Snapshot, 1 }, 2);
        byte[] wrong = WelcomeFor(TeamId.Team2, 2);
        client.OnReceived(wrong, wrong.Length);
        wrong = WelcomeFor(TeamId.Team1, 1);
        client.OnReceived(wrong, wrong.Length);
        Assert.That(client.State, Is.EqualTo(ClientState.Greeting));
        Assert.That(client.Stats.Refused, Is.EqualTo(4));
        client.OnReceived(right, right.Length);
        Assert.That((client.State, client.Claimant, client.JoinedAtTick), Is.EqualTo((ClientState.Joined, new UnitId(3, 1), 9u)));
        client.OnReceived(right, right.Length);
        Assert.That(client.Stats.Refused, Is.EqualTo(5), "a second welcome is out of place");
    }

    [Test]
    public void A_refusal_sent_as_a_message_while_greeting_is_taken_too()
    {
        var client = new ClientSession(new WireContent(Content), new Sink(), TeamId.Team1, 0);
        client.OnConnected();
        var buffer = new byte[8];
        var w = new BitWriter(buffer);
        new Refusal { Reason = RefusalReason.MatchOver }.Write(w);
        client.OnReceived(buffer, w.ByteCount);
        Assert.That((client.State, client.Refusal), Is.EqualTo((ClientState.Refused, RefusalReason.MatchOver)));
    }

    [Test]
    public void A_count_past_the_buffer_is_refused_before_anything_reads_it()
    {
        var (server, loop) = Start(size: 1);
        ClientSession client = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        long before = client.Stats.BytesReceived;
        client.OnReceived(new byte[] { (byte)MessageType.Snapshot }, 5);
        client.OnReceived(new byte[] { (byte)MessageType.Snapshot }, 0);
        Assert.That((client.Stats.Refused, client.Stats.SnapshotsDropped, client.Stats.BytesReceived - before), Is.EqualTo((2, 0, 0L)));
    }

    // ---------------- Playing ----------------

    [Test]
    public void Two_clients_play_and_every_tick_hold_exactly_what_the_server_sees()
    {
        var (server, loop) = Start(size: 3);
        ClientSession one = loop.Join(TeamId.Team1, 0);
        ClientSession two = loop.Join(TeamId.Team2, 1);
        loop.Pump();
        Unit mine = server.Session.Team1[0];
        Vec2 start = mine.Position;
        Assert.That(one.Queue(Command.Move(UnitId.None, start + new Vec2(6, 0))), Is.True, "the unit is the server's business");
        Assert.That(one.Queued, Is.EqualTo(1));
        for (int t = 0; t < 300; t++)
        {
            Tick(server, loop, one, two);
            Assert.That(one.Queued, Is.Zero);
            uint tick = (uint)server.World.Tick;
            Assert.That((one.LatestTick, two.LatestTick), Is.EqualTo((tick, tick)), $"tick {tick}");
            Assert.That(one.Latest!.ContentEquals(Seen(server, TeamId.Team1)), Is.True, $"team 1 at {tick}");
            Assert.That(two.Latest!.ContentEquals(Seen(server, TeamId.Team2)), Is.True, $"team 2 at {tick}");
        }
        var move = server.Recording!.Commands.Find(c => c.Command.Unit == mine.Id);
        Assert.That((move.Tick, move.Command.Type, move.Command.Point), Is.EqualTo((1L, CommandType.Move, start + new Vec2(6, 0))));
        Assert.That(one.Stats.FullSnapshots, Is.EqualTo(1), "one full snapshot, then deltas against what was acknowledged");
        Assert.That(one.Stats.Deltas, Is.EqualTo(299));
        Assert.That((one.Stats.SnapshotsDropped, one.Stats.Refused), Is.EqualTo((0, 0)));
        Assert.That((one.Sequence, one.AcknowledgedFrame, one.Unacknowledged), Is.EqualTo(((ushort)1, (ushort)1, 0)), "one frame of orders, taken");
        Assert.That(server.TryGetStats(loop.PeerOf(one), out PeerStats stats), Is.True);
        Assert.That((stats.InputsAccepted, stats.InputsRefused, stats.FramesApplied, stats.FramesRepeated), Is.EqualTo((300, 0, 1, 0)),
            "the snapshot of the tick it was sent on acknowledged it, so it went once");
        Assert.That(one.Stats.BytesReceived, Is.EqualTo(stats.BytesSent), "every byte the server sent arrived");
    }

    [Test]
    public void Under_loss_and_reordering_the_session_keeps_only_good_snapshots_and_catches_up()
    {
        var (server, loop) = Start(size: 3);
        loop.LossPercent = 20;
        loop.Reorder = true;
        ClientSession client = loop.Join(TeamId.Team1, 1);
        loop.Pump();
        var seen = new Dictionary<uint, Snapshot>();
        int behind = 0;
        for (int t = 0; t < 600; t++)
        {
            Tick(server, loop, client);
            seen[(uint)server.World.Tick] = Seen(server, TeamId.Team1);
            if (client.LatestTick != (uint)server.World.Tick) behind++;
        }
        Assert.That(client.Stats.Deltas, Is.GreaterThan(300));
        Assert.That(behind, Is.GreaterThan(30), "losses were felt");
        // Every snapshot it kept is exactly what the server saw at that tick.
        int checkedTicks = 0;
        foreach (var (tick, snapshot) in seen)
        {
            if (!client.History.TryGet(tick, out Snapshot got)) continue;
            Assert.That(got.ContentEquals(snapshot), Is.True, $"tick {tick}");
            checkedTicks++;
        }
        Assert.That(checkedTicks, Is.GreaterThan(30));
        // A clean link brings it level at once.
        loop.LossPercent = 0;
        loop.Reorder = false;
        Tick(server, loop, client);
        Tick(server, loop, client);
        Assert.That(client.LatestTick, Is.EqualTo((uint)server.World.Tick));
        Assert.That(client.Latest!.ContentEquals(Seen(server, TeamId.Team1)), Is.True);
    }

    [Test]
    public void Late_snapshots_fill_the_history_but_never_replace_the_newest_and_repeats_are_dropped()
    {
        var (server, loop) = Start(size: 1);
        ClientSession client = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        Tick(server, loop, client);
        loop.Reorder = true;
        // Three ticks' deltas in one delivery, newest first: the two older ones arrive after it.
        client.SendInput();
        loop.Pump();
        server.Tick();
        Snapshot two = Seen(server, TeamId.Team1);
        server.Tick();
        server.Tick();
        loop.Pump();
        Assert.That(client.LatestTick, Is.EqualTo(4u));
        Assert.That(client.Latest!.ContentEquals(Seen(server, TeamId.Team1)), Is.True, "the late ones did not replace the newest");
        Assert.That(client.History.TryGet(2, out Snapshot kept) && kept.ContentEquals(two), Is.True, "but they are kept");
        Assert.That((client.Stats.Deltas, client.Stats.SnapshotsDropped), Is.EqualTo((3, 0)), "one full, then three deltas");

        // The same delta twice: the second is dropped.
        var buffer = new byte[4096];
        var w = new BitWriter(buffer);
        var history = new SnapshotHistory();
        Assert.That(client.History.TryGet(3, out Snapshot three), Is.True);
        Snapshot copy = history.Capture(server.World, TeamId.Team1, server.Wire);
        Assert.That(copy.Tick, Is.EqualTo(4u));
        Assert.That(copy.Write(w), Is.True);
        client.OnReceived(buffer, w.ByteCount);
        Assert.That((client.Stats.FullSnapshots, client.Stats.SnapshotsDropped), Is.EqualTo((1, 1)), "tick 4 again, in full");
        Assert.That(three.Tick, Is.EqualTo(3u));
    }

    [Test]
    public void The_queue_takes_what_one_input_holds_and_only_commands_with_a_wire_form()
    {
        var client = new ClientSession(new WireContent(Content), new Sink(), TeamId.Team1, 0);
        UnitId any = new UnitId(1, 1);
        Assert.That(client.Queue(default), Is.False, "no command");
        Assert.That(client.Queue(Command.Buy(any, -1)), Is.False);
        Assert.That(client.Queue(Command.Sell(any, -1)), Is.False);
        Assert.That(client.Queue(Command.LevelUp(any, -1)), Is.False);
        Assert.That(client.Queue(Command.FromParts((CommandType)200, any, Vec2.Zero, UnitId.None, 0)), Is.False);
        for (int i = 0; i < ClientInput.MaxCommandsPerFrame; i++) Assert.That(client.Queue(Command.Stop(any)), Is.True);
        Assert.That(client.Queue(Command.Stop(any)), Is.False, "a frame is full");
        Assert.That(client.Queued, Is.EqualTo(ClientInput.MaxCommandsPerFrame));
        Assert.That(client.Queue(Command.Buy(any, 0)), Is.False);
    }

    [Test]
    public void Each_input_acknowledges_the_newest_snapshot_and_the_server_deltas_against_it()
    {
        var (server, loop) = Start(size: 1);
        ClientSession client = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        for (int t = 0; t < 5; t++) Tick(server, loop, client);
        Assert.That((client.Sequence, client.LatestTick), Is.EqualTo(((ushort)0, 5u)), "no orders, so no frames: inputs that only acknowledge");
        Assert.That(server.TryGetStats(loop.PeerOf(client), out PeerStats stats), Is.True);
        Assert.That((stats.FullSnapshots, stats.Deltas), Is.EqualTo((1, 4)), "the first input acknowledged nothing yet");
    }

    [Test]
    public void An_input_on_the_wire_holds_the_sequence_the_acknowledgement_and_the_commands()
    {
        var sink = new Sink();
        var wire = new WireContent(Content);
        var client = new ClientSession(wire, sink, TeamId.Team1, 0);
        client.OnConnected();
        var buffer = new byte[64];
        var w = new BitWriter(buffer);
        new Welcome { Team = TeamId.Team1, Pick = 0, Claimant = new UnitId(2, 1), Tick = 0, Token = 1 }.Write(w);
        client.OnReceived(buffer, w.ByteCount);
        client.Queue(Command.Move(UnitId.None, new Vec2(10, 20)));
        client.Queue(Command.Recall(UnitId.None));
        Assert.That(client.SendInput(), Is.True);
        Assert.That(client.SendInput(), Is.True);
        var input = new ClientInput();
        var (first, reliable) = sink.Sent[1];
        Assert.That(reliable, Is.False, "inputs go unreliable: what is lost goes again with the next");
        Assert.That(input.TryRead(new BitReader(first, first.Length), new UnitId(2, 1)), Is.True);
        Assert.That((input.Sequence, input.AckedSnapshotTick, input.FrameCount, input.Count), Is.EqualTo(((ushort)1, 0u, 1, 2)));
        Assert.That((input[0].Type, input[0].Point, input[1].Type), Is.EqualTo((CommandType.Move, new Vec2(10, 20), CommandType.Recall)));
        var (second, secondReliable) = sink.Sent[2];
        Assert.That(secondReliable, Is.False);
        Assert.That(input.TryRead(new BitReader(second, second.Length), new UnitId(2, 1)), Is.True);
        Assert.That((input.Sequence, input.FrameCount, input.FrameSequence(0), input.Count), Is.EqualTo(((ushort)1, 1, (ushort)1, 2)),
            "nothing acknowledged it yet, so the frame goes again");
        Assert.That((client.Stats.InputsSent, client.Stats.Frames, client.Sequence, client.Unacknowledged), Is.EqualTo((2, 1, (ushort)1, 1)));
        Assert.That(client.Stats.BytesSent, Is.EqualTo(sink.Sent.Sum(m => (long)m.Data.Length)));
    }

    [Test]
    public void Under_loss_every_order_is_taken_once_and_in_order_and_the_acknowledgement_lets_it_go()
    {
        var (server, loop) = Start(size: 3);
        loop.LossPercent = 25;
        loop.Reorder = true;
        ClientSession client = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        Unit mine = server.Session.Team1[0];
        Vec2 start = mine.Position;
        var ordered = new List<Vec2>();
        int mostPending = 0;
        for (int t = 0; t < 400; t++)
        {
            Vec2 to = start + new Vec2(t % 9, t % 4);
            Assert.That(client.Queue(Command.Move(UnitId.None, to)), Is.True);
            ordered.Add(to);
            Tick(server, loop, client);
            mostPending = Math.Max(mostPending, client.Unacknowledged);
        }
        loop.LossPercent = 0;
        loop.Reorder = false;
        Tick(server, loop, client);
        Tick(server, loop, client);
        Assert.That((client.Sequence, client.AcknowledgedFrame, client.Unacknowledged), Is.EqualTo(((ushort)400, (ushort)400, 0)));
        Assert.That(server.TryGetStats(loop.PeerOf(client), out PeerStats stats), Is.True);
        Assert.That((stats.FramesApplied, stats.InputsRefused, stats.FramesDeferred, stats.CommandsDropped), Is.EqualTo((400, 0, 0, 0)));
        Assert.That(stats.FramesRepeated, Is.GreaterThan(50), "frames went again until acknowledged");
        Assert.That(mostPending, Is.InRange(2, ClientSession.MaxPendingFrames - 1), "losses held frames back, but never filled the ring");
        var recorded = server.Recording!.Commands.Where(c => c.Command.Unit == mine.Id).Select(c => c.Command.Point).ToList();
        Assert.That(recorded, Is.EqualTo(ordered));
    }

    [Test]
    public void With_nothing_acknowledged_a_message_holds_the_oldest_frames_and_a_full_ring_makes_orders_wait()
    {
        var sink = new Sink();
        var client = new ClientSession(new WireContent(Content), sink, TeamId.Team1, 0);
        client.OnConnected();
        var buffer = new byte[64];
        var w = new BitWriter(buffer);
        new Welcome { Team = TeamId.Team1, Pick = 0, Claimant = new UnitId(2, 1), Tick = 0, Token = 1 }.Write(w);
        client.OnReceived(buffer, w.ByteCount);
        for (int i = 0; i < ClientSession.MaxPendingFrames; i++)
        {
            client.Queue(Command.Stop(UnitId.None));
            client.SendInput();
        }
        Assert.That((client.Sequence, client.Unacknowledged), Is.EqualTo(((ushort)ClientSession.MaxPendingFrames, ClientSession.MaxPendingFrames)));
        client.Queue(Command.Recall(UnitId.None));
        Assert.That(client.SendInput(), Is.True, "the acknowledgement still goes");
        Assert.That((client.Sequence, client.Queued), Is.EqualTo(((ushort)ClientSession.MaxPendingFrames, 1)), "the order waits for room");
        var input = new ClientInput();
        var (last, _) = sink.Sent[sink.Sent.Count - 1];
        Assert.That(input.TryRead(new BitReader(last, last.Length), new UnitId(2, 1)), Is.True);
        Assert.That((input.FrameCount, input.FrameSequence(0), input.Sequence), Is.EqualTo((ClientInput.MaxFrames, (ushort)1, (ushort)ClientInput.MaxFrames)),
            "the oldest first: the server takes a frame only after the one before it");
    }

    [Test]
    public void An_acknowledgement_of_a_frame_never_sent_or_an_old_one_changes_nothing()
    {
        var (server, loop) = Start(size: 1);
        ClientSession client = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        client.Queue(Command.Stop(UnitId.None));
        client.SendInput();
        client.Queue(Command.Recall(UnitId.None));
        client.SendInput(); // two frames out; the server has not run yet
        Assert.That(client.Unacknowledged, Is.EqualTo(2));
        var history = new SnapshotHistory();
        var buffer = new byte[4096];
        void Deliver(ushort ack)
        {
            server.Tick(); // its own snapshots wait in the loop, never pumped
            Snapshot forged = history.Capture(server.World, TeamId.Team1, server.Wire);
            forged.InputAck = ack;
            var w = new BitWriter(buffer);
            Assert.That(forged.Write(w), Is.True);
            client.OnReceived(buffer, w.ByteCount);
            Assert.That(client.LatestTick, Is.EqualTo(forged.Tick), "taken");
        }
        Deliver(3);
        Assert.That((client.AcknowledgedFrame, client.Unacknowledged), Is.EqualTo(((ushort)0, 2)), "frame 3 was never sent");
        Deliver(65535);
        Assert.That((client.AcknowledgedFrame, client.Unacknowledged), Is.EqualTo(((ushort)0, 2)), "older than what was acknowledged");
        Deliver(1);
        Assert.That((client.AcknowledgedFrame, client.Unacknowledged), Is.EqualTo(((ushort)1, 1)));
        Deliver(1);
        Deliver(0);
        Assert.That((client.AcknowledgedFrame, client.Unacknowledged), Is.EqualTo(((ushort)1, 1)), "repeats and old ones change nothing");
        Deliver(2);
        Assert.That((client.AcknowledgedFrame, client.Unacknowledged), Is.EqualTo(((ushort)2, 0)));
    }

    [Test]
    public void Coming_back_after_a_hang_up_lets_go_of_what_the_server_took_and_sends_the_rest_and_what_was_queued_offline()
    {
        var (server, loop) = Start(size: 1);
        ClientSession client = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        UnitId me = client.Claimant;
        loop.LossPercent = 100;
        client.Queue(Command.Stop(UnitId.None));
        client.SendInput(); // frame 1, lost
        loop.LossPercent = 0;
        client.Queue(Command.Recall(UnitId.None));
        client.SendInput(); // frames 1 and 2 arrive: taken, but no snapshot has said so yet
        loop.Pump();
        loop.LossPercent = 100;
        client.Queue(Command.Claim(UnitId.None));
        client.SendInput(); // frames 1 to 3, lost
        loop.LossPercent = 0;
        Assert.That((server.SeatStats(TeamId.Team1, 0).FramesApplied, client.Unacknowledged), Is.EqualTo((2, 3)));

        loop.Leave(client);
        Assert.That(client.Queue(Command.Move(UnitId.None, new Vec2(30, 30))), Is.True, "an order given offline waits in the queue");
        Assert.That(client.SendInput(), Is.False);
        Assert.That(client.Reconnect(), Is.True);
        Assert.That((client.State, client.Reconnect()), Is.EqualTo((ClientState.Connecting, false)), "once");
        loop.Pump();
        Assert.That((client.State, client.Claimant, client.AcknowledgedFrame, client.Unacknowledged, client.Sequence),
            Is.EqualTo((ClientState.Joined, me, (ushort)2, 1, (ushort)3)), "the welcome said frame 2: frame 3 goes again");
        Tick(server, loop, client);
        Assert.That((client.Sequence, client.AcknowledgedFrame, client.Unacknowledged), Is.EqualTo(((ushort)4, (ushort)4, 0)));
        Assert.That((client.Stats.Reconnects, client.Stats.FramesLost, client.Stats.FullSnapshots), Is.EqualTo((1, 0, 1)));
        Assert.That(client.Latest!.ContentEquals(Seen(server, TeamId.Team1)), Is.True);
        PeerStats seat = server.SeatStats(TeamId.Team1, 0);
        Assert.That((seat.FramesApplied, seat.InputsRefused), Is.EqualTo((4, 0)));
        Assert.That(server.Recording!.Commands.Where(c => c.Command.Unit == me).Select(c => c.Command.Type),
            Is.EqualTo(new[] { CommandType.Stop, CommandType.Recall, CommandType.Stop, CommandType.Claim, CommandType.Move }),
            "each order once and in order, the server's stop for the hang-up between");
    }

    [Test]
    public void What_a_session_holds_that_the_server_never_applied_is_counted_from_the_frames_it_applied()
    {
        var (server, loop) = Start(size: 1);
        ClientSession client = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        Assert.That(client.CommandsNotApplied(0), Is.Zero, "nothing made, nothing held");
        client.Queue(Command.Stop(UnitId.None));
        Tick(server, loop, client); // frame 1 taken and acknowledged
        Assert.That((client.Unacknowledged, server.SeatStats(TeamId.Team1, 0).FramesApplied), Is.EqualTo((0, 1)));
        loop.LossPercent = 100;
        client.Queue(Command.Recall(UnitId.None));
        client.Queue(Command.Claim(UnitId.None));
        client.SendInput(); // frame 2, two commands, lost
        loop.LossPercent = 0;
        client.Queue(Command.Move(UnitId.None, new Vec2(30, 30))); // queued, not yet in a frame
        loop.Leave(client);
        Assert.That(server.SeatStats(TeamId.Team1, 0).FramesApplied, Is.EqualTo(1));
        Assert.That(client.CommandsNotApplied(1), Is.EqualTo(3), "frame 2's two and the queued one");
        Assert.That(client.CommandsNotApplied(2), Is.EqualTo(1), "had frame 2 been taken without its acknowledgement coming back");
        Assert.That(client.CommandsNotApplied(0), Is.EqualTo(-1), "frame 1 was acknowledged, so it was applied");
        Assert.That(client.CommandsNotApplied(3), Is.EqualTo(-1), "only two frames were made");
    }

    [Test]
    public void Only_a_session_that_was_welcomed_and_lost_its_connection_can_come_back()
    {
        var (server, loop) = Start(size: 1);
        ClientSession never = loop.Join(TeamId.Team1, 0);
        Assert.That(never.Reconnect(), Is.False, "still connecting");
        loop.Pump();
        Assert.That(never.Reconnect(), Is.False, "joined");
        ClientSession taken = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        Assert.That((taken.State, taken.Reconnect()), Is.EqualTo((ClientState.Refused, false)), "refused: the seat is not its to take");
        var lonely = new ClientSession(new WireContent(Content), new Sink(), TeamId.Team1, 0);
        lonely.OnConnected();
        lonely.OnDisconnected(null, 0);
        Assert.That((lonely.State, lonely.Token, lonely.Reconnect()), Is.EqualTo((ClientState.Disconnected, 0UL, false)), "never welcomed: no token");
        Assert.That((never.Stats.Reconnects, lonely.Stats.Reconnects), Is.EqualTo((0, 0)));
        Assert.That(new ClientSession(new WireContent(Content), new Sink(), TeamId.Team1, 0).Id, Is.Not.EqualTo(lonely.Id).And.Not.Zero, "ids are drawn");
        Assert.That(new ClientSession(new WireContent(Content), new Sink(), TeamId.Team1, 0, id: 42).Id, Is.EqualTo(42u));
    }

    [Test]
    public void When_another_session_played_the_seat_meanwhile_what_was_pending_is_given_up_not_mistaken_for_taken()
    {
        var (server, loop) = Start(size: 1);
        ClientSession a = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        UnitId me = a.Claimant;
        loop.LossPercent = 100;
        a.Queue(Command.Stop(UnitId.None));
        a.SendInput();
        a.Queue(Command.Recall(UnitId.None));
        a.SendInput(); // A's frames 1 and 2, lost
        loop.LossPercent = 0;
        loop.Leave(a);

        ClientSession b = loop.Join(TeamId.Team1, 0, token: a.Token); // the same player, another device
        loop.Pump();
        b.Queue(Command.Claim(UnitId.None));
        Tick(server, loop, b);
        b.Queue(Command.Claim(UnitId.None));
        Tick(server, loop, b); // B's frames 1 and 2, taken
        loop.Leave(b);

        Assert.That(a.Reconnect(), Is.True);
        loop.Pump();
        Assert.That((a.State, a.Unacknowledged, a.Stats.FramesLost, a.Sequence, a.AcknowledgedFrame), Is.EqualTo((ClientState.Joined, 0, 2, (ushort)2, (ushort)2)),
            "frame 2 was B's, so A's 1 and 2 are given up, not counted as taken");
        a.Queue(Command.Move(UnitId.None, new Vec2(30, 30)));
        Tick(server, loop, a);
        Assert.That(server.Recording!.Commands.Where(c => c.Command.Unit == me).Select(c => c.Command.Type),
            Is.EqualTo(new[] { CommandType.Stop, CommandType.Claim, CommandType.Claim, CommandType.Stop, CommandType.Move }),
            "the server's stops for each leave, B's two claims, then A's move as frame 3; A's old orders never");
        Assert.That(a.CommandsNotApplied(1), Is.Zero, "of A's own frames only frame 3 was applied; 1 and 2 were given up, not held");
        Assert.That(server.SeatStats(TeamId.Team1, 0).InputsRefused, Is.Zero);
    }

    [Test]
    public void Random_bytes_in_any_state_never_throw_and_never_join()
    {
        var wire = new WireContent(Content);
        var random = new Pcg32(5, 9);
        var buffer = new byte[300];
        for (int round = 0; round < 3000; round++)
        {
            var client = new ClientSession(wire, new Sink(), TeamId.Team1, 0);
            if (round % 3 > 0) client.OnConnected();
            int count = random.NextInt(buffer.Length);
            for (int i = 0; i < count; i++) buffer[i] = (byte)random.NextUInt();
            if (round % 3 == 2 && count > 0) buffer[0] = (byte)(2 + random.NextInt(2)); // snapshot or delta
            Assert.DoesNotThrow(() =>
            {
                client.OnReceived(buffer, count);
                client.OnReceived(buffer, count + 1 > buffer.Length ? buffer.Length + 1 : -1);
                client.OnReceived(null!, 3);
                client.OnDisconnected(buffer, count);
            });
            Assert.That(client.State, Is.Not.EqualTo(ClientState.Joined));
        }
    }

    [Test]
    public void Leaving_ends_the_session_and_the_seat_waits_for_its_holder()
    {
        var (server, loop) = Start(size: 1, new ServerOptions());
        ClientSession client = loop.Join(TeamId.Team1, 0);
        loop.Pump();
        UnitId mine = client.Claimant;
        Assert.That(client.Token, Is.Not.Zero, "the welcome gave the seat's token");
        Assert.That(server.Driver!.Brain(TeamId.Team1).IsHeld(mine), Is.True);
        Tick(server, loop, client);
        loop.Leave(client);
        Assert.That(client.State, Is.EqualTo(ClientState.Disconnected));
        Assert.That((server.PeerAt(TeamId.Team1, 0), server.IsAwaited(TeamId.Team1, 0)), Is.EqualTo((-1, true)));
        Assert.That(server.Driver.Brain(TeamId.Team1).IsHeld(mine), Is.True, "60 s before the bot plays it");
        Assert.That(client.SendInput(), Is.False);
    }

    [Test]
    public void A_new_session_with_the_token_takes_the_seat_back_sees_the_match_at_once_and_numbers_its_frames_on()
    {
        var (server, loop) = Start(size: 3);
        ClientSession first = loop.Join(TeamId.Team1, 2);
        loop.Pump();
        for (int t = 0; t < 30; t++)
        {
            if (t % 10 == 0) first.Queue(Command.Stop(UnitId.None));
            Tick(server, loop, first);
        }
        Assert.That((first.Sequence, first.AcknowledgedFrame), Is.EqualTo(((ushort)3, (ushort)3)));
        loop.Leave(first);
        for (int t = 0; t < 20; t++) server.Tick();

        ClientSession back = loop.Join(TeamId.Team1, 2, token: first.Token);
        loop.Pump();
        Assert.That((back.State, back.Claimant, back.Token, back.Sequence, back.AcknowledgedFrame),
            Is.EqualTo((ClientState.Joined, first.Claimant, first.Token, (ushort)3, (ushort)3)), "its frames go on after the seat's last");
        back.Queue(Command.Recall(UnitId.None));
        long before = server.World.Tick;
        Tick(server, loop, back);
        Assert.That(back.Latest!.ContentEquals(Seen(server, TeamId.Team1)), Is.True, "level with the match on its first tick");
        Assert.That((back.Stats.FullSnapshots, back.Stats.Deltas), Is.EqualTo((1, 0)));
        Assert.That((back.Sequence, back.AcknowledgedFrame, back.Unacknowledged), Is.EqualTo(((ushort)4, (ushort)4, 0)));
        Assert.That(server.Recording!.Commands.Where(c => c.Tick > before && c.Command.Unit == back.Claimant).Select(c => c.Command.Type),
            Is.EqualTo(new[] { CommandType.Recall }), "taken, not mistaken for an old frame");
        Tick(server, loop, back);
        Assert.That(back.Stats.Deltas, Is.EqualTo(1));

        ClientSession stranger = loop.Join(TeamId.Team1, 2);
        loop.Pump();
        Assert.That((stranger.State, stranger.Refusal), Is.EqualTo((ClientState.Refused, RefusalReason.SeatTaken)));
        ClientSession again = loop.Join(TeamId.Team1, 2, token: first.Token);
        loop.Pump();
        Assert.That((again.State, back.State, back.Refusal), Is.EqualTo((ClientState.Joined, ClientState.Refused, RefusalReason.Replaced)),
            "the token wins over a connection still up: that one is told why it was dropped");
    }
}
