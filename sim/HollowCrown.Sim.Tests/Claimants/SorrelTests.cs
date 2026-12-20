using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Sorrel, the Dead Queen's Gardener: seeds bloom into heals after 2 s unless an enemy tramples them (docs/BLUEPRINT.md §13).</summary>
public class SorrelTests
{
    private const int Seed = 1;
    private static readonly Vec2 Plot = new Vec2(15, 10);

    private World _world = null!;
    private Match _match = null!;
    private Unit _sorrel = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 4);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AreaSystem(),
            new DeathSystem(),
        });
        _sorrel = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.sorrel"), TeamId.Team1, V(10, 10));
        _sorrel.Abilities.Learn(Seed);
    }

    private Unit Spawn(TeamId team, Vec2 at, float health = 1000f)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, 4);
        u.RestoreFullHealth();
        if (health < 1000f) _world.Combat.Deal(null, u, HollowCrown.Sim.Combat.DamageType.True, 1000f - health);
        u.RespawnPoint = at;
        return u;
    }

    /// <summary>Plants a seed on <see cref="Plot"/>; returns the tick it went into the ground.</summary>
    private long Plant()
    {
        _world.Commands.Enqueue(Command.Cast(_sorrel.Id, Seed, Plot, UnitId.None));
        for (int i = 0; i < 30 && _world.Areas.Count == 0; i++) _match.Step();
        Assert.That(_world.Areas.Count, Is.EqualTo(1), "the seed is in the ground");
        return _world.Tick;
    }

    private void RunTo(long tick)
    {
        while (_world.Tick < tick) _match.Step();
    }

    [Test]
    public void A_seed_blooms_once_after_two_seconds_and_heals_the_allies_around_it()
    {
        Unit ally = Spawn(TeamId.Team1, V(16.5f, 10), health: 500f);
        Unit enemy = Spawn(TeamId.Team2, V(15, 12.4f), health: 500f); // inside the bloom, off the seed itself
        long planted = Plant();

        RunTo(planted + SimInfo.SecondsToTicks(2) - 1);
        Assert.That(ally.Health, Is.EqualTo(500f), "not a moment early");
        _match.Step();
        Assert.That(ally.Health, Is.EqualTo(560f), "60 at rank 1");
        Assert.That(enemy.Health, Is.EqualTo(500f), "blooms heal allies only");

        RunTo(_world.Tick + SimInfo.SecondsToTicks(3));
        Assert.That(ally.Health, Is.EqualTo(560f), "once");
        Assert.That(_world.Areas.Count, Is.EqualTo(0));
    }

    [Test]
    public void An_enemy_stepping_on_the_seed_tramples_it()
    {
        Unit ally = Spawn(TeamId.Team1, V(16.5f, 10), health: 500f);
        Unit enemy = Spawn(TeamId.Team2, V(15, 14));
        long planted = Plant();
        _world.Commands.Enqueue(Command.Move(enemy.Id, V(15, 6))); // straight across the seed

        RunTo(planted + SimInfo.SecondsToTicks(3));
        Assert.That(_world.Areas.Count, Is.EqualTo(0), "the seed is gone");
        Assert.That(ally.Health, Is.EqualTo(500f), "and never bloomed");
    }

    [Test]
    public void Walking_near_the_seed_does_not_trample_it_and_neither_do_allies()
    {
        Unit ally = Spawn(TeamId.Team1, V(15, 10.2f), health: 500f); // an ally standing right on it
        Unit enemy = Spawn(TeamId.Team2, V(13, 13.4f));
        long planted = Plant();
        _world.Commands.Enqueue(Command.Move(enemy.Id, V(17, 13.4f))); // passes 1.4 m from the seed, outside 0.75 + 0.5

        RunTo(planted + SimInfo.SecondsToTicks(2));
        Assert.That(ally.Health, Is.EqualTo(560f), "it bloomed");
    }

    [Test]
    public void A_negative_trample_radius_is_a_content_error()
    {
        const string abilities = """
        { "schema": 1, "abilities": [ { "id": "s", "targeting": { "type": "Point", "range": 5 }, "cooldown": 1,
          "effects": [ { "type": "SpawnArea", "radius": 2, "duration": 1, "interval": 1, "trampleRadius": -1,
            "onPulse": [ { "type": "Heal", "amount": 10 } ] } ] } ] }
        """;
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        string all = string.Join("\n", Assert.Throws<ContentException>(() => AbilityLibrary.Load(abilities, registry))!.Errors);
        Assert.That(all, Does.Contain("trampleRadius cannot be negative"));
    }

    [Test]
    public void Seeds_are_deterministic_and_allocation_free()
    {
        ulong Play()
        {
            SetUp();
            Spawn(TeamId.Team1, V(16, 10), health: 300f);
            Unit enemy = Spawn(TeamId.Team2, V(15, 16));
            long allocated = 0;
            for (int i = 0; i < 900; i++)
            {
                if (i % 150 == 10) _world.Commands.Enqueue(Command.Cast(_sorrel.Id, Seed, Plot, UnitId.None));
                if (i == 400) _world.Commands.Enqueue(Command.Move(enemy.Id, V(15, 4)));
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
