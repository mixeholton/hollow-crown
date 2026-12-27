using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Pings as the player's side has them, over the wire.</summary>
public class PingsHudTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private readonly Loopback _loop = new Loopback();
    private MatchServer _server = null!;
    private ClientLink _me = null!, _friend = null!, _foe = null!;
    private double _time;

    [SetUp]
    public void SetUp()
    {
        _server = new MatchServer(Content, MatchConfig.Standard(3, 3), _loop, new ServerOptions());
        _loop.Server = _server;
        _me = new ClientLink(Content, _loop.Join(TeamId.Team1, 0));
        _friend = new ClientLink(Content, _loop.Join(TeamId.Team1, 1));
        _foe = new ClientLink(Content, _loop.Join(TeamId.Team2, 0));
        Run(30);
    }

    private void Run(int ticks)
    {
        for (int t = 0; t < ticks; t++)
        {
            for (int f = 0; f < 2; f++)
            {
                _loop.Pump();
                foreach (ClientLink link in new[] { _me, _friend, _foe }) link.Frame(_time);
                _time += 1.0 / 60;
            }
            _server.Tick();
        }
    }

    [Test]
    public void The_whole_team_reads_who_points_where_and_the_other_side_nothing()
    {
        _me.Session.Queue(Command.Ping(_me.Session.Claimant, new Vec2(70, 40), PingKind.Danger));
        Run(8);
        foreach (ClientLink link in new[] { _me, _friend })
        {
            Assert.That(link.Pings.Count, Is.EqualTo(1));
            PingMark p = link.Pings[0];
            Assert.That((p.Unit, p.Kind, p.At), Is.EqualTo((_me.Session.Claimant, PingKind.Danger, new Vec2(70, 40))));
            Assert.That(PingsHud.Words(in p), Is.EqualTo("Brakka: danger"));
            Assert.That(p.Seconds, Is.EqualTo((link.LatestTick - p.Tick) / 30f).Within(1e-4f).And.InRange(0.03f, 0.3f));
        }
        Assert.That(_foe.Pings.Count, Is.Zero);
        Assert.That(() => _foe.Pings[0], Throws.TypeOf<System.ArgumentOutOfRangeException>());
        Run(5 * 30);
        Assert.That((_me.Pings.Count, _friend.Pings.Count), Is.EqualTo((0, 0)), "over");
        _friend.Session.Queue(Command.Ping(_friend.Session.Claimant, new Vec2(70, 40), PingKind.Here));
        Run(8);
        Assert.That(PingsHud.Words(_me.Pings[0]), Is.EqualTo("Lady Vesper: come here").Or.EqualTo("Vesper: come here"));
        Assert.That(PingsHud.Lasts, Is.EqualTo(5f));
    }
}
