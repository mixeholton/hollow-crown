using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Core;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>The client's view of the match from snapshots alone (docs/BLUEPRINT.md §3, Client match view row).</summary>
public class ClientMatchViewTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);

    private readonly byte[] _buffer = new byte[64 * 1024];

    /// <summary>What the client has: the snapshot as it came off the wire, never the server's copy.</summary>
    private Snapshot Received(World world, TeamId team, Snapshot sent, Snapshot back)
    {
        sent.Capture(world, team, Wire);
        var writer = new BitWriter(_buffer);
        Assert.That(sent.Write(writer), Is.True);
        Assert.That(back.TryRead(new BitReader(_buffer, writer.ByteCount), Wire), Is.True);
        return back;
    }

    [Test]
    public void Every_structure_is_known_from_the_map_with_the_ids_the_server_gives_them()
    {
        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(5, 9));
        var view = new ClientMatchView(Content, Wire, TeamId.Team1);
        var structures = new List<Unit>();
        foreach (Unit u in session.World.Units)
            if (u.Role == UnitRole.Structure) structures.Add(u);
        Assert.That(view.StructureCount, Is.EqualTo(structures.Count).And.GreaterThan(2));
        for (int i = 0; i < structures.Count; i++)
        {
            Unit u = structures[i];
            ref readonly UnitView s = ref view.Structure(i);
            Assert.That((s.Id, s.Team, s.Role, Wire.Archetype(s.Archetype), s.Position, s.Health, s.MaxHealth, s.IsDead),
                Is.EqualTo((u.Id, u.Team, UnitRole.Structure, u.Archetype, Quantize.Point(u.Position), Quantize.ToWhole(u.Health),
                    Quantize.ToWhole(u.Health), false)));
        }

        Assert.That((view.Tick, view.Count), Is.EqualTo((0L, 0)), "nothing known before the first snapshot");
        var sent = new Snapshot();
        Snapshot first = Received(session.World, TeamId.Team1, sent, new Snapshot());
        Assert.That(view.Update(first), Is.True);
        int enemyStructures = structures.FindAll(u => u.Team == TeamId.Team2).Count;
        int fogged = 0;
        for (int i = 0; i < view.Count; i++)
        {
            ref readonly KnownUnit k = ref view[i];
            if (k.Visible) continue;
            fogged++;
            Assert.That((k.View.Team, k.View.Role, k.SeenAtTick, k.View.Health), Is.EqualTo((TeamId.Team2, UnitRole.Structure, 0L, k.View.MaxHealth)),
                "an enemy structure never seen: where the map puts it, at full health");
        }
        Assert.That(fogged, Is.EqualTo(enemyStructures), "no enemy structure is in sight from the fountain");
        Assert.That(view.Count, Is.EqualTo(first.Count + enemyStructures));
    }

    [Test]
    public void A_snapshot_no_newer_than_the_last_or_for_the_other_team_changes_nothing()
    {
        var match = new LiveMatch(seed: 6);
        match.Step(30);
        var view = new ClientMatchView(Content, Wire, TeamId.Team2);
        var sent = new Snapshot();
        var older = new Snapshot();
        Received(match.World, TeamId.Team2, sent, older);
        match.Step(30);
        Snapshot newer = Received(match.World, TeamId.Team2, sent, new Snapshot());
        Assert.That(view.Update(newer), Is.True);
        int count = view.Count;
        Assert.That(view.Update(older), Is.False, "older");
        Assert.That(view.Update(newer), Is.False, "the same tick again");
        Assert.That((view.Tick, view.Count), Is.EqualTo(((long)newer.Tick, count)));
        Snapshot theirs = Received(match.World, TeamId.Team1, sent, new Snapshot());
        Assert.Throws<ArgumentException>(() => view.Update(theirs));
        Assert.Throws<ArgumentNullException>(() => view.Update(null!));
        Assert.Throws<ArgumentNullException>(() => new ClientMatchView(null!, Wire, TeamId.Team1));
        Assert.Throws<ArgumentNullException>(() => new ClientMatchView(Content, null!, TeamId.Team1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ClientMatchView(Content, Wire, TeamId.Neutral));
    }

    /// <summary>
    /// The bots' TeamPerception is the reference: it reads the world, the view only snapshots. Every tick of a
    /// Medium 5v5, for both teams, the view holds each unit the perception holds, as visible or remembered, at
    /// the same place, health and tick it was last seen; and anything more is a fallen unit the snapshot showed.
    /// </summary>
    [TestCase(9_000, 4UL)]
    [TestCase(36_000, 5UL, Category = "FullMatch")]
    public void From_snapshots_alone_the_view_knows_what_the_bots_perception_knows(int ticks, ulong seed)
    {
        var match = new LiveMatch(seed);
        TeamId[] teams = { TeamId.Team1, TeamId.Team2 };
        var views = new ClientMatchView[2];
        var perceptions = new TeamPerception[2];
        var backs = new Snapshot[2];
        for (int t = 0; t < 2; t++)
        {
            views[t] = new ClientMatchView(Content, Wire, teams[t]);
            perceptions[t] = new TeamPerception(teams[t], MatchFactory.UnitCapacity);
            backs[t] = new Snapshot();
        }
        var sent = new Snapshot();
        var found = new Dictionary<UnitId, int>();
        int remembered = 0, foggedStructures = 0, fallenShown = 0, rubble = 0;
        while (match.World.Tick < ticks && !match.World.IsOver)
        {
            match.Step();
            for (int t = 0; t < 2; t++)
            {
                ClientMatchView view = views[t];
                TeamPerception perception = perceptions[t];
                perception.Update(match.World);
                Assert.That(view.Update(Received(match.World, teams[t], sent, backs[t])), Is.True);
                Assert.That(view.Tick, Is.EqualTo(perception.Tick));
                found.Clear();
                for (int i = 0; i < view.Count; i++)
                {
                    Assert.That(found.ContainsKey(view[i].View.Id), Is.False, "each unit once");
                    found[view[i].View.Id] = i;
                }
                for (int i = 0; i < perception.Count; i++)
                {
                    Sighting s = perception[i];
                    string what = $"tick {match.World.Tick}, {teams[t]} sees {s.Id} ({s.Role}, {s.Team})";
                    Assert.That(found.TryGetValue(s.Id, out int at), Is.True, what);
                    ref readonly KnownUnit k = ref view[at];
                    Assert.That((k.Visible, k.SeenAtTick, k.View.Position, k.View.Health, k.View.IsDead),
                        Is.EqualTo((s.Visible, s.SeenAtTick, Quantize.Point(s.Position), Quantize.ToWhole(s.Health), false)), what);
                    found.Remove(s.Id);
                    if (!s.Visible && s.Role == UnitRole.Claimant) remembered++;
                    if (!s.Visible && s.Role == UnitRole.Structure) foggedStructures++;
                }
                foreach (int at in found.Values)
                {
                    ref readonly KnownUnit k = ref view[at];
                    Assert.That(k.View.IsDead && (k.Visible || k.View.Role == UnitRole.Structure), Is.True,
                        $"tick {match.World.Tick}: only the fallen in sight and rubble are more ({k.View.Id} {k.View.Role}, visible {k.Visible})");
                    fallenShown++;
                    if (!k.Visible) rubble++;
                }
            }
        }
        TestContext.Out.WriteLine($"{match.World.Tick} ticks: {remembered} remembered Claimants, {foggedStructures} fogged structures, {fallenShown} fallen shown, {rubble} rubble remembered");
        Assert.That(Math.Min(remembered, Math.Min(foggedStructures, fallenShown)), Is.GreaterThan(100), "every case came up");
        if (ticks >= 36_000) Assert.That(rubble, Is.GreaterThan(100), "Bulwarks fall by 20 minutes, and stay rubble out of sight");
    }

    [Test]
    public void Updating_allocates_nothing()
    {
        var match = new LiveMatch(seed: 4);
        match.Step(3 * 60 * 30);
        var view = new ClientMatchView(Content, Wire, TeamId.Team1);
        var sent = new Snapshot();
        var backs = new Snapshot[8];
        for (int i = 0; i < backs.Length; i++)
        {
            backs[i] = Received(match.World, TeamId.Team1, sent, new Snapshot());
            match.Step();
        }
        Assert.That(view.Update(backs[0]), Is.True);
        int next = 1;
        long bytes = Allocations.Fewest(() =>
        {
            view.Update(backs[next++]);
            view.Update(backs[next++]);
        });
        Assert.That(bytes, Is.Zero);
        Assert.That(next, Is.EqualTo(7));
    }
}
