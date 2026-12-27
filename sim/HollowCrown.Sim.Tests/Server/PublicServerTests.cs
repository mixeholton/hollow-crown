using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Client;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using LiteNetLib;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>What a server needs on the internet: limits for one address and one connection, and stopping without breaking matches off.</summary>
public class PublicServerTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);

    private readonly Loopback _loop = new Loopback();
    private readonly List<string> _said = new List<string>();
    private Lobby _lobby = null!;

    private void Open(Action<LobbyOptions>? change = null)
    {
        var options = new LobbyOptions
        {
            TeamSize = 1, MaxRooms = 10, RoomsPerAddress = 2, WrongCodes = 3, Log = _said.Add, EmptySeconds = 1000, SilentSeconds = 1000,
            Match = _ => new ServerOptions { Bots = null, RecordReplay = false },
        };
        change?.Invoke(options);
        _loop.First = _lobby = new Lobby(Content, _loop, options);
    }

    private ClientSession Come(string? address = null, uint room = 0, bool practice = false)
    {
        _loop.Address = address;
        ClientSession s = _loop.Join(TeamId.Team1, 0, Wire);
        (s.Room, s.Practice) = (room, practice);
        _loop.Pump();
        return s;
    }

    private void Beats(double seconds)
    {
        for (int i = 0; i < seconds * 30; i++) _lobby.Tick();
        _loop.Pump();
    }

    private void Begin(ClientSession who)
    {
        who.Choose(Wire.ArchetypeIndex("claimant.vesper"), true);
        _loop.Pump();
        var clock = Stopwatch.StartNew();
        while (_lobby.Find(who.Room)!.Match == null && clock.Elapsed.TotalSeconds < 20)
        {
            _lobby.Tick();
            Thread.Sleep(20);
        }
        _loop.Pump();
        Assert.That(who.State, Is.EqualTo(ClientState.Joined));
    }

    // ---------------- One address ----------------

    [TestCase("203.0.113.7", "203.0.113.7")]
    [TestCase("::ffff:203.0.113.7", "203.0.113.7")]
    [TestCase("192.168.1.4", "192.168.1.4")]
    [TestCase("2001:db8:1:2:3:4:5:6", "2001:db8:1:2::/64")]
    [TestCase("2001:db8:1:2:ffff::1", "2001:db8:1:2::/64")]
    [TestCase("127.0.0.1", null)]
    [TestCase("::1", null)]
    [TestCase("::ffff:127.0.0.1", null)]
    public void An_address_stands_for_a_household_and_this_computer_for_nobody(string address, string? whose) =>
        Assert.That(NetAddress.Of(IPAddress.Parse(address)), Is.EqualTo(whose));

    [Test]
    public void One_address_has_only_so_many_connections()
    {
        IPAddress home = IPAddress.Parse("203.0.113.7"), other = IPAddress.Parse("203.0.113.8");
        var crowd = new Crowd(2);
        Assert.That((crowd.HasRoomFor(home), crowd.AddressOf(1)), Is.EqualTo((true, (string?)null)));
        crowd.Enter(1, home);
        crowd.Enter(2, home);
        Assert.That((crowd.HasRoomFor(home), crowd.HasRoomFor(other), crowd.TurnedAway, crowd.AddressOf(1)), Is.EqualTo((false, true, 1, "203.0.113.7")));
        crowd.Leave(1);
        Assert.That((crowd.HasRoomFor(home), crowd.AddressOf(1)), Is.EqualTo((true, (string?)null)));
        for (int i = 3; i < 20; i++) crowd.Enter(i, IPAddress.Loopback);
        Assert.That(crowd.HasRoomFor(IPAddress.Loopback), Is.True, "whoever tries it at home");
        var open = new Crowd(0);
        for (int i = 0; i < 20; i++) open.Enter(i, home);
        Assert.That((open.HasRoomFor(home), open.AddressOf(3)), Is.EqualTo((true, "203.0.113.7")));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Crowd(-1));
    }

    [Test]
    public void A_connection_may_send_much_for_a_moment_but_not_for_long()
    {
        long now = 5;
        var crowd = new Crowd(0, seconds: () => now);
        Assert.That(crowd.IsDue(), Is.False);
        now++;
        Assert.That((crowd.IsDue(), crowd.IsDue()), Is.EqualTo((true, false)), "once a second");
        crowd.Enter(1, IPAddress.Loopback);
        long heard = 0;
        for (int i = 0; i < 100; i++) Assert.That(crowd.IsFlood(1, heard += Crowd.PerSecond), Is.False);
        Assert.That(crowd.IsFlood(1, heard += Crowd.PerSecond + Crowd.Over), Is.False, "what a game held back while it hung");
        Assert.That((crowd.IsFlood(1, heard += Crowd.PerSecond + 1), crowd.TurnedAway), Is.EqualTo((true, 1)));
        crowd.Enter(1, IPAddress.Loopback);
        Assert.That(crowd.IsFlood(1, Crowd.PerSecond + Crowd.Over), Is.False);
        for (int i = 0; i < 5; i++) Assert.That(crowd.IsFlood(1, Crowd.PerSecond + Crowd.Over), Is.False);
        Assert.That(crowd.IsFlood(1, 2 * (Crowd.PerSecond + Crowd.Over)), Is.False, "it was quiet since");
        crowd.Enter(1, IPAddress.Loopback);
        for (int i = 0; i < 20; i++) crowd.IsFlood(1, 0);
        Assert.That(crowd.IsFlood(1, Crowd.PerSecond + Crowd.Over + 1), Is.True, "whoever was quiet has saved nothing up");
        Assert.That(crowd.IsFlood(9, 1_000_000), Is.False, "nobody");
    }

    [Test]
    public void One_address_has_only_so_many_matches_open_and_others_are_let_be()
    {
        Open();
        ClientSession one = Come("home"), two = Come("home"), three = Come("home");
        Assert.That((one.State, two.State, three.State, three.Refusal), Is.EqualTo((ClientState.Choosing, ClientState.Choosing, ClientState.Refused, RefusalReason.TooMany)));
        Assert.That((Come("away").State, Come("home", one.Room).State), Is.EqualTo((ClientState.Choosing, ClientState.Choosing)), "into one that is open it may");
        for (int i = 0; i < 5; i++) Assert.That(Come().State, Is.EqualTo(ClientState.Choosing), "nobody is counted who is not known");
        Open(o => (o.RoomsPerAddress, o.MaxRooms) = (0, 6));
        for (int i = 0; i < 6; i++) Assert.That(Come("home").State, Is.EqualTo(ClientState.Choosing));
        Assert.That(Come("home").Refusal, Is.EqualTo(RefusalReason.ServerFull));
    }

    [Test]
    public void Whoever_tries_codes_must_wait_and_is_not_told_the_right_one_meanwhile()
    {
        Open();
        ClientSession host = Come("away");
        uint wrong = host.Room == 1 ? 2u : 1u;
        for (int i = 0; i < 3; i++) Assert.That(Come("home", wrong).Refusal, Is.EqualTo(RefusalReason.NoSuchRoom));
        Beats(58);
        Assert.That((Come("home", wrong).Refusal, Come("home", host.Room).Refusal), Is.EqualTo((RefusalReason.TooMany, RefusalReason.TooMany)));
        Assert.That((Come("away", wrong).Refusal, Come("home").State), Is.EqualTo((RefusalReason.NoSuchRoom, ClientState.Choosing)), "it may still open one");
        Beats(3);
        Assert.That(Come("home", host.Room).State, Is.EqualTo(ClientState.Choosing));
        for (int i = 0; i < 9; i++) Assert.That(Come(null, wrong).Refusal, Is.EqualTo(RefusalReason.NoSuchRoom));
        // The minute counts from the first wrong one, not from the last.
        Come("other", wrong);
        Beats(50);
        for (int i = 0; i < 2; i++) Come("other", wrong);
        Assert.That(Come("other", wrong).Refusal, Is.EqualTo(RefusalReason.TooMany));
        Beats(11);
        Assert.That(Come("other", wrong).Refusal, Is.EqualTo(RefusalReason.NoSuchRoom));
        Open(o => o.WrongCodes = 0);
        for (int i = 0; i < 9; i++) Assert.That(Come("home", wrong).Refusal, Is.EqualTo(RefusalReason.NoSuchRoom));
    }

    // ---------------- Rooms nobody uses ----------------

    [Test]
    public void A_room_left_open_for_hours_is_closed_though_somebody_is_in_it()
    {
        Open(o => (o.GatherSeconds, o.PlaySeconds) = (20, 40));
        ClientSession idle = Come(), plays = Come();
        Beats(15);
        Begin(plays);
        Assert.That(_lobby.Rooms, Has.Count.EqualTo(2));
        Beats(10);
        Assert.That((_lobby.Rooms.Count, idle.State, plays.State), Is.EqualTo((1, ClientState.Disconnected, ClientState.Joined)));
        Beats(25);
        Assert.That(_lobby.Rooms, Has.Count.EqualTo(1), "it counts from the match's beginning");
        Beats(10);
        Assert.That(_lobby.Rooms, Is.Empty);
    }

    // ---------------- Stopping ----------------

    [Test]
    public void A_server_that_retires_plays_its_matches_out_and_opens_none()
    {
        Open(o => o.TeamSize = 3);
        ClientSession plays = Come(), chooses = Come(), practises = Come(practice: true);
        Begin(plays);
        Begin(practises);
        _lobby.Retire();
        _lobby.Retire();
        _loop.Pump();
        Assert.That((plays.State, chooses.Refusal, practises.Refusal), Is.EqualTo((ClientState.Joined, RefusalReason.Closing, RefusalReason.Closing)));
        Assert.That((_lobby.IsRetiring, _lobby.Rooms.Count, _said.Last()), Is.EqualTo((true, 1, "to stop, after 1 more to be played out")));
        Assert.That((Come().Refusal, Come(null, plays.Room).State), Is.EqualTo((RefusalReason.Closing, ClientState.Joined)), "a friend still comes in");
        _loop.Leave(plays);
        plays.Reconnect();
        _loop.Pump();
        Assert.That(plays.State, Is.EqualTo(ClientState.Joined));
        long before = _lobby.Rooms[0].Match!.World.Tick;
        Beats(1);
        Assert.That(_lobby.Rooms[0].Match!.World.Tick, Is.EqualTo(before + 30));
        _lobby.End();
        _loop.Pump();
        Assert.That((_lobby.Rooms.Count, plays.State, plays.Refusal), Is.EqualTo((0, ClientState.Refused, RefusalReason.Closing)));
    }

    [Test]
    public void A_match_whose_making_has_begun_is_played_too()
    {
        using var gate = new ManualResetEventSlim(false);
        Open(o => o.Match = _ =>
        {
            gate.Wait(20_000);
            return new ServerOptions { Bots = null };
        });
        ClientSession one = Come();
        one.Choose(Wire.ArchetypeIndex("claimant.vesper"), true);
        _loop.Pump();
        _lobby.Tick();
        _lobby.Retire();
        gate.Set();
        Assert.That(_lobby.Rooms, Has.Count.EqualTo(1));
        Begin(one);
    }

    // ---------------- Over UDP ----------------

    private sealed class Ear : IServerEvents
    {
        public readonly List<int> In = new List<int>(), Heard = new List<int>();
        public void OnConnected(int peer) => In.Add(peer);
        public void OnDisconnected(int peer) => In.Remove(peer);
        public void OnReceived(int peer, byte[] data, int count) => Heard.Add(count);
    }

    /// <summary>Somebody with the game's key and no game.</summary>
    private sealed class Stranger : IDisposable
    {
        private readonly NetManager _manager;
        public NetPeer? Peer;
        public RefusalReason Refusal;
        public bool Left;

        public Stranger(int port)
        {
            var listener = new EventBasedNetListener();
            _manager = new NetManager(listener) { EnableStatistics = true };
            listener.PeerConnectedEvent += p => Peer = p;
            listener.PeerDisconnectedEvent += (_, info) =>
            {
                Left = true;
                byte[] said = info.AdditionalData.GetRemainingBytes();
                var refusal = new Refusal();
                if (said.Length > 0 && refusal.TryRead(new BitReader(said, said.Length))) Refusal = refusal.Reason;
            };
            _manager.Start();
            _manager.Connect("127.0.0.1", port, LiteNetTransport.Key);
        }

        public void Poll() => _manager.PollEvents();
        public void Send(int bytes, DeliveryMethod method) => Peer!.Send(new byte[bytes], method);
        public void Go() => Peer!.Disconnect();
        public void Dispose() => _manager.Stop();
    }

    private static bool Until(Func<bool> done, LiteNetTransport server, params Stranger[] strangers)
    {
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < 5000)
        {
            server.Poll();
            server.Flush();
            foreach (Stranger s in strangers) s.Poll();
            if (done()) return true;
            Thread.Sleep(1);
        }
        return false;
    }

    [Test]
    public void Connections_from_one_address_past_the_limit_are_turned_away_with_the_reason_until_one_leaves()
    {
        var crowd = new Crowd(2, _ => "home");
        using var transport = new LiteNetTransport(10, crowd);
        var ear = new Ear();
        transport.Start(ear, 0);
        using Stranger a = new Stranger(transport.Port), b = new Stranger(transport.Port);
        Assert.That(Until(() => ear.In.Count == 2, transport, a, b), Is.True);
        Assert.That((transport.AddressOf(ear.In[0]), transport.AddressOf(77)), Is.EqualTo(("home", (string?)null)));
        using var c = new Stranger(transport.Port);
        Assert.That(Until(() => c.Left, transport, a, b, c), Is.True);
        Assert.That((c.Refusal, crowd.TurnedAway, ear.In.Count), Is.EqualTo((RefusalReason.TooMany, 1, 2)));
        a.Go();
        Assert.That(Until(() => ear.In.Count == 1, transport, a, b), Is.True);
        using var d = new Stranger(transport.Port);
        Assert.That(Until(() => ear.In.Count == 2, transport, b, d), Is.True);
        Assert.That(new LiteNetTransport(1).AddressOf(0), Is.Null);
    }

    [Test]
    public void Whoever_floods_is_dropped_and_the_others_stay()
    {
        long now = 0;
        var crowd = new Crowd(0, seconds: () => now);
        using var transport = new LiteNetTransport(10, crowd);
        var ear = new Ear();
        transport.Start(ear, 0);
        using Stranger loud = new Stranger(transport.Port), calm = new Stranger(transport.Port);
        Assert.That(Until(() => ear.In.Count == 2, transport, loud, calm), Is.True);
        for (int i = 0; i < 1300; i++)
        {
            loud.Send(900, DeliveryMethod.Unreliable); // two do not fit one datagram
            if (i % 20 == 0) Until(() => ear.Heard.Count >= i - 20, transport, loud, calm);
        }
        calm.Send(900, DeliveryMethod.Unreliable);
        Assert.That(Until(() => ear.Heard.Count >= 1290, transport, loud, calm), Is.True, $"{ear.Heard.Count}");
        Assert.That(ear.In, Has.Count.EqualTo(2));
        now = 1;
        Assert.That(Until(() => loud.Left, transport, loud, calm), Is.True);
        Assert.That((ear.In.Count, calm.Left, crowd.TurnedAway), Is.EqualTo((1, false, 1)));
    }

    [Test]
    public void No_message_comes_in_in_pieces_but_one_goes_out_so()
    {
        using var transport = new LiteNetTransport(10);
        var ear = new Ear();
        transport.Start(ear, 0);
        using var big = new Stranger(transport.Port);
        using var client = new Stranger(transport.Port);
        Assert.That(Until(() => ear.In.Count == 2, transport, big, client), Is.True);
        big.Send(20_000, DeliveryMethod.ReliableUnordered);
        client.Send(300, DeliveryMethod.ReliableOrdered);
        client.Send(301, DeliveryMethod.ReliableOrdered); // these go in one datagram
        client.Send(302, DeliveryMethod.Sequenced);
        Assert.That(Until(() => ear.Heard.Count >= 3, transport, big, client), Is.True);
        Until(() => false, transport, big, client);
        Assert.That(ear.Heard, Is.EquivalentTo(new[] { 300, 301, 302 }));
        int got = 0;
        foreach (int peer in ear.In) transport.Send(peer, new byte[20_000], 20_000, reliable: true);
        Assert.That(Until(() => (got = (int)client.Peer!.Statistics.BytesReceived) > 20_000, transport, big, client), Is.True, $"{got}");
    }

    [Test]
    public void A_datagram_is_whole_if_nothing_in_it_is_a_piece()
    {
        static bool Whole(params byte[] datagram) => WholeOnly.IsWhole(datagram);
        const byte channeled = 1, merged = 13, piece = 0x80;
        Assert.That((Whole(channeled, 9, 9), Whole(channeled | piece, 9, 9), Whole()), Is.EqualTo((true, false, false)));
        Assert.That(Whole(merged, 2, 0, channeled, piece, 3, 0, channeled, 7, 7), Is.True, "what a packet holds is its own matter");
        Assert.That(Whole(merged, 2, 0, channeled, 7, 3, 0, channeled | piece, 7, 7), Is.False);
        Assert.That(Whole(merged | 0x60, 2, 0, channeled | piece, 7), Is.False, "of a later connection's number");
        Assert.That(Whole(merged, 4, 0, merged, 1, 0, channeled | piece), Is.False);
        Assert.That((Whole(merged), Whole(merged, 1), Whole(merged, 1, 0), Whole(merged, 0xFF, 0xFF, channeled)), Is.EqualTo((true, true, true, true)), "cut short");
    }

    [Test]
    public void A_host_that_retires_ends_when_its_last_room_is_gone_and_tells_who_is_in()
    {
        using var transport = new LiteNetTransport(10);
        var lobby = new Lobby(Content, transport, new LobbyOptions { TeamSize = 1 });
        transport.Start(lobby, 0);
        var host = new LobbyHost(lobby, transport);
        using var cancel = new CancellationTokenSource();
        Task run = Task.Run(() => host.Run(cancel.Token));
        using var client = new Stranger(transport.Port);
        Wait(() => client.Peer != null, client);
        var bytes = new byte[Hello.MaxBytes];
        var w = new BitWriter(bytes);
        new Hello { Fingerprint = Wire.Fingerprint }.Write(w);
        client.Peer!.Send(bytes, 0, w.ByteCount, DeliveryMethod.ReliableOrdered);
        Wait(() => lobby.Rooms.Count == 1, client);
        Assert.That((host.IsRetiring, run.IsCompleted), Is.EqualTo((false, false)));
        host.Retire();
        Wait(() => client.Left, client);
        Assert.That((client.Refusal, run.Wait(5000), host.IsRetiring, cancel.IsCancellationRequested), Is.EqualTo((RefusalReason.Closing, true, true, false)));

        static void Wait(Func<bool> done, Stranger client)
        {
            var clock = Stopwatch.StartNew();
            while (!done() && clock.ElapsedMilliseconds < 5000)
            {
                client.Poll();
                Thread.Sleep(2);
            }
            Assert.That(done(), Is.True);
        }
    }

    [Test]
    public void A_probe_tells_a_server_that_lives_from_one_that_hangs_and_from_none()
    {
        using var transport = new LiteNetTransport(1);
        var ear = new Ear();
        transport.Start(ear, 0);
        Assert.That(Probe.Answers("127.0.0.1", transport.Port, 0.3), Is.False, "it does not poll");
        using var cancel = new CancellationTokenSource();
        Task run = Task.Run(() =>
        {
            while (!cancel.IsCancellationRequested)
            {
                transport.Poll();
                Thread.Sleep(1);
            }
        });
        Assert.That(Probe.Answers("127.0.0.1", transport.Port), Is.True);
        cancel.Cancel();
        run.Wait();
        Assert.That((ear.In.Count, transport.Connections), Is.EqualTo((0, 0)), "and takes no seat");
        int port = transport.Port;
        transport.Dispose();
        Assert.That(Probe.Answers("127.0.0.1", port), Is.False, "when it has given up asking");
    }

    [Test]
    public void The_command_line_sets_the_limit_and_asks_a_server()
    {
        Assert.That((Program.Parse(new[] { "--lobby", "2" }).PerAddress, Program.Parse(new[] { "--lobby", "2", "--per-address", "0" }).PerAddress), Is.EqualTo((12, 0)));
        Assert.That((Program.Parse(Array.Empty<string>()).Probe, Program.Parse(new[] { "--probe", "7770" }).Probe), Is.EqualTo((0, 7770)));
        foreach (string bad in new[] { "0", "70000", "x" }) Assert.Throws<ArgumentException>(() => Program.Parse(new[] { "--probe", bad }));
        Assert.Throws<ArgumentException>(() => Program.Parse(new[] { "--per-address", "-1" }));
        Assert.That(Program.Main(new[] { "--probe", "9" }), Is.EqualTo(1), "nobody is there");
        var defaults = new LobbyOptions();
        Assert.That((defaults.RoomsPerAddress, defaults.WrongCodes, defaults.GatherSeconds, defaults.PlaySeconds), Is.EqualTo((4, 10, 1800.0, 10800.0)));
    }
}
