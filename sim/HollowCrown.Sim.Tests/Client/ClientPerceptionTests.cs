using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

public class ClientPerceptionTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);

    private readonly byte[] _buffer = new byte[64 * 1024];

    private Snapshot Received(World world, TeamId team, Snapshot sent, Snapshot back)
    {
        sent.Capture(world, team, Wire);
        var writer = new BitWriter(_buffer);
        Assert.That(sent.Write(writer), Is.True);
        Assert.That(back.TryRead(new BitReader(_buffer, writer.ByteCount), Wire), Is.True);
        return back;
    }

    /// <summary>
    /// The server's TeamPerception is the reference. Every tick of a Medium 5v5, for both teams, the perception a
    /// client fills from its snapshots lists the same units in the same order, each the same to the wire's precision;
    /// a Claimant's attack range only without the modifiers no player sees as a number.
    /// </summary>
    [TestCase(9_000, 4UL)]
    [TestCase(36_000, 5UL, Category = "FullMatch")]
    public void From_snapshots_alone_a_client_perceives_what_the_server_perceives(int ticks, ulong seed)
    {
        var match = new LiveMatch(seed);
        TeamId[] teams = { TeamId.Team1, TeamId.Team2 };
        var views = new ClientMatchView[2];
        var clients = new ClientPerception[2];
        var servers = new TeamPerception[2];
        var backs = new Snapshot[2];
        for (int t = 0; t < 2; t++)
        {
            views[t] = new ClientMatchView(Content, Wire, teams[t]);
            clients[t] = new ClientPerception(Content, Wire, teams[t]);
            servers[t] = new TeamPerception(teams[t], MatchFactory.UnitCapacity);
            backs[t] = new Snapshot();
        }
        var sent = new Snapshot();
        int compared = 0, rangeAdded = 0, foggedProtected = 0, foggedUnprotected = 0;
        while (match.World.Tick < ticks && !match.World.IsOver)
        {
            match.Step();
            if (match.World.Tick % 900 == 0) // whoever plays, there are rods to tell from other devices
                foreach (Unit by in new[] { match.Session.Team1[0], match.Session.Team2[0] })
                    foreach (IEffect effect in Content.Abilities.Get("emeric.rod").Effects) effect.Apply(new EffectContext(match.World, by, 1, by.Position, null));
            for (int t = 0; t < 2; t++)
            {
                TeamPerception server = servers[t];
                server.Update(match.World);
                Assert.That(views[t].Update(Received(match.World, teams[t], sent, backs[t])), Is.True);
                clients[t].Fill(views[t]);
                TeamPerception client = clients[t].Perception;
                Assert.That((client.Team, client.Tick, client.Count), Is.EqualTo((server.Team, server.Tick, server.Count)), $"tick {server.Tick}, {teams[t]}");
                for (int i = 0; i < server.Count; i++)
                {
                    Sighting s = server[i], c = client[i];
                    string what = $"tick {server.Tick}, {teams[t]}: {s.Id} ({s.Role}, {s.Brain}, {s.Team})";
                    Assert.That((c.Id, c.Team, c.Role, c.Brain, c.Visible, c.SeenAtTick, c.IsInvulnerable),
                        Is.EqualTo((s.Id, s.Team, s.Role, s.Brain, s.Visible, s.SeenAtTick, s.IsInvulnerable)), what);
                    Assert.That(c.Lane, Is.SameAs(s.Lane), what);
                    Assert.That((c.Position, c.Health, c.MaxHealth, c.Radius),
                        Is.EqualTo((Quantize.Point(s.Position), (float)Quantize.ToWhole(s.Health), (float)Quantize.ToWhole(s.MaxHealth), s.Radius)), what);
                    Assert.That(c.Device, Is.SameAs(s.Device), what);
                    Assert.That(c.Summon, Is.EqualTo(s.Summon), what);
                    if (s.Role == UnitRole.Claimant) Assert.That(c.Level, Is.EqualTo(s.Level), what);
                    else Assert.That(c.Level, Is.EqualTo(1), what);
                    if (s.Role != UnitRole.Claimant) Assert.That(c.AttackRange, Is.EqualTo(s.AttackRange), what);
                    else if (c.AttackRange != s.AttackRange)
                    {
                        Assert.That(c.AttackRange, Is.LessThan(s.AttackRange), $"{what}: only what a modifier adds is missing");
                        rangeAdded++;
                    }
                    if (!s.Visible && s.Role == UnitRole.Structure)
                    {
                        if (s.IsInvulnerable) foggedProtected++;
                        else foggedUnprotected++;
                    }
                    compared++;
                }
            }
        }
        TestContext.Progress.WriteLine($"{compared:N0} sightings compared; claimant range short of a modifier {rangeAdded:N0}; fogged structures protected {foggedProtected:N0}, not {foggedUnprotected:N0}");
        Assert.That(Math.Min(foggedProtected, foggedUnprotected), Is.GreaterThan(100), "fogged structures both protected and not");
    }

    /// <summary>
    /// A lane of the enemy's broken far out of sight, one Bulwark at a time: the view learns each one's protection
    /// from the news (who stands), as the server's perception reads it from the world, down to the Throne's.
    /// </summary>
    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void Protection_out_of_sight_follows_the_news(TeamId viewer)
    {
        TeamId foe = viewer == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1;
        var (session, _) = BotMatchTests.Seat(5, seed: 4);
        World world = session.World;
        var view = new ClientMatchView(Content, Wire, viewer);
        var client = new ClientPerception(Content, Wire, viewer);
        var server = new TeamPerception(viewer, MatchFactory.UnitCapacity);
        var sent = new Snapshot();
        var back = new Snapshot();
        var lane = new System.Collections.Generic.List<Unit>();
        Unit? throne = null;
        foreach (Unit u in world.Units)
        {
            if (u.Team != foe) continue;
            if (u.Brain.Kind == BrainKind.Throne) throne = u;
            if (u.Brain.Kind == BrainKind.Bulwark && (u.Brain.Lane == null || ReferenceEquals(u.Brain.Lane, Content.Map.Lanes[0]))) lane.Add(u);
        }
        lane.Sort((x, y) => x.Brain.Tier.CompareTo(y.Brain.Tier));
        Assert.That(lane.Count, Is.EqualTo(5), "a lane and the Throne's guards");
        int flips = 0;
        void Check(string what)
        {
            session.Match.Step(); // the rules update protection, the news who stands
            server.Update(world);
            Assert.That(view.Update(Received(world, viewer, sent, back)), Is.True);
            client.Fill(view);
            Assert.That(client.Perception.Count, Is.EqualTo(server.Count), what);
            for (int i = 0; i < server.Count; i++)
            {
                if (server[i].Team != foe || server[i].Role != UnitRole.Structure) continue;
                Assert.That(server[i].Visible, Is.False, $"{what}: out of sight");
                Assert.That(client.Perception[i].IsInvulnerable, Is.EqualTo(server[i].IsInvulnerable), $"{what}: {server[i].Id}");
            }
        }
        Check("at the start");
        Assert.That(throne!.IsInvulnerable && lane[1].IsInvulnerable, Is.True, "the inner Bulwark and the Throne start protected");
        foreach (Unit bulwark in lane)
        {
            world.Combat.Deal(null, bulwark, global::HollowCrown.Sim.Combat.DamageType.True, 1e7f);
            Check($"tier {bulwark.Brain.Tier} down");
            flips++;
        }
        Assert.That(throne.IsInvulnerable, Is.True, "the knight still stands");
        Assert.That(world.Units.TryGet(world.Knights[(int)foe - 1].Unit, out Unit? knight), Is.True);
        world.Combat.Deal(null, knight!, global::HollowCrown.Sim.Combat.DamageType.True, 1e7f);
        Check("the knight down");
        Assert.That(throne.IsInvulnerable, Is.False, "a whole lane, both guards and the knight down: the Throne is open");
        Assert.That(flips, Is.EqualTo(lane.Count));
    }

    [Test]
    public void Filling_allocates_nothing_and_refuses_another_teams_view()
    {
        var match = new LiveMatch(4);
        var view = new ClientMatchView(Content, Wire, TeamId.Team1);
        var client = new ClientPerception(Content, Wire, TeamId.Team1);
        var sent = new Snapshot();
        var back = new Snapshot();
        for (int i = 0; i < 100; i++)
        {
            match.Step();
            view.Update(Received(match.World, TeamId.Team1, sent, back));
            client.Fill(view);
        }
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) client.Fill(view);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
        Assert.Throws<ArgumentException>(() => client.Fill(new ClientMatchView(Content, Wire, TeamId.Team2)));
        Assert.Throws<ArgumentNullException>(() => client.Fill(null!));
    }

    [Test]
    public void Sightings_go_in_slot_order()
    {
        var perception = new TeamPerception(TeamId.Team1, 8);
        Sighting At(int slot) => new Sighting(new UnitId(slot, 1), TeamId.Team1, UnitRole.Claimant, BrainKind.None, null, Vec2.Zero,
            0.5f, 1f, 1f, 1f, false, 1, true, 0);
        perception.Begin(7);
        perception.Append(At(2));
        Assert.Throws<ArgumentException>(() => perception.Append(At(2)));
        Assert.Throws<ArgumentException>(() => perception.Append(At(1)));
        perception.Append(At(3));
        Assert.That((perception.Tick, perception.Count, perception[1].Id.Index), Is.EqualTo((7L, 2, 3)));
        for (int slot = 4; slot < 10; slot++) perception.Append(At(slot));
        Assert.Throws<InvalidOperationException>(() => perception.Append(At(10)), "no more than it has room for");
    }

    /// <summary>A Claimant's attack range at its level, the way its stats grow (none grows it today: this content does).</summary>
    [Test]
    public void A_Claimants_range_is_its_own_at_its_level()
    {
        GameContent content = GameContent.Load(p => p == "claimants/claimants.json"
            ? MatchFactoryTests.Read(p).Replace("\"attackRange\": [5.5, 0]", "\"attackRange\": [5.5, 0.25]")
            : MatchFactoryTests.Read(p));
        var wire = new WireContent(content);
        MatchSession session = MatchFactory.Create(content, MatchConfig.Standard(1, 3));
        Unit quill = session.Team2[0];
        global::HollowCrown.Sim.Economy.EconomySystem.GrantExperience(quill, global::HollowCrown.Sim.Economy.Progression.TotalExperienceFor(7));
        session.Match.Step();
        var view = new ClientMatchView(content, wire, TeamId.Team2);
        var client = new ClientPerception(content, wire, TeamId.Team2);
        var sent = new Snapshot();
        sent.Capture(session.World, TeamId.Team2, wire);
        var writer = new BitWriter(_buffer);
        Assert.That(sent.Write(writer), Is.True);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(_buffer, writer.ByteCount), wire), Is.True);
        Assert.That(view.Update(back), Is.True);
        client.Fill(view);
        int at = -1;
        for (int i = 0; i < client.Perception.Count; i++) if (client.Perception[i].Id == quill.Id) at = i;
        Assert.That(quill.Stats.Level, Is.EqualTo(7));
        Assert.That(client.Perception[at].AttackRange, Is.EqualTo(quill.Stats.Get(StatId.AttackRange)).And.EqualTo(5.5f + 6 * 0.25f));
    }
}
