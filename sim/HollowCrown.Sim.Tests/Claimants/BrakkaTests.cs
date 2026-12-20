using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Terrain;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Brakka, the Royal Mason: walls that are real terrain for 4 s (docs/BLUEPRINT.md §13).</summary>
public class BrakkaTests
{
    private const int WallSlot = 2;
    private const int CollapseSlot = AbilitySlots.Ultimate;

    private World _world = null!;
    private Match _match = null!;
    private Unit _brakka = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        Vec2[] arena = { V(0, 0), V(60, 0), V(60, 40), V(0, 40) };
        _world = new World(32, seed: 6) { Navigation = NavGrid.Build(60, 40, arena, Array.Empty<Vec2[]>()) };
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
            new ProjectileSystem(), new AreaSystem(), new TerrainSystem(),
        });
        ClaimantDefinition def = ClaimantCatalogueTests.Roster().Get("claimant.brakka");
        _brakka = ClaimantSetup.Spawn(_world, def, TeamId.Team1, V(24, 20));
        for (int slot = 0; slot < 4; slot++) _brakka.Abilities.Learn(slot);
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private Unit Enemy(Vec2 at)
    {
        Unit u = _world.Units.Spawn(TeamId.Team2, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 2000);
        u.Stats.SetBase(StatId.MoveSpeed, 4);
        u.RestoreFullHealth();
        return u;
    }

    private Vec2[] Wall(int slot) => new[] { _world.Terrain.Corner(slot, 0), _world.Terrain.Corner(slot, 1), _world.Terrain.Corner(slot, 2), _world.Terrain.Corner(slot, 3) };

    private static Vec2[] Closed(Vec2[] polygon) => new[] { polygon[0], polygon[1], polygon[2], polygon[3], polygon[0] };

    private void RaiseWallAt(Vec2 point)
    {
        _world.Commands.Enqueue(Command.Cast(_brakka.Id, WallSlot, point));
        _match.Step();
        Assert.That(_world.Terrain.Count, Is.EqualTo(1), "the wall is up");
    }

    private static IEffect Skillshot()
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        const string json = """
            { "schema": 1, "abilities": [ { "id": "test.bolt", "targeting": { "type": "Direction", "range": 20 }, "cooldown": 1,
              "effects": [ { "type": "SpawnProjectile", "speed": 30, "range": 20, "width": 0.6,
                "onHit": [ { "type": "Damage", "damageType": "True", "amount": 100 } ] } ] } ] }
            """;
        return AbilityLibrary.Load(json, registry).Get("test.bolt").Effects[0];
    }

    [Test]
    public void The_wall_rises_across_the_aim_line_and_shuts_its_ground()
    {
        RaiseWallAt(V(30, 20));
        Vec2[] wall = Wall(0);

        Assert.That(Geometry.Contains(wall, V(30, 20)), Is.True);
        Assert.That(Geometry.Contains(wall, V(30, 22.3f)), Is.True, "rank 1 is 5 m long, running across the aim");
        Assert.That(Geometry.Contains(wall, V(30, 23)), Is.False);
        Assert.That(Geometry.Contains(wall, V(31, 20)), Is.False, "1 m thick");
        Assert.That(_world.Navigation!.IsOpen(V(30, 20)), Is.False);
        Assert.That(_brakka.Resource, Is.LessThan(_brakka.Stats.Get(StatId.MaxResource)), "it cost mana");
    }

    [Test]
    public void Units_walk_around_the_wall_and_one_caught_inside_is_pushed_out()
    {
        Unit caught = Enemy(V(30, 21));
        Unit walker = Enemy(V(34, 20));
        RaiseWallAt(V(30, 20));
        Vec2[] wall = Wall(0);
        _match.Step();
        Assert.That(Geometry.Contains(wall, caught.Position), Is.False, "pushed out of the stone");

        _world.Commands.Enqueue(Command.Move(walker.Id, V(26, 20)));
        _match.Step(); // the command becomes an order
        int ticks = 0;
        for (; ticks < 120 && walker.Order.Type == OrderType.Move; ticks++)
        {
            _match.Step();
            Assert.That(Geometry.DistanceToPolyline(walker.Position, Closed(wall)), Is.GreaterThanOrEqualTo(walker.Radius - 0.05f),
                "never through the wall, nor clipping it");
            Assert.That(Geometry.Contains(wall, walker.Position), Is.False);
        }
        Assert.That(Vec2.Distance(walker.Position, V(26, 20)), Is.LessThan(0.01f), "but it gets there");
        Assert.That(ticks, Is.GreaterThan((int)(8f / 4f * SimInfo.TicksPerSecond)), "the long way round");
    }

    [Test]
    public void Skillshots_of_both_teams_stop_at_the_wall()
    {
        Unit behind = Enemy(V(36, 20));
        Unit ally = _world.Units.Spawn(TeamId.Team1, V(24, 22), 0.5f);
        ally.Stats.SetBase(StatId.MaxHealth, 2000);
        ally.RestoreFullHealth();
        Unit shooter = Enemy(V(36, 22));
        RaiseWallAt(V(30, 21));
        IEffect bolt = Skillshot();

        bolt.Apply(new EffectContext(_world, _brakka, 1, V(44, 20), null));
        bolt.Apply(new EffectContext(_world, shooter, 1, V(16, 22), null));
        Run(30);

        Assert.That(behind.Health, Is.EqualTo(2000f), "Brakka's own wall stops his team's shot");
        Assert.That(ally.Health, Is.EqualTo(2000f), "and the enemy's");
        Assert.That(_world.Projectiles.Count, Is.EqualTo(0), "both ended at the stone");

        Run(120); // the wall is down
        bolt.Apply(new EffectContext(_world, _brakka, 1, V(44, 20), null));
        Run(30);
        Assert.That(behind.Health, Is.EqualTo(1900f), "with no wall the same shot lands");
    }

    [Test]
    public void The_wall_stands_four_seconds_then_the_ground_opens()
    {
        RaiseWallAt(V(30, 20));
        long raised = _world.Tick;
        long lastTick = raised + SimInfo.SecondsToTicks(4) - 1; // up for ticks raised..lastTick: 120 ticks
        while (_world.Tick < lastTick - 1) _match.Step();
        Assert.That(_world.Terrain.Count, Is.EqualTo(1), "still up for its last tick");
        Assert.That(_world.Navigation!.IsOpen(V(30, 20)), Is.False);
        _match.Step();
        Assert.That(_world.Terrain.Count, Is.EqualTo(0));
        Assert.That(_world.Navigation!.IsOpen(V(30, 20)), Is.True);
    }

    [Test]
    public void Collapse_knocks_up_and_hurts_everyone_in_the_blast_and_walls_it_off()
    {
        Unit near = Enemy(V(29, 20));
        Unit far = Enemy(V(29, 30));
        _brakka.Stats.Level = 6;
        _world.Commands.Enqueue(Command.Cast(_brakka.Id, CollapseSlot, V(29, 21)));
        Run(10);

        Assert.That(near.Health, Is.LessThan(2000f));
        Assert.That(near.Statuses.Has(StatusKind.KnockUp, _world.Tick), Is.True);
        Assert.That(far.Health, Is.EqualTo(2000f));
        Assert.That(_world.Terrain.Count, Is.EqualTo(1));
    }

    [Test]
    public void Walls_are_deterministic_and_raising_them_does_not_allocate()
    {
        ulong Play()
        {
            SetUp();
            Unit walker = Enemy(V(36, 20));
            long allocated = 0;
            for (int i = 0; i < 900; i++)
            {
                if (i % 450 == 10) _world.Commands.Enqueue(Command.Cast(_brakka.Id, WallSlot, V(30, 20)));
                if (i % 60 == 0) _world.Commands.Enqueue(Command.Move(walker.Id, i % 120 == 0 ? V(20, 20) : V(40, 20)));
                long before = GC.GetAllocatedBytesForCurrentThread();
                _match.Step();
                if (i > 5) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Assert.That(allocated, Is.EqualTo(0));
            return new StateHasher().Hash(_world);
        }

        ulong first = Play();
        ulong second = Play();
        Assert.That(second, Is.EqualTo(first));
    }
}
