using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Commands;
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

    /// <summary>
    /// The client's news against the server's: everything the same, except the enemy half of the jungle (never on
    /// the wire, and never read by a bot) and positions, which the client knows to the wire's centimetre.
    /// </summary>
    internal static void AssertSameNews(MatchNews client, MatchNews server, TeamId team, string what)
    {
        Assert.That(client.PitCount, Is.EqualTo(server.PitCount), what);
        for (int i = 0; i < server.PitCount; i++)
        {
            MonsterPit c = client.Pit(i), s = server.Pit(i);
            Assert.That((c.Position, c.Up, c.NextSpawnTick, c.Monster, c.Which, c.IsElder), Is.EqualTo((s.Position, s.Up, s.NextSpawnTick, s.Monster, s.Which, s.IsElder)), $"{what}: pit {i}");
        }
        Assert.That(client.CampCount, Is.EqualTo(server.CampCount), what);
        int own = 0;
        for (int i = 0; i < server.CampCount; i++)
        {
            JungleCamp c = client.Camp(i), s = server.Camp(i);
            Assert.That((c.Position, c.Side), Is.EqualTo((s.Position, s.Side)), $"{what}: camp {i}");
            if (s.Side != team) continue;
            own++;
            Assert.That((c.Up, c.NextSpawnTick), Is.EqualTo((s.Up, s.NextSpawnTick)), $"{what}: camp {i}");
        }
        Assert.That(own, Is.GreaterThan(0));
        Assert.That((client.BulwarkCount, client.LaneCount, client.OuterFallen), Is.EqualTo((server.BulwarkCount, server.LaneCount, server.OuterFallen)), what);
        for (int i = 0; i < server.BulwarkCount; i++)
        {
            BulwarkNews c = client.Bulwark(i), s = server.Bulwark(i);
            Assert.That((c.Id, c.Team, c.Lane?.Id, c.Tier, c.Standing), Is.EqualTo((s.Id, s.Team, s.Lane?.Id, s.Tier, s.Standing)), $"{what}: Bulwark {i}");
        }
        for (int lane = 0; lane < server.LaneCount; lane++)
        {
            Assert.That(client.Lane(lane).Id, Is.EqualTo(server.Lane(lane).Id), what);
            foreach (TeamId t in new[] { TeamId.Team1, TeamId.Team2 })
                Assert.That(client.Fallen(t, lane), Is.EqualTo(server.Fallen(t, lane)), $"{what}: lane {lane}");
        }
        foreach (TeamId t in new[] { TeamId.Team1, TeamId.Team2 })
            Assert.That((client.Alive(t), client.Boons(t).ContentEquals(server.Boons(t))), Is.EqualTo((server.Alive(t), true)), $"{what}: {t}");
        Assert.That((client.HasCrown, client.CrownStatus, client.CrownSpawnTick, client.CrownPosition, client.CrownHolder, client.CrownCarrier),
            Is.EqualTo((server.HasCrown, server.CrownStatus, server.CrownSpawnTick, Quantize.Point(server.CrownPosition), server.CrownHolder, server.CrownCarrier)),
            $"{what}: Crown");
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
        int fogged = 0, protectedUnseen = 0;
        for (int i = 0; i < view.Count; i++)
        {
            ref readonly KnownUnit k = ref view[i];
            if (k.Visible) continue;
            fogged++;
            Assert.That((k.View.Team, k.View.Role, k.SeenAtTick, k.View.Health), Is.EqualTo((TeamId.Team2, UnitRole.Structure, 0L, k.View.MaxHealth)),
                "an enemy structure never seen: where the map puts it, at full health");
            Assert.That(session.World.Units.TryGet(k.View.Id, out Unit? u) && u!.IsInvulnerable == k.View.Invulnerable, Is.True,
                "and protected as the match starts it");
            if (k.View.Invulnerable) protectedUnseen++;
        }
        Assert.That(protectedUnseen, Is.GreaterThan(0), "the inner Bulwarks are protected");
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
        var serverNews = new MatchNews();
        var found = new Dictionary<UnitId, int>();
        int remembered = 0, foggedStructures = 0, fallenShown = 0, rubble = 0;
        while (match.World.Tick < ticks && !match.World.IsOver)
        {
            match.Step();
            serverNews.Update(match.World);
            for (int t = 0; t < 2; t++)
            {
                ClientMatchView view = views[t];
                TeamPerception perception = perceptions[t];
                perception.Update(match.World);
                Assert.That(view.Update(Received(match.World, teams[t], sent, backs[t])), Is.True);
                Assert.That(view.Tick, Is.EqualTo(perception.Tick));
                AssertSameNews(view.News, serverNews, teams[t], $"tick {match.World.Tick}, {teams[t]}");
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
                    Assert.That(Wire.LaneAt(k.View.Lane), Is.SameAs(s.Lane), what);
                    // Out of sight too: protection follows from which Bulwarks stand, which the news tells.
                    Assert.That(k.View.Invulnerable, Is.EqualTo(s.IsInvulnerable), what);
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

    /// <summary>
    /// What Medium bots never do, staged in a real 1v1: the Crown is claimed and worn (it appears after one second
    /// here), and a Team1 Claimant kills a Gaoler, so Team1 sieges. Both teams' views keep the server's news.
    /// </summary>
    [Test]
    public void The_view_hears_of_the_Crowned_one_and_of_a_siege()
    {
        string quick = """
            { "schema": 1, "spawnSeconds": 1, "channelSeconds": 3, "claimRange": 2.5, "carrierMoveSpeed": -0.1,
              "auraClaimantPower": 0.1, "auraLevyMoveSpeed": 0.15 }
            """;
        GameContent content = GameContent.Load(p => p == "objectives/crown.json" ? quick : MatchFactoryTests.Read(p));
        var wire = new WireContent(content);
        MatchSession session = MatchFactory.Create(content, MatchConfig.Standard(1, 3));
        World world = session.World;
        Unit hero = session.Team1[0];
        TeamId[] teams = { TeamId.Team1, TeamId.Team2 };
        var views = new[] { new ClientMatchView(content, wire, TeamId.Team1), new ClientMatchView(content, wire, TeamId.Team2) };
        var server = new MatchNews();
        var sent = new Snapshot();
        var back = new Snapshot();
        var buffer = new byte[64 * 1024];
        void Check()
        {
            server.Update(world);
            for (int t = 0; t < 2; t++)
            {
                sent.Capture(world, teams[t], wire);
                var w = new BitWriter(buffer);
                Assert.That(sent.Write(w), Is.True);
                Assert.That(back.TryRead(new BitReader(buffer, w.ByteCount), wire), Is.True);
                Assert.That(views[t].Update(back), Is.True);
                AssertSameNews(views[t].News, server, teams[t], $"tick {world.Tick}, {teams[t]}");
            }
        }

        while (world.Crown!.Status == CrownStatus.Absent)
        {
            session.Match.Step();
            Check();
        }
        world.Commands.Enqueue(Command.Claim(hero.Id)); // once it lies on the dais
        for (int i = 0; i < 3000 && world.Crown!.Status != CrownStatus.Carried; i++)
        {
            session.Match.Step();
            // Sight is judged every few ticks: until it is again, the enemy has not heard who wears it.
            while (world.Crown!.Status == CrownStatus.Carried && !world.CanSee(TeamId.Team2, hero) && i++ < 3000) session.Match.Step();
            Check();
        }
        Assert.That((world.Crown!.Status, world.Crown.Carrier), Is.EqualTo((CrownStatus.Carried, hero.Id)));
        world.Commands.Enqueue(Command.Move(hero.Id, hero.Position + new Vec2(-6, 0)));
        for (int i = 0; i < 60; i++)
        {
            session.Match.Step();
            Check();
        }
        Assert.That(views[1].News.CrownPosition, Is.EqualTo(Quantize.Point(hero.Position)), "the enemy sees the Crowned one walk");

        int pit = -1;
        while (pit < 0 && world.Tick < 20_000) // the Gaoler appears at 10:00
        {
            session.Match.Step();
            for (int c = 0; c < world.Camps.Count; c++)
                if (world.Camps[c].Id.StartsWith("gaoler.", StringComparison.Ordinal) && CampSystem.AnyAlive(world, world.Camps[c])) pit = c;
        }
        Assert.That(pit, Is.GreaterThanOrEqualTo(0));
        Assert.That(world.Units.TryGet(world.Camps[pit].Members[0], out Unit? gaoler), Is.True);
        world.Combat.Deal(hero, gaoler!, DamageType.True, 1e7f);
        session.Match.Step();
        Check();
        Assert.That(world.Boons!.Gaolers(TeamId.Team1), Is.EqualTo(1), "the Gaoler fell to Team1");
        Assert.That((views[1].News.Boons(TeamId.Team1).Gaolers, views[1].News.Boons(TeamId.Team1).UntilLast), Is.EqualTo((1, world.Tick + 180 * SimInfo.TicksPerSecond)));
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
