using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>What the client tells its player when there is nothing to play (M7).</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class ClientNoticeTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private readonly Loopback _loop = new Loopback();
    private double _now;

    private ClientLink Join(TeamId team = TeamId.Team1, int pick = 0, int wait = 0, WireContent? wire = null)
    {
        _loop.Server ??= new MatchServer(Content, MatchConfig.Standard(1, 3), _loop, new ServerOptions { Bots = null, WaitForPlayers = wait });
        return new ClientLink(Content, _loop.Join(team, pick, wire));
    }

    private void Run(int ticks, params ClientLink[] links)
    {
        for (int t = 0; t < ticks; t++)
        {
            _loop.Server!.Tick();
            _loop.Pump();
            _now += 1.0 / 30;
            foreach (ClientLink link in links) link.Frame(_now);
        }
    }

    private string Title(ClientLink link) => ClientNotice.Of(link, _now).Title;

    [Test]
    public void It_says_connecting_then_waiting_and_nothing_once_the_match_runs()
    {
        ClientLink one = Join(wait: 2);
        Assert.That((Title(one), ClientNotice.Of(one, _now).Detail, ClientNotice.Of(one, _now).Escape), Is.EqualTo(("Connecting", "", "Escape: leave the game")));
        Assert.That((ClientNotice.Of(one, _now, home: true).Escape, ClientNotice.Of(one, _now, home: true).MayLeave), Is.EqualTo(("Escape: back to the start", true)));
        Run(90, one);
        Assert.That((Title(one), ClientNotice.Of(one, _now).MayLeave), Is.EqualTo(("Waiting for the other players", false)), "the settings are there, with the way out");
        ClientLink two = Join(TeamId.Team2);
        Run(5, one, two);
        Assert.That(ClientNotice.Of(one, _now).IsNone && ClientNotice.Of(two, _now).IsNone, Is.True);
        Assert.That((ClientNotice.Of(one, _now).MayLeave, default(ClientNotice).MayLeave), Is.EqualTo((false, false)));
    }

    [Test]
    public void It_says_when_the_server_falls_silent_and_when_the_connection_is_gone()
    {
        ClientLink one = Join();
        Run(30, one);
        double heard = _now;
        void Silence(double seconds)
        {
            while (_now < heard + seconds)
            {
                _now += 1.0 / 60;
                one.Frame(_now);
            }
        }
        Silence(1.4);
        Assert.That(ClientNotice.Of(one, _now).IsNone, Is.True, "a hitch is no news");
        Silence(1.6);
        Assert.That((Title(one), ClientNotice.Of(one, _now).MayLeave), Is.EqualTo(("The server is silent", false)));
        _loop.Leave(one.Session);
        Assert.That((Title(one), ClientNotice.Of(one, _now).Detail, ClientNotice.Of(one, _now).MayLeave), Is.EqualTo(("Connection lost", "Coming back to your seat", true)));
        Silence(ClientNotice.LongSeconds - 0.1);
        Assert.That(ClientNotice.Of(one, _now).Detail, Is.EqualTo("Coming back to your seat"));
        Silence(ClientNotice.LongSeconds + 0.1);
        Assert.That(ClientNotice.Of(one, _now).Detail, Does.StartWith("Still trying. Check your network"));
        Assert.That(one.Session.Reconnect(), Is.True);
        Assert.That(Title(one), Is.EqualTo("Connection lost"), "until it is back");
        _loop.Pump();
        one.Frame(_now);
        Assert.That(one.Session.State, Is.EqualTo(ClientState.Joined));
        Assert.That(ClientNotice.Of(one, _now).IsNone, Is.True, "back: the silence before counts no more");
        Run(5, one);
        Assert.That(ClientNotice.Of(one, _now).IsNone, Is.True);
    }

    [Test]
    public void A_server_that_never_answered_is_tried_again_and_the_player_told()
    {
        var link = new ClientLink(Content, new ClientSession(new WireContent(Content), new Nowhere(), TeamId.Team1, 0));
        Assert.That(link.Session.Retry(), Is.False, "still trying");
        link.Session.OnDisconnected(null, 0);
        Assert.That(ClientNotice.Of(link, 0).Detail, Does.StartWith("No answer"));
        Assert.That((link.Session.Reconnect(), link.Session.Retry(), link.Session.State), Is.EqualTo((false, true, ClientState.Connecting)));
        Assert.That((Title(link), link.Session.Stats.Reconnects), Is.EqualTo(("Connecting", 0)));
        Assert.That(ClientNotice.Of(link, 0).Detail, Does.StartWith("No answer"), "still so while it tries");

        ClientLink one = Join();
        Run(5, one);
        _loop.Leave(one.Session);
        Assert.That((one.Session.Retry(), one.Session.State), Is.EqualTo((false, ClientState.Disconnected)), "one that had a seat comes back with its token");
    }

    [Test]
    public void What_is_in_the_way_before_any_server_is_asked_is_told_until_one_answers()
    {
        var details = new HashSet<string>();
        foreach (ConnectTrouble trouble in Enum.GetValues<ConnectTrouble>())
        {
            var link = new ClientLink(Content, new ClientSession(new WireContent(Content), new Nowhere(), TeamId.Team1, 0));
            link.Session.OnFailed(trouble);
            Assert.That((link.Session.State, link.Session.Unanswered, link.Session.Trouble), Is.EqualTo((ClientState.Disconnected, true, trouble)));
            Assert.That((details.Add(ClientNotice.Of(link, 0).Detail), Title(link)), Is.EqualTo((true, "Connecting")), $"{trouble} reads as another");
            Assert.That(link.Session.Retry(), Is.True);
            Assert.That(details, Does.Contain(ClientNotice.Of(link, 0).Detail), "still so while it tries");
            link.Session.OnConnected();
            link.Session.OnFailed(ConnectTrouble.NoSocket);
            Assert.That((link.Session.State, link.Session.Trouble), Is.EqualTo((ClientState.Greeting, ConnectTrouble.None)), "it has got through");
        }
        ClientLink one = Join();
        Run(1, one);
        _loop.Leave(one.Session);
        Assert.That(one.Session.Reconnect(), Is.True);
        one.Session.OnFailed(ConnectTrouble.NoSocket);
        Assert.That((one.Session.State, one.Session.Unanswered, Title(one)), Is.EqualTo((ClientState.Disconnected, false, "Connection lost")));
    }

    private static void Turn(ClientSession session, RefusalReason reason)
    {
        var bytes = new byte[8];
        var w = new BitWriter(bytes);
        new Refusal { Reason = reason }.Write(w);
        session.OnDisconnected(bytes, w.ByteCount);
    }

    [Test]
    public void A_full_server_turns_away_who_is_new_but_not_who_has_a_seat()
    {
        ClientLink one = Join();
        Turn(one.Session, RefusalReason.ServerFull);
        Assert.That(one.Session.State, Is.EqualTo(ClientState.Refused));
        ClientLink two = Join(TeamId.Team2);
        Run(1, two);
        _loop.Leave(two.Session);
        two.Session.Reconnect();
        Turn(two.Session, RefusalReason.ServerFull);
        Assert.That((two.Session.State, Title(two)), Is.EqualTo((ClientState.Disconnected, "Connection lost")), "there will be room again");
        two.Session.Reconnect();
        Turn(two.Session, RefusalReason.Replaced);
        Assert.That(two.Session.State, Is.EqualTo(ClientState.Refused));
    }

    [TestCase(RefusalReason.MatchOver, "The match is over. Join another")]
    [TestCase(RefusalReason.NoSuchRoom, "No match has this code. It is mistyped, or the match is over: ask your friend for it again")]
    public void Who_comes_back_to_a_match_that_is_gone_has_not_mistyped_it(RefusalReason reason, string stranger)
    {
        var link = new ClientLink(Content, new ClientSession(new WireContent(Content), new Nowhere(), TeamId.Team1, 0));
        Turn(link.Session, reason);
        Assert.That(ClientNotice.Of(link, 0).Detail, Is.EqualTo(stranger));
        link = new ClientLink(Content, new ClientSession(new WireContent(Content), new Nowhere(), TeamId.Team1, 0, token: 5));
        Turn(link.Session, reason);
        Assert.That(ClientNotice.Of(link, 0).Detail, Is.EqualTo("The match you were in is over"));
    }

    [Test]
    public void A_server_that_has_heard_too_much_from_this_address_is_waited_for_by_who_has_a_seat()
    {
        ClientLink one = Join();
        Turn(one.Session, RefusalReason.TooMany);
        Assert.That((one.Session.State, ClientNotice.Of(one, 0).Detail), Is.EqualTo((ClientState.Refused, "Too much came from your network at once. Wait a minute and try again")));
        ClientLink two = Join(TeamId.Team2);
        Run(1, two);
        _loop.Leave(two.Session);
        two.Session.Reconnect();
        Turn(two.Session, RefusalReason.TooMany);
        Assert.That((two.Session.State, Title(two)), Is.EqualTo((ClientState.Disconnected, "Connection lost")));
    }

    [Test]
    public void A_server_that_stops_says_so_and_nobody_waits_for_it()
    {
        ClientLink one = Join();
        Turn(one.Session, RefusalReason.Closing);
        Assert.That((one.Session.State, ClientNotice.Of(one, 0).Detail), Is.EqualTo((ClientState.Refused, "The server is about to stop. Try again in a few minutes")));
        ClientLink two = Join(TeamId.Team2);
        Run(1, two);
        Turn(two.Session, RefusalReason.Closing);
        Assert.That((two.Session.State, ClientNotice.Of(two, 0).Detail), Is.EqualTo((ClientState.Refused, "The server is stopping, and your match with it. Try again in a few minutes")));
    }

    [Test]
    public void Whoever_drops_while_choosing_is_told_so()
    {
        var wire = new WireContent(Content);
        _loop.Server = null;
        _loop.First = new ChoosingServer(Content, _loop, new ChoosingOptions { TeamSize = 1 });
        ClientLink one = new ClientLink(Content, _loop.Join(TeamId.Team1, 0, wire));
        Assert.That(one.Session.HasChosen, Is.False);
        _loop.Pump();
        Assert.That((one.Session.State, one.Session.HasChosen, ClientNotice.Of(one, 0).IsNone), Is.EqualTo((ClientState.Choosing, true, true)));
        _loop.Leave(one.Session);
        Assert.That((Title(one), ClientNotice.Of(one, 0).Detail, ClientNotice.Of(one, 0).MayLeave), Is.EqualTo(("Connection lost", "Coming back to the others", true)));
        one.Session.Retry();
        one.Session.OnDisconnected(null, 0);
        Assert.That((Title(one), ClientNotice.Of(one, 0).Detail), Is.EqualTo(("Connection lost", ClientNotice.Of(one, 0).Detail)));
        Assert.That(ClientNotice.Of(one, 0).Detail, Does.StartWith("No answer"));
        one.Session.Retry();
        Turn(one.Session, RefusalReason.ServerFull);
        Assert.That(one.Session.State, Is.EqualTo(ClientState.Disconnected), "it keeps trying");
        one.Session.Retry();
        Turn(one.Session, RefusalReason.NoSuchRoom);
        Assert.That(ClientNotice.Of(one, 0).Detail, Is.EqualTo("The match you were in is over"));
    }

    [Test]
    public void A_game_that_cannot_begin_says_what_to_do()
    {
        Assert.That((ClientNotice.Broken.IsNone, ClientNotice.Broken.MayLeave, ClientNotice.Broken.Detail), Is.EqualTo((false, true, "Start the game again. If it stays so, its files are damaged: get it anew")));
    }

    private sealed class Nowhere : IClientTransport
    {
        public void Send(byte[] data, int count, bool reliable) { }
    }

    [Test]
    public void Every_refusal_has_its_reason()
    {
        ClientLink one = Join();
        Run(1, one);
        ClientLink taken = Join();
        ClientLink beyond = Join(pick: 1);
        _loop.Pump();
        Assert.That((Title(taken), ClientNotice.Of(taken, 0).Detail), Is.EqualTo(("The server turned you away", "Someone else has this seat. Join with another")));
        Assert.That(ClientNotice.Of(beyond, 0).Detail, Is.EqualTo("This match has no such seat. Join with another"));

        var details = new HashSet<string>();
        foreach (RefusalReason reason in Enum.GetValues(typeof(RefusalReason)).Cast<RefusalReason>().Where(r => r != RefusalReason.None))
        {
            var link = new ClientLink(Content, new ClientSession(new WireContent(Content), new Nowhere(), TeamId.Team1, 0));
            Turn(link.Session, reason);
            Assert.That((link.Session.State, ClientNotice.Of(link, 0).MayLeave), Is.EqualTo((ClientState.Refused, true)));
            Assert.That(details.Add(ClientNotice.Of(link, 0).Detail), Is.True, $"{reason} reads as another");
        }
    }

    [TestCase(TeamId.Team2, MatchResult.Team1Won, "Victory", "Defeat")]
    [TestCase(TeamId.Team1, MatchResult.Team2Won, "Defeat", "Victory")]
    public void The_end_is_told_to_each_side_and_stands_when_the_server_goes(TeamId loser, MatchResult result, string first, string second)
    {
        ClientLink one = Join(), two = Join(TeamId.Team2);
        Run(10, one, two);
        Fell(loser);
        Run(3, one, two);
        Assert.That(_loop.Server!.World.Result, Is.EqualTo(result));
        Assert.That((Title(one), Title(two), one.Session.IsOver), Is.EqualTo((first, second, true)));
        Assert.That(ClientNotice.Of(one, _now, home: true).Title, Is.EqualTo(first));
        Assert.That((ClientNotice.Of(one, _now, home: true).Escape, ClientNotice.Of(two, _now).Escape), Is.EqualTo(("Escape: back to the start", "Escape: leave the game")));
        _now += 60;
        _loop.Leave(one.Session);
        Assert.That(Title(one), Is.EqualTo(first));
        ClientLink late = Join();
        _loop.Pump();
        Assert.That(late.Session.State, Is.EqualTo(ClientState.Refused));
        Assert.That(ClientNotice.Of(late, _now).Detail, Is.EqualTo("The match is over. Join another"));
    }

    [Test]
    public void Both_Thrones_at_once_is_a_draw()
    {
        ClientLink one = Join();
        Run(10, one);
        Fell(TeamId.Team1, TeamId.Team2);
        Run(3, one);
        Assert.That(Title(one), Is.EqualTo("Draw"));
        Assert.That((ClientNotice.Of(one, _now).Detail, ClientNotice.Of(one, _now, home: true).Escape), Is.EqualTo(("Both Thrones fell at once", "Escape: back to the start")));
    }

    /// <summary>The Orchard Bulwarks from the outermost in, then the Throne, of every side named, together.</summary>
    private void Fell(params TeamId[] sides)
    {
        World world = _loop.Server!.World;
        for (int tier = 1; tier <= 5; tier++) // 4: the Throne's guards
        {
            foreach (Unit u in world.Units)
                if (sides.Contains(u.Team) && (tier == 5
                        ? u.Brain.Kind == BrainKind.Throne
                        : tier == 4 && u.Brain.Kind == BrainKind.Knight || u.Brain.Kind == BrainKind.Bulwark && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier))
                    world.Combat.Deal(null, u, Sim.Combat.DamageType.True, 1e7f);
            _loop.Server.Tick();
        }
    }

    [Test]
    public void Asking_every_frame_allocates_nothing()
    {
        ClientLink one = Join();
        Run(30, one);
        int none = 0;
        for (int i = 0; i < 10; i++) none += ClientNotice.Of(one, _now + i).IsNone ? 1 : 0;
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) none += ClientNotice.Of(one, _now + i).IsNone ? 1 : 0;
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        Assert.That(none, Is.EqualTo(4), "two frames within a second and a half, twice");
    }
}
