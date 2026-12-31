using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Client;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>Private matches (M9): opened by one, joined by a code, bots in the seats left, many on one server.</summary>
public class LobbyTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);

    private static int Of(string name) => Wire.ArchetypeIndex("claimant." + name);

    /// <summary>A lobby with its clients in memory.</summary>
    private sealed class Inn
    {
        public readonly Loopback Loop = new Loopback();
        public readonly Lobby Lobby;
        private readonly List<ClientSession> _all = new List<ClientSession>();
        public readonly List<string> Said = new List<string>();
        public readonly List<BotTier> Asked = new List<BotTier>();
        public readonly List<(Room Room, Exception Error)> Failed = new List<(Room, Exception)>();

        public Inn(int size = 1, int rooms = 3, Func<BotTier, ServerOptions>? match = null)
        {
            Loop.First = Lobby = new Lobby(Content, Loop, new LobbyOptions
            {
                Failed = (room, error) => Failed.Add((room, error)),
                TeamSize = size, MaxRooms = rooms, Log = Said.Add, EmptySeconds = 2, LingerSeconds = 1, SilentSeconds = 1,
                Match = tier =>
                {
                    lock (Asked) Asked.Add(tier);
                    return match?.Invoke(tier) ?? new ServerOptions { Bots = null, RecordReplay = false };
                },
            });
        }

        public ClientSession Come(uint room = 0, TeamId team = TeamId.Team1, int pick = 0, ulong token = 0, BotTier bots = BotTier.Medium, bool practice = false)
        {
            ClientSession s = Loop.Join(team, pick, Wire, token);
            (s.Room, s.Bots, s.Practice) = (room, bots, practice);
            _all.Add(s);
            Loop.Pump();
            return s;
        }

        public void Beats(int beats)
        {
            for (int i = 0; i < beats; i++)
            {
                Lobby.Tick();
                Loop.Pump();
                foreach (ClientSession s in _all) s.SendInput();
            }
        }

        /// <summary>They choose, and the match is made beside the ticks.</summary>
        public MatchServer? Begin(uint room, params (ClientSession Who, string Name)[] players)
        {
            foreach (var (who, name) in players) who.Choose(Of(name), true);
            Loop.Pump();
            return Made(room);
        }

        public MatchServer? Made(uint room)
        {
            var clock = Stopwatch.StartNew();
            while (Lobby.Find(room) is Room r && r.Match == null && clock.Elapsed.TotalSeconds < 20)
            {
                Beats(1);
                Thread.Sleep(1);
            }
            Loop.Pump();
            return Lobby.Find(room)?.Match;
        }
    }

    private static string Played(MatchServer match, ClientSession by) =>
        match.Session.Team1.Concat(match.Session.Team2).Single(u => u.Id == by.Claimant).Archetype;

    [Test]
    public void One_opens_a_friend_comes_by_the_code_and_they_play_beside_bots()
    {
        var inn = new Inn(size: 5);
        ClientSession one = inn.Come(bots: BotTier.Hard);
        Assert.That((one.State, one.Room != 0, inn.Lobby.Rooms.Count), Is.EqualTo((ClientState.Choosing, true, 1)));
        Assert.That(RoomCode.TryParse(RoomCode.ToText(one.Room), out uint typed), Is.True);
        ClientSession two = inn.Come(typed);
        Assert.That((two.State, two.Team, two.Pick, two.Room), Is.EqualTo((ClientState.Choosing, TeamId.Team1, 1, one.Room)), "the seat asked for is taken, so the next");
        Assert.That((one.Choosing[TeamId.Team1, 1].Held, one.Team, one.Pick), Is.EqualTo((true, TeamId.Team1, 0)));

        MatchServer match = inn.Begin(one.Room, (one, "vesper"), (two, "rook"))!;
        Assert.That((match.Players, one.State, two.State, one.Token != 0, two.Token != one.Token), Is.EqualTo((2, ClientState.Joined, ClientState.Joined, true, true)));
        Assert.That((Played(match, one), Played(match, two)), Is.EqualTo(("claimant.vesper", "claimant.rook")));
        Assert.That(inn.Asked, Is.EqualTo(new[] { BotTier.Hard }));
        inn.Beats(4);
        Assert.That((one.LatestTick, two.LatestTick), Is.EqualTo(((uint)match.World.Tick, (uint)match.World.Tick)));
        Assert.That(inn.Said, Is.EqualTo(new[] { $"room {RoomCode.ToText(typed)}: opened, Hard bots", $"room {RoomCode.ToText(typed)}: begun with 2 in" }));
    }

    [Test]
    public void The_bots_of_a_room_are_those_its_opener_asked_for()
    {
        ServerOptions options = new LobbyOptions().Match(BotTier.Easy);
        Assert.That((options.Bots != null, options.RecordReplay, options.SendRecording), Is.EqualTo((true, true, true)));
        var match = new MatchServer(Content, MatchConfig.Standard(1, 1), new Loopback(), options);
        Assert.That(match.Driver, Is.Not.Null);
    }

    [Test]
    public void One_is_opened_for_practice_and_has_dummies_and_no_bots_and_is_never_recorded()
    {
        var inn = new Inn(size: 5, match: tier => new LobbyOptions().Match(tier));
        ClientSession me = inn.Come(practice: true), other = inn.Come();
        Assert.That((me.Choosing.TeamSize, other.Choosing.TeamSize), Is.EqualTo((PracticeGround.TeamSize, 5)), "the next is a match as ever");
        Assert.That((me.Choosing.Bots, other.Choosing.Bots, inn.Come(bots: BotTier.Hard).Choosing.Bots), Is.EqualTo(((BotTier?)null, (BotTier?)BotTier.Medium, (BotTier?)BotTier.Hard)));
        MatchServer match = inn.Begin(me.Room, (me, "nell"))!;
        Assert.That((match.World.Practice != null, match.Driver, match.Recording, match.TeamSize), Is.EqualTo((true, (BotDriver?)null, (Replay?)null, 3)));
        Assert.That((Played(match, me), inn.Said[0]), Is.EqualTo(("claimant.nell", $"room {RoomCode.ToText(me.Room)}: opened for practice")));
        MatchServer ordinary = inn.Begin(other.Room, (other, "nell"))!;
        Assert.That((ordinary.World.Practice, ordinary.Driver != null, ordinary.Recording != null), Is.EqualTo(((PracticeGround?)null, true, true)));
    }

    [Test]
    public void Rooms_know_nothing_of_each_other()
    {
        var inn = new Inn();
        ClientSession a = inn.Come(), b = inn.Come();
        Assert.That((a.Room != b.Room, inn.Lobby.Rooms.Count), Is.EqualTo((true, 2)));
        MatchServer match = inn.Begin(a.Room, (a, "vesper"))!;
        inn.Beats(3);
        Assert.That((b.State, b.Choosing[TeamId.Team1, 0].Claimant), Is.EqualTo((ClientState.Choosing, 0)));
        b.Choose(Of("vesper"), false); // the same one, in another match
        inn.Loop.Pump();
        Assert.That(b.Choosing[TeamId.Team1, 0].Claimant, Is.EqualTo(Of("vesper")));
        Assert.That((match.World.Tick, match.Refused), Is.EqualTo((3L, 0)));
    }

    [Test]
    public void Whoever_comes_gets_a_free_seat_on_the_side_asked_for_then_on_the_other_then_none()
    {
        var inn = new Inn(size: 3);
        ClientSession first = inn.Come(team: TeamId.Team2, pick: 1);
        var seats = new List<(TeamId, int)> { (first.Team, first.Pick) };
        for (int i = 0; i < 5; i++)
        {
            ClientSession s = inn.Come(first.Room, TeamId.Team2, 1);
            seats.Add((s.Team, s.Pick));
        }
        Assert.That(seats, Is.EqualTo(new[] { (TeamId.Team2, 1), (TeamId.Team2, 2), (TeamId.Team2, 0), (TeamId.Team1, 1), (TeamId.Team1, 2), (TeamId.Team1, 0) }));
        ClientSession late = inn.Come(first.Room);
        Assert.That((late.State, late.Refusal, inn.Lobby.Rooms[0].Players), Is.EqualTo((ClientState.Refused, RefusalReason.RoomFull, 6)));
    }

    [Test]
    public void A_wrong_code_is_told_so_and_opens_nothing()
    {
        var inn = new Inn();
        ClientSession lost = inn.Come(room: 77);
        Assert.That((lost.State, lost.Refusal, inn.Lobby.Rooms.Count, inn.Lobby.Refused), Is.EqualTo((ClientState.Refused, RefusalReason.NoSuchRoom, 0, 1)));
    }

    [Test]
    public void No_more_rooms_than_there_may_be()
    {
        var inn = new Inn(rooms: 2);
        ClientSession a = inn.Come();
        inn.Come();
        Assert.That(inn.Come().Refusal, Is.EqualTo(RefusalReason.ServerFull));
        Assert.That(inn.Come(a.Room).State, Is.EqualTo(ClientState.Choosing), "but a friend still comes in");
        Assert.Throws<ArgumentOutOfRangeException>(() => new Inn(rooms: 0));
    }

    [Test]
    public void A_friend_may_come_when_it_has_begun_and_takes_over_a_bot()
    {
        var inn = new Inn(size: 3);
        ClientSession one = inn.Come();
        MatchServer match = inn.Begin(one.Room, (one, "vesper"))!;
        ClientSession late = inn.Come(one.Room);
        Assert.That((late.State, late.Team, late.Pick, match.Players), Is.EqualTo((ClientState.Joined, TeamId.Team1, 1, 2)));
        Assert.That(late.Claimant, Is.EqualTo(match.Session.Team1[1].Id));
        inn.Beats(4);
        Assert.That(late.LatestTick, Is.EqualTo((uint)match.World.Tick));
        for (int i = 0; i < 4; i++) Assert.That(inn.Come(one.Room).State, Is.EqualTo(ClientState.Joined));
        Assert.That(inn.Come(one.Room).Refusal, Is.EqualTo(RefusalReason.RoomFull));
    }

    [Test]
    public void Whoever_drops_out_of_a_match_comes_back_to_their_own_seat_and_nobody_else_gets_it()
    {
        var inn = new Inn();
        ClientSession one = inn.Come();
        MatchServer match = inn.Begin(one.Room, (one, "vesper"))!;
        inn.Loop.Leave(one);
        ClientSession other = inn.Come(one.Room);
        Assert.That((other.Team, other.State), Is.EqualTo((TeamId.Team2, ClientState.Joined)));
        Assert.That(one.Reconnect(), Is.True);
        inn.Loop.Pump();
        Assert.That((one.State, one.Team, Played(match, one), match.Players), Is.EqualTo((ClientState.Joined, TeamId.Team1, "claimant.vesper", 2)));
        // Started again, with what it had written down.
        ClientSession again = inn.Come(one.Room, token: one.Token);
        Assert.That((again.State, one.Refusal), Is.EqualTo((ClientState.Joined, RefusalReason.Replaced)));
    }

    /// <summary>A game started again knows its token and the room, but not which seat it was given or moved to.</summary>
    [Test]
    public void A_game_started_again_gets_its_own_seat_by_the_token_wherever_that_is()
    {
        var inn = new Inn(size: 3);
        ClientSession one = inn.Come();
        ClientSession friend = inn.Come(one.Room);
        one.Move(TeamId.Team2, 2);
        inn.Loop.Pump();
        MatchServer match = inn.Begin(one.Room, (one, "vesper"), (friend, "rook"))!;
        inn.Loop.Leave(one);
        ClientSession again = inn.Come(one.Room, token: one.Token);
        Assert.That((again.State, again.Team, again.Pick, again.Token, Played(match, again)),
            Is.EqualTo((ClientState.Joined, TeamId.Team2, 2, one.Token, "claimant.vesper")));
        Assert.That((match.Players, match.Refused), Is.EqualTo((2, 0)));
        // A token of nothing here is no way into anybody's seat: it is forgotten, and a free seat taken as by anyone new.
        ClientSession other = inn.Come(one.Room, TeamId.Team2, 2, token: one.Token ^ 1);
        Assert.That((other.State, other.Token), Is.EqualTo((ClientState.Disconnected, 0ul)));
        other.Retry();
        inn.Loop.Pump();
        Assert.That((other.State, other.Team, other.Pick), Is.EqualTo((ClientState.Joined, TeamId.Team2, 0)));
    }

    [Test]
    public void Whoever_drops_while_choosing_comes_back_to_the_same_room()
    {
        var inn = new Inn(size: 3);
        ClientSession one = inn.Come();
        uint room = one.Room;
        inn.Loop.Leave(one);
        Assert.That(one.Retry(), Is.True);
        inn.Loop.Pump();
        Assert.That((one.State, one.Room, inn.Lobby.Rooms.Count), Is.EqualTo((ClientState.Choosing, room, 1)));
        // And when the others have begun meanwhile, into the match.
        ClientSession two = inn.Come(room);
        inn.Loop.Leave(one);
        inn.Begin(room, (two, "rook"));
        one.Retry();
        inn.Loop.Pump();
        Assert.That((one.State, one.Pick, two.Pick), Is.EqualTo((ClientState.Joined, 0, 1)));
    }

    [Test]
    public void A_token_without_a_room_is_forgotten_and_opens_nothing_until_it_is()
    {
        var inn = new Inn();
        ClientSession old = inn.Come(token: 99);
        Assert.That((old.State, old.Token, inn.Lobby.Rooms.Count), Is.EqualTo((ClientState.Disconnected, 0ul, 0)));
        old.Retry();
        inn.Loop.Pump();
        Assert.That((old.State, inn.Lobby.Rooms.Count), Is.EqualTo((ClientState.Choosing, 1)));
    }

    [Test]
    public void A_room_everybody_has_left_is_kept_a_while_and_then_closed()
    {
        var inn = new Inn();
        ClientSession one = inn.Come();
        inn.Loop.Leave(one);
        inn.Beats(55); // of 60
        one.Retry();
        inn.Loop.Pump();
        Assert.That(one.State, Is.EqualTo(ClientState.Choosing));
        inn.Beats(100);
        Assert.That(inn.Lobby.Rooms, Has.Count.EqualTo(1), "somebody is in");
        MatchServer match = inn.Begin(one.Room, (one, "vesper"))!;
        inn.Beats(100);
        Assert.That(inn.Lobby.Rooms, Has.Count.EqualTo(1));
        inn.Loop.Leave(one);
        inn.Beats(55);
        Assert.That((inn.Lobby.Rooms.Count, match.World.Tick), Is.GreaterThanOrEqualTo((1, 150L)));
        inn.Beats(6);
        Assert.That((inn.Lobby.Rooms.Count, inn.Said.Last()), Is.EqualTo((0, $"room {RoomCode.ToText(one.Room)}: closed")));
        one.Reconnect();
        inn.Loop.Pump();
        Assert.That(one.Refusal, Is.EqualTo(RefusalReason.NoSuchRoom));
    }

    /// <summary>Team 2's Throne comes down: a lane's Bulwarks first, outermost in, and its guards.</summary>
    private static void Fell(MatchServer match, Action beat)
    {
        for (int tier = 1; tier <= 5; tier++)
        {
            foreach (Unit u in match.World.Units)
                if (u.Team == TeamId.Team2 && (tier == 5 ? u.Brain.Kind == BrainKind.Throne : tier == 4 && u.Brain.Kind == BrainKind.Knight || u.Brain.Kind == BrainKind.Bulwark && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier))
                    match.World.Combat.Deal(null, u, DamageType.True, 1e7f);
            beat();
        }
    }

    [Test]
    public void When_a_match_is_over_all_who_are_in_it_get_its_recording_and_nobody_before()
    {
        var inn = new Inn(size: 3, match: _ => new ServerOptions { Bots = null });
        ClientSession one = inn.Come(), two = inn.Come(one.Room, TeamId.Team2), gone = inn.Come(one.Room);
        MatchServer match = inn.Begin(one.Room, (one, "vesper"), (two, "rook"), (gone, "kesh"))!;
        inn.Beats(3);
        inn.Loop.Leave(gone);
        Fell(match, () =>
        {
            Assert.That((one.Recording, two.Recording), Is.EqualTo(((byte[]?)null, (byte[]?)null)), "it tells where everybody is");
            Assert.That((one.Report, two.Report), Is.EqualTo(((MatchReport?)null, (MatchReport?)null)), "and this what they carry");
            inn.Beats(1);
        });
        Assert.That((one.IsOver, gone.Recording, gone.Report), Is.EqualTo((true, (byte[]?)null, (MatchReport?)null)));
        Assert.That((one.Report!.Result, two.Report!.Result, two.Report.Tick), Is.EqualTo((MatchResult.Team1Won, MatchResult.Team1Won, (uint)match.World.Tick)));
        Assert.That(two.Recording, Is.EqualTo(one.Recording).And.Not.Null);
        Replay replay = Replay.Read(new System.IO.MemoryStream(one.Recording!));
        Assert.That((replay.EndTick, replay.Result, replay.Team1[0], replay.ContentFingerprint), Is.EqualTo((match.World.Tick, MatchResult.Team1Won, "claimant.vesper", Content.Fingerprint)));
        byte[] first = one.Recording!;
        inn.Beats(5);
        Assert.That(one.Recording, Is.SameAs(first));
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void A_match_that_is_not_recorded_or_not_to_be_sent_ends_without_one(bool record, bool send)
    {
        var inn = new Inn(match: _ => new ServerOptions { Bots = null, RecordReplay = record, SendRecording = send });
        ClientSession one = inn.Come();
        Fell(inn.Begin(one.Room, (one, "vesper"))!, () => inn.Beats(1));
        inn.Beats(3);
        Assert.That((one.IsOver, one.Recording), Is.EqualTo((true, (byte[]?)null)));
    }

    [Test]
    public void A_match_that_is_over_is_closed_when_all_have_heard_of_it()
    {
        var inn = new Inn();
        ClientSession one = inn.Come(), two = inn.Come(one.Room);
        MatchServer match = inn.Begin(one.Room, (one, "vesper"), (two, "rook"))!;
        Fell(match, () => inn.Beats(1));
        Assert.That((match.World.Result, one.IsOver), Is.EqualTo((MatchResult.Team1Won, true)));
        inn.Beats(25); // of 30
        Assert.That((inn.Lobby.Rooms.Count, one.State), Is.EqualTo((1, ClientState.Joined)));
        Assert.That(inn.Said.Last(), Is.EqualTo($"room {RoomCode.ToText(one.Room)}: Team1Won at tick {match.World.Tick}"));
        Assert.That(inn.Come(one.Room).Refusal, Is.EqualTo(RefusalReason.MatchOver), "and not that it is full");
        inn.Beats(7);
        Assert.That((inn.Lobby.Rooms.Count, one.State), Is.EqualTo((0, ClientState.Disconnected)));
    }

    [Test]
    public void While_a_match_is_made_the_others_play_on()
    {
        using var gate = new ManualResetEventSlim(true);
        var inn = new Inn(match: _ =>
        {
            gate.Wait(20_000);
            return new ServerOptions { Bots = null };
        });
        ClientSession one = inn.Come(), two = inn.Come();
        MatchServer match = inn.Begin(one.Room, (one, "vesper"))!;
        gate.Reset();
        two.Choose(Of("rook"), true);
        inn.Loop.Pump();
        long before = match.World.Tick;
        inn.Beats(20);
        Assert.That((match.World.Tick - before, inn.Lobby.Find(two.Room)!.Match), Is.EqualTo((20L, (MatchServer?)null)));
        gate.Set();
        Assert.That(inn.Made(two.Room), Is.Not.Null);
        Assert.That(two.State, Is.EqualTo(ClientState.Joined));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void A_match_that_fails_is_closed_and_the_others_go_on(bool whenMade)
    {
        int made = 0;
        var inn = new Inn(match: _ => Interlocked.Increment(ref made) > 1 ? new ServerOptions { Bots = null }
            : new ServerOptions { Bots = (u, s, p) => whenMade ? throw new InvalidOperationException("made badly") : new Bad(u.Id) });
        ClientSession bad = inn.Come(), good = inn.Come();
        inn.Begin(bad.Room, (bad, "vesper"));
        MatchServer match = inn.Begin(good.Room, (good, "vesper"))!;
        inn.Beats(5);
        Assert.That((inn.Lobby.Rooms.Count, bad.State, good.State, match.World.Tick >= 5), Is.EqualTo((1, ClientState.Disconnected, ClientState.Joined, true)));
        Assert.That(inn.Said.Count(l => l.Contains("failed: System.InvalidOperationException")), Is.EqualTo(1));
        Assert.That((inn.Failed.Count, inn.Failed[0].Room.Match == null, inn.Failed[0].Error.Message), Is.EqualTo((1, whenMade, whenMade ? "made badly" : "thought badly")));
    }

    private sealed class Bad : IBot
    {
        public UnitId Unit { get; }
        public int ReactionTicks => 0;
        public Bad(UnitId unit) => Unit = unit;
        public void Think(BotContext context) => throw new InvalidOperationException("thought badly");
    }

    [Test]
    public void Whoever_says_nothing_is_dropped_and_nonsense_is_counted()
    {
        var ear = new Ear();
        var lobby = new Lobby(Content, ear, new LobbyOptions { SilentSeconds = 1 });
        lobby.OnConnected(1);
        lobby.OnConnected(1); // told twice
        lobby.OnConnected(2);
        lobby.OnReceived(2, new byte[] { 200, 1 }, 2);
        Assert.That(ear.Dropped, Is.EqualTo(new[] { (2, RefusalReason.Malformed) }));
        lobby.OnReceived(3, new byte[2], 2);
        lobby.OnReceived(1, new byte[2], 5);
        Assert.That((lobby.Refused, lobby.Rooms.Count), Is.EqualTo((3, 0)));
        for (int i = 0; i < 28; i++) lobby.Tick();
        Assert.That(ear.Dropped, Has.Count.EqualTo(1));
        for (int i = 0; i < 4; i++) lobby.Tick();
        Assert.That(ear.Dropped, Is.EqualTo(new[] { (2, RefusalReason.Malformed), (1, RefusalReason.None) }));
        lobby.OnDisconnected(1);
    }

    [Test]
    public void Another_version_is_told_so_before_a_room_is_opened()
    {
        var ear = new Ear();
        var lobby = new Lobby(Content, ear);
        lobby.OnConnected(1);
        var bytes = new byte[Hello.MaxBytes];
        var w = new BitWriter(bytes);
        new Hello { Version = Protocol.Version + 1, Fingerprint = Wire.Fingerprint }.Write(w);
        lobby.OnReceived(1, bytes, w.ByteCount);
        Assert.That((ear.Dropped.Single(), lobby.Rooms.Count), Is.EqualTo(((1, RefusalReason.Version), 0)));
    }

    /// <summary>The whole way over UDP: two matches at once, one of them with a friend who drops out and comes back.</summary>
    [Test]
    public void Over_the_network_two_rooms_play_at_once()
    {
        using var street = new Street(1);
        ClientSession one = street.Come(0, TeamId.Team1), two = street.Come(one.Room, TeamId.Team1), alone = street.Come(0, TeamId.Team1);
        Assert.That((two.Team, two.Room, alone.Room != one.Room), Is.EqualTo((TeamId.Team2, one.Room, true)));
        one.Choose(Of("vesper"), true);
        two.Choose(Of("rook"), true);
        alone.Choose(Of("vesper"), true);
        street.Until(() => street.All.TrueForAll(s => s.LatestTick > 10));
        UnitId claimant = two.Claimant;
        street.Ends[1].Reconnect(abrupt: true);
        uint seen = two.LatestTick;
        street.Until(() => two.State == ClientState.Joined && two.LatestTick > seen + 5);
        Assert.That((two.Claimant, two.Stats.Reconnects), Is.EqualTo((claimant, 1)));
        Assert.That((street.Lobby.Rooms.Count, street.Host.Times.Count > 10), Is.EqualTo((2, true)));
    }

    /// <summary>
    /// The whole way of a private match with 60 to 110 ms each way and a tenth of the messages lost: opened, joined by the code, a seat
    /// changed, chosen, played, dropped out of and come back to, and entered late.
    /// </summary>
    [Test]
    public void Over_a_bad_link_a_private_match_goes_its_whole_way()
    {
        using var street = new Street(3, 60, 110, 10);
        ClientSession one = street.Come(0, TeamId.Team1), two = street.Come(one.Room, TeamId.Team1);
        Assert.That((two.Room, two.Team, two.Pick), Is.EqualTo((one.Room, TeamId.Team1, 1)));
        Assert.That(two.Move(TeamId.Team2, 2), Is.True);
        street.Until(() => (two.Team, two.Pick) == (TeamId.Team2, 2));
        one.Choose(Of("vesper"), true);
        two.Choose(Of("rook"), true);
        street.Until(() => one.LatestTick > 60 && two.LatestTick > 60);
        MatchServer match = street.Lobby.Find(one.Room)!.Match!;
        Assert.That((Played(match, one), Played(match, two), two.Team, two.Pick), Is.EqualTo(("claimant.vesper", "claimant.rook", TeamId.Team2, 2)));

        UnitId claimant = two.Claimant;
        street.Ends[1].Reconnect(abrupt: true);
        uint seen = two.LatestTick;
        street.Until(() => two.State == ClientState.Joined && two.LatestTick > seen + 30);
        ClientSession late = street.Come(one.Room, TeamId.Team2);
        // The game started again: a new session with the token alone, while the old one lingers.
        ClientSession again = street.Come(one.Room, TeamId.Team1, one.Token);
        street.Until(() => again.LatestTick > 0 && late.LatestTick > 0 && one.State == ClientState.Refused);
        Assert.That((two.Claimant, again.Claimant, again.Token, one.Refusal), Is.EqualTo((claimant, one.Claimant, one.Token, RefusalReason.Replaced)));
        Assert.That((late.Team, late.Claimant == claimant, match.Players, street.Lobby.Rooms.Count), Is.EqualTo((TeamId.Team2, false, 3, 1)));
        Assert.That(street.Lost, Is.GreaterThan(20), "it was a bad one");
    }

    /// <summary>A lobby on a real socket with its own thread, as the program runs it, and clients that come to it, over a bad link if told so.</summary>
    private sealed class Street : IDisposable
    {
        private readonly LiteNetTransport _transport = new LiteNetTransport(12);
        private readonly CancellationTokenSource _enough = new CancellationTokenSource(TimeSpan.FromSeconds(40));
        private readonly LinkProxy? _link;
        private readonly Thread _serving;
        public readonly Lobby Lobby;
        public readonly LobbyHost Host;
        public readonly List<LiteNetClientTransport> Ends = new List<LiteNetClientTransport>();
        public readonly List<ClientSession> All = new List<ClientSession>();

        public Street(int size, int minMs = 0, int maxMs = 0, int loss = 0)
        {
            Lobby = new Lobby(Content, _transport, new LobbyOptions { TeamSize = size, Match = _ => new ServerOptions { Bots = null, RecordReplay = false } });
            _transport.Start(Lobby, 0);
            if (maxMs > 0) _link = new LinkProxy(new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, _transport.Port), 0, minMs, maxMs, loss);
            Host = new LobbyHost(Lobby, _transport);
            _serving = new Thread(() => Host.Run(_enough.Token));
            _serving.Start();
        }

        public long Lost => _link == null ? 0 : _link.Stats.ToServerDropped + _link.Stats.ToClientsDropped;

        public ClientSession Come(uint room, TeamId team, ulong token = 0)
        {
            var end = new LiteNetClientTransport();
            var session = new ClientSession(Wire, end, team, 0, token) { Room = room };
            end.Connect(session, "127.0.0.1", _link?.Port ?? _transport.Port);
            Ends.Add(end);
            All.Add(session);
            Until(() => session.State == ClientState.Choosing || session.State == ClientState.Joined);
            return session;
        }

        public void Until(Func<bool> done)
        {
            while (!done())
            {
                Assert.That(_enough.IsCancellationRequested, Is.False, "too long");
                foreach (LiteNetClientTransport end in Ends) end.Poll();
                foreach (ClientSession s in All) s.SendInput();
                Thread.Sleep(1);
            }
        }

        public void Dispose()
        {
            _enough.Cancel();
            _serving.Join();
            foreach (LiteNetClientTransport end in Ends) end.Dispose();
            _link?.Dispose();
            _transport.Dispose();
            _enough.Dispose();
        }
    }

    [Test]
    public void The_program_keeps_a_lobby_or_plays_one_match_and_not_both()
    {
        Assert.That((Program.Parse(new[] { "--lobby", "12" }).Lobby, Program.Parse(Array.Empty<string>()).Lobby), Is.EqualTo((12, 0)));
        foreach (string[] other in new[] { new[] { "--choose", "0" }, new[] { "--pick", "nell" }, new[] { "--wait", "1" }, new[] { "--fight" }, new[] { "--practice" }, new[] { "--fast" }, new[] { "--replay", "x" } })
            Assert.Throws<ArgumentException>(() => Program.Parse(new[] { "--lobby", "2" }.Concat(other).ToArray()), other[0]);
        Assert.Throws<ArgumentException>(() => Program.Parse(new[] { "--lobby", "0" }));
        Assert.That(Program.Parse(new[] { "--lobby", "2", "--loss", "1", "--latency", "1-2" }).Loss, Is.EqualTo(1), "over a bad link, though");
    }

    private sealed class Ear : IServerTransport
    {
        public readonly List<(int, RefusalReason)> Dropped = new List<(int, RefusalReason)>();
        public int MaxUnreliableBytes(int peer) => 1200;
        public void Send(int peer, byte[] data, int count, bool reliable) { }

        public void Disconnect(int peer, byte[]? data, int count)
        {
            var refusal = new Refusal();
            Dropped.Add((peer, data != null && refusal.TryRead(new BitReader(data, count)) ? refusal.Reason : RefusalReason.None));
        }
    }
}
