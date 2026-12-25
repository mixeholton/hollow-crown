using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M8: whoever a match will show is known at its start, to be made ready one at a time.</summary>
public class FirstSightsTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private static List<(string, TeamId)> All(FirstSights sights, Snapshot from)
    {
        var all = new List<(string, TeamId)>();
        while (sights.Next(from, out string id, out TeamId team)) all.Add((id, team));
        return all;
    }

    [Test]
    public void The_ten_come_first_seen_or_not_then_everybody_else_once_a_side()
    {
        var wire = new WireContent(Content);
        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(5, 3));
        session.Match.Step();
        var snapshot = new Snapshot();
        snapshot.Capture(session.World, TeamId.Team2, wire);
        var sights = new FirstSights(new UnitLooks(Content, wire));

        List<(string, TeamId)> all = All(sights, snapshot);
        Assert.That(all.Take(10), Is.EquivalentTo(session.Team1.Concat(session.Team2).Select(u => (u.Archetype, u.Team))));
        Assert.That(all, Is.Unique);
        foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
            Assert.That(new[] { ("levy.footman", team), ("levy.mangonel", team), ("device.watch_candle", team) }, Is.SubsetOf(all));
        Assert.That(all.Where(a => a.Item1.StartsWith("monster.", StringComparison.Ordinal)).Select(a => a.Item2).Distinct(), Is.EqualTo(new[] { TeamId.Neutral }));
        Assert.That(all.Count(a => a.Item1.StartsWith("monster.", StringComparison.Ordinal)), Is.EqualTo(Content.Monsters.MonsterIds.Count));
        Assert.That(all.Skip(10).Any(a => a.Item1.StartsWith("claimant.", StringComparison.Ordinal) || a.Item1 == "throne"), Is.False);
        Assert.That(sights.Next(snapshot, out _, out _), Is.False, "once");
    }

    [Test]
    public void Without_a_match_there_is_nobody_and_it_waits_for_one()
    {
        var wire = new WireContent(Content);
        var sights = new FirstSights(new UnitLooks(Content, wire));
        Assert.That(sights.Next(null, out string id, out _), Is.False);
        Assert.That((id, sights.Next(new Snapshot(), out _, out _)), Is.EqualTo(("", false)));
        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        session.Match.Step();
        var snapshot = new Snapshot();
        snapshot.Capture(session.World, TeamId.Team1, wire);
        Assert.That(sights.Next(snapshot, out id, out _), Is.True);
        Assert.That(id, Does.StartWith("claimant."));
    }
}
