using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M6 HUD (d): the bar over each unit.</summary>
public class UnitBarTests
{
    private static readonly UnitId Me = new UnitId(3, 1), Other = new UnitId(4, 1);

    private static SceneUnit Unit(UnitKind kind = UnitKind.Claimant, TeamId team = TeamId.Team1) => new SceneUnit
    {
        Id = Other, Kind = kind, Team = team, Health = 0.5f, Resource = 0.25f, Level = 6,
    };

    private static UnitBar Read(in SceneUnit u, TeamId team = TeamId.Team1)
    {
        Assert.That(UnitBar.TryRead(u, Me, team, out UnitBar bar), Is.True);
        return bar;
    }

    [Test]
    public void The_side_is_seen_from_the_players_team()
    {
        SceneUnit own = Unit();
        own.Id = Me;
        Assert.That(Read(own).Side, Is.EqualTo(BarSide.Own));
        Assert.That(Read(Unit()).Side, Is.EqualTo(BarSide.Ally));
        Assert.That(Read(Unit(team: TeamId.Team2)).Side, Is.EqualTo(BarSide.Enemy));
        Assert.That(Read(Unit(), TeamId.Team2).Side, Is.EqualTo(BarSide.Enemy));
        Assert.That(Read(Unit(team: TeamId.Team2), TeamId.Team2).Side, Is.EqualTo(BarSide.Ally));
        Assert.That(Read(Unit(UnitKind.Monster, TeamId.Neutral)).Side, Is.EqualTo(BarSide.Neutral));
    }

    [Test]
    public void What_cannot_be_hurt_says_so_unless_it_is_the_players_side()
    {
        SceneUnit u = Unit(UnitKind.Structure, TeamId.Team2);
        u.Invulnerable = true;
        Assert.That(Read(u).Side, Is.EqualTo(BarSide.Protected));
        Assert.That(Read(u, TeamId.Team2).Side, Is.EqualTo(BarSide.Ally));
        u = Unit(UnitKind.Monster, TeamId.Neutral);
        u.Invulnerable = true;
        Assert.That(Read(u).Side, Is.EqualTo(BarSide.Protected), "a monster walking home");
    }

    [TestCase(0.5f, 0f, 0.5f, 0f)]
    [TestCase(0.5f, 0.2f, 0.5f, 0.2f)]
    [TestCase(0.8f, 0.2f, 0.8f, 0.2f)]
    [TestCase(1f, 0.25f, 0.8f, 0.2f)]
    [TestCase(0.5f, 1.5f, 0.25f, 0.75f)]
    public void A_shield_follows_the_health_and_always_fits(float health, float shield, float barHealth, float barShield)
    {
        SceneUnit u = Unit();
        u.Health = health;
        u.Shield = shield;
        UnitBar bar = Read(u);
        Assert.That(bar.Health, Is.EqualTo(barHealth).Within(1e-6f));
        Assert.That(bar.Shield, Is.EqualTo(barShield).Within(1e-6f));
    }

    [Test]
    public void The_fallen_and_the_unknown_have_none_and_only_a_Claimant_has_a_resource()
    {
        SceneUnit u = Unit();
        Assert.That((Read(u).Resource, Read(u).Level), Is.EqualTo((0.25f, 6)));
        u.Dead = true;
        Assert.That(UnitBar.TryRead(u, Me, TeamId.Team1, out _), Is.False);
        Assert.That(UnitBar.TryRead(Unit(UnitKind.Unknown), Me, TeamId.Team1, out _), Is.False);
        foreach (UnitKind kind in new[] { UnitKind.Levy, UnitKind.Monster, UnitKind.Structure })
        {
            u = Unit(kind);
            u.Resource = u.Level = 0;
            Assert.That((Read(u).Resource, Read(u).Level), Is.EqualTo((-1f, 0)), kind.ToString());
        }
    }

    /// <summary>Nine minutes of a Medium 5v5 as Team 2 sees it: every bar against the live unit it stands over.</summary>
    [Test]
    public void In_a_match_every_bar_is_the_live_units()
    {
        GameContent content = MatchFactoryTests.Content();
        MatchConfig config = Lineups.Draw(5, 9);
        MatchSession session = MatchFactory.Create(content, config);
        var driver = new BotDriver(session.World, BotMatch.Utilities(session, content, config));
        var wire = new WireContent(content);
        var history = new SnapshotHistory();
        var interpolator = new SnapshotInterpolator();
        var scene = new UnitScene(new UnitLooks(content, wire));
        UnitId me = session.Team2[2].Id;
        var sides = new Dictionary<BarSide, int>();
        int shields = 0, levels = 0;
        // A light by the enemy's Throne: none may touch it yet, and the bots do not get to see it in time.
        session.World.Lanterns.Add(TeamId.Team2, session.World.Shop!.ShopOf(TeamId.Team1) + new Vec2(4f, 0f), 6f, 9 * 60 * 30);
        while (session.World.Tick < 9 * 60 * 30)
        {
            driver.Think();
            session.Match.Step();
            if (session.World.Tick % 5 != 0) continue;
            history.Capture(session.World, TeamId.Team2, wire);
            interpolator.Update(history, (uint)session.World.Tick, session.World.Tick);
            scene.Update(interpolator);
            int bars = 0, living = 0;
            foreach (Unit unit in session.World.Units) if (!unit.IsDead && unit.Role != UnitRole.Device && session.World.CanSee(TeamId.Team2, unit)) living++;
            for (int i = 0; i < scene.Count; i++)
            {
                Assert.That(session.World.Units.TryGet(scene[i].Id, out Unit? u), Is.True);
                bool shown = UnitBar.TryRead(scene[i], me, TeamId.Team2, out UnitBar bar);
                Assert.That(shown, Is.EqualTo(!u!.IsDead && (u.Role != UnitRole.Device || u.Health < u.Stats.Get(StatId.MaxHealth))));
                if (!shown || u.Role == UnitRole.Device) continue;
                bars++;
                sides[bar.Side] = sides.GetValueOrDefault(bar.Side) + 1;
                float max = u.Stats.Get(StatId.MaxHealth), whole = Math.Max(max, u.Health + u.Shields.Total), within = 1.5f / max;
                Assert.That(bar.Health, Is.EqualTo(u.Health / whole).Within(within), $"{u.Archetype}");
                Assert.That(bar.Shield, Is.EqualTo(u.Shields.Total / whole).Within(within), $"{u.Archetype}");
                Assert.That(bar.Level, Is.EqualTo(u.Role == UnitRole.Claimant ? u.Stats.Level : 0));
                Assert.That(bar.Resource, u.Role == UnitRole.Claimant ? Is.EqualTo(u.Resource / Math.Max(1f, u.Stats.Get(StatId.MaxResource))).Within(0.01f) : Is.EqualTo(-1f));
                if (bar.Shield > 0f) shields++;
                if (bar.Level > 1) levels++;
            }
            Assert.That(bars, Is.EqualTo(living), "one for every living unit in sight");
        }
        TestContext.Progress.WriteLine($"{string.Join(", ", sides)}; shielded {shields}, past level 1 {levels}");
        foreach (BarSide side in Enum.GetValues<BarSide>()) Assert.That(sides.GetValueOrDefault(side), Is.GreaterThan(0), side.ToString());
        Assert.That(new[] { shields, levels }, Has.All.GreaterThan(0));
    }
}
