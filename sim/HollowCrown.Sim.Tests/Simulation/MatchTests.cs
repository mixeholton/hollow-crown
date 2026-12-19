using System;
using System.Collections.Generic;

namespace HollowCrown.Sim.Tests.Simulation;

public class MatchTests
{
    /// <summary>Test system that writes its name into a shared log each tick.</summary>
    private sealed class RecordingSystem : ISimSystem
    {
        private readonly List<string> _log;
        public RecordingSystem(SimPhase phase, string name, List<string> log)
        {
            Phase = phase;
            Name = name;
            _log = log;
        }
        public SimPhase Phase { get; }
        public string Name { get; }
        public void Tick(World world) => _log.Add(Name);
    }

    private sealed class CountingSystem : ISimSystem
    {
        public SimPhase Phase => SimPhase.Movement;
        public string Name => "count";
        public long LastTickSeen = -1;
        public int Runs;
        public void Tick(World world)
        {
            Runs++;
            LastTickSeen = world.Tick;
        }
    }

    private static World NewWorld() => new(unitCapacity: 16, seed: 1);

    [Test]
    public void Step_advances_tick_and_time()
    {
        var match = new Match(NewWorld(), Array.Empty<ISimSystem>());

        for (int i = 0; i < 30; i++) match.Step();

        Assert.That(match.World.Tick, Is.EqualTo(30));
        Assert.That(match.World.TimeSeconds, Is.EqualTo(1.0).Within(1e-9));
    }

    [Test]
    public void Systems_run_in_phase_order_whatever_the_registration_order()
    {
        var log = new List<string>();
        ISimSystem[] systems =
        {
            new RecordingSystem(SimPhase.Cleanup, "cleanup", log),
            new RecordingSystem(SimPhase.Movement, "movement", log),
            new RecordingSystem(SimPhase.Commands, "commands", log),
            new RecordingSystem(SimPhase.Vision, "vision", log),
            new RecordingSystem(SimPhase.Combat, "combat", log),
        };
        var match = new Match(NewWorld(), systems);

        match.Step();

        Assert.That(log, Is.EqualTo(new[] { "commands", "movement", "combat", "vision", "cleanup" }));
    }

    [Test]
    public void Systems_in_the_same_phase_keep_registration_order()
    {
        var log = new List<string>();
        ISimSystem[] systems =
        {
            new RecordingSystem(SimPhase.Combat, "attacks", log),
            new RecordingSystem(SimPhase.Commands, "commands", log),
            new RecordingSystem(SimPhase.Combat, "casts", log),
        };
        var match = new Match(NewWorld(), systems);

        match.Step();

        Assert.That(log, Is.EqualTo(new[] { "commands", "attacks", "casts" }));
    }

    [Test]
    public void Phase_order_matches_the_blueprint()
    {
        var phases = (SimPhase[])Enum.GetValues(typeof(SimPhase));
        Assert.That(phases, Is.EqualTo(new[]
        {
            SimPhase.Statuses, SimPhase.Commands, SimPhase.Ai, SimPhase.Casting, SimPhase.Movement, SimPhase.Combat,
            SimPhase.Projectiles, SimPhase.Areas, SimPhase.Economy, SimPhase.Vision,
            SimPhase.Cleanup,
        }));
    }

    [Test]
    public void Each_system_runs_once_per_step_and_sees_the_new_tick()
    {
        var counter = new CountingSystem();
        var match = new Match(NewWorld(), new ISimSystem[] { counter });

        match.Step();
        match.Step();

        Assert.That(counter.Runs, Is.EqualTo(2));
        Assert.That(counter.LastTickSeen, Is.EqualTo(2));
    }

    [Test]
    public void Stepping_allocates_nothing()
    {
        var match = new Match(NewWorld(), new ISimSystem[] { new CountingSystem(), new CountingSystem() });
        for (int i = 0; i < 10; i++) match.Step();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) match.Step();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void Same_seed_gives_same_world_random_stream()
    {
        var a = new World(unitCapacity: 4, seed: 77);
        var b = new World(unitCapacity: 4, seed: 77);
        for (int i = 0; i < 100; i++)
            Assert.That(a.Rng.NextUInt(), Is.EqualTo(b.Rng.NextUInt()));
    }
}
