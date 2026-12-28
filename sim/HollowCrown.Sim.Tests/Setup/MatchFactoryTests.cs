using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Setup;

/// <summary>The one place a full match is assembled: content, the Hollow Court, both teams and every system.</summary>
public class MatchFactoryTests
{
    internal static string Read(string relative) =>
        File.ReadAllText(Claimants.ClaimantCatalogueTests.ContentPath("content/" + relative));

    private static GameContent? _content;
    internal static GameContent Content() => _content ??= GameContent.Load(Read);

    [Test]
    public void All_content_loads_together()
    {
        GameContent c = Content();
        Assert.That(c.Map.Id, Is.EqualTo("hollow_court"));
        Assert.That(c.Claimants.Count, Is.GreaterThanOrEqualTo(15));
        Assert.That(new object[] { c.Structures, c.Levies, c.Monsters, c.Crown, c.Regalia, c.Economy, c.Abilities }, Has.None.Null);
    }

    [Test]
    public void Errors_from_every_file_are_gathered_with_their_paths()
    {
        string Broken(string path) => path switch
        {
            "economy/economy.json" => """{ "schema": 1, "startingGold": -5 }""",
            "abilities/claimants.json" => """{ "schema": 1, "abilities": [ { "id": "x" } ] }""",
            _ => Read(path),
        };
        var e = Assert.Throws<ContentException>(() => GameContent.Load(Broken))!;
        Assert.That(e.Errors.Any(m => m.StartsWith("economy/economy.json: ")), Is.True, string.Join("\n", e.Errors));
        Assert.That(e.Errors.Any(m => m.StartsWith("abilities/claimants.json: ")), Is.True);
    }

    private static string Teams(int size, params string[] picks)
    {
        MatchConfig c = MatchConfig.WithPicks(Content(), size, 9, picks);
        Assert.That(c.Seed, Is.EqualTo(9UL));
        return string.Join(" v ", new[] { c.Team1, c.Team2 }.Select(t => string.Join(",", t.Select(id => id.Substring(9)))));
    }

    [Test]
    public void Whoever_is_picked_takes_the_seat_of_their_role_from_the_standard_line_up()
    {
        const string standard = "brakka,mordaunt,vesper,ilse,sorrel v grael,kesh,quill,rook,wren";
        Assert.That(Teams(5), Is.EqualTo(standard));
        Assert.That(Teams(5, "quill", "brakka"), Is.EqualTo(standard), "in it already");
        Assert.That(Teams(5, "tobias"), Is.EqualTo("tobias,mordaunt,vesper,ilse,sorrel v grael,kesh,quill,rook,wren"));
        Assert.That(Teams(5, "vesper", "claimant.Ysolt"), Is.EqualTo("brakka,mordaunt,vesper,ilse,sorrel v grael,kesh,ysolt,rook,wren"), "not from another pick");
        Assert.That(Teams(5, "LINNET", "gawen", "blaise", "linnet"), Is.EqualTo("brakka,linnet,vesper,gawen,blaise v grael,kesh,quill,rook,wren"));
        Assert.That(Teams(1, "ysolt"), Is.EqualTo("ysolt v quill"));
    }

    [Test]
    public void A_pick_nobody_knows_or_without_a_seat_is_refused()
    {
        Assert.That(Assert.Throws<System.ArgumentException>(() => Teams(5, "nobody"))!.Message, Does.Contain("no Claimant is called 'nobody'"));
        Assert.That(Assert.Throws<System.ArgumentException>(() => Teams(5, "vesper", "quill", "ysolt"))!.Message, Does.Contain("no seat for claimant.ysolt"));
        Assert.That(Assert.Throws<System.ArgumentException>(() => Teams(1, "tobias"))!.Message, Does.Contain("none left for a Solo"));
    }

    [TestCase(1)]
    [TestCase(3)]
    [TestCase(5)]
    public void Standard_line_ups_stand_in_their_fountains(int size)
    {
        MatchSession s = MatchFactory.Create(Content(), MatchConfig.Standard(size));
        foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
        {
            IReadOnlyList<Unit> claimants = s.Team(team);
            Assert.That(claimants, Has.Count.EqualTo(size));
            var fountain = Content().Map.Spawns.Single(sp => sp.Team == team);
            foreach (Unit u in claimants)
            {
                Assert.That(u.Team, Is.EqualTo(team));
                Assert.That(u.Role, Is.EqualTo(UnitRole.Claimant));
                Assert.That(Vec2.Distance(u.Position, fountain.Position), Is.LessThan(fountain.Radius));
                Assert.That(s.World.Navigation!.IsOpen(u.Position), Is.True, $"{u} stands on open ground");
                Assert.That(u.RespawnPoint, Is.EqualTo(u.Position));
            }
            Assert.That(claimants.Select(u => u.Position).Distinct().Count(), Is.EqualTo(size), "nobody shares a spot");
        }
        for (int i = 0; i < size; i++)
        {
            Vec2 mirrored = Content().Map.Mirror(s.Team1[i].Position);
            Assert.That(Vec2.Distance(s.Team2[i].Position, mirrored), Is.LessThan(1e-4f), "pick i of each team mirror each other");
        }
        int structures = 0;
        foreach (Unit u in s.World.Units) if (u.Role == UnitRole.Structure) structures++;
        Assert.That(structures, Is.GreaterThan(10));
        Assert.That(s.World.Camps, Is.Not.Empty);
        Assert.That(s.World.Shop, Is.Not.Null);
        Assert.That(s.World.MapWalls!.Count, Is.EqualTo(Content().Map.Walls.Count));
        Assert.That(s.World.Vision, Is.Not.Null);
    }

    [Test]
    public void Every_unit_at_the_start_has_a_twin_on_the_other_team_with_its_spawn_number_at_its_mirror_image()
    {
        // Ties between targets go to the lower team serial, so serial k of Team 1 must be the mirror of serial k of
        // Team 2: same role, mirrored position. Structures come from the map's list, Claimants from the seat order.
        MatchSession s = MatchFactory.Create(Content(), MatchConfig.Standard(5));
        var units = new List<Unit>();
        foreach (Unit u in s.World.Units) units.Add(u);
        List<Unit> team1 = units.Where(u => u.Team == TeamId.Team1).ToList();

        Assert.That(team1, Has.Count.EqualTo(units.Count(u => u.Team == TeamId.Team2)));
        foreach (Unit u in team1)
        {
            Unit twin = units.Single(o => o.Team == TeamId.Team2 && o.TeamSerial == u.TeamSerial);
            Assert.That(twin.Role, Is.EqualTo(u.Role), $"serial {u.TeamSerial}");
            Assert.That(Vec2.Distance(twin.Position, Content().Map.Mirror(u.Position)), Is.LessThan(1e-4f),
                $"serial {u.TeamSerial}: {u.Role} at {u.Position} against {twin.Position}");
        }
    }

    [Test]
    public void Uneven_or_oversized_teams_are_refused()
    {
        Assert.Throws<ArgumentException>(() => MatchFactory.Create(Content(),
            new MatchConfig { Team1 = new[] { "claimant.ilse" }, Team2 = Array.Empty<string>() }));
        string[] six = Enumerable.Repeat("claimant.ilse", 6).ToArray();
        Assert.Throws<ArgumentException>(() => MatchFactory.Create(Content(), new MatchConfig { Team1 = six, Team2 = six }));
        Assert.Throws<ArgumentOutOfRangeException>(() => MatchConfig.Standard(4));
    }

    [Test]
    public void Every_system_in_the_sim_is_registered_exactly_once()
    {
        Type[] all = typeof(ISimSystem).Assembly.GetTypes()
            .Where(t => typeof(ISimSystem).IsAssignableFrom(t) && t.IsClass && !t.IsAbstract).ToArray();
        Type[] registered = MatchFactory.Systems(Content()).Select(sys => sys.GetType()).ToArray();
        Assert.That(registered, Is.Unique);
        Assert.That(registered, Is.EquivalentTo(all.Where(t => t != typeof(TeamFight) && t != typeof(PracticeGround))), "a new system must be added to MatchFactory.Systems (the staged fight and practice are never part of a match)");
    }

    [Test]
    public void An_idle_5v5_runs_three_minutes_deterministically_without_allocating()
    {
        ulong Play()
        {
            MatchSession s = MatchFactory.Create(Content(), MatchConfig.Standard(5, seed: 21));
            long allocated = 0;
            for (int i = 0; i < 3 * 1800; i++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                s.Match.Step();
                if (i > 2400) allocated += GC.GetAllocatedBytesForCurrentThread() - before; // after the first waves meet
            }
            Assert.That(allocated, Is.EqualTo(0));
            int levies = 0;
            foreach (Unit u in s.World.Units) if (u.Brain.Kind == BrainKind.Levy) levies++;
            Assert.That(levies, Is.GreaterThan(0), "the waves are marching");
            Assert.That(s.World.IsOver, Is.False);
            return new StateHasher().Hash(s.World);
        }

        ulong first = Play();
        ulong second = Play();
        Assert.That(second, Is.EqualTo(first));
    }
}
