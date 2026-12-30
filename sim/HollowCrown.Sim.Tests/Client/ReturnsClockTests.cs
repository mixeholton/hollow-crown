using System;
using System.Linq;
using System.Text.RegularExpressions;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Tests.Core;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>When what comes back comes back, by its place, as a team may know it (the owner's notes of 2026-12-29).</summary>
public class ReturnsClockTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private sealed class Match
    {
        public readonly MatchSession Session;
        public readonly ReturnsClock Clock;
        private readonly ClientMatchView _view;
        private readonly WireContent _wire;
        private readonly TeamId _team;
        private readonly Snapshot _snapshot = new Snapshot();

        public Match(GameContent content, MatchConfig config, TeamId team)
        {
            Session = MatchFactory.Create(content, config);
            _team = team;
            _wire = new WireContent(content);
            _view = new ClientMatchView(content, _wire, team);
            Clock = new ReturnsClock(content);
        }

        public World World => Session.World;
        public Unit Me => (_team == TeamId.Team1 ? Session.Team1 : Session.Team2)[0];

        public void Update()
        {
            _snapshot.Capture(World, _team, _wire);
            Assert.That(_view.Update(_snapshot), Is.True);
            Clock.Update(_snapshot, _view);
        }

        /// <summary>Steps to a second of the match, telling the clock every sixth tick.</summary>
        public void RunTo(double second)
        {
            for (long until = (long)(second * 30); World.Tick < until;)
            {
                Session.Match.Step();
                if (World.Tick % 6 == 0) Update();
            }
        }

        public CampState Camp(string id) => World.Camps.Find(c => c.Id == id)!;
        public ReturnMark At(Vec2 place) => Marks().Single(m => Vec2.Distance(m.Position, place) < 0.1f);
        public ReturnMark[] Marks() => Enumerable.Range(0, Clock.Count).Select(i => Clock[i]).ToArray();
        public Unit[] Creatures(string camp) => Camp(camp).Members.Select(id => World.Units.TryGet(id, out Unit? u) ? u! : null!).Where(u => u != null).ToArray();
        public void Kill(Unit unit) => World.Combat.Deal(null, unit, DamageType.True, 1e7f);
    }

    private static int Seconds(long until, long tick) => (int)Math.Ceiling((until - tick) / 30.0);

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void At_first_it_counts_down_to_everything_on_both_halves(TeamId team)
    {
        var match = new Match(Content, MatchConfig.Standard(1, 3), team);
        match.RunTo(10);
        ReturnMark[] marks = match.Marks();
        Assert.That(marks.Count(m => m.Kind == ReturnKind.Camp), Is.EqualTo(Content.Map.Camps.Count));
        foreach (CampState camp in match.World.Camps)
        {
            ReturnMark mark = match.At(camp.Position);
            Assert.That((mark.State, mark.Seconds, mark.Side), Is.EqualTo((ReturnState.Waiting, Seconds(camp.NextSpawnTick, match.World.Tick), BarSide.Neutral)), camp.Id);
            Assert.That(mark.Kind, Is.EqualTo(camp.Great switch { GreatMonster.Hound => ReturnKind.Hound, GreatMonster.Gaoler => ReturnKind.Gaoler, _ => ReturnKind.Camp }));
        }
        ReturnMark crown = marks.Single(m => m.Kind == ReturnKind.Crown);
        Assert.That((crown.State, crown.Seconds), Is.EqualTo((ReturnState.Waiting, Seconds(match.World.Crown!.SpawnTick, match.World.Tick))));
        Assert.That(Vec2.Distance(crown.Position, match.World.Crown.Dais), Is.LessThan(0.01f));
        Assert.That(marks.Where(m => m.Kind == ReturnKind.Knight).Select(m => m.State), Is.EqualTo(new[] { ReturnState.There, ReturnState.There }));
        Assert.That(marks.Select(m => m.IsSoon), Has.None.True);
        match.RunTo(74);
        Assert.That(match.Marks().Select(m => m.IsSoon), Has.None.True);
        match.RunTo(75);
        Assert.That(match.Marks().Where(m => m.IsSoon).Select(m => (m.Kind, m.Seconds)).Distinct(), Is.EqualTo(new[] { (ReturnKind.Camp, 15) }));
    }

    [Test]
    public void Once_they_have_come_the_own_half_is_known_and_the_enemy_s_is_not()
    {
        var match = new Match(Content, MatchConfig.Standard(1, 3), TeamId.Team1);
        match.RunTo(95);
        foreach (CampState camp in match.World.Camps.Where(c => c.Great == GreatMonster.None))
            Assert.That(match.At(camp.Position).State, Is.EqualTo(camp.Mirrored ? ReturnState.Unsure : ReturnState.There), camp.Id);
        foreach (string id in new[] { "west_golems", "east_golems" }) match.Kill(match.Creatures(id).Single());
        match.RunTo(100);
        CampState west = match.Camp("west_golems"), east = match.Camp("east_golems");
        Assert.That(west.NextSpawnTick, Is.GreaterThan(0));
        ReturnMark own = match.At(west.Position);
        Assert.That((own.State, own.Seconds), Is.EqualTo((ReturnState.Waiting, Seconds(west.NextSpawnTick, match.World.Tick))));
        Assert.That(match.At(east.Position).State, Is.EqualTo(ReturnState.Unsure), "it fell where nobody of the team saw it");
    }

    /// <summary>The player stands by a camp of the enemy's: what falls before their eyes is counted, and only a whole camp starts the clock.</summary>
    [Test]
    public void Of_the_enemy_s_half_it_knows_what_the_team_saw_fall()
    {
        var match = new Match(Content, MatchConfig.Standard(1, 3), TeamId.Team1);
        CampState camp = match.Camp("east_wolves");
        match.RunTo(89);
        match.Me.Position = camp.Position + new Vec2(-3.5f, 0f);
        match.RunTo(91);
        Assert.That(match.At(camp.Position).State, Is.EqualTo(ReturnState.There), "seen");
        Unit[] wolves = match.Creatures("east_wolves");
        Assert.That(wolves, Has.Length.EqualTo(3));
        match.Kill(wolves[0]);
        match.RunTo(94);
        match.Kill(wolves[1]);
        match.RunTo(97);
        Assert.That(match.At(camp.Position).State, Is.EqualTo(ReturnState.There), "one is left");
        match.Kill(wolves[2]);
        match.RunTo(100);
        ReturnMark mark = match.At(camp.Position);
        Assert.That((mark.State, mark.Seconds), Is.EqualTo((ReturnState.Waiting, Seconds(camp.NextSpawnTick, match.World.Tick))));
        Assert.That(match.Marks().Count(m => m.Kind == ReturnKind.Camp && m.State == ReturnState.Unsure), Is.EqualTo(Content.Map.Camps.Count / 2 - 1), "no other is touched by it");
        match.Me.Position = match.World.Camps.Find(c => c.Id == "west_wolves")!.Position + new Vec2(4f, 0f);
        long back = camp.NextSpawnTick;
        match.RunTo((back - 30) / 30.0);
        Assert.That(match.At(camp.Position).State, Is.EqualTo(ReturnState.Waiting), "counted on out of sight");
        match.RunTo(back / 30.0 + 1);
        Assert.That(match.At(camp.Position).State, Is.EqualTo(ReturnState.Unsure), "it has come, and may be gone again");
    }

    /// <summary>One seen to fall and the rest unseen: the next time, two before one's eyes are not a whole camp of three.</summary>
    [Test]
    public void Those_of_two_spawns_are_not_taken_for_one()
    {
        var match = new Match(Content, MatchConfig.Standard(1, 3), TeamId.Team1);
        CampState camp = match.Camp("east_wolves");
        Vec2 beside = camp.Position + new Vec2(-3.5f, 0f), away = new Vec2(20f, 64f);
        match.RunTo(89);
        match.Me.Position = beside;
        match.RunTo(91);
        match.Kill(match.Creatures("east_wolves")[0]);
        match.RunTo(92);
        match.Me.Position = away;
        match.RunTo(94);
        foreach (Unit wolf in match.Creatures("east_wolves")) match.Kill(wolf);
        match.RunTo(96);
        Assert.That(match.At(camp.Position).State, Is.EqualTo(ReturnState.Unsure));
        match.RunTo(camp.NextSpawnTick / 30.0 + 1);
        match.Me.Position = beside;
        match.RunTo(match.World.Tick / 30.0 + 1);
        Unit[] wolves = match.Creatures("east_wolves");
        Assert.That(wolves, Has.Length.EqualTo(3));
        match.Kill(wolves[0]);
        match.Kill(wolves[1]);
        match.RunTo(match.World.Tick / 30.0 + 1);
        match.Me.Position = away;
        match.RunTo(match.World.Tick / 30.0 + 1);
        Assert.That(match.At(camp.Position).State, Is.EqualTo(ReturnState.Unsure), "the third may live");
        match.Me.Position = beside;
        match.RunTo(match.World.Tick / 30.0 + 1);
        match.Kill(wolves[2]);
        match.RunTo(match.World.Tick / 30.0 + 1);
        ReturnMark mark = match.At(camp.Position);
        Assert.That((mark.State, mark.Seconds), Is.EqualTo((ReturnState.Waiting, Seconds(camp.NextSpawnTick, match.World.Tick))), "now all three of this time have fallen");
    }

    /// <summary>A creature that strayed is its own camp's, the nearest, and a great one is no camp's.</summary>
    [Test]
    public void A_creature_is_counted_for_its_own_camp()
    {
        var match = new Match(Content, MatchConfig.Standard(1, 3), TeamId.Team1);
        CampState flock = match.Camp("east_ravens"), hart = match.Camp("east_orchard_hart");
        Assert.That(Vec2.Distance(flock.Position, hart.Position), Is.InRange(22f, 24f), "the two that lie nearest one another");
        match.RunTo(91);
        Unit raven = match.Creatures("east_ravens")[0];
        raven.Position = flock.Position + (hart.Position - flock.Position) * 0.485f;
        match.Me.Position = raven.Position + new Vec2(1f, 0f);
        match.World.Units.TryGet(hart.Members[0], out Unit? other);
        other!.Position = new Vec2(200f, 100f); // out of the way
        match.RunTo(91.2);
        Assert.That((match.At(flock.Position).State, match.At(hart.Position).State), Is.EqualTo((ReturnState.There, ReturnState.Unsure)));
        var west = new Match(Content, MatchConfig.Standard(1, 3), TeamId.Team2);
        west.RunTo(301);
        west.Me.Position = west.World.Camps.Find(c => c.Great == GreatMonster.Hound)!.Position + new Vec2(4f, 0f);
        west.RunTo(301.4);
        Assert.That(west.Marks().Count(m => m.Kind == ReturnKind.Camp && m.State == ReturnState.Unsure), Is.EqualTo(Content.Map.Camps.Count / 2), "the Hound beside one is no camp's");
    }

    /// <summary>Content without the knight, and a map whose Thrones nobody guards: no mark for one, and none stands there.</summary>
    [TestCase("structures/structures.json", """,\s*\{ "id": "guard\.empty_harness".*?\}""")]
    [TestCase("maps/hollow_court.json", """\{"kind": "Bulwark", "team": "Team[12]", "tier": 4.*?\},\s*""")]
    public void Without_a_knight_none_is_waited_for(string file, string without)
    {
        string json = MatchFactoryTests.Read(file), less = Regex.Replace(json, without, "", RegexOptions.Singleline);
        Assert.That(less, Has.Length.LessThan(json.Length));
        GameContent content = GameContent.Load(p => p == file ? less : MatchFactoryTests.Read(p));
        var match = new Match(content, MatchConfig.Standard(1, 3), TeamId.Team1);
        match.RunTo(1);
        Assert.That(match.World.Knights, Is.Empty);
        Assert.That(match.Marks().Select(m => m.Kind), Has.None.EqualTo(ReturnKind.Knight));
    }

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void A_fallen_knight_is_counted_down_by_its_side(TeamId team)
    {
        var match = new Match(Content, MatchConfig.Standard(1, 3), team);
        for (int second = 1; second <= 4; second++) // tier by tier, until a road to each is open
        {
            match.RunTo(second);
            foreach (Unit u in match.World.Units)
                if (u.Brain.Kind == BrainKind.Bulwark && !u.IsInvulnerable) match.Kill(u);
        }
        match.RunTo(5);
        foreach (KnightState knight in match.World.Knights)
        {
            Assert.That(match.World.Units.TryGet(knight.Unit, out Unit? harness) && !harness!.IsInvulnerable, Is.True);
            match.Kill(harness!);
        }
        match.RunTo(8);
        foreach (KnightState knight in match.World.Knights)
        {
            ReturnMark mark = match.At(knight.Home);
            Assert.That((mark.Kind, mark.State, mark.Seconds, mark.Side), Is.EqualTo((ReturnKind.Knight, ReturnState.Waiting,
                Seconds(knight.NextSpawnTick, match.World.Tick), knight.Team == team ? BarSide.Ally : BarSide.Enemy)));
        }
    }

    [Test]
    public void The_Crown_and_a_great_monster_that_are_there_are_not_waited_for()
    {
        GameContent content = GameContent.Load(p => p == "objectives/crown.json" ? """
            { "schema": 1, "spawnSeconds": 2, "channelSeconds": 3, "claimRange": 2.5, "carrierMoveSpeed": -0.1,
              "auraClaimantPower": 0.1, "auraLevyMoveSpeed": 0.15 }
            """ : MatchFactoryTests.Read(p));
        var match = new Match(content, MatchConfig.Standard(1, 3), TeamId.Team1);
        match.RunTo(3);
        Assert.That(match.World.Crown!.Status, Is.EqualTo(CrownStatus.OnGround));
        Assert.That(match.Marks().Single(m => m.Kind == ReturnKind.Crown).State, Is.EqualTo(ReturnState.There));
        match.RunTo(301);
        Assert.That(match.Marks().Single(m => m.Kind == ReturnKind.Hound).State, Is.EqualTo(ReturnState.There));
        Assert.That(match.Marks().Single(m => m.Kind == ReturnKind.Gaoler).State, Is.EqualTo(ReturnState.Waiting));
    }

    /// <summary>
    /// Ten minutes of one who goes from camp to camp of the enemy's half while creatures fall here and there, before its
    /// eyes and elsewhere, whole camps and parts of them: whatever it counts down to is what the world counts down to, and it
    /// never says "there" of a camp that is not.
    /// </summary>
    [TestCase(TeamId.Team1, 9ul)]
    [TestCase(TeamId.Team2, 4ul)]
    public void Whatever_the_team_sees_it_is_never_wrong(TeamId team, ulong seed)
    {
        var match = new Match(Content, MatchConfig.Standard(1, 3), team);
        var chance = new Pcg32(seed, 1);
        CampState[] theirs = match.World.Camps.Where(c => c.Great == GreatMonster.None && c.Mirrored == (team == TeamId.Team1)).ToArray();
        CampState by = theirs[0];
        int counted = 0, unsure = 0, there = 0, unseen = 0;
        while (match.World.Tick < 10 * 60 * 30)
        {
            long tick = match.World.Tick;
            if (tick % 240 == 0) by = theirs[chance.NextInt(theirs.Length)];
            if (tick % 240 == 0 || match.Me.IsDead) match.Me.Position = by.Position + new Vec2(3f, 0f);
            if (tick % 40 == 20)
            {
                CampState camp = chance.NextInt(3) > 0 ? by : theirs[chance.NextInt(theirs.Length)];
                Unit? prey = match.Creatures(camp.Id).FirstOrDefault(u => !u.IsDead);
                if (prey != null) match.Kill(prey);
            }
            match.Session.Match.Step();
            if (match.World.Tick % 6 != 0) continue;
            match.Update();
            for (int i = 0; i < Content.Map.Camps.Count; i++)
            {
                CampState camp = match.World.Camps[i];
                ReturnMark mark = match.Clock[i];
                bool enemys = theirs.Contains(camp);
                if (mark.State == ReturnState.Unsure)
                {
                    unsure++;
                    if (camp.NextSpawnTick > 0) unseen++;
                }
                else if (mark.State == ReturnState.There) there++;
                else
                {
                    Assert.That(mark.Seconds, Is.EqualTo(Seconds(camp.NextSpawnTick, match.World.Tick)), $"{camp.Id} at {match.World.Tick}");
                    if (enemys && match.World.Tick > 91 * 30) counted++;
                }
                Assert.That(mark.State == ReturnState.Unsure, Is.False.Or.EqualTo(enemys), camp.Id);
                if (mark.State == ReturnState.There) Assert.That(CampSystem.AnyAlive(match.World, camp), Is.True, $"{camp.Id} at {match.World.Tick}");
            }
        }
        TestContext.Progress.WriteLine($"counted {counted}, unsure {unsure}, of them empty {unseen}, there {there}");
        Assert.That(new[] { counted, unsure, unseen, there }, Has.All.GreaterThan(500));
    }

    [Test]
    public void The_client_keeps_it_and_it_costs_no_memory()
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, new ServerOptions());
        loop.Server = server;
        var link = new ClientLink(Content, loop.Join(TeamId.Team1, 0));
        Assert.That(link.Returns.Count, Is.Zero);
        double time = 0;
        for (int tick = 0; tick < 90; tick++, time += 1.0 / 30)
        {
            loop.Pump();
            link.Frame(time);
            server.Tick();
        }
        Assert.That(link.Returns.Count, Is.EqualTo(Content.Map.Camps.Count + 2 + 1 + 2));
        Assert.That(link.Returns[0].Seconds, Is.EqualTo(EventsLeft(link)));
        Snapshot latest = link.Session.Latest!;
        long bytes = Allocations.Fewest(() => link.Returns.Update(latest, link.View));
        Assert.That(bytes, Is.Zero);
    }

    private static int EventsLeft(ClientLink link) => Seconds((long)(Content.Map.Camps[0].FirstSpawnSeconds * 30), link.LatestTick);
}
