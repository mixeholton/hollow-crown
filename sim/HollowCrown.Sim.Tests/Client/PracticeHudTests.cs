using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>What the panel of a practice match says, from the snapshots of one.</summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class PracticeHudTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private readonly Loopback _loop = new Loopback();
    private readonly MatchServer _server;
    private readonly ClientSession _session;
    private readonly ClientLink _link;
    private double _now;

    public PracticeHudTests()
    {
        _loop.Server = _server = new MatchServer(Content, MatchConfig.Standard(3, 3), _loop, new ServerOptions { Practice = true });
        _session = _loop.Join(TeamId.Team1, 0);
        _link = new ClientLink(Content, _session);
        Ticks(5);
    }

    private PracticeHud Hud => _link.Practice;

    private void Ticks(int ticks)
    {
        for (int t = 0; t < ticks; t++)
        {
            _loop.Pump();
            _link.Frame(_now += SimInfo.SecondsPerTick);
            _server.Tick();
        }
    }

    [Test]
    public void It_shows_how_the_match_is_set_as_the_server_has_it()
    {
        Assert.That((Hud.IsShown, Hud.NoCooldowns, Hud.HasLevies, Hud.Damage), Is.EqualTo((true, false, false, 0)));
        int seen = Hud.Version;
        Ticks(3);
        Assert.That(Hud.Version, Is.EqualTo(seen), "nothing to draw anew");
        var controls = new PlayerControls(new ClaimantKits(Content, _session.Wire), _session.Claimant, TeamId.Team1);
        controls.Practise(PracticeAsk.CooldownsOff);
        controls.Practise(PracticeAsk.LeviesOn);
        for (int i = 0; i < controls.CommandCount; i++) Assert.That(_session.Queue(controls.Command(i)), Is.True);
        Ticks(6);
        Assert.That((Hud.NoCooldowns, Hud.HasLevies, Hud.Version > seen), Is.EqualTo((true, true, true)));
        Assert.That(_link.Hud.Shop.IsOpen, Is.True, "far from the fountain");
        Assert.That(_session.Queue(Command.FromParts(CommandType.Practise, _session.Claimant, Vec2.Zero, UnitId.None, -1)), Is.False);
    }

    /// <summary>A practice match on its own, a snapshot of it taken every tick.</summary>
    private sealed class Bout
    {
        public readonly MatchSession Session = PracticeGround.Create(Content, MatchConfig.Standard(3, 3));
        public readonly PracticeHud Hud = new PracticeHud();
        private readonly WireContent _wire = new WireContent(Content);
        private readonly Snapshot _snapshot = new Snapshot();

        public Unit Me => Session.Team1[0];

        public void Ticks(int ticks, bool heard = true)
        {
            for (int t = 0; t < ticks; t++)
            {
                Session.Match.Step();
                if (heard) Hear();
            }
        }

        private void Hear()
        {
            _snapshot.Capture(Session.World, TeamId.Team1, _wire);
            Hud.Update(_snapshot, Me.Id);
        }

        /// <summary>In a tick of its own; twice heard, as a snapshot that comes again.</summary>
        public void Strike(Unit from, Unit target, float amount)
        {
            Session.Match.Step();
            Session.World.Combat.Deal(from, target, DamageType.True, amount);
            Hear();
            Hear();
        }
    }

    [Test]
    public void It_counts_what_ones_own_blows_do_from_the_first_to_the_last()
    {
        var bout = new Bout();
        MatchSession match = bout.Session;
        bout.Strike(bout.Me, match.Team2[0], 100f);
        bout.Ticks(4);
        Assert.That((bout.Hud.Damage, bout.Hud.Largest, bout.Hud.Seconds, bout.Hud.PerSecond), Is.EqualTo((100, 100, 0f, 0f)), "one blow has no rate");
        bout.Ticks(25);
        int seen = bout.Hud.Version;
        bout.Strike(bout.Me, match.Team2[1], 60f);
        Assert.That(bout.Hud.Version, Is.GreaterThan(seen), "to be drawn anew");
        bout.Strike(match.Team1[1], match.Team2[0], 200f); // not one's own
        bout.Strike(bout.Me, match.Team2[0], 40f);
        bout.Ticks(4);
        Assert.That((bout.Hud.Damage, bout.Hud.Largest, bout.Hud.Seconds), Is.EqualTo((200, 100, 32f / 30f)));
        Assert.That(bout.Hud.PerSecond, Is.EqualTo(200f / (32f / 30f)).Within(0.01f));
    }

    [Test]
    public void After_a_pause_it_stands_until_the_next_blow_and_begins_anew()
    {
        var bout = new Bout();
        Unit foe = bout.Session.Team2[0];
        bout.Strike(bout.Me, foe, 100f);
        bout.Ticks((int)(PracticeHud.PauseSeconds * 30) - 1);
        bout.Strike(bout.Me, foe, 50f);
        bout.Ticks(4);
        Assert.That((bout.Hud.Damage, bout.Hud.Largest), Is.EqualTo((150, 100)), "in time");
        bout.Ticks(200);
        Assert.That(bout.Hud.Damage, Is.EqualTo(150), "to be read");
        bout.Strike(bout.Me, foe, 30f);
        bout.Ticks(3, heard: false); // lost on the way: the next tells it too
        bout.Ticks(1);
        Assert.That((bout.Hud.Damage, bout.Hud.Largest, bout.Hud.Seconds), Is.EqualTo((30, 30, 0f)));
    }

    [Test]
    public void In_any_other_match_there_is_none()
    {
        var loop = new Loopback();
        var server = loop.Server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, new ServerOptions { Bots = null });
        var link = new ClientLink(Content, loop.Join(TeamId.Team1, 0));
        for (int t = 0; t < 10; t++)
        {
            loop.Pump();
            link.Frame(t / 30.0);
            if (t == 4) server.World.Combat.Deal(server.Session.Team1[0], server.Session.Team2[0], DamageType.True, 100f);
            server.Tick();
        }
        Assert.That((link.Snapshots > 5, link.Practice.IsShown, link.Practice.Damage), Is.EqualTo((true, false, 0)));
    }
}
