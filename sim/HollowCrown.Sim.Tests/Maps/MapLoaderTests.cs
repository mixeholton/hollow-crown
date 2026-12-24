using System;
using System.IO;
using System.Linq;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Maps;

public class MapLoaderTests
{
    /// <summary>A small fair map: 40 × 20, one lane, one wall per side.</summary>
    private const string Small = """
    {
      "schema": 1, "id": "test_small", "size": [40, 20], "symmetry": "Point",
      "boundary": [[0, 0], [40, 0], [40, 20], [0, 20]],
      "walls": [ [[10, 12], [14, 12], [14, 16], [10, 16]], [[30, 8], [26, 8], [26, 4], [30, 4]] ],
      "brush": [ [[16, 2], [18, 2], [18, 4], [16, 4]], [[24, 18], [22, 18], [22, 16], [24, 16]] ],
      "lanes": [ { "id": "mid", "waypoints": [[3, 10], [37, 10]] } ],
      "spawns": [ { "team": "Team1", "position": [1, 10], "radius": 1 }, { "team": "Team2", "position": [39, 10], "radius": 1 } ],
      "structures": [
        { "kind": "Throne", "team": "Team1", "position": [2, 10] },
        { "kind": "Throne", "team": "Team2", "position": [38, 10] },
        { "kind": "Bulwark", "team": "Team1", "lane": "mid", "tier": 1, "position": [12, 10] },
        { "kind": "Bulwark", "team": "Team2", "lane": "mid", "tier": 1, "position": [28, 10] }
      ],
      "camps": [
        { "id": "west_wolves", "monster": "hollow.wolf_pack", "position": [10, 4], "firstSpawn": 90, "respawn": 120 },
        { "id": "east_wolves", "monster": "hollow.wolf_pack", "position": [30, 16], "firstSpawn": 90, "respawn": 120 }
      ],
      "objectives": [ { "kind": "Crown", "position": [20, 10] } ]
    }
    """;

    private static string ContentPath(string relative)
    {
        // Walk up from the test binaries to the repository root (the folder holding content/).
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null, "could not find the repository's content folder");
        return Path.Combine(dir!.FullName, "content", relative);
    }

    private static string[] ErrorsFor(string json) => Assert.Throws<ContentException>(() => MapLoader.Load(json))!.Errors.ToArray();

    // ---------------- The real map ----------------

    [Test]
    public void The_Hollow_Court_loads_and_passes_every_check_including_symmetry()
    {
        MapDefinition map = MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));

        Assert.That(map.Id, Is.EqualTo("hollow_court"));
        Assert.That(map.Symmetry, Is.EqualTo(MapSymmetry.Reflection), "both teams send a role to the same lane: its halves must match");
        Assert.That(map.Lanes.Select(l => l.Id), Is.EquivalentTo(new[] { "kings_road", "moat", "orchard" }));
        Assert.That(map.Structures.Count(s => s.Kind == StructureKind.Bulwark), Is.EqualTo(22), "3 per lane per team, and 2 that guard each Throne");
        Assert.That(map.Structures.Count(s => s.Kind == StructureKind.Bulwark && s.Lane.Length == 0 && s.Tier == 4), Is.EqualTo(4));
        Assert.That(map.Structures.Count(s => s.Kind == StructureKind.Throne), Is.EqualTo(2));
        Assert.That(map.Camps, Has.Count.EqualTo(10));
        Assert.That(map.Objectives.Single(o => o.Kind == ObjectiveKind.Crown).Position, Is.EqualTo(new Vec2(map.Width / 2, map.Spawns[0].Position.Y)), "the dais is halfway between the bases");
        Assert.That((map.Objectives.Count(o => o.Kind == ObjectiveKind.Gaoler), map.Objectives.Count(o => o.Kind == ObjectiveKind.Hound)), Is.EqualTo((1, 1)), "a pit each, on the centre line");
    }

    /// <summary>What the owner asked for after playing: a rhombus, less open space, more bushes, far to the top and near to the bottom.</summary>
    [Test]
    public void The_Hollow_Court_is_ways_between_walls_with_a_long_lane_and_a_short_one()
    {
        MapDefinition map = MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
        float walls = map.Walls.Sum(w => Math.Abs(Geometry.SignedArea2(w)) / 2f);
        float court = Math.Abs(Geometry.SignedArea2(map.Boundary)) / 2f;
        Assert.That(walls / court, Is.InRange(0.29f, 0.36f), "ways between walls, not a field with some walls in it, and wide enough for a fight (the third playtest)");

        Assert.That(court / (map.Width * map.Height), Is.InRange(0.5f, 0.7f), "a rhombus with blunt corners");
        foreach (StructurePlacement t in map.Structures.Where(s => s.Kind == StructureKind.Throne))
            Assert.That(Math.Min(t.Position.X, map.Width - t.Position.X), Is.LessThan(20f), "a Throne in either sharp corner");

        Assert.That(map.Brush, Has.Count.GreaterThanOrEqualTo(30));
        foreach (Vec2[] b in map.Brush)
        {
            float wide = b.Max(p => p.X) - b.Min(p => p.X), deep = b.Max(p => p.Y) - b.Min(p => p.Y);
            Assert.That(Math.Abs(Geometry.SignedArea2(b)) / 2f, Is.GreaterThan(7f), $"room to hide at {b[0]}");
            Assert.That(Math.Min(wide, deep), Is.GreaterThan(2f), $"no sliver at {b[0]}");
        }

        float Long(string lane)
        {
            Vec2[] way = map.FindLane(lane)!.Waypoints;
            return Enumerable.Range(1, way.Length - 1).Sum(i => Vec2.Distance(way[i - 1], way[i]));
        }
        Assert.That(Long("moat") / Long("orchard"), Is.InRange(1.2f, 1.5f), "far to the top");
        Assert.That(Long("orchard") / Long("kings_road"), Is.InRange(1.1f, 1.4f), "near to the bottom");
    }

    [Test]
    public void The_Hollow_Court_lanes_join_the_two_bases()
    {
        MapDefinition map = MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
        Vec2 west = map.Spawns.Single(s => s.Team == TeamId.Team1).Position;
        Vec2 east = map.Spawns.Single(s => s.Team == TeamId.Team2).Position;
        foreach (Lane lane in map.Lanes)
        {
            Assert.That(Vec2.Distance(lane.Waypoints[0], west), Is.LessThan(15f), $"{lane.Id} starts at the west base");
            Assert.That(Vec2.Distance(lane.Waypoints[^1], east), Is.LessThan(15f), $"{lane.Id} ends at the east base");
        }
    }

    // ---------------- A small map and what it accepts ----------------

    [Test]
    public void A_valid_small_map_loads_with_walkability_and_counter_clockwise_polygons()
    {
        MapDefinition map = MapLoader.Load(Small);

        Assert.That(map.IsWalkable(new Vec2(5, 5)), Is.True);
        Assert.That(map.IsWalkable(new Vec2(12, 14)), Is.False, "inside a wall");
        Assert.That(map.IsWalkable(new Vec2(-1, 5)), Is.False, "outside the boundary");
        Assert.That(map.Walls.All(w => Geometry.SignedArea2(w) > 0f), Is.True, "the clockwise wall was turned around");
        Assert.That(map.Mirror(new Vec2(10, 4)), Is.EqualTo(new Vec2(30, 16)));
    }

    [Test]
    public void A_Bulwark_on_no_lane_guards_its_Throne_and_stands_by_it()
    {
        const string last = "\"tier\": 1, \"position\": [28, 10] }";
        string With(string one, string two) => Small.Replace(last, last +
            $", {{ \"kind\": \"Bulwark\", \"team\": \"Team1\", \"tier\": 2, \"position\": {one} }}, {{ \"kind\": \"Bulwark\", \"team\": \"Team2\", \"tier\": 2, \"position\": {two} }}");
        MapDefinition map = MapLoader.Load(With("[5, 4]", "[35, 16]"));
        Assert.That(map.Structures.Where(s => s.Tier == 2).Select(s => s.Lane), Is.EqualTo(new[] { "", "" }));
        Assert.That(ErrorsFor(With("[15, 10]", "[25, 10]")), Has.Some.Contains("12 m from its Throne"), "13 m is too far, though the lane runs there");
        Assert.That(ErrorsFor(With("[36, 10]", "[4, 10]")), Has.Some.Contains("12 m from its Throne"), "the enemy's does not count");
        Assert.That(ErrorsFor(With("[5, 4]", "[35, 15]")), Has.Some.Contains("no mirrored structure"));
        Assert.That(ErrorsFor(With("[5, 4]", "[35, 16]").Replace("\"lane\": \"mid\", \"tier\": 1, \"position\": [28, 10]", "\"tier\": 1, \"position\": [28, 10]")),
            Has.Some.Contains("no mirrored structure"), "a guard is no mirror of a Bulwark on a lane");
    }

    // ---------------- Errors ----------------

    [TestCase("[[10, 12], [14, 12], [14, 16], [10, 16]]", "[[10, 12], [14, 16], [14, 12], [10, 16]]", "crosses itself")]
    [TestCase("[[10, 12], [14, 12], [14, 16], [10, 16]]", "[[10, 12], [14, 12], [14, 26], [10, 16]]", "outside the boundary")]
    [TestCase("[[10, 12], [14, 12], [14, 16], [10, 16]]", "[[10, 8], [14, 8], [14, 16], [10, 16]]", "runs through walls")]
    [TestCase("\"position\": [12, 10]", "\"position\": [12, 14]", "not walkable")]
    [TestCase("\"position\": [12, 10]", "\"position\": [12, 2]", "from its lane")]
    [TestCase("\"lane\": \"mid\", \"tier\": 1, \"position\": [12, 10]", "\"lane\": \"top\", \"tier\": 1, \"position\": [12, 10]", "unknown lane")]
    [TestCase("{ \"kind\": \"Throne\", \"team\": \"Team2\", \"position\": [38, 10] },", "", "exactly one Throne")]
    [TestCase("\"id\": \"east_wolves\"", "\"id\": \"west_wolves\"", "duplicate id")]
    [TestCase("\"schema\": 1", "\"schema\": 2", "schema must be 1")]
    [TestCase("\"size\": [40, 20]", "\"size\": [40]", "size must be [x, y]")]
    [TestCase("\"symmetry\": \"Point\"", "\"symmetry\": \"Point\", \"weather\": \"rain\"", "weather")]
    [TestCase("\"kind\": \"Crown\"", "\"kind\": \"Dragon\"", "Dragon")]
    public void Mistakes_are_reported(string find, string replace, string expected)
    {
        Assert.That(Small.Contains(find, StringComparison.Ordinal), Is.True, "test setup: text to replace");
        string[] errors = ErrorsFor(Small.Replace(find, replace));
        Assert.That(errors, Has.Some.Contains(expected), string.Join("\n", errors));
    }

    [TestCase("\"position\": [28, 10]", "\"position\": [29, 10]", "no mirrored structure")]
    [TestCase("[[30, 8], [26, 8], [26, 4], [30, 4]]", "[[31, 8], [26, 8], [26, 4], [31, 4]]", "no mirrored wall")]
    [TestCase("\"position\": [20, 10]", "\"position\": [21, 10]", "no mirrored Crown")]
    [TestCase("\"position\": [30, 16], \"firstSpawn\": 90", "\"position\": [30, 16], \"firstSpawn\": 60", "no mirrored camp")]
    [TestCase("{ \"team\": \"Team2\", \"position\": [39, 10], \"radius\": 1 }", "{ \"team\": \"Team2\", \"position\": [39, 10], \"radius\": 2 }", "no mirrored spawn")]
    public void An_unfair_map_fails_the_symmetry_check(string find, string replace, string expected)
    {
        Assert.That(Small.Contains(find, StringComparison.Ordinal), Is.True, "test setup: text to replace");
        string[] errors = ErrorsFor(Small.Replace(find, replace));
        Assert.That(errors, Has.Some.Contains(expected), string.Join("\n", errors));
    }

    /// <summary>
    /// The owner's rule (2026-12-23): nobody stands hidden in a bush and within a Bulwark's reach. Every point of every
    /// bush is further away than a Bulwark shoots at the largest Claimant.
    /// </summary>
    [Test]
    public void No_bush_lies_within_a_Bulwarks_reach()
    {
        GameContent content = HollowCrown.Sim.Tests.Setup.MatchFactoryTests.Content();
        float body = Enumerable.Range(0, content.Claimants.Count).Max(c => content.Claimants[c].Radius);
        Assert.That(content.Map.Brush, Is.Not.Empty);
        foreach (StructurePlacement s in content.Map.Structures.Where(s => s.Kind == StructureKind.Bulwark))
        {
            StructureDefinition bulwark = content.Structures.Get($"bulwark.tier{s.Tier}");
            float reach = bulwark.AttackRange + bulwark.Radius + body;
            foreach (Vec2[] bush in content.Map.Brush)
            {
                Assert.That(Geometry.Contains(bush, s.Position), Is.False);
                float near = Enumerable.Range(0, bush.Length).Min(i => Geometry.DistanceToSegment(s.Position, bush[i], bush[(i + 1) % bush.Length]));
                Assert.That(near, Is.GreaterThan(reach), $"the bush at {bush[0]} from the Bulwark at {s.Position}");
            }
        }
    }

    /// <summary>The small map reflected across its centre line instead of turned: wall, brush and camp east of the line mirror the west ones.</summary>
    private static readonly string SmallReflected = Small
        .Replace("\"symmetry\": \"Point\"", "\"symmetry\": \"Reflection\"")
        .Replace("[[30, 8], [26, 8], [26, 4], [30, 4]]", "[[30, 12], [26, 12], [26, 16], [30, 16]]")
        .Replace("[[24, 18], [22, 18], [22, 16], [24, 16]]", "[[24, 2], [22, 2], [22, 4], [24, 4]]")
        .Replace("\"position\": [30, 16], \"firstSpawn\"", "\"position\": [30, 4], \"firstSpawn\"");

    [Test]
    public void A_reflected_map_passes_the_reflection_check_and_a_turned_one_does_not()
    {
        MapDefinition map = MapLoader.Load(SmallReflected);
        Assert.That(map.Symmetry, Is.EqualTo(MapSymmetry.Reflection));
        Assert.That(map.Mirror(new Vec2(10, 4)), Is.EqualTo(new Vec2(30, 4)), "across x = 20, y kept");
        Assert.That(map.MirrorOffset(new Vec2(1, 2)), Is.EqualTo(new Vec2(-1, 2)));
        Assert.That(MapLoader.Load(Small).Mirror(new Vec2(10, 4)), Is.EqualTo(new Vec2(30, 16)), "a turn moves y too");
        Assert.That(MapLoader.Load(Small).MirrorOffset(new Vec2(1, 2)), Is.EqualTo(new Vec2(-1, -2)));

        string[] errors = ErrorsFor(Small.Replace("\"symmetry\": \"Point\"", "\"symmetry\": \"Reflection\""));
        Assert.That(errors, Has.Some.Contains("no mirrored wall"));
        Assert.That(errors, Has.Some.Contains("no mirrored brush"));
        Assert.That(errors, Has.Some.Contains("no mirrored camp"));
    }

    [TestCase("[[30, 12], [26, 12], [26, 16], [30, 16]]", "[[31, 12], [26, 12], [26, 16], [31, 16]]", "no mirrored wall")]
    [TestCase("\"position\": [30, 4], \"firstSpawn\": 90", "\"position\": [30, 5], \"firstSpawn\": 90", "no mirrored camp")]
    [TestCase("\"position\": [28, 10]", "\"position\": [29, 10]", "no mirrored structure")]
    public void An_unfair_reflected_map_fails_the_check(string find, string replace, string expected)
    {
        Assert.That(SmallReflected.Contains(find, StringComparison.Ordinal), Is.True, "test setup: text to replace");
        string[] errors = ErrorsFor(SmallReflected.Replace(find, replace));
        Assert.That(errors, Has.Some.Contains(expected), string.Join("\n", errors));
    }

    [Test]
    public void Structures_listed_out_of_mirror_order_fail_the_check_though_each_has_a_mirror()
    {
        // Swap Team 2's two structures: both still have mirrors, but Team 2's first spawn is no longer Team 1's
        // first spawn's mirror, and ties between targets go to the earlier spawn.
        const string throne = "{ \"kind\": \"Throne\", \"team\": \"Team2\", \"position\": [38, 10] }";
        const string bulwark = "{ \"kind\": \"Bulwark\", \"team\": \"Team2\", \"lane\": \"mid\", \"tier\": 1, \"position\": [28, 10] }";
        Assume.That(SmallReflected.Contains(throne, StringComparison.Ordinal) && SmallReflected.Contains(bulwark, StringComparison.Ordinal), Is.True);
        string swapped = SmallReflected.Replace(throne, "@T").Replace(bulwark, throne).Replace("@T", bulwark);

        string[] errors = ErrorsFor(swapped);

        Assert.That(errors, Has.Some.Contains("structures out of order"), string.Join("\n", errors));
        Assert.That(errors, Has.None.Contains("no mirrored structure"));
    }

    [Test]
    public void Under_the_reflection_every_Hollow_Court_lane_is_its_own_mirror()
    {
        MapDefinition map = MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
        foreach (Lane lane in map.Lanes)
        {
            Vec2[] w = lane.Waypoints;
            for (int i = 0; i < w.Length; i++)
                Assert.That(Vec2.Distance(map.Mirror(w[i]), w[w.Length - 1 - i]), Is.LessThan(1e-3f), $"{lane.Id} waypoint {i}");
        }
    }

    [Test]
    public void Symmetry_is_only_checked_when_asked_for()
    {
        Assert.DoesNotThrow(() => MapLoader.Load(Small.Replace("\"symmetry\": \"Point\"", "\"symmetry\": \"None\"")
                                                      .Replace("\"position\": [28, 10]", "\"position\": [29, 10]")));
    }

    [Test]
    public void Every_problem_is_reported_at_once()
    {
        string broken = Small.Replace("\"radius\": 1 }, { \"team\": \"Team2\"", "\"radius\": 0 }, { \"team\": \"Team2\"")
                             .Replace("\"firstSpawn\": 90, \"respawn\": 120 },", "\"firstSpawn\": 90, \"respawn\": 0 },")
                             .Replace("\"tier\": 1, \"position\": [12, 10]", "\"tier\": 0, \"position\": [12, 10]");
        Assert.That(ErrorsFor(broken), Has.Length.GreaterThanOrEqualTo(3));
    }

    [Test]
    public void Broken_json_is_a_content_error_with_a_position()
    {
        string[] errors = ErrorsFor("{ \"schema\": 1, }");
        Assert.That(errors.Single(), Does.Contain("line 1"));
    }
}

public class GeometryTests
{
    private static readonly Vec2[] Square = { new(0, 0), new(4, 0), new(4, 4), new(0, 4) };

    [Test]
    public void Contains_tells_inside_from_outside()
    {
        Assert.That(Geometry.Contains(Square, new Vec2(2, 2)), Is.True);
        Assert.That(Geometry.Contains(Square, new Vec2(5, 2)), Is.False);
        Assert.That(Geometry.Contains(Square, new Vec2(2, -0.01f)), Is.False);
    }

    [Test]
    public void Signed_area_is_positive_counter_clockwise()
    {
        Assert.That(Geometry.SignedArea2(Square), Is.EqualTo(32f));
        Assert.That(Geometry.SignedArea2(Square.Reverse().ToArray()), Is.EqualTo(-32f));
    }

    [Test]
    public void Segment_intersection_counts_crossing_and_touching_but_not_parallel_gaps()
    {
        Assert.That(Geometry.SegmentsIntersect(new(0, 0), new(4, 4), new(0, 4), new(4, 0)), Is.True, "crossing");
        Assert.That(Geometry.SegmentsIntersect(new(0, 0), new(2, 0), new(2, 0), new(2, 3)), Is.True, "touching at an end");
        Assert.That(Geometry.SegmentsIntersect(new(0, 0), new(4, 0), new(0, 1), new(4, 1)), Is.False, "parallel");
        Assert.That(Geometry.SegmentsIntersect(new(0, 0), new(1, 0), new(2, 0), new(3, 0)), Is.False, "collinear with a gap");
    }

    [Test]
    public void A_bow_tie_is_not_simple()
    {
        Assert.That(Geometry.IsSimple(Square), Is.True);
        Assert.That(Geometry.IsSimple(new Vec2[] { new(0, 0), new(4, 4), new(4, 0), new(0, 4) }), Is.False);
        Assert.That(Geometry.IsSimple(new Vec2[] { new(0, 0), new(0, 0), new(4, 4) }), Is.False, "repeated point");
    }

    [Test]
    public void Distances_to_segments_and_polylines()
    {
        Assert.That(Geometry.DistanceToSegment(new(2, 3), new(0, 0), new(4, 0)), Is.EqualTo(3f));
        Assert.That(Geometry.DistanceToSegment(new(7, 4), new(0, 0), new(4, 0)), Is.EqualTo(5f), "past the end");
        Assert.That(Geometry.DistanceToPolyline(new(5, 2), new Vec2[] { new(0, 0), new(4, 0), new(4, 4) }), Is.EqualTo(1f));
    }
}
