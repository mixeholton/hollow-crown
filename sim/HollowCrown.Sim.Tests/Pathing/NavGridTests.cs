using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Pathing;

using HollowCrown.Sim.Tests.Core;

namespace HollowCrown.Sim.Tests.Pathing;

public class NavGridTests
{
    private static Vec2 V(float x, float y) => new Vec2(x, y);

    private static Vec2[] Rect(float x0, float y0, float x1, float y1) => new[] { V(x0, y0), V(x1, y0), V(x1, y1), V(x0, y1) };

    private static NavGrid Field(params Vec2[][] walls) => NavGrid.Build(20, 20, Rect(0, 0, 20, 20), walls);

    private static float Length(Vec2 start, List<Vec2> path)
    {
        float total = 0f;
        Vec2 at = start;
        foreach (Vec2 p in path) { total += Vec2.Distance(at, p); at = p; }
        return total;
    }

    private static void AssertWalkable(NavGrid grid, Vec2 start, List<Vec2> path)
    {
        Vec2 at = start;
        foreach (Vec2 p in path)
        {
            Assert.That(grid.HasLineOfSight(at, p), Is.True, $"segment {at} -> {p} crosses a blocked cell");
            at = p;
        }
    }

    private static string ContentPath(string relative)
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null, "could not find the repository's content folder");
        return Path.Combine(dir!.FullName, "content", relative);
    }

    // ---------------- Building ----------------

    [Test]
    public void Cells_near_walls_and_the_boundary_are_blocked_by_the_clearance()
    {
        NavGrid grid = Field(Rect(8, 8, 12, 12));

        Assert.That(grid.IsOpen(V(5, 5)), Is.True);
        Assert.That(grid.IsOpen(V(10, 10)), Is.False, "inside the wall");
        Assert.That(grid.IsOpen(V(7.75f, 10)), Is.False, "0.25 m from the wall, inside the 0.6 m clearance");
        Assert.That(grid.IsOpen(V(7.25f, 10)), Is.True, "0.75 m from the wall");
        Assert.That(grid.IsOpen(V(0.25f, 10)), Is.False, "too close to the boundary");
        Assert.That(grid.IsOpen(V(-1, 10)), Is.False, "outside the map");
        Assert.That(grid.IsOpen(V(25, 10)), Is.False, "outside the grid");
    }

    [Test]
    public void Building_rejects_a_bad_cell_size()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NavGrid.Build(20, 20, Rect(0, 0, 20, 20), Array.Empty<Vec2[]>(), 0f));
    }

    // ---------------- Line of sight ----------------

    [Test]
    public void Line_of_sight_is_blocked_by_walls_and_clear_in_the_open()
    {
        NavGrid grid = Field(Rect(9, 2, 11, 18));

        Assert.That(grid.HasLineOfSight(V(5, 5), V(5, 15)), Is.True);
        Assert.That(grid.HasLineOfSight(V(5, 5), V(15, 5)), Is.False);
        Assert.That(grid.HasLineOfSight(V(5, 19), V(15, 19)), Is.True, "the 2 m gap above the wall leaves a 0.8 m band for unit centres");
        Assert.That(grid.HasLineOfSight(V(5, 18.25f), V(15, 18.25f)), Is.False, "0.25 m above the wall is inside the clearance");
        Assert.That(grid.HasLineOfSight(V(5, 5), V(5, 5)), Is.True, "a point sees itself");
    }

    [Test]
    public void Line_of_sight_through_an_exact_cell_corner_needs_both_side_cells_open()
    {
        // Cells (0.5 m) with blocked cells diagonally touching at (10, 10): the cells above-left and below-right.
        NavGrid grid = Field(Array.Empty<Vec2[]>());
        grid.SetBlocked(Rect(9.5f, 10f, 10f, 10.5f), true);
        grid.SetBlocked(Rect(10f, 9.5f, 10.5f, 10f), true);

        Assert.That(grid.HasLineOfSight(V(9.25f, 9.25f), V(10.75f, 10.75f)), Is.False, "the diagonal passes exactly between the two blocks");
        Assert.That(grid.HasLineOfSight(V(9.25f, 10.75f), V(10.75f, 9.25f)), Is.False, "passes through both blocked cells");
    }

    // ---------------- Paths ----------------

    [Test]
    public void In_the_open_the_path_is_the_goal_alone()
    {
        NavGrid grid = Field();
        var path = new List<Vec2>();

        Assert.That(grid.TryFindPath(V(3, 3), V(17, 15), path), Is.True);
        Assert.That(path, Is.EqualTo(new[] { V(17, 15) }));
    }

    [Test]
    public void A_wall_is_walked_around_by_a_short_smoothed_path()
    {
        // Wall from the bottom edge up to y = 15 at x = 10; the way round is over its top.
        NavGrid grid = Field(Rect(9.5f, 0, 10.5f, 15));
        var path = new List<Vec2>();
        Vec2 start = V(5, 5), goal = V(15, 5);

        Assert.That(grid.TryFindPath(start, goal, path), Is.True);
        AssertWalkable(grid, start, path);
        Assert.That(path[^1], Is.EqualTo(goal));
        // Lower bound: over both top corners of the bare wall. Reference: around the wall grown by the 0.6 m clearance
        // into a box (x 8.9..11.1, top 15.6), which is what a unit's centre must actually clear.
        float lower = 2f * Vec2.Distance(start, V(9.5f, 15f)) + 1f;
        float inflated = 2f * Vec2.Distance(start, V(8.9f, 15.6f)) + 2.2f;
        float length = Length(start, path);
        Assert.That(length, Is.GreaterThanOrEqualTo(lower));
        Assert.That(length, Is.LessThan(inflated * 1.05f), "within 5% of the clearance-inflated shortest path; the rest is the 0.5 m cell size");
        Assert.That(path.Count, Is.LessThanOrEqualTo(4), "string pulling removes the staircase");
    }

    [Test]
    public void A_u_shaped_trap_is_escaped()
    {
        // A cup open to the left with the start inside it; the goal is behind the cup's back.
        NavGrid grid = Field(Rect(6, 6, 14, 7), Rect(13, 6, 14, 14), Rect(6, 13, 14, 14));
        var path = new List<Vec2>();
        Vec2 start = V(11, 10), goal = V(17, 10);

        Assert.That(grid.TryFindPath(start, goal, path), Is.True);
        AssertWalkable(grid, start, path);
        Assert.That(Length(start, path), Is.GreaterThan(Vec2.Distance(start, goal) + 6f), "it must leave the cup first");
    }

    [Test]
    public void A_gap_narrower_than_two_clearances_is_shut_and_a_wider_one_is_open()
    {
        var path = new List<Vec2>();
        // A full-height wall at x = 10 with a 1 m gap: 1 m < 2 × 0.6 m, so no unit fits.
        NavGrid narrow = Field(Rect(9.5f, 0, 10.5f, 9.5f), Rect(9.5f, 10.5f, 10.5f, 20));
        Assert.That(narrow.TryFindPath(V(5, 10), V(15, 10), path), Is.False);
        Assert.That(path, Is.Empty);

        // A 3 m gap fits.
        NavGrid wide = Field(Rect(9.5f, 0, 10.5f, 8.5f), Rect(9.5f, 11.5f, 10.5f, 20));
        Assert.That(wide.TryFindPath(V(5, 10), V(15, 10), path), Is.True);
        AssertWalkable(wide, V(5, 10), path);
    }

    [Test]
    public void An_enclosed_goal_is_unreachable()
    {
        NavGrid grid = Field(Rect(12, 12, 18, 13), Rect(12, 17, 18, 18), Rect(12, 12, 13, 18), Rect(17, 12, 18, 18));
        var path = new List<Vec2>();

        Assert.That(grid.TryFindPath(V(3, 3), V(15, 15), path), Is.False);
        Assert.That(path, Is.Empty);
    }

    [Test]
    public void A_goal_inside_a_wall_is_moved_to_the_nearest_open_point()
    {
        NavGrid grid = Field(Rect(9, 9, 11, 11));
        var path = new List<Vec2>();

        Assert.That(grid.TryFindPath(V(3, 10), V(9.2f, 10), path), Is.True);
        Vec2 end = path[^1];
        Assert.That(grid.IsOpen(end), Is.True);
        Assert.That(Vec2.Distance(end, V(9.2f, 10)), Is.LessThan(1.0f), "snapped to the wall's near side");
    }

    [Test]
    public void A_start_inside_a_wall_is_moved_out_first()
    {
        NavGrid grid = Field(Rect(9, 9, 11, 11));
        var path = new List<Vec2>();

        Assert.That(grid.TryFindPath(V(9.1f, 10), V(3, 10), path), Is.True);
        Assert.That(path[^1], Is.EqualTo(V(3, 10)));
    }

    [Test]
    public void Paths_do_not_squeeze_between_diagonally_touching_blocks()
    {
        // A diagonal chain of blocked cells from corner to corner splits the field; diagonal steps through it are banned.
        NavGrid grid = NavGrid.Build(10, 10, Rect(0, 0, 10, 10), Array.Empty<Vec2[]>(), 0.5f, 0f);
        for (int i = 0; i < 20; i++)
            grid.SetBlocked(Rect(i * 0.5f, i * 0.5f, i * 0.5f + 0.5f, i * 0.5f + 0.5f), true);
        var path = new List<Vec2>();

        Assert.That(grid.TryFindPath(V(7.25f, 2.25f), V(2.25f, 7.25f), path), Is.False);
    }

    [Test]
    public void Run_time_blocking_changes_paths_and_unblocking_restores_them()
    {
        NavGrid grid = Field();
        var path = new List<Vec2>();
        Vec2[] wall = Rect(9.5f, 0, 10.5f, 15);

        grid.SetBlocked(wall, true);
        Assert.That(grid.TryFindPath(V(5, 5), V(15, 5), path), Is.True);
        Assert.That(path, Has.Count.GreaterThan(1));

        grid.SetBlocked(wall, false);
        Assert.That(grid.TryFindPath(V(5, 5), V(15, 5), path), Is.True);
        Assert.That(path, Has.Count.EqualTo(1));
    }

    [Test]
    public void Searches_are_deterministic()
    {
        NavGrid a = Field(Rect(9.5f, 0, 10.5f, 15), Rect(4, 16, 16, 17));
        NavGrid b = Field(Rect(9.5f, 0, 10.5f, 15), Rect(4, 16, 16, 17));
        var pa = new List<Vec2>();
        var pb = new List<Vec2>();

        for (int i = 0; i < 5; i++)
        {
            a.TryFindPath(V(2 + i, 3), V(18 - i, 4), pa);
            b.TryFindPath(V(2 + i, 3), V(18 - i, 4), pb);
            Assert.That(pa, Is.EqualTo(pb));
        }
    }

    // ---------------- The Hollow Court ----------------

    [Test]
    public void On_the_Hollow_Court_every_spawn_camp_objective_and_structure_neighbour_is_reachable()
    {
        MapDefinition map = MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
        NavGrid grid = NavGrid.Build(map);
        var path = new List<Vec2>(256);
        Vec2 from = map.Spawns[0].Position;
        var targets = new List<(string Name, Vec2 Point)> { ("enemy spawn", map.Spawns[1].Position) };
        foreach (CampPlacement camp in map.Camps) targets.Add((camp.Id, camp.Position));
        foreach (ObjectivePlacement objective in map.Objectives) targets.Add((objective.Kind.ToString(), objective.Position));
        foreach (StructurePlacement s in map.Structures) targets.Add(($"{s.Team} {s.Kind} {s.Lane} {s.Tier}", s.Position));
        foreach (Lane lane in map.Lanes) foreach (Vec2 w in lane.Waypoints) targets.Add(($"{lane.Id} waypoint", w));

        foreach (var (name, point) in targets)
        {
            Assert.That(grid.TryFindPath(from, point, path), Is.True, $"no path to {name}");
            AssertWalkable(grid, from, path);
            Assert.That(Vec2.Distance(path[^1], point), Is.LessThan(1.5f), $"{name} is not close to open ground");
        }
    }

    [Test]
    public void A_point_on_a_cell_boundary_and_its_mirror_image_are_judged_alike()
    {
        // Walls 0..4 and 16..20 mirror each other; the open strip between them ends on the cell boundaries at 4.5 and
        // 15.5. Math.Floor alone puts 4.5 in the open cell to its right and 15.5 in the shut cell to its right.
        NavGrid grid = Field(Rect(0, 0, 4, 20), Rect(16, 0, 20, 20));
        Assume.That(grid.IsOpen(V(4.75f, 10)) && grid.IsOpen(V(15.25f, 10)), Is.True);
        Assume.That(grid.IsOpen(V(4.25f, 10)) || grid.IsOpen(V(15.75f, 10)), Is.False);

        Assert.That(grid.IsOpen(V(4.5f, 10)), Is.EqualTo(grid.IsOpen(V(15.5f, 10))));
        Assert.That(grid.HasLineOfSight(V(4.5f, 10), V(15.5f, 10)), Is.EqualTo(grid.HasLineOfSight(V(15.5f, 10), V(4.5f, 10))));
    }

    [Test]
    public void Line_of_sight_is_the_same_both_ways_from_a_point_on_the_centre_line()
    {
        // The wall's clearance shuts the cell just left of x = 10 and leaves the one to its right open.
        NavGrid grid = Field(Rect(2, 2, 9.3f, 18));
        Assume.That(grid.IsOpen(V(9.75f, 10)), Is.False);
        Assume.That(grid.IsOpen(V(10.25f, 10)), Is.True);

        Assert.That(grid.HasLineOfSight(V(10, 10), V(16, 10)), Is.True, "looking away from the wall");
        Assert.That(grid.HasLineOfSight(V(16, 10), V(10, 10)), Is.True, "and back");
    }

    [Test]
    public void The_nearest_open_point_is_the_nearest_by_distance_not_by_rings_of_cells()
    {
        // A block round p with a notch at one corner: the notch is 6 cells out on both axes (4.24 m), the open ground
        // straight out is 8 cells away (4 m). Searching ring by ring would stop at the notch.
        NavGrid grid = Field();
        grid.SetBlocked(new[] { V(6.5f, 6.5f), V(14, 6.5f), V(14, 13), V(13, 13), V(13, 14), V(6.5f, 14) }, true);
        Vec2 p = V(10.25f, 10.25f);
        Assume.That(grid.IsOpen(V(13.25f, 13.25f)), Is.True);

        Assert.That(grid.TryNearestOpen(p, out Vec2 open), Is.True);
        Assert.That(Vec2.Distance(open, p), Is.EqualTo(4f).Within(1e-4f), $"{open}");
    }

    [Test]
    public void Equally_near_open_points_are_chosen_alike_for_a_point_and_its_mirror_image()
    {
        // Blocks narrow in x and tall in y, mirror images across x = 10: from inside, left and right are equally near.
        NavGrid grid = Field();
        grid.SetBlocked(Rect(4, 7.25f, 6.5f, 13.25f), true);
        grid.SetBlocked(Rect(13.5f, 7.25f, 16, 13.25f), true);
        Vec2 p = V(5.25f, 10.25f), m = V(14.75f, 10.25f);

        Assert.That(grid.TryNearestOpen(p, out Vec2 a), Is.True);
        Assert.That(grid.TryNearestOpen(m, out Vec2 b), Is.True);
        Assert.That(Vec2.Distance(a, p), Is.EqualTo(1.5f).Within(1e-4f));
        Assert.That(b, Is.EqualTo(V(20 - a.X, a.Y)), $"{a} and {b}");
    }

    [Test]
    public void A_detour_round_a_block_and_its_mirror_image_go_round_mirror_image_sides()
    {
        // Each block sits square across its walk, so going round left or right ties exactly: the tie must be broken
        // the same way relative to each start, not by raw cell number.
        NavGrid grid = Field(Rect(4.25f, 8, 8.25f, 12), Rect(11.75f, 8, 15.75f, 12));
        var path = new List<Vec2>();
        var mirrored = new List<Vec2>();

        Assert.That(grid.TryFindPath(V(6.25f, 3), V(6.25f, 17), path), Is.True);
        Assert.That(grid.TryFindPath(V(13.75f, 3), V(13.75f, 17), mirrored), Is.True);

        Assert.That(mirrored, Has.Count.EqualTo(path.Count));
        for (int i = 0; i < path.Count; i++)
            Assert.That(Vec2.Distance(mirrored[i], V(20 - path[i].X, path[i].Y)), Is.LessThan(1e-4f), $"{string.Join(" ", path)} against {string.Join(" ", mirrored)}");
    }

    [Test]
    public void On_the_Hollow_Court_every_point_on_the_half_metre_lattice_is_open_exactly_when_its_mirror_image_is()
    {
        // Every integer map coordinate (spawns, lane ends, camps) sits on a cell boundary.
        MapDefinition map = MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
        NavGrid grid = NavGrid.Build(map);
        int mismatches = 0;
        string first = "";
        for (float x = 0f; x <= map.Width; x += 0.5f)
        for (float y = 0f; y <= map.Height; y += 0.5f)
        {
            Vec2 p = V(x, y), m = map.Mirror(p);
            if (grid.IsOpen(p) == grid.IsOpen(m)) continue;
            if (mismatches++ == 0) first = $"{p} is {(grid.IsOpen(p) ? "open" : "shut")} but {m} is not";
        }
        Assert.That(mismatches, Is.Zero, first);
    }

    [Test]
    public void On_the_Hollow_Court_a_path_and_its_mirror_image_are_the_same_walk()
    {
        MapDefinition map = MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
        NavGrid grid = NavGrid.Build(map);
        var path = new List<Vec2>(256);
        var mirrored = new List<Vec2>(256);
        var starts = new List<Vec2> { map.Spawns[0].Position };
        foreach (Lane lane in map.Lanes) starts.Add(lane.Waypoints[0]);
        var goals = new List<Vec2>();
        foreach (CampPlacement camp in map.Camps) goals.Add(camp.Position);
        foreach (ObjectivePlacement objective in map.Objectives) goals.Add(objective.Position);
        foreach (Lane lane in map.Lanes) goals.AddRange(lane.Waypoints);

        foreach (Vec2 start in starts)
        foreach (Vec2 goal in goals)
        {
            Assert.That(grid.TryFindPath(start, goal, path), Is.True);
            Assert.That(grid.TryFindPath(map.Mirror(start), map.Mirror(goal), mirrored), Is.True);
            Assert.That(mirrored, Has.Count.EqualTo(path.Count), $"{start} -> {goal}: {string.Join(" ", path)} against {string.Join(" ", mirrored)}");
            for (int i = 0; i < path.Count; i++)
                Assert.That(Vec2.Distance(mirrored[i], map.Mirror(path[i])), Is.LessThan(1e-3f),
                    $"{start} -> {goal}, corner {i}: {string.Join(" ", path)} against {string.Join(" ", mirrored)}");
        }
    }

    [Test]
    public void On_the_Hollow_Court_searches_allocate_nothing_and_stay_fast()
    {
        MapDefinition map = MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
        var watch = Stopwatch.StartNew();
        NavGrid grid = NavGrid.Build(map);
        long buildMs = watch.ElapsedMilliseconds;
        var path = new List<Vec2>(512);
        Vec2 a = map.Spawns[0].Position, b = map.Spawns[1].Position;
        Vec2 moatCamp = map.Camps[0].Position;

        grid.TryFindPath(a, b, path); // warm-up (JIT)
        watch.Restart();
        const int searches = 50, runs = 3;
        int expanded = 0;
        long allocated = Allocations.Fewest(() =>
        {
            for (int i = 0; i < searches; i++)
            {
                grid.TryFindPath(i % 2 == 0 ? a : moatCamp, i % 2 == 0 ? b : a, path);
                expanded += grid.LastExpanded;
            }
        }, runs);
        double perSearchMs = watch.Elapsed.TotalMilliseconds / (searches * runs);
        expanded /= runs;

        TestContext.Progress.WriteLine($"NavGrid {grid.Columns}x{grid.Rows}: build {buildMs} ms, {perSearchMs:F3} ms per long search, {expanded / searches} cells expanded on average");
        Assert.That(allocated, Is.EqualTo(0), "path searches must not allocate");
        Assert.That(perSearchMs, Is.LessThan(20.0), "long searches are rare; this is a loose ceiling for slow CI machines");
    }
}
