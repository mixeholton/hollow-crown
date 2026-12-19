using System;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Determinism;

/// <summary>
/// Same seed + same commands must give the same state hash on every tick (docs/BLUEPRINT.md §2.1, §11.1).
/// </summary>
public class DeterminismTests
{
    private const int Ticks = 10_000;

    private static Match NewMatch(ulong seed) =>
        new(new World(unitCapacity: 64, seed: seed),
            new ISimSystem[] { new CommandSystem(), new MovementSystem() });

    /// <summary>
    /// A scripted "chaos player": spawns, moves, stops and despawns units at random, using the world's own
    /// random stream so the script is part of the deterministic simulation.
    /// </summary>
    private static void ChaosInput(World world, UnitId[] handles, int extraMoveTick = -1)
    {
        Pcg32 rng = world.Rng;
        int slot = rng.NextInt(handles.Length);
        bool alive = world.Units.TryGet(handles[slot], out Unit? unit);

        switch (rng.NextInt(10))
        {
            case 0:
                if (!alive && world.Units.Count < world.Units.Capacity)
                {
                    Unit spawned = world.Units.Spawn(
                        (TeamId)(1 + rng.NextInt(2)), new Vec2(rng.Range(0, 150), rng.Range(0, 150)), 0.5f);
                    spawned.Stats.SetBase(StatId.MoveSpeed, rng.Range(2.5f, 4.5f));
                    handles[slot] = spawned.Id;
                }
                break;
            case 1:
                if (alive) world.Units.Despawn(unit!.Id);
                break;
            case 2:
                if (alive) world.Commands.Enqueue(Command.Stop(unit!.Id));
                break;
            default:
                if (alive)
                    world.Commands.Enqueue(Command.Move(unit!.Id, new Vec2(rng.Range(0, 150), rng.Range(0, 150))));
                break;
        }

        if (world.Tick == extraMoveTick)
        {
            // Send one extra order to the first living unit (there is always one by tick 500).
            foreach (Unit first in world.Units)
            {
                world.Commands.Enqueue(Command.Move(first.Id, new Vec2(1, 1)));
                break;
            }
        }
    }

    [Test]
    public void Same_seed_and_inputs_give_identical_hashes_every_tick()
    {
        Match a = NewMatch(seed: 2026), b = NewMatch(seed: 2026);
        var handlesA = new UnitId[48];
        var handlesB = new UnitId[48];
        var hasherA = new StateHasher();
        var hasherB = new StateHasher();

        for (int tick = 0; tick < Ticks; tick++)
        {
            ChaosInput(a.World, handlesA);
            ChaosInput(b.World, handlesB);
            a.Step();
            b.Step();

            ulong hashA = hasherA.Hash(a.World), hashB = hasherB.Hash(b.World);
            if (hashA != hashB)
                Assert.Fail($"Desync at tick {a.World.Tick}: {hashA:X16} vs {hashB:X16}");
        }

        Assert.That(a.World.Units.Count, Is.GreaterThan(0), "the script should leave units alive");
    }

    [Test]
    public void Different_seeds_give_different_hashes()
    {
        Match a = NewMatch(seed: 1), b = NewMatch(seed: 2);
        var handlesA = new UnitId[48];
        var handlesB = new UnitId[48];
        for (int tick = 0; tick < 300; tick++)
        {
            ChaosInput(a.World, handlesA);
            ChaosInput(b.World, handlesB);
            a.Step();
            b.Step();
        }

        Assert.That(new StateHasher().Hash(a.World), Is.Not.EqualTo(new StateHasher().Hash(b.World)));
    }

    [Test]
    public void One_extra_command_changes_the_hash()
    {
        Match a = NewMatch(seed: 5), b = NewMatch(seed: 5);
        var handlesA = new UnitId[48];
        var handlesB = new UnitId[48];
        bool diverged = false;
        for (int tick = 0; tick < 2000 && !diverged; tick++)
        {
            ChaosInput(a.World, handlesA);
            ChaosInput(b.World, handlesB, extraMoveTick: 500);
            a.Step();
            b.Step();
            diverged = new StateHasher().Hash(a.World) != new StateHasher().Hash(b.World);
        }

        Assert.That(diverged, Is.True, "the hash must notice a single changed order");
    }

    [Test]
    public void Moving_one_unit_by_a_millimetre_changes_the_hash()
    {
        var world = new World(unitCapacity: 4, seed: 1);
        Unit unit = world.Units.Spawn(TeamId.Team1, new Vec2(10, 10), 0.5f);
        var hasher = new StateHasher();
        ulong before = hasher.Hash(world);

        unit.Position += new Vec2(0.001f, 0);

        Assert.That(hasher.Hash(world), Is.Not.EqualTo(before));
    }

    [Test]
    public void Hashing_allocates_nothing_after_warm_up()
    {
        var world = new World(unitCapacity: 400, seed: 1);
        for (int i = 0; i < 400; i++) world.Units.Spawn(TeamId.Team1, new Vec2(i, i), 0.5f);
        var hasher = new StateHasher();
        hasher.Hash(world);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) hasher.Hash(world);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }
}
