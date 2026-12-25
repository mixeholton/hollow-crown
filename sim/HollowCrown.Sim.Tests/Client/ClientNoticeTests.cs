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
        Assert.That((Title(one), ClientNotice.Of(one, _now).Detail), Is.EqualTo(("Connecting", "")));
        Assert.That(ClientNotice.Of(one, _now, home: true).Detail, Is.EqualTo("Escape: back to the start"));
        Run(90, one);
        Assert.That(Title(one), Is.EqualTo("Waiting for the other players"));
        ClientLink two = Join(TeamId.Team2);
        Run(5, one, two);
        Assert.That(ClientNotice.Of(one, _now).IsNone && ClientNotice.Of(two, _now).IsNone, Is.True);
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
        Assert.That(Title(one), Is.EqualTo("The server is silent"));
        _loop.Leave(one.Session);
        Assert.That(Title(one), Is.EqualTo("Connection lost"));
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
        Assert.That((Title(taken), ClientNotice.Of(taken, 0).Detail), Is.EqualTo(("The server turned you away", "Someone else has this seat")));
        Assert.That(ClientNotice.Of(beyond, 0).Detail, Is.EqualTo("The match has no such seat"));

        var details = new HashSet<string>();
        foreach (RefusalReason reason in Enum.GetValues(typeof(RefusalReason)).Cast<RefusalReason>().Where(r => r != RefusalReason.None))
        {
            var link = new ClientLink(Content, new ClientSession(new WireContent(Content), new Nowhere(), TeamId.Team1, 0));
            var bytes = new byte[8];
            var w = new BitWriter(bytes);
            new Refusal { Reason = reason }.Write(w);
            link.Session.OnDisconnected(bytes, w.ByteCount);
            Assert.That(link.Session.State, Is.EqualTo(ClientState.Refused));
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
        Assert.That((ClientNotice.Of(one, _now, home: true).Detail, ClientNotice.Of(two, _now, home: true).Detail),
            Is.EqualTo((ClientNotice.Of(one, _now).Detail + ". Escape: back to the start", ClientNotice.Of(two, _now).Detail + ". Escape: back to the start")));
        _now += 60;
        _loop.Leave(one.Session);
        Assert.That(Title(one), Is.EqualTo(first));
        ClientLink late = Join();
        _loop.Pump();
        Assert.That(late.Session.State, Is.EqualTo(ClientState.Refused));
        Assert.That(ClientNotice.Of(late, _now).Detail, Is.EqualTo("The match is over"));
    }

    [Test]
    public void Both_Thrones_at_once_is_a_draw()
    {
        ClientLink one = Join();
        Run(10, one);
        Fell(TeamId.Team1, TeamId.Team2);
        Run(3, one);
        Assert.That(Title(one), Is.EqualTo("Draw"));
        Assert.That(ClientNotice.Of(one, _now, home: true).Detail, Is.EqualTo(ClientNotice.Of(one, _now).Detail + ". Escape: back to the start"));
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
                        : u.Brain.Kind == BrainKind.Bulwark && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier))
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
