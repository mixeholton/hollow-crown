using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Units;

public class UnitPoolTests
{
    private static UnitPool NewPool(int capacity = 8) => new(capacity);

    [Test]
    public void Spawned_unit_is_alive_and_found_by_its_id()
    {
        var pool = NewPool();
        Unit unit = pool.Spawn(TeamId.Team1, new Vec2(3, 4), radius: 0.5f);

        Assert.That(unit.IsAlive, Is.True);
        Assert.That(unit.Team, Is.EqualTo(TeamId.Team1));
        Assert.That(unit.Position, Is.EqualTo(new Vec2(3, 4)));
        Assert.That(unit.Radius, Is.EqualTo(0.5f));
        Assert.That(pool.TryGet(unit.Id, out Unit? found), Is.True);
        Assert.That(found, Is.SameAs(unit));
        Assert.That(pool.Count, Is.EqualTo(1));
    }

    [Test]
    public void Despawned_unit_is_gone()
    {
        var pool = NewPool();
        UnitId id = pool.Spawn(TeamId.Team2, Vec2.Zero, 1f).Id;

        pool.Despawn(id);

        Assert.That(pool.TryGet(id, out _), Is.False);
        Assert.That(pool.Count, Is.EqualTo(0));
    }

    [Test]
    public void Stale_id_never_reaches_a_reused_slot()
    {
        var pool = NewPool(capacity: 1);
        UnitId oldId = pool.Spawn(TeamId.Team1, Vec2.Zero, 1f).Id;
        pool.Despawn(oldId);

        Unit newcomer = pool.Spawn(TeamId.Team2, Vec2.Zero, 1f);

        Assert.That(newcomer.Id.Index, Is.EqualTo(oldId.Index), "slot should be reused");
        Assert.That(newcomer.Id, Is.Not.EqualTo(oldId));
        Assert.That(pool.TryGet(oldId, out _), Is.False);
    }

    [Test]
    public void Reused_unit_starts_clean()
    {
        var pool = NewPool(capacity: 1);
        Unit first = pool.Spawn(TeamId.Team1, new Vec2(9, 9), 2f);
        typeof(Unit).GetProperty(nameof(Unit.Calling))!.SetValue(first, HollowCrown.Sim.Claimants.ClaimantRole.Support);
        pool.Despawn(first.Id);

        Unit second = pool.Spawn(TeamId.Neutral, new Vec2(1, 1), 0.25f);

        Assert.That(second.Calling, Is.EqualTo(default(HollowCrown.Sim.Claimants.ClaimantRole)));

        Assert.That(second.Team, Is.EqualTo(TeamId.Neutral));
        Assert.That(second.Position, Is.EqualTo(new Vec2(1, 1)));
        Assert.That(second.Radius, Is.EqualTo(0.25f));
    }

    [Test]
    public void Each_team_counts_its_own_spawns_from_one_and_a_reused_slot_takes_the_next_number()
    {
        var pool = NewPool();
        Unit a1 = pool.Spawn(TeamId.Team1, Vec2.Zero, 1f);
        int a1Serial = a1.TeamSerial;
        Unit b1 = pool.Spawn(TeamId.Team2, Vec2.Zero, 1f);
        Unit a2 = pool.Spawn(TeamId.Team1, Vec2.Zero, 1f);
        pool.Despawn(a1.Id);
        Unit a3 = pool.Spawn(TeamId.Team1, Vec2.Zero, 1f);
        Unit n1 = pool.Spawn(TeamId.Neutral, Vec2.Zero, 1f);

        Assert.That(new[] { a1Serial, a2.TeamSerial, a3.TeamSerial }, Is.EqualTo(new[] { 1, 2, 3 }));
        Assert.That(a3.Id.Index, Is.EqualTo(0), "a3 took a1's slot but not its number");
        Assert.That(b1.TeamSerial, Is.EqualTo(1));
        Assert.That(n1.TeamSerial, Is.EqualTo(1));
    }

    [Test]
    public void Default_id_is_none_and_never_found()
    {
        var pool = NewPool();
        pool.Spawn(TeamId.Team1, Vec2.Zero, 1f);

        Assert.That(default(UnitId).IsNone, Is.True);
        Assert.That(pool.TryGet(default, out _), Is.False);
    }

    [Test]
    public void Despawning_twice_or_a_stale_id_throws()
    {
        var pool = NewPool();
        UnitId id = pool.Spawn(TeamId.Team1, Vec2.Zero, 1f).Id;
        pool.Despawn(id);

        Assert.Throws<InvalidOperationException>(() => pool.Despawn(id));
    }

    [Test]
    public void Spawning_past_capacity_throws()
    {
        var pool = NewPool(capacity: 2);
        pool.Spawn(TeamId.Team1, Vec2.Zero, 1f);
        pool.Spawn(TeamId.Team1, Vec2.Zero, 1f);

        Assert.Throws<InvalidOperationException>(() => pool.Spawn(TeamId.Team1, Vec2.Zero, 1f));
    }

    [Test]
    public void Iteration_visits_alive_units_in_slot_order()
    {
        var pool = NewPool();
        Unit a = pool.Spawn(TeamId.Team1, Vec2.Zero, 1f);
        Unit b = pool.Spawn(TeamId.Team1, Vec2.Zero, 1f);
        Unit c = pool.Spawn(TeamId.Team1, Vec2.Zero, 1f);
        pool.Despawn(b.Id);

        var seen = new System.Collections.Generic.List<Unit>();
        foreach (Unit u in pool) seen.Add(u);

        Assert.That(seen, Is.EqualTo(new[] { a, c }));
    }

    [Test]
    public void Steady_state_ticks_allocate_nothing()
    {
        var pool = new UnitPool(capacity: 512);
        var ids = new UnitId[200];

        void OneTick()
        {
            for (int i = 0; i < ids.Length; i++)
                ids[i] = pool.Spawn(TeamId.Team1, new Vec2(i, i), 0.5f).Id;
            float sum = 0;
            foreach (Unit u in pool) sum += u.Position.X;
            for (int i = 0; i < ids.Length; i++)
                if (pool.TryGet(ids[i], out Unit? u)) u.Position += new Vec2(sum * 0f, 1f);
            for (int i = 0; i < ids.Length; i++)
                pool.Despawn(ids[i]);
        }

        for (int warmup = 0; warmup < 10; warmup++) OneTick();

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int tick = 0; tick < 300; tick++) OneTick();
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }
}
