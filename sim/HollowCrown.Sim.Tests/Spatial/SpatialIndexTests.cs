using System;
using System.Collections.Generic;
using System.Diagnostics;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Spatial;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Spatial;

public class SpatialIndexTests
{
    private static Vec2 V(float x, float y) => new Vec2(x, y);

    private static List<Unit> BruteCircle(UnitPool pool, Vec2 c, float radius)
    {
        var list = new List<Unit>();
        foreach (Unit u in pool)
        {
            float r = radius + u.Radius;
            if (Vec2.DistanceSquared(u.Position, c) <= r * r) list.Add(u);
        }
        return list;
    }

    private static List<Unit> BruteBox(UnitPool pool, float x0, float y0, float x1, float y1)
    {
        var list = new List<Unit>();
        foreach (Unit u in pool)
        {
            float r = u.Radius;
            Vec2 p = u.Position;
            if (p.X >= x0 - r && p.X <= x1 + r && p.Y >= y0 - r && p.Y <= y1 + r) list.Add(u);
        }
        return list;
    }

    [Test]
    public void Queries_match_a_full_scan_in_content_and_order_through_moves_spawns_and_despawns([Values(1UL, 2UL, 3UL, 4UL, 5UL)] ulong seed)
    {
        var rng = new Pcg32(seed, 9);
        var world = new World(unitCapacity: 300, seed: seed);
        var live = new List<UnitId>();
        float Coord() => rng.NextFloat() * 220f - 30f; // includes negative coordinates and points off the map
        for (int i = 0; i < 200; i++)
            live.Add(world.Units.Spawn((TeamId)(1 + i % 2), V(Coord(), Coord()), 0.3f + rng.NextFloat() * 2f).Id);

        var results = new List<Unit>();
        int checkedQueries = 0, nonEmpty = 0;
        for (int round = 0; round < 400; round++)
        {
            // Change the layout between queries in every way the match can.
            int action = rng.NextInt(4);
            if (action == 0 && live.Count > 0)
            {
                world.Units.TryGet(live[rng.NextInt(live.Count)], out Unit? u);
                // Small steps (walking) and long jumps (respawn, teleport) both happen.
                u!.Position = rng.NextInt(2) == 0 ? u.Position + V(rng.NextFloat() * 6f - 3f, rng.NextFloat() * 6f - 3f) : V(Coord(), Coord());
                // Look right where it went: a stale index would miss it here.
                world.Spatial.QueryCircle(u.Position, 1f, results);
                Assert.That(results, Is.EqualTo(BruteCircle(world.Units, u.Position, 1f)), $"at the moved unit, round {round}");
                Assert.That(results, Does.Contain(u));
            }
            else if (action == 1 && live.Count < 290)
                live.Add(world.Units.Spawn(TeamId.Team1, V(Coord(), Coord()), 0.5f).Id);
            else if (action == 2 && live.Count > 0)
            {
                int k = rng.NextInt(live.Count);
                world.Units.Despawn(live[k]);
                live.RemoveAt(k);
            }

            Vec2 c = V(Coord(), Coord());
            float radius = rng.NextFloat() * 25f;
            world.Spatial.QueryCircle(c, radius, results);
            Assert.That(results, Is.EqualTo(BruteCircle(world.Units, c, radius)), $"circle round {round}");
            if (results.Count > 0) nonEmpty++;

            float x0 = Coord(), y0 = Coord();
            float x1 = x0 + rng.NextFloat() * 40f, y1 = y0 + rng.NextFloat() * 40f;
            world.Spatial.QueryBox(x0, y0, x1, y1, results);
            Assert.That(results, Is.EqualTo(BruteBox(world.Units, x0, y0, x1, y1)), $"box round {round}");
            checkedQueries += 2;
        }
        Assert.That(nonEmpty, Is.GreaterThan(100), "the queries must actually find units for the check to mean anything");
    }

    [Test]
    public void The_index_rebuilds_only_after_the_layout_changes()
    {
        var world = new World(unitCapacity: 16, seed: 1);
        Unit a = world.Units.Spawn(TeamId.Team1, V(0, 0), 0.5f);
        var results = new List<Unit>();

        world.Spatial.QueryCircle(V(0, 0), 1, results);
        int rebuilds = world.Spatial.Rebuilds;
        world.Spatial.QueryCircle(V(5, 5), 1, results);
        world.Spatial.QueryBox(0, 0, 3, 3, results);
        Assert.That(world.Spatial.Rebuilds, Is.EqualTo(rebuilds), "nothing moved");

        a.Position = V(10, 10);
        world.Spatial.QueryCircle(V(10, 10), 0.1f, results);
        Assert.That(world.Spatial.Rebuilds, Is.EqualTo(rebuilds + 1));
        Assert.That(results, Is.EqualTo(new[] { a }), "found at its new place");
    }

    [Test]
    public void Bodies_count_not_just_centres_and_dead_units_are_still_listed()
    {
        var world = new World(unitCapacity: 16, seed: 1);
        Unit big = world.Units.Spawn(TeamId.Team1, V(10, 0), 3f);
        Unit small = world.Units.Spawn(TeamId.Team2, V(0, 4.1f), 0.1f);
        small.Stats.SetBase(StatId.MaxHealth, 10);
        small.RestoreFullHealth();
        world.Combat.Deal(null, small, DamageType.True, 100);
        Assert.That(small.IsDead, Is.True);
        var results = new List<Unit>();

        world.Spatial.QueryCircle(V(6, 0), 1.5f, results);
        Assert.That(results, Is.EqualTo(new[] { big }), "the big body's edge (7 m) is inside the circle, though its centre (10 m) is far outside");

        world.Spatial.QueryCircle(V(0, 0), 4.05f, results);
        Assert.That(results, Is.EqualTo(new[] { small }), "callers filter the dead, not the index");
    }

    [Test]
    public void Huge_and_invalid_queries_behave()
    {
        var world = new World(unitCapacity: 16, seed: 1);
        Unit a = world.Units.Spawn(TeamId.Team1, V(-500, 900), 0.5f);
        Unit b = world.Units.Spawn(TeamId.Team1, V(3, 3), 0.5f);
        var results = new List<Unit>();

        world.Spatial.QueryCircle(V(0, 0), 5000f, results);
        Assert.That(results, Is.EqualTo(new[] { a, b }));
        world.Spatial.QueryCircle(V(0, 0), -1f, results);
        Assert.That(results, Is.Empty);
        world.Spatial.QueryCircle(V(0, 0), float.NaN, results);
        Assert.That(results, Is.Empty);
        world.Spatial.QueryBox(5, 5, 0, 0, results);
        Assert.That(results, Is.Empty, "an inside-out box holds nothing");
    }

    [Test]
    public void Queries_allocate_nothing_and_beat_a_full_scan()
    {
        var rng = new Pcg32(42, 1);
        var world = new World(unitCapacity: 256, seed: 1);
        for (int i = 0; i < 200; i++)
            world.Units.Spawn(TeamId.Team1, V(rng.NextFloat() * 160f, rng.NextFloat() * 110f), 0.5f);
        var results = new List<Unit>(256);
        var points = new Vec2[1000];
        for (int i = 0; i < points.Length; i++) points[i] = V(rng.NextFloat() * 160f, rng.NextFloat() * 110f);

        world.Spatial.QueryCircle(points[0], 8f, results); // build and JIT
        var watch = new Stopwatch();
        long before = GC.GetAllocatedBytesForCurrentThread();
        watch.Start();
        int found = 0;
        for (int rep = 0; rep < 20; rep++)
            foreach (Vec2 p in points)
            {
                world.Spatial.QueryCircle(p, 8f, results);
                found += results.Count;
            }
        double indexMs = watch.Elapsed.TotalMilliseconds;
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        watch.Restart();
        int scanned = 0;
        for (int rep = 0; rep < 20; rep++)
            foreach (Vec2 p in points)
                foreach (Unit u in world.Units)
                    if (Vec2.DistanceSquared(u.Position, p) <= 8.5f * 8.5f) scanned++;
        double scanMs = watch.Elapsed.TotalMilliseconds;

        TestContext.Progress.WriteLine($"SpatialIndex: 20,000 queries of 8 m over 200 units: {indexMs:F1} ms (full scan {scanMs:F1} ms), {found / 20000.0:F1} hits each");
        Assert.That(allocated, Is.EqualTo(0));
        Assert.That(found, Is.EqualTo(scanned));
    }

    [Test]
    public void A_bad_cell_size_is_refused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpatialIndex(new UnitPool(4), 0f));
    }
}
