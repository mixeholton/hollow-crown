using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Terrain;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Combat;

/// <summary>The map's own walls stop line projectiles where they first touch them (docs/BLUEPRINT.md §13).</summary>
public class MapWallTests
{
    private sealed class Recorder : IEffect
    {
        public readonly List<UnitId> Hits = new List<UnitId>();
        public void Apply(in EffectContext context) => Hits.Add(context.Target!.Id);
    }

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    // A 2 m block across y 8..12, and an L whose arms leave an open notch over x 22..26, y 2..8.
    private static readonly Vec2[] Block = { V(10, 8), V(12, 8), V(12, 12), V(10, 12) };
    private static readonly Vec2[] Ell = { V(20, 0), V(26, 0), V(26, 2), V(22, 2), V(22, 8), V(20, 8) };

    private World _world = null!;
    private Match _match = null!;
    private Unit _archer = null!;
    private Recorder _hits = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(16, seed: 8) { MapWalls = new MapWalls(new[] { Block, Ell }) };
        _match = new Match(_world, new ISimSystem[] { new MovementSystem(), new ProjectileSystem() });
        _archer = _world.Units.Spawn(TeamId.Team1, V(5, 10), 0.5f);
        _hits = new Recorder();
    }

    private Unit Foe(Vec2 at)
    {
        Unit u = _world.Units.Spawn(TeamId.Team2, at, 0.5f);
        u.Stats.SetBase(HollowCrown.Sim.Stats.StatId.MaxHealth, 100);
        u.RestoreFullHealth();
        return u;
    }

    private void Fire(Vec2 direction, float range = 15f, int maxHits = 3)
    {
        Assert.That(_world.Projectiles.SpawnLine(_archer, direction, 20f, range, 0.5f, maxHits, Affects.Enemies, 1,
            new IEffect[] { _hits }), Is.True);
        for (int i = 0; i < 60 && _world.Projectiles.Count > 0; i++) _match.Step();
        Assert.That(_world.Projectiles.Count, Is.EqualTo(0), "the bolt is spent");
    }

    [Test]
    public void A_wall_stops_the_bolt_and_shields_whoever_stands_behind_it()
    {
        Unit before = Foe(V(8, 10));
        Unit behind = Foe(V(15, 10));
        Fire(V(1, 0));
        Assert.That(_hits.Hits, Is.EqualTo(new[] { before.Id }), "the one in front is hit; the wall takes the rest");
        Assert.That(_hits.Hits, Does.Not.Contain(behind.Id));
    }

    [Test]
    public void A_clear_line_past_the_wall_still_hits()
    {
        Unit beside = Foe(V(15, 13.2f)); // the bolt at y 13 passes 1 m above the block
        _archer.Position = V(5, 13);
        Fire(V(1, 0));
        Assert.That(_hits.Hits, Is.EqualTo(new[] { beside.Id }));
    }

    [Test]
    public void A_bolt_flies_through_the_notch_of_an_L_shaped_wall()
    {
        Unit inNotch = Foe(V(23, 5)); // inside the L's open corner
        _archer.Position = V(30, 5);
        Fire(V(-1, 0));
        Assert.That(_hits.Hits, Is.EqualTo(new[] { inNotch.Id }), "a convex outline would have stopped it at x 26");
    }

    [Test]
    public void The_first_touch_is_exact_for_any_simple_polygon()
    {
        Assert.That(Geometry.SegmentFirstHitPolygon(V(30, 5), V(-1, 0), 20f, Ell, out float along), Is.True);
        Assert.That(along, Is.EqualTo(8f).Within(1e-4f), "the inner arm at x 22");
        Assert.That(Geometry.SegmentFirstHitPolygon(V(30, 1), V(-1, 0), 20f, Ell, out along), Is.True);
        Assert.That(along, Is.EqualTo(4f).Within(1e-4f), "the outer edge at x 26");
        Assert.That(Geometry.SegmentFirstHitPolygon(V(10, 5), V(1, 0), 20f, Ell, out along), Is.True);
        Assert.That(along, Is.EqualTo(10f).Within(1e-4f), "from the west the outer edge at x 20 comes first");
        Assert.That(Geometry.SegmentFirstHitPolygon(V(21, 4), V(1, 0), 5f, Ell, out along), Is.True);
        Assert.That(along, Is.EqualTo(0f), "starting inside");
        Assert.That(Geometry.SegmentFirstHitPolygon(V(30, 5), V(-1, 0), 7.9f, Ell, out _), Is.False, "falls short");
        Assert.That(Geometry.SegmentFirstHitPolygon(V(30, 10), V(-1, 0), 20f, Ell, out _), Is.False, "passes above");
    }

    [Test]
    public void Of_several_walls_the_nearest_counts_whatever_their_order()
    {
        Vec2[] far = { V(16, 8), V(18, 8), V(18, 12), V(16, 12) };
        Assert.That(new MapWalls(new[] { Block, far }).FirstHit(V(5, 10), V(1, 0), 20f, out float along), Is.True);
        Assert.That(along, Is.EqualTo(5f).Within(1e-4f));
        Assert.That(new MapWalls(new[] { far, Block }).FirstHit(V(5, 10), V(1, 0), 20f, out along), Is.True);
        Assert.That(along, Is.EqualTo(5f).Within(1e-4f));
    }

    [Test]
    public void The_court_map_feeds_its_walls_in()
    {
        MapDefinition map = MapLoader.Load(System.IO.File.ReadAllText(Claimants.ClaimantCatalogueTests.ContentPath("content/maps/hollow_court.json")));
        var walls = MapWalls.Build(map);
        Assert.That(walls.Count, Is.EqualTo(map.Walls.Count));
        Assert.That(walls.Count, Is.GreaterThan(0));
    }

    [Test]
    public void Wall_checks_allocate_nothing()
    {
        Foe(V(8, 10));
        Fire(V(1, 0)); // warm-up: the systems size their buffers on first use
        _world.Projectiles.SpawnLine(_archer, V(1, 0), 20f, 15f, 0.5f, 3, Affects.Enemies, 1, new IEffect[] { new NoOp() });
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 30; i++) _match.Step();
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
    }

    private sealed class NoOp : IEffect
    {
        public void Apply(in EffectContext context) { }
    }
}
