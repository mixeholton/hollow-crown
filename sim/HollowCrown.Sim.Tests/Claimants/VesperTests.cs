using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Lady Vesper, the Lamplighter: lanterns that light the fog, darkness that blinds (docs/BLUEPRINT.md §13).</summary>
public class VesperTests
{
    private const int Lantern = 1;
    private const int Snuff = 2;

    private const string Field = """
        { "schema": 1, "id": "field", "size": [80, 30], "symmetry": "Point",
          "boundary": [[0, 0], [80, 0], [80, 30], [0, 30]], "walls": [], "brush": [],
          "lanes": [ { "id": "road", "waypoints": [[5, 15], [75, 15]] } ],
          "spawns": [ { "team": "Team1", "position": [1, 15], "radius": 1 }, { "team": "Team2", "position": [79, 15], "radius": 1 } ],
          "structures": [ { "kind": "Throne", "team": "Team1", "position": [2, 15] }, { "kind": "Throne", "team": "Team2", "position": [78, 15] } ],
          "camps": [], "objectives": [] }
        """;

    private World _world = null!;
    private Match _match = null!;
    private Unit _vesper = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(16, seed: 11) { Vision = VisionGrid.Build(MapLoader.Load(Field)) };
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AreaSystem(), new VisionSystem(),
        });
        _vesper = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.vesper"), TeamId.Team1, V(20, 15));
        _vesper.Abilities.Learn(Lantern);
        _vesper.Abilities.Learn(Snuff);
    }

    private Unit Spawn(TeamId team, Vec2 at, float sight)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.RestoreFullHealth();
        u.SightRange = sight;
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    [Test]
    public void A_lantern_lets_her_team_see_into_the_fog_for_six_seconds()
    {
        Unit lurker = Spawn(TeamId.Team2, V(32, 21), 0f); // 13.4 m from her (sight 11), 5.8 m from the lantern (radius 7)
        Unit scout = Spawn(TeamId.Team1, V(28, 19), 0f); // inside the lantern's light, but blind itself
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team1, lurker), Is.False, "hidden in the fog");

        _world.Commands.Enqueue(Command.Cast(_vesper.Id, Lantern, V(27, 18)));
        Run(VisionSystem.UpdateTicks + 1);
        long lit = _world.Tick;
        Assert.That(_world.CanSee(TeamId.Team1, lurker), Is.True, "the lantern shows it");
        Assert.That(_world.CanSee(TeamId.Team2, scout), Is.False, "the lantern is only her team's light");

        while (_world.Tick < lit + SimInfo.SecondsToTicks(6) + VisionSystem.UpdateTicks) _match.Step();
        Assert.That(_world.Lanterns.Count, Is.EqualTo(0));
        Assert.That(_world.CanSee(TeamId.Team1, lurker), Is.False, "burnt out");
    }

    [Test]
    public void Enemies_in_her_darkness_lose_most_of_their_sight()
    {
        Unit watcher = Spawn(TeamId.Team2, V(28, 15), 10f);
        Unit ally = Spawn(TeamId.Team1, V(21, 15), 8f); // 7 m from the watcher
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team2, ally), Is.True, "in plain sight");

        _world.Commands.Enqueue(Command.Cast(_vesper.Id, Snuff, watcher.Position));
        Run(VisionSystem.UpdateTicks * 2);
        Assert.That(watcher.Statuses.Strongest(StatusKind.Nearsight, _world.Tick), Is.EqualTo(0.7f).Within(1e-5f));
        Assert.That(_world.CanSee(TeamId.Team2, ally), Is.False, "3 m of sight left: the ally slips out of view");
        Assert.That(_world.CanSee(TeamId.Team1, watcher), Is.True, "her own team still sees just fine");

        Run((int)SimInfo.SecondsToTicks(5));
        Assert.That(_world.CanSee(TeamId.Team2, ally), Is.True, "light returns when the darkness lifts");
    }

    [Test]
    public void Nearsight_needs_a_magnitude_between_0_and_1()
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        const string json = """
            { "schema": 1, "abilities": [ { "id": "test.dark", "targeting": { "type": "Self" }, "cooldown": 1,
              "effects": [ { "type": "ApplyStatus", "status": "Nearsight", "duration": 1, "magnitude": 2 },
                           { "type": "Reveal", "radius": 0, "duration": 1 } ] } ] }
            """;
        string all = string.Join("\n", Assert.Throws<HollowCrown.Sim.Data.ContentException>(() => AbilityLibrary.Load(json, registry))!.Errors);
        Assert.That(all, Does.Contain("nearsight magnitude must be above 0 and at most 1"));
        Assert.That(all, Does.Contain("radius and duration must be positive"));
    }

    [Test]
    public void Lanterns_and_darkness_are_deterministic_and_allocation_free()
    {
        ulong Play()
        {
            SetUp();
            Unit watcher = Spawn(TeamId.Team2, V(28, 15), 10f);
            long allocated = 0;
            for (int i = 0; i < 900; i++)
            {
                if (i % 450 == 0) _world.Commands.Enqueue(Command.Cast(_vesper.Id, Lantern, V(27, 18)));
                if (i % 450 == 30) _world.Commands.Enqueue(Command.Cast(_vesper.Id, Snuff, watcher.Position));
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
