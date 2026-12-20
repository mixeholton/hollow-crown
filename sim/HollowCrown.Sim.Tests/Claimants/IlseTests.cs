using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Ilse, the Huntmistress: her hits thread tethers; three of them reel the target in or her out (docs/BLUEPRINT.md §13).</summary>
public class IlseTests
{
    private const int SlipTheLine = 1;
    private const int ReelIn = 2;

    private World _world = null!;
    private Match _match = null!;
    private Unit _ilse = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 5);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
            new ProjectileSystem(), new DeathSystem(),
        });
        _ilse = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.ilse"), TeamId.Team1, V(10, 10));
        for (int slot = 0; slot < 3; slot++) _ilse.Abilities.Learn(slot);
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 20000);
        u.Stats.SetBase(StatId.MoveSpeed, 3);
        u.RestoreFullHealth();
        u.RespawnPoint = at;
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    /// <summary>Ilse shoots <paramref name="prey"/> until it holds <paramref name="count"/> tethers, then stands still.</summary>
    private void Thread(Unit prey, int count)
    {
        _world.Commands.Enqueue(Command.Attack(_ilse.Id, prey.Id));
        for (int i = 0; i < 600 && prey.TethersFrom(_ilse, _world.Tick) < count; i++) _match.Step();
        _world.Commands.Enqueue(Command.Stop(_ilse.Id));
        _match.Step();
        Assert.That(prey.TethersFrom(_ilse, _world.Tick), Is.EqualTo(count));
    }

    private void Cast(int slot, Unit target)
    {
        _world.Commands.Enqueue(Command.Cast(_ilse.Id, slot, target.Position, target.Id));
        Run(45);
    }

    [Test]
    public void Her_hits_stack_tethers_to_three_and_they_snap_four_seconds_after_the_last()
    {
        Unit prey = Spawn(TeamId.Team2, V(14, 10));
        _world.Commands.Enqueue(Command.Attack(_ilse.Id, prey.Id));
        int most = 0;
        long lastChange = 0;
        int previous = 0;
        for (int i = 0; i < (int)SimInfo.SecondsToTicks(10); i++)
        {
            _match.Step();
            int now = prey.TethersFrom(_ilse, _world.Tick);
            if (now != previous) lastChange = _world.Tick;
            previous = now;
            most = Math.Max(most, now);
        }
        Assert.That(most, Is.EqualTo(3), "ten seconds of shooting still holds only three");
        Assert.That(prey.TetheredUntilTick, Is.GreaterThan(lastChange), "each hit refreshes the four seconds");

        _world.Commands.Enqueue(Command.Stop(_ilse.Id));
        Run(2);
        long until = prey.TetheredUntilTick;
        Assert.That(until - _world.Tick, Is.LessThanOrEqualTo(SimInfo.SecondsToTicks(4)));
        while (_world.Tick < until - 1) _match.Step();
        Assert.That(prey.TethersFrom(_ilse, _world.Tick), Is.EqualTo(3));
        _match.Step();
        Assert.That(prey.TethersFrom(_ilse, _world.Tick), Is.EqualTo(0));
    }

    [Test]
    public void Only_her_attacks_thread_tethers_and_a_rival_huntress_starts_over()
    {
        Unit prey = Spawn(TeamId.Team2, V(14, 10));
        Thread(prey, 2);
        Unit archer = Spawn(TeamId.Team1, V(10, 12));
        archer.Stats.SetBase(StatId.AttackDamage, 50);
        archer.Stats.SetBase(StatId.AttackSpeed, 1);
        archer.Stats.SetBase(StatId.AttackRange, 6);
        float health = prey.Health;
        _world.Commands.Enqueue(Command.Attack(archer.Id, prey.Id));
        for (int i = 0; i < 90 && prey.Health == health; i++) _match.Step();
        Assert.That(prey.Health, Is.LessThan(health), "the archer's arrow landed");
        Assert.That(prey.TethersFrom(_ilse, _world.Tick), Is.EqualTo(2), "an archer without the passive neither threads nor cuts");
        Assert.That(prey.TethersFrom(archer, _world.Tick), Is.EqualTo(0));
        _world.Commands.Enqueue(Command.Stop(archer.Id));

        Unit rival = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.ilse"), TeamId.Team1, V(12, 13));
        _world.Commands.Enqueue(Command.Attack(rival.Id, prey.Id));
        for (int i = 0; i < 300 && prey.TethersFrom(rival, _world.Tick) == 0; i++) _match.Step();
        Assert.That(prey.TethersFrom(rival, _world.Tick), Is.EqualTo(1), "a new huntress starts from one");
        Assert.That(prey.TethersFrom(_ilse, _world.Tick), Is.EqualTo(0), "and her old tethers are cut");
    }

    [Test]
    public void Reel_In_with_three_tethers_hauls_the_target_to_her_and_spends_them()
    {
        Unit prey = Spawn(TeamId.Team2, V(13, 10)); // 3 m apart: a full 5 m haul would drag it 2 m past her
        Thread(prey, 3);
        float health = prey.Health;
        Cast(ReelIn, prey);

        Assert.That(prey.Position.X, Is.GreaterThan(_ilse.Position.X), "still on its own side of her");
        float gap = (prey.Position - _ilse.Position).Length;
        Assert.That(gap, Is.EqualTo(prey.Radius + _ilse.Radius).Within(0.15f), "pulled until the bodies meet, never past her");
        Assert.That(prey.Tethers, Is.EqualTo(0), "the tethers are spent");
        Assert.That(prey.Health, Is.EqualTo(health), "the reel itself does no damage");
    }

    [Test]
    public void Reel_In_without_three_tethers_only_stings_and_keeps_them()
    {
        Unit prey = Spawn(TeamId.Team2, V(14, 10));
        Thread(prey, 2);
        Vec2 before = prey.Position;
        float health = prey.Health;
        _world.Commands.Enqueue(Command.Cast(_ilse.Id, ReelIn, prey.Position, prey.Id));
        for (int i = 0; i < 45 && prey.Health == health; i++) _match.Step();

        Assert.That(prey.Health, Is.LessThan(health), "the fallback damage lands");
        Assert.That((prey.Position - before).Length, Is.LessThan(0.05f), "nothing is pulled");
        Assert.That(prey.TethersFrom(_ilse, _world.Tick), Is.EqualTo(2), "nothing is spent");
    }

    [Test]
    public void Slip_the_Line_with_three_tethers_throws_her_away_from_the_target()
    {
        Unit prey = Spawn(TeamId.Team2, V(14, 10));
        Thread(prey, 3);
        Vec2 start = _ilse.Position;
        Cast(SlipTheLine, prey);

        Assert.That(_ilse.Position.X, Is.EqualTo(start.X - 5f).Within(0.1f), "five metres straight back");
        Assert.That(_ilse.Position.Y, Is.EqualTo(start.Y).Within(0.1f));
        Assert.That(prey.Tethers, Is.EqualTo(0));
        Assert.That(prey.Statuses.Has(StatusKind.Slow, _world.Tick), Is.False, "the slow is only the fallback");
    }

    [Test]
    public void Rooted_she_cannot_slip_and_keeps_her_tethers()
    {
        Unit prey = Spawn(TeamId.Team2, V(14, 10));
        Thread(prey, 3);
        _ilse.ApplyStatus(StatusKind.Root, _world.NewModifierSource(), prey.Id, _world.Tick, SimInfo.SecondsToTicks(3));
        Vec2 start = _ilse.Position;
        Cast(SlipTheLine, prey);

        Assert.That((_ilse.Position - start).Length, Is.LessThan(0.05f));
        Assert.That(prey.TethersFrom(_ilse, _world.Tick), Is.EqualTo(3), "nothing spent on a leap that never happened");
    }

    [Test]
    public void Slip_the_Line_without_tethers_slows_instead()
    {
        Unit prey = Spawn(TeamId.Team2, V(14, 10));
        Vec2 start = _ilse.Position;
        _world.Commands.Enqueue(Command.Cast(_ilse.Id, SlipTheLine, prey.Position, prey.Id));
        for (int i = 0; i < 45 && !prey.Statuses.Has(StatusKind.Slow, _world.Tick); i++) _match.Step();

        Assert.That(prey.Statuses.Has(StatusKind.Slow, _world.Tick), Is.True);
        Assert.That((_ilse.Position - start).Length, Is.LessThan(0.05f), "she stays put");
    }

    [Test]
    public void Death_cuts_the_tethers()
    {
        Unit prey = Spawn(TeamId.Team2, V(14, 10));
        Thread(prey, 2);
        _world.Combat.Deal(null, prey, DamageType.True, 1e6f);
        _match.Step();
        Assert.That(prey.Tethers, Is.EqualTo(0));
        Assert.That(prey.TetheredBy, Is.EqualTo(UnitId.None));
    }

    [Test]
    public void Bad_tether_passives_and_reels_are_content_errors()
    {
        const string claimants = """
        { "schema": 1, "claimants": [ { "id": "x", "name": "X", "role": "Carry", "radius": 0.5, "sight": 10,
          "stats": { "maxHealth": [500, 1], "attackDamage": [50, 1], "attackSpeed": [0.6, 0], "attackRange": [5, 0], "moveSpeed": [3, 0] },
          "abilities": [], "passive": { "type": "Tether", "max": 2.5, "seconds": 4 } } ] }
        """;
        string all = string.Join("\n", Assert.Throws<ContentException>(() => ClaimantCatalogue.Load(claimants, ClaimantCatalogueTests.Abilities()))!.Errors);
        Assert.That(all, Does.Contain("max must be a whole number from 1"));

        const string abilities = """
        { "schema": 1, "abilities": [ { "id": "r", "targeting": { "type": "Unit", "range": 5 }, "cooldown": 5,
          "effects": [ { "type": "Reel", "pull": "Target", "needs": 0, "distance": 5, "speed": 10 } ] } ] }
        """;
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        all = string.Join("\n", Assert.Throws<ContentException>(() => AbilityLibrary.Load(abilities, registry))!.Errors);
        Assert.That(all, Does.Contain("needs must be a whole number from 1"));
    }

    [Test]
    public void Tethers_and_reels_are_deterministic_and_allocation_free()
    {
        ulong Play()
        {
            SetUp();
            Unit prey = Spawn(TeamId.Team2, V(14, 10));
            _world.Commands.Enqueue(Command.Attack(_ilse.Id, prey.Id));
            long allocated = 0;
            for (int i = 0; i < 900; i++)
            {
                if (i == 300) _world.Commands.Enqueue(Command.Cast(_ilse.Id, ReelIn, prey.Position, prey.Id));
                if (i == 360) _world.Commands.Enqueue(Command.Attack(_ilse.Id, prey.Id));
                if (i == 700) _world.Commands.Enqueue(Command.Cast(_ilse.Id, SlipTheLine, prey.Position, prey.Id));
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
