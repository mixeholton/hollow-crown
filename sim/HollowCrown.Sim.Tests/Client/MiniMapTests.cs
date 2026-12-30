using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Tests.Core;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M6 HUD (e): what the minimap shows, from snapshots alone.</summary>
public class MiniMapTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    /// <summary>A match of Medium bots, and one team's minimap of it.</summary>
    private sealed class Match
    {
        public readonly MatchSession Session;
        public readonly BotDriver Driver;
        public readonly ClientMatchView View;
        public readonly MiniMap Map;
        public readonly TeamId Team;
        private readonly WireContent _wire;
        private readonly Snapshot _snapshot = new Snapshot();

        public Match(GameContent content, MatchConfig config, TeamId team)
        {
            Session = MatchFactory.Create(content, config);
            Driver = new BotDriver(Session.World, BotMatch.Utilities(Session, content, config));
            _wire = new WireContent(content);
            View = new ClientMatchView(content, _wire, team);
            Map = new MiniMap(content.Map, new UnitLooks(content, _wire));
            Team = team;
        }

        public World World => Session.World;
        public Unit Me => (Team == TeamId.Team1 ? Session.Team1 : Session.Team2)[0];

        public void Step(bool bots = true)
        {
            if (bots) Driver.Think();
            Session.Match.Step();
        }

        public void Update()
        {
            _snapshot.Capture(World, Team, _wire);
            Assert.That(View.Update(_snapshot), Is.True);
            Map.Update(View, Me.Id);
        }

        public Dictionary<UnitId, MapDot> Dots() => Enumerable.Range(0, Map.Count).ToDictionary(i => Map[i].Id, i => Map[i]);
    }

    /// <summary>
    /// Eight minutes of a 5v5 as Team 2 has it, against the world: a mark for each living unit it can see, each standing
    /// structure, and each enemy Claimant seen in the last six seconds and not seen to fall; no other, and in order.
    /// </summary>
    [Test]
    public void In_a_match_it_marks_what_the_team_knows_and_no_more()
    {
        var match = new Match(Content, Lineups.Draw(5, 9), TeamId.Team2);
        var lastSeen = new Dictionary<UnitId, (long Tick, Vec2 At)>();
        int remembered = 0, forgotten = 0, monsters = 0, levies = 0, hiddenEnemies = 0, inTheFog = 0;
        while (match.World.Tick < 8 * 60 * 30)
        {
            match.Step();
            if (match.World.Tick % 5 != 0) continue;
            match.Update();
            long tick = match.World.Tick;
            Dictionary<UnitId, MapDot> dots = match.Dots(); // throws for two of one unit
            int expected = 0;
            foreach (Unit u in match.World.Units)
            {
                bool enemyClaimant = u.Role == UnitRole.Claimant && u.Team == TeamId.Team1, sees = match.World.CanSee(TeamId.Team2, u);
                if (enemyClaimant && sees)
                {
                    if (u.IsDead) lastSeen.Remove(u.Id);
                    else lastSeen[u.Id] = (tick, Quantize.Point(u.Position));
                }
                bool memory = enemyClaimant && !sees && lastSeen.TryGetValue(u.Id, out (long Tick, Vec2 At) seen) && tick - seen.Tick <= MiniMap.RememberTicks;
                if (enemyClaimant && !sees && !memory && lastSeen.ContainsKey(u.Id)) forgotten++;
                CampState? pit = match.World.Camps.Find(c => c.Great != GreatMonster.None && c.Members[0] == u.Id);
                bool shown = memory || (!u.IsDead && (sees || u.Role == UnitRole.Structure || pit != null));
                Assert.That(dots.ContainsKey(u.Id), Is.EqualTo(shown), $"tick {tick}: {u.Id} {u.Archetype}, sees {sees}, dead {u.IsDead}");
                if (!shown)
                {
                    if (!u.IsDead) hiddenEnemies++;
                    continue;
                }
                expected++;
                MapDot d = dots[u.Id];
                Assert.That(d.Remembered, Is.EqualTo(memory));
                Assert.That(d.Great, Is.EqualTo(pit?.Great ?? GreatMonster.None));
                if (pit != null && !sees) inTheFog++;
                Assert.That(d.Position, Is.EqualTo(pit != null && !sees ? pit.Position : memory ? lastSeen[u.Id].At : Quantize.Point(u.Position)));
                Assert.That(d.Side, Is.EqualTo(u == match.Me ? BarSide.Own : u.Team == TeamId.Team2 ? BarSide.Ally : u.Team == TeamId.Neutral ? BarSide.Neutral : BarSide.Enemy));
                Assert.That(d.Kind, Is.EqualTo(u.Role == UnitRole.Claimant ? UnitKind.Claimant : u.Role == UnitRole.Structure ? UnitKind.Structure : u.Role == UnitRole.Device ? UnitKind.Device
                    : u.Team == TeamId.Neutral || u.Brain.Kind == BrainKind.Knight ? UnitKind.Monster : UnitKind.Levy));
                Assert.That(d.Radius, Is.EqualTo(pit != null ? MiniMap.GreatRadius : u.Radius).Within(1e-6f), u.Archetype);
                if (memory) remembered++;
                if (d.Kind == UnitKind.Monster) monsters++;
                if (d.Kind == UnitKind.Levy) levies++;
            }
            Assert.That(match.Map.Count, Is.EqualTo(expected));
            int before = 0;
            for (int i = 0; i < match.Map.Count; i++)
            {
                MapDot d = match.Map[i];
                int order = d.Kind switch { UnitKind.Structure => 0, UnitKind.Monster => 1, UnitKind.Levy or UnitKind.Device => 2, _ => d.Side == BarSide.Own ? 5 : d.Remembered ? 3 : 4 };
                Assert.That(order, Is.GreaterThanOrEqualTo(before), "the ones that matter on top");
                before = order;
            }
        }
        TestContext.Progress.WriteLine($"remembered {remembered}, forgotten {forgotten}, monsters {monsters}, levies {levies}, enemies not shown {hiddenEnemies}");
        Assert.That(new[] { remembered, forgotten, monsters, levies, hiddenEnemies, inTheFog }, Has.All.GreaterThan(20));
    }

    [Test]
    public void A_Bulwark_that_falls_in_the_fog_leaves_the_map()
    {
        var match = new Match(Content, MatchConfig.Standard(1, 3), TeamId.Team1);
        for (int t = 0; t < 90; t++) match.Step(bots: false);
        match.Update();
        Unit? outer = null;
        foreach (Unit u in match.World.Units)
            if (u.Team == TeamId.Team2 && u.Role == UnitRole.Structure && !u.IsInvulnerable && !match.World.CanSee(TeamId.Team1, u)) outer ??= u;
        Assert.That(match.Dots()[outer!.Id].Side, Is.EqualTo(BarSide.Enemy), "known from the map, never seen");
        match.World.Combat.Deal(match.Me, outer, DamageType.True, 1e7f);
        for (int t = 0; t < 3; t++) match.Step(bots: false);
        Assert.That((outer.IsDead, match.World.CanSee(TeamId.Team1, outer)), Is.EqualTo((true, false)));
        match.Update();
        Assert.That(match.Dots().ContainsKey(outer.Id), Is.False);
    }

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void Both_ends_of_the_own_passages_are_on_it_while_they_are_open(TeamId team)
    {
        var match = new Match(Content, MatchConfig.Standard(1, 3), team);
        match.Step(bots: false);
        match.Update();
        var own = Content.Map.Passages.Where(p => p.Team == team).ToArray();
        Assert.That(match.Map.Doors.ToArray(), Is.EqualTo(new[] { own[0].Door, own[0].Exit, own[1].Door, own[1].Exit }));
        for (int tier = 1; tier <= 2; tier++)
        {
            foreach (Unit u in match.World.Units)
                if (u.Team == team && u.Brain.Kind == BrainKind.Bulwark && u.Brain.Lane?.Id == own[0].Lane && u.Brain.Tier == tier) match.World.Combat.Deal(null, u, DamageType.True, 1e7f);
            for (int t = 0; t < 3; t++) match.Step(bots: false);
            match.Update();
            Assert.That(match.Map.Doors.ToArray(), Is.EqualTo(tier == 1 ? new[] { own[0].Door, own[0].Exit, own[1].Door, own[1].Exit } : new[] { own[1].Door, own[1].Exit }));
        }
    }

    [Test]
    public void The_Crown_is_on_it_while_it_lies_and_while_it_is_worn()
    {
        GameContent content = GameContent.Load(p => p == "objectives/crown.json" ? """
            { "schema": 1, "spawnSeconds": 2, "channelSeconds": 3, "claimRange": 2.5, "carrierMoveSpeed": -0.1,
              "auraClaimantPower": 0.1, "auraLevyMoveSpeed": 0.15 }
            """ : MatchFactoryTests.Read(p));
        foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
        {
            var match = new Match(content, MatchConfig.Standard(1, 3), team);
            match.Step(bots: false);
            match.Update();
            Assert.That(match.Map.Crown, Is.Null, "not up yet");
            while (match.World.Crown!.Status == CrownStatus.Absent) match.Step(bots: false);
            match.Update();
            Assert.That(match.Map.Crown, Is.EqualTo(Quantize.Point(match.World.Crown.Position)));
            Unit wearer = match.Session.Team1[0];
            match.World.Commands.Enqueue(Command.Claim(wearer.Id));
            for (int t = 0; t < 3000 && match.World.Crown.Status != CrownStatus.Carried; t++) match.Step(bots: false);
            match.World.Commands.Enqueue(Command.Move(wearer.Id, wearer.Position + new Vec2(-6, 0)));
            for (int t = 0; t < 60; t++) match.Step(bots: false);
            match.Update();
            Assert.That(match.World.Crown.Status, Is.EqualTo(CrownStatus.Carried));
            Assert.That(match.Map.Crown, Is.EqualTo(Quantize.Point(wearer.Position)), $"{team} sees who wears it, and where");
        }
    }

    [Test]
    public void Places_on_it_and_on_the_ground_are_each_others()
    {
        var map = new MiniMap(Content.Map, new UnitLooks(Content, new WireContent(Content)));
        float w = Content.Map.Width, h = Content.Map.Height;
        Assert.That(map.ToMap(new Vec2(0f, h)), Is.EqualTo(new Vec2(0f, 0f)), "north west, top left");
        Assert.That(map.ToMap(new Vec2(w, 0f)), Is.EqualTo(new Vec2(1f, 1f)));
        Assert.That(map.ToGround(new Vec2(0.25f, 0.25f)), Is.EqualTo(new Vec2(w * 0.25f, h * 0.75f)));
        foreach (Vec2 p in new[] { new Vec2(12f, 90f), new Vec2(80f, 55f), new Vec2(155f, 3f) })
            Assert.That(Vec2.Distance(map.ToGround(map.ToMap(p)), p), Is.LessThan(1e-3f));
        Assert.That(map.ToGround(new Vec2(-1f, 2f)), Is.EqualTo(new Vec2(0f, 0f)), "off it, the nearest place on it");
        Assert.That(map.ToGround(new Vec2(3f, -1f)), Is.EqualTo(new Vec2(w, h)));
    }

    /// <summary>In a running client, over the server: the minimap is that of the newest snapshot, the own Claimant marked.</summary>
    [Test]
    public void The_client_keeps_it_from_its_snapshots()
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, new ServerOptions());
        loop.Server = server;
        var link = new ClientLink(Content, loop.Join(TeamId.Team1, 0));
        Assert.That(link.Map.Count, Is.Zero);
        double time = 0;
        for (int tick = 0; tick < 300; tick++, time += 1.0 / 30)
        {
            loop.Pump();
            link.Frame(time);
            if (link.Snapshots > 0)
            {
                MapDot last = link.Map[link.Map.Count - 1];
                Assert.That((last.Id, last.Side), Is.EqualTo((link.Session.Claimant, BarSide.Own)));
            }
            server.Tick();
        }
        Assert.That(link.Snapshots, Is.GreaterThan(200));
        MiniMap map = link.Map;
        long bytes = Allocations.Fewest(() => map.Update(link.View, link.Session.Claimant));
        Assert.That(bytes, Is.Zero);
    }
}
