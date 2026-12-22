using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Core;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M6 HUD (f): the scoreboard and the kill feed, from snapshots alone.</summary>
public class ScoreHudTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);

    private MatchSession _session = null!;
    private readonly Snapshot _snapshot = new();
    private ScoreHud _hud = null!;

    [SetUp]
    public void SetUp()
    {
        _session = MatchFactory.Create(Content, MatchConfig.Standard(5, 3));
        _hud = new ScoreHud(Content, Wire);
        Step(1);
    }

    private Unit One(int pick) => _session.Team1[pick];
    private Unit Two(int pick) => _session.Team2[pick];

    private void Step(int ticks)
    {
        for (int t = 0; t < ticks; t++) _session.Match.Step();
    }

    private void Show(TeamId team, Unit me)
    {
        _snapshot.Capture(_session.World, team, Wire);
        _hud.Update(_snapshot, me.Id);
    }

    private void Kill(Unit? by, Unit on) => _session.World.Combat.Deal(by, on, DamageType.True, 1e6f);
    private void Hit(Unit by, Unit on) => _session.World.Combat.Deal(by, on, DamageType.True, 1f);

    private string[] Board() => Enumerable.Range(0, _hud.Count)
        .Select(i => $"{_hud[i].Name} {_hud[i].Side} {_hud[i].Kills}/{_hud[i].Deaths}/{_hud[i].Assists}").ToArray();

    private string[] Feed() => Enumerable.Range(0, _hud.FeedCount).Select(i =>
    {
        FeedLine f = _hud.Feed(i);
        return $"{f.Number}: {f.Killer} ({f.KillerSide}) {f.Victim} ({f.VictimSide}) +{f.Assists}{(f.Mine ? " mine" : "")}";
    }).ToArray();

    [Test]
    public void The_own_team_comes_first_in_pick_order_whichever_team_it_is()
    {
        Hit(One(3), Two(4));
        Kill(One(2), Two(4));
        Kill(Two(0), One(1));
        Step(1);
        Show(TeamId.Team1, One(2));
        Assert.That(Board(), Is.EqualTo(new[]
        {
            "Brakka Ally 0/0/0", "Mordaunt Ally 0/1/0", "Lady Vesper Own 1/0/0", "Ilse Ally 0/0/1", "Sorrel Ally 0/0/0",
            "Sir Grael Enemy 1/0/0", "Kesh Enemy 0/0/0", "Quill Enemy 0/0/0", "Rook Enemy 0/0/0", "Mother Wren Enemy 0/1/0",
        }));
        Assert.That((_hud.OwnCount, _hud.OwnKills, _hud.EnemyKills), Is.EqualTo((5, 1, 1)));
        Assert.That((_hud[2].Unit, _hud[9].Unit), Is.EqualTo((One(2).Id, Two(4).Id)));

        Kill(One(0), Two(3));
        Step(1);
        Show(TeamId.Team2, Two(4));
        Assert.That(Board().Take(5), Is.EqualTo(new[] { "Sir Grael Ally 1/0/0", "Kesh Ally 0/0/0", "Quill Ally 0/0/0", "Rook Ally 0/1/0", "Mother Wren Own 0/1/0" }));
        Assert.That(Board()[5], Is.EqualTo("Brakka Enemy 1/0/0"));
        Assert.That((_hud.OwnCount, _hud.OwnKills, _hud.EnemyKills), Is.EqualTo((5, 1, 2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = _hud[10]);
    }

    [Test]
    public void The_fallen_count_down_in_whole_seconds_to_the_tick_they_return()
    {
        Kill(Two(0), One(0));
        Step(1);
        long back = One(0).RespawnAtTick;
        while (One(0).IsDead)
        {
            Show(TeamId.Team2, Two(0));
            int expected = (int)Math.Ceiling((back - _session.World.Tick) / 30.0);
            Assert.That(_hud[5].RespawnSeconds, Is.EqualTo(expected).And.GreaterThan(0), $"{back - _session.World.Tick} ticks left");
            Step(1);
        }
        Show(TeamId.Team2, Two(0));
        Assert.That((_hud[5].RespawnSeconds, _hud[0].RespawnSeconds), Is.EqualTo((0, 0)));
    }

    [Test]
    public void The_feed_tells_each_death_for_six_seconds_and_whether_the_player_had_a_part()
    {
        Show(TeamId.Team1, One(2));
        Assert.That(_hud.FeedCount, Is.Zero);
        Hit(One(3), Two(4));
        Hit(One(2), Two(4));
        Kill(One(0), Two(4)); // the player helped
        Step(30);
        Kill(null, One(1)); // no one's
        Step(30);
        Kill(Two(1), One(2)); // the player died
        Step(1);
        string[] all =
        {
            "0: Brakka (Ally) Mother Wren (Enemy) +2 mine",
            "1:  (Neutral) Mordaunt (Ally) +0",
            "2: Kesh (Enemy) Lady Vesper (Own) +0 mine",
        };
        Show(TeamId.Team1, One(2));
        Assert.That(Feed(), Is.EqualTo(all));
        Show(TeamId.Team2, Two(4));
        Assert.That(new[] { _hud.Feed(0).Mine, _hud.Feed(1).Mine, _hud.Feed(2).Mine }, Is.EqualTo(new[] { true, false, false }), "to the one who fell first");
        Show(TeamId.Team2, Two(1));
        Assert.That(new[] { _hud.Feed(0).Mine, _hud.Feed(1).Mine, _hud.Feed(2).Mine }, Is.EqualTo(new[] { false, false, true }), "to the last killer");

        long first = _snapshot.Score.Recent(0).Tick;
        Step((int)(first + 6 * 30 - 1 - _session.World.Tick));
        Show(TeamId.Team1, One(2));
        Assert.That(Feed(), Is.EqualTo(all), "still there on the last tick of the six seconds");
        Step(1);
        Show(TeamId.Team1, One(2));
        Assert.That(Feed(), Is.EqualTo(all.Skip(1)), "then gone, the others under their numbers");
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = _hud.Feed(2));
        Step(60);
        Show(TeamId.Team1, One(2));
        Assert.That(_hud.FeedCount, Is.Zero);
        Assert.That(_hud[2].Deaths, Is.EqualTo(1), "the board forgets nothing");
    }

    [Test]
    public void Of_many_deaths_at_once_the_feed_shows_the_last_five_and_the_player_killing_is_the_players()
    {
        Kill(One(0), Two(1));
        Kill(One(0), Two(2));
        Step(1);
        for (int i = 1; i < 5; i++) Kill(Two(0), One(i));
        Step(1);
        Kill(One(0), Two(0));
        Step(1);
        Show(TeamId.Team1, One(0));
        Assert.That(_hud.FeedCount, Is.EqualTo(ScoreHud.MaxFeed));
        Assert.That(Enumerable.Range(0, 5).Select(i => _hud.Feed(i).Number), Is.EqualTo(new[] { 2, 3, 4, 5, 6 }));
        Assert.That((_hud.Feed(0).Mine, _hud.Feed(4).Killer, _hud.Feed(4).KillerSide, _hud.Feed(4).Mine), Is.EqualTo((false, "Brakka", BarSide.Own, true)));

        foreach (Unit last in new[] { One(0), Two(3), Two(4) }) Kill(null, last);
        Step(1);
        Show(TeamId.Team1, One(0));
        Assert.That(_snapshot.Score.RecentFalls, Is.LessThan(_snapshot.Score.FallCount), "the snapshot no longer tells them all");
        Assert.That(Enumerable.Range(0, 5).Select(i => _hud.Feed(i).Number), Is.EqualTo(new[] { 5, 6, 7, 8, 9 }));
    }

    [Test]
    public void Before_a_snapshot_there_is_nothing_and_an_unknown_player_has_no_part()
    {
        _hud.Update(new Snapshot(), One(0).Id);
        Assert.That((_hud.Count, _hud.OwnCount, _hud.FeedCount), Is.EqualTo((0, 0, 0)));
        Assert.Throws<ArgumentNullException>(() => _hud.Update(null!, One(0).Id));
        Kill(null, One(0));
        Step(1);
        _snapshot.Capture(_session.World, TeamId.Team1, Wire);
        _hud.Update(_snapshot, UnitId.None);
        Assert.That((_hud.Count, _hud.Feed(0).Mine, _hud.Feed(0).VictimSide), Is.EqualTo((10, false, BarSide.Ally)));
        _hud.Update(new Snapshot(), One(0).Id);
        Assert.That((_hud.Count, _hud.OwnKills + _hud.EnemyKills, _hud.FeedCount), Is.EqualTo((0, 0, 0)), "and nothing stays");
    }

    /// <summary>In a running client, over the server: the board is that of the newest snapshot, the own Claimant marked.</summary>
    [Test]
    public void The_client_keeps_it_from_its_snapshots()
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, new ServerOptions());
        loop.Server = server;
        var link = new ClientLink(Content, loop.Join(TeamId.Team2, 0));
        Assert.That(link.Score.Count, Is.Zero);
        for (int tick = 0; tick < 60; tick++)
        {
            loop.Pump();
            link.Frame(tick / 30.0);
            server.Tick();
        }
        ScoreHud score = link.Score;
        Assert.That((score.Count, score[0].Unit, score[0].Side, score[1].Side), Is.EqualTo((2, link.Session.Claimant, BarSide.Own, BarSide.Enemy)));
    }

    [Test]
    public void Updating_allocates_nothing()
    {
        Kill(One(0), Two(0));
        Step(1);
        Show(TeamId.Team1, One(0));
        Assert.That(Allocations.Fewest(() =>
        {
            for (int i = 0; i < 100; i++) _hud.Update(_snapshot, One(0).Id);
        }), Is.Zero);
    }

    [TestCase("Brakka, the Royal Mason", "Brakka")]
    [TestCase("Mother Wren, the Abbess", "Mother Wren")]
    [TestCase("Nameless", "Nameless")]
    public void A_short_name_leaves_out_the_title(string name, string expected) =>
        Assert.That(HudText.ShortName(name), Is.EqualTo(expected));
}
