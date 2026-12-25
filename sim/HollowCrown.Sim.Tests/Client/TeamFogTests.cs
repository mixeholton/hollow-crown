using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Core;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M6 HUD (e2): the client's own fog against the server's, and the lanterns and darkness it needs on the wire.</summary>
public class TeamFogTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);
    private static TeamFog Fog() => new TeamFog(Content.Map, new UnitLooks(Content, Wire));

    /// <summary>A snapshot as the client gets it: written and read back.</summary>
    private static Snapshot Sent(World world, TeamId team)
    {
        var sent = new Snapshot();
        sent.Capture(world, team, Wire);
        var buffer = new byte[64 * 1024];
        var w = new BitWriter(buffer);
        Assert.That(sent.Write(w), Is.True);
        var got = new Snapshot();
        Assert.That(got.TryRead(new BitReader(buffer, w.ByteCount), Wire), Is.True);
        Assert.That(got.ContentEquals(sent), Is.True);
        return got;
    }

    private static int Differences(TeamFog fog, World world, TeamId team)
    {
        int differ = 0;
        for (int row = 0; row < fog.Rows; row++)
            for (int col = 0; col < fog.Columns; col++)
                if (fog.Sees(col, row) != world.Vision!.Sees(team, col, row)) differ++;
        return differ;
    }

    /// <summary>
    /// Six minutes of a Medium 5v5, both teams: at each rebuild of the server's fog the client's shows the same cells,
    /// but for the few that a unit within a centimetre of a cell's edge moves.
    /// </summary>
    [Test]
    public void In_a_match_it_is_the_fog_the_server_has()
    {
        var live = new LiveMatch(4);
        World world = live.World;
        TeamId[] teams = { TeamId.Team1, TeamId.Team2 };
        TeamFog[] fogs = { Fog(), Fog() };
        long cells = 0, differ = 0, seen = 0;
        int exact = 0, rebuilds = 0, lanterns = 0, dimmed = 0;
        while (world.Tick < 6 * 1800)
        {
            if (world.Tick is 4 * 1800 or 5 * 1800) // the bots may not cast a darkness in these minutes
                foreach (Unit u in live.Session.Team1.Concat(live.Session.Team2)) u.Statuses.Add(StatusKind.Nearsight, default, u.Id, world.Tick, 150, 0.6f);
            live.Step();
            bool rebuilt = world.Tick % VisionSystem.UpdateTicks == 1;
            for (int t = 0; t < 2; t++)
            {
                if (!rebuilt && world.Tick % 30 != 0) continue;
                Snapshot s = Sent(world, teams[t]);
                bool updated = fogs[t].Update(s);
                Assert.That(updated, Is.EqualTo(rebuilt), "when the server does, and not between");
                if (!rebuilt || world.Tick % 15 != 1) continue;
                int d = Differences(fogs[t], world, teams[t]);
                rebuilds++;
                if (d == 0) exact++;
                differ += d;
                cells += fogs[t].Columns * fogs[t].Rows;
                for (int row = 0; row < fogs[t].Rows; row += 5)
                    for (int col = 0; col < fogs[t].Columns; col += 5)
                        if (fogs[t].Sees(col, row)) seen++;
                lanterns += s.LanternCount;
                for (int i = 0; i < s.Count; i++)
                    if (s[i].Team == teams[t] && s[i].Dim > 0) dimmed++;
            }
        }
        TestContext.Progress.WriteLine($"{exact} of {rebuilds} exact, {differ} of {cells} cells differ; lanterns {lanterns}, dimmed {dimmed}, seen {seen * 25.0 / cells:P1}");
        Assert.That(exact, Is.GreaterThan(rebuilds * 0.7));
        Assert.That(differ, Is.LessThan(cells * 0.0005));
        Assert.That(seen, Is.GreaterThan(0));
        Assert.That(new[] { lanterns, dimmed }, Has.All.GreaterThan(0), "both matter here, or this proves less than it says");
    }

    [Test]
    public void A_lantern_lights_its_own_teams_fog_until_it_burns_out_and_is_no_news_to_the_other()
    {
        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        World world = session.World;
        var at = new Vec2(80.5f, 55.5f);
        TeamFog own = Fog(), other = Fog();
        Assert.That(own.Sees(at), Is.False, "nothing before the first snapshot");
        session.Match.Step();
        own.Update(Sent(world, TeamId.Team1));
        other.Update(Sent(world, TeamId.Team2));
        Assert.That((own.Sees(at), other.Sees(at)), Is.EqualTo((false, false)));
        world.Lanterns.Add(TeamId.Team1, at, 7f, world.Tick + 30);
        world.Lanterns.Add(TeamId.Team1, new Vec2(own.Columns - 0.5f, 50.5f), 3f, world.Tick + 30); // against the east edge
        for (int i = 0; i < 3; i++) session.Match.Step();
        Snapshot mine = Sent(world, TeamId.Team1), theirs = Sent(world, TeamId.Team2);
        Assert.That((mine.LanternCount, theirs.LanternCount), Is.EqualTo((2, 0)));
        Assert.That((mine.Lantern(0).Center, mine.Lantern(0).RadiusCm), Is.EqualTo((Quantize.Point(at), 700)));
        own.Update(mine);
        other.Update(theirs);
        Assert.That((own.Sees(at), other.Sees(at)), Is.EqualTo((true, false)));
        Assert.That(own.Sees(at + new Vec2(200f, 0f)) || own.Sees(-1, 0) || own.Sees(0, own.Rows), Is.False, "off the map there is nothing to see");
        Assert.That((own.Sees(own.Columns - 1, 50), own.Sees(-1, 51)), Is.EqualTo((true, false)), "nor does a row run on into the next");
        Assert.That(Differences(own, world, TeamId.Team1), Is.Zero);
        for (int i = 0; i < 30; i++) session.Match.Step();
        own.Update(Sent(world, TeamId.Team1));
        Assert.That(own.Sees(at), Is.False);
        Assert.That(Differences(own, world, TeamId.Team1), Is.Zero);
        Assert.That(mine.TryRead(new BitReader(new byte[1], 1), Wire), Is.False);
        Assert.That(mine.LanternCount, Is.Zero, "a refused read keeps none");
    }

    /// <summary>Soot and a curtain by the lane: both sides' fog is the server's, cell for cell, while they are there and after.</summary>
    [Test]
    public void Soot_and_curtains_blind_the_client_as_they_blind_the_server()
    {
        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        World world = session.World;
        Unit me = session.Team1[0], foe = session.Team2[0];
        (me.Position, foe.Position) = (new Vec2(104f, 64f), new Vec2(112f, 64f));
        void Do(string ability, Vec2 at)
        {
            foreach (global::HollowCrown.Sim.Abilities.IEffect effect in Content.Abilities.Get(ability).Effects)
                effect.Apply(new global::HollowCrown.Sim.Abilities.EffectContext(world, me, 1, at, me));
        }
        void Same(string when)
        {
            for (int t = 0; t < 3; t++) session.Match.Step();
            foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
            {
                TeamFog fog = Fog();
                fog.Update(Sent(world, team));
                int wrong = 0;
                for (int row = 45; row < 85; row++)
                    for (int column = 85; column < 130; column++)
                    {
                        var at = new Vec2(column + 0.5f, row + 0.5f);
                        if (fog.Sees(at) != world.Vision!.Sees(team, at)) wrong++;
                    }
                Assert.That(wrong, Is.Zero, $"{when}, {team}");
            }
        }
        Same("before");
        bool seen = world.CanSee(TeamId.Team2, me);
        Do("corvin.soot", me.Position);
        Same("soot");
        Assert.That((seen, world.CanSee(TeamId.Team2, me)), Is.EqualTo((true, false)));
        for (int t = 0; t < 120; t++) session.Match.Step();
        (me.Position, foe.Position) = (new Vec2(104f, 64f), new Vec2(112f, 64f));
        Same("after");
        Assert.That(world.CanSee(TeamId.Team2, me), Is.True);
        Do("edith.curtain", new Vec2(108f, 64f));
        Same("a curtain");
        Assert.That(world.CanSee(TeamId.Team2, me), Is.False);
    }

    [Test]
    public void In_the_dark_a_unit_lights_less_and_fallen_nothing()
    {
        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        World world = session.World;
        Unit me = session.Team1[0];
        TeamFog fog = Fog();
        session.Match.Step();
        fog.Update(Sent(world, TeamId.Team1));
        int Lit()
        {
            int lit = 0;
            for (int row = 49; row < 81; row++)
                for (int col = 94; col < 128; col++)
                    if (fog.Sees(col, row)) lit++;
            return lit;
        }
        int others = Lit(); // a Bulwark's light reaches in
        me.Position = new Vec2(110.5f, 64.5f);
        for (int i = 0; i < 3; i++) session.Match.Step();
        fog.Update(Sent(world, TeamId.Team1));
        int light = Lit();
        Assert.That(light, Is.GreaterThan(others + 200));
        me.Statuses.Add(StatusKind.Nearsight, default, me.Id, world.Tick, 4, 0.7f);
        for (int i = 0; i < 3; i++) session.Match.Step();
        Snapshot dark = Sent(world, TeamId.Team1);
        Assert.That(Enumerable.Range(0, dark.Count).Single(i => dark[i].Id == me.Id) is int at && dark[at].Dim == 70, Is.True);
        fog.Update(dark);
        Assert.That(Lit(), Is.InRange(others + 1, others + (light - others) / 4));
        Assert.That(Differences(fog, world, TeamId.Team1), Is.Zero);
        for (int i = 0; i < 3; i++) session.Match.Step();
        fog.Update(Sent(world, TeamId.Team1));
        Assert.That(Lit(), Is.EqualTo(light), "it has passed");
        world.Combat.Deal(session.Team2[0], me, HollowCrown.Sim.Combat.DamageType.True, 1e7f);
        for (int i = 0; i < 3; i++) session.Match.Step();
        Assert.That(me.IsDead, Is.True);
        fog.Update(Sent(world, TeamId.Team1));
        Assert.That(Lit(), Is.EqualTo(others));
    }

    /// <summary>What the delta carries: a lantern lit, unchanged and gone; a darkness that deepens under the same status.</summary>
    [Test]
    public void Lanterns_and_darkness_cross_a_delta_and_cost_a_bit_while_they_stand()
    {
        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        World world = session.World;
        Unit me = session.Team1[0];
        var buffer = new byte[64 * 1024];
        var w = new BitWriter(buffer);
        Snapshot last = Sent(world, TeamId.Team1);
        int Cross(Action<Snapshot> check)
        {
            session.Match.Step();
            Snapshot now = Sent(world, TeamId.Team1), back = new Snapshot();
            w.Reset();
            Assert.That(now.WriteDelta(w, last), Is.True);
            Assert.That(back.TryReadDelta(new BitReader(buffer, w.ByteCount), last, Wire), Is.True);
            Assert.That(back.ContentEquals(now), Is.True);
            check(back);
            last = back;
            return w.ByteCount;
        }
        int Dim(Snapshot s) => s[s.Private(0).View].Dim;
        Cross(s => Assert.That((s.LanternCount, Dim(s)), Is.EqualTo((0, 0))));
        int quiet = Cross(_ => { });
        world.Lanterns.Add(TeamId.Team1, new Vec2(110f, 64f), 7f, world.Tick + 5);
        int lit = Cross(s => Assert.That(s.LanternCount, Is.EqualTo(1)));
        Assert.That(lit, Is.GreaterThan(quiet));
        Assert.That(Cross(s => Assert.That(s.Lantern(0).RadiusCm, Is.EqualTo(700))), Is.LessThan(lit), "standing, it is one bit");
        world.Lanterns.Add(TeamId.Team1, new Vec2(120f, 64f), 6f, world.Tick + 9);
        Cross(s => Assert.That((s.LanternCount, s.Lantern(1).RadiusCm), Is.EqualTo((2, 600))));
        for (int i = 0; i < 4; i++) Cross(_ => { });
        Assert.That((last.LanternCount, last.Lantern(0).RadiusCm), Is.EqualTo((1, 600)), "the first burnt out");
        me.Statuses.Add(StatusKind.Nearsight, default, me.Id, world.Tick, 60, 0.7f);
        Cross(s => Assert.That(Dim(s), Is.EqualTo(70)));
        me.Statuses.Add(StatusKind.Nearsight, default, me.Id, world.Tick, 5, 0.9f);
        Cross(s => Assert.That(Dim(s), Is.EqualTo(90)));
        for (int i = 0; i < 6; i++) Cross(_ => { });
        Assert.That(Dim(last), Is.EqualTo(70), "the shorter one has passed");

        // One burns out as the next is lit: as many as before, but another place, then another size.
        world.Lanterns.Add(TeamId.Team1, new Vec2(70f, 50f), 6f, world.Tick + 2);
        Cross(s => Assert.That((s.LanternCount, s.Lantern(0).Center.Y), Is.EqualTo((1, 50f))));
        world.Lanterns.Add(TeamId.Team1, new Vec2(70f, 52f), 6f, world.Tick + 2);
        Cross(s => Assert.That((s.LanternCount, s.Lantern(0).Center.Y), Is.EqualTo((1, 52f))));
        world.Lanterns.Add(TeamId.Team1, new Vec2(70f, 52f), 5f, world.Tick + 2);
        Cross(s => Assert.That((s.LanternCount, s.Lantern(0).RadiusCm), Is.EqualTo((1, 500))));
    }

    /// <summary>In a running client, over the server: its fog follows its snapshots, and rebuilding it allocates nothing.</summary>
    [Test]
    public void The_client_keeps_it_from_its_snapshots()
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, new ServerOptions());
        loop.Server = server;
        var link = new ClientLink(Content, loop.Join(TeamId.Team2, 0));
        double time = 0;
        for (int tick = 0; tick < 300; tick++, time += 1.0 / 30)
        {
            loop.Pump();
            link.Frame(time);
            server.Tick();
        }
        Assert.That(link.Fog.Updates, Is.InRange(90, 101), "ten a second");
        Snapshot latest = link.Session.Latest!;
        for (int i = 0; i < latest.Count; i++)
            if (latest[i].Team == TeamId.Team2 && !latest[i].IsDead) Assert.That(link.Fog.Sees(latest[i].Position), Is.True);
        MatchSession session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        var snapshots = new Snapshot[60];
        for (int i = 0; i < snapshots.Length; i++)
        {
            for (int k = 0; k < 3; k++) session.Match.Step();
            snapshots[i] = Sent(session.World, TeamId.Team1);
        }
        TeamFog fog = Fog();
        int next = 0;
        long bytes = Allocations.Fewest(() => fog.Update(snapshots[next++]));
        Assert.That(bytes, Is.Zero);
        Assert.That(fog.Update(snapshots[0]), Is.False, "only ever forward");
    }
}
