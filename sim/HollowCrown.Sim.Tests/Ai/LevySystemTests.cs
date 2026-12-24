using System;
using System.Collections.Generic;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Ai;

public class LevySystemTests
{
    private World _world = null!;
    private Match _match = null!;

    /// <summary>An L-shaped lane: Team1's base at (0, 0), a bend at (30, 0), Team2's base at (30, 30).</summary>
    private static readonly Lane Lane = new Lane("test_lane", new[] { new Vec2(0, 0), new Vec2(30, 0), new Vec2(30, 30) });

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 64, seed: 3);
        _match = new Match(_world, new ISimSystem[]
        {
            new CommandSystem(), new LevySystem(), new MovementSystem(), new AttackSystem(), new ProjectileSystem(), new DeathSystem(),
        });
    }

    private Unit Levy(TeamId team, Vec2 at, float damage = 10f)
    {
        Unit u = Unit(team, at, damage);
        u.Brain.AssignLevy(Lane, team);
        return u;
    }

    private Unit Unit(TeamId team, Vec2 at, float damage = 10f, UnitRole role = UnitRole.Expendable)
    {
        Unit u = _world.Units.Spawn(team, at, 0.4f);
        u.Role = role;
        u.Stats.SetBase(StatId.MaxHealth, 300);
        u.Stats.SetBase(StatId.MoveSpeed, 6);
        u.Stats.SetBase(StatId.AttackDamage, damage);
        u.Stats.SetBase(StatId.AttackSpeed, 1);
        u.Stats.SetBase(StatId.AttackRange, 1);
        u.RestoreFullHealth();
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private static UnitId TargetOf(Unit u) => u.Order.Type == OrderType.Attack ? u.Order.Target : UnitId.None;

    // ---------------- Lane walking ----------------

    [Test]
    public void Each_team_walks_the_lane_toward_the_enemy_base_through_every_bend_and_stops_at_the_end()
    {
        // One team at a time, so they do not meet and fight.
        Unit red = Levy(TeamId.Team1, V(0, 0));
        bool passedBend = false;
        for (int i = 0; i < 600; i++)
        {
            _match.Step();
            if (Vec2.Distance(red.Position, V(30, 0)) <= LevySystem.WaypointReach + 0.1f) passedBend = true;
            Assert.That(red.Position.X, Is.LessThanOrEqualTo(30.001f), "never cuts past the bend");
        }
        Assert.That(passedBend, Is.True, "turned at the bend (within the waypoint reach), not diagonally across");
        Assert.That(Vec2.Distance(red.Position, V(30, 30)), Is.LessThan(0.8f), "waits at the enemy end");
        Assert.That(red.Order.Type, Is.EqualTo(OrderType.None));

        Unit blue2 = Levy(TeamId.Team2, V(30, 30));
        _world.Units.Despawn(red.Id);
        Run(600);
        Assert.That(Vec2.Distance(blue2.Position, V(0, 0)), Is.LessThan(0.8f), "Team2 walks it backwards");
    }

    // ---------------- Target choice ----------------

    [Test]
    public void A_Levy_attacks_the_nearest_enemy_within_reach_and_ignores_those_beyond()
    {
        Unit levy = Levy(TeamId.Team1, V(0, 0));
        Unit near = Unit(TeamId.Team2, V(0, 5));
        Unit nearer = Unit(TeamId.Team2, V(0, -4));
        Unit far = Unit(TeamId.Team2, V(0, -9));

        _match.Step();

        Assert.That(TargetOf(levy), Is.EqualTo(nearer.Id));
        Assert.That(near.Id, Is.Not.EqualTo(far.Id)); // keeps the analyzer quiet about unused locals
    }

    [Test]
    public void Between_two_enemies_equally_near_a_Levy_takes_the_one_spawned_first_whatever_its_slot()
    {
        // The pool hands a freed slot out again, so the later spawn gets the lower slot: slot order and spawn order
        // disagree, as they do between the two teams' mirror-image Levies in a match.
        Unit filler = Unit(TeamId.Team2, V(50, 50));
        Unit first = Unit(TeamId.Team2, V(0, 4));
        _world.Units.Despawn(filler.Id);
        Unit second = Unit(TeamId.Team2, V(0, 4));
        Assume.That(second.Id.Index, Is.LessThan(first.Id.Index));
        Assume.That(first.TeamSerial, Is.LessThan(second.TeamSerial));
        Unit levy = Levy(TeamId.Team1, V(0, 0));

        _match.Step();

        Assert.That(TargetOf(levy), Is.EqualTo(first.Id));
    }

    [Test]
    public void Nothing_in_reach_means_walking_on()
    {
        Unit levy = Levy(TeamId.Team1, V(0, 0));
        Unit(TeamId.Team2, V(0, 9)); // body 8.2 m away: out of the 7 m reach

        _match.Step();

        Assert.That(levy.Order.Type, Is.EqualTo(OrderType.Move));
    }

    [Test]
    public void Levies_come_before_Claimants_and_Claimants_before_structures()
    {
        Unit levy = Levy(TeamId.Team1, V(0, 0));
        Unit bulwark = Unit(TeamId.Team2, V(1.5f, 0), role: UnitRole.Structure);
        Unit claimant = Unit(TeamId.Team2, V(0, 2.5f), role: UnitRole.Claimant);
        Unit enemyLevy = Unit(TeamId.Team2, V(0, -6));

        _match.Step();
        Assert.That(TargetOf(levy), Is.EqualTo(enemyLevy.Id), "the furthest, but Levies first");

        _world.Units.Despawn(enemyLevy.Id);
        Run(LevySystem.ScanTicks + 1);
        Assert.That(TargetOf(levy), Is.EqualTo(claimant.Id), "then the Claimant");

        _world.Units.Despawn(claimant.Id);
        Run(LevySystem.ScanTicks + 1);
        Assert.That(TargetOf(levy), Is.EqualTo(bulwark.Id), "the structure last");
    }

    [Test]
    public void Neutral_monsters_are_never_targeted()
    {
        Unit levy = Levy(TeamId.Team1, V(0, 0));
        Unit(TeamId.Neutral, V(0, 2));

        _match.Step();

        Assert.That(levy.Order.Type, Is.EqualTo(OrderType.Move));
    }

    [Test]
    public void A_Levy_lets_go_of_a_Claimant_as_soon_as_an_enemy_Levy_is_in_reach()
    {
        Unit levy = Levy(TeamId.Team1, V(0, 0));
        Unit claimant = Unit(TeamId.Team2, V(0, 3), role: UnitRole.Claimant);
        _match.Step();
        Assert.That(TargetOf(levy), Is.EqualTo(claimant.Id));
        Run(LevySystem.ScanTicks * 3);
        Assert.That(TargetOf(levy), Is.EqualTo(claimant.Id), "alone with it, it keeps at it");

        Unit enemyLevy = Unit(TeamId.Team2, V(0, -2));
        Run(LevySystem.ScanTicks);

        Assert.That(TargetOf(levy), Is.EqualTo(enemyLevy.Id));
    }

    [TestCase(UnitRole.Expendable)]
    [TestCase(UnitRole.Structure)]
    public void A_Levy_keeps_any_other_target_when_a_nearer_or_better_one_walks_up(UnitRole kept)
    {
        Unit levy = Levy(TeamId.Team1, V(0, 0));
        Unit first = Unit(TeamId.Team2, V(0, 3), role: kept);
        _match.Step();
        Assert.That(TargetOf(levy), Is.EqualTo(first.Id));

        Unit(TeamId.Team2, V(0, -1.5f));
        Run(LevySystem.ScanTicks * 3);

        Assert.That(TargetOf(levy), Is.EqualTo(first.Id));
    }

    [Test]
    public void A_Levy_that_answered_a_call_for_help_goes_back_to_the_Levies_when_the_call_is_over()
    {
        // Found by bots: it never did, so one trade turned a whole wave on a Claimant for good. It followed him home
        // past every Levy of his own, at his own speed, and half of all Levy damage to Claimants was dealt that way.
        Unit levy = Levy(TeamId.Team1, V(0, 0), damage: 1f);
        Unit enemyLevy = Unit(TeamId.Team2, V(0, -1.5f), damage: 1f);
        Unit ally = Unit(TeamId.Team1, V(4, 0), role: UnitRole.Claimant);
        Unit enemyClaimant = Unit(TeamId.Team2, V(5.5f, 0), role: UnitRole.Claimant);
        _match.Step();
        _world.Combat.Deal(enemyClaimant, ally, DamageType.True, 1f);
        long hit = _world.Tick;
        Run(LevySystem.ScanTicks + 1);
        Assert.That(TargetOf(levy), Is.EqualTo(enemyClaimant.Id), "it came to help");

        while (_world.Tick < hit + LevySystem.CallForHelpTicks)
        {
            _match.Step();
            Assert.That(TargetOf(levy), Is.EqualTo(enemyClaimant.Id), "and keeps at it for as long as the call lasts");
        }
        Run(LevySystem.ScanTicks + 2);

        Assert.That(TargetOf(levy), Is.EqualTo(enemyLevy.Id), "then back to its own fight");
    }

    [Test]
    public void A_call_for_help_overrides_the_current_target()
    {
        Unit levy = Levy(TeamId.Team1, V(0, 0), damage: 1f);
        Unit enemyLevy = Unit(TeamId.Team2, V(0, -1.5f));
        Unit ally = Unit(TeamId.Team1, V(4, 0), role: UnitRole.Claimant);
        Unit enemyClaimant = Unit(TeamId.Team2, V(5.5f, 0), role: UnitRole.Claimant);
        _match.Step();
        Assert.That(TargetOf(levy), Is.EqualTo(enemyLevy.Id));

        _world.Commands.Enqueue(Command.Attack(enemyClaimant.Id, ally.Id));
        int switchedAfter = -1;
        for (int i = 1; i <= 60 && switchedAfter < 0; i++)
        {
            _match.Step();
            if (TargetOf(levy) == enemyClaimant.Id) switchedAfter = i;
        }

        Assert.That(ally.LastAttacker, Is.EqualTo(enemyClaimant.Id));
        Assert.That(switchedAfter, Is.GreaterThan(0), "the Levy came to its Claimant's defence");
        Assert.That(switchedAfter, Is.LessThanOrEqualTo(30 + LevySystem.ScanTicks), "within a wind-up plus one look-around");
    }

    [Test]
    public void Helping_against_one_attacker_it_does_not_turn_to_a_second_nearer_one()
    {
        Unit levy = Levy(TeamId.Team1, V(0, 0), damage: 1f);
        Unit ally = Unit(TeamId.Team1, V(1, 0), role: UnitRole.Claimant);
        Unit second = Unit(TeamId.Team1, V(-1, 0), role: UnitRole.Claimant);
        Unit attacker = Unit(TeamId.Team2, V(5, 0), role: UnitRole.Claimant);
        Unit nearer = Unit(TeamId.Team2, V(-3, 0), role: UnitRole.Claimant);
        levy.Stats.SetBase(StatId.MoveSpeed, 0f); // walking up to the first would make the second the farther one
        _world.Combat.Deal(attacker, ally, DamageType.True, 1f);
        Run(LevySystem.ScanTicks + 1);
        Assert.That(TargetOf(levy), Is.EqualTo(attacker.Id));

        _world.Combat.Deal(nearer, second, DamageType.True, 1f);
        Run(LevySystem.ScanTicks * 2);

        Assert.That(TargetOf(levy), Is.EqualTo(attacker.Id));
    }

    [Test]
    public void An_old_attack_on_an_ally_is_no_call_for_help()
    {
        Unit ally = Unit(TeamId.Team1, V(4, 0), role: UnitRole.Claimant);
        Unit enemyClaimant = Unit(TeamId.Team2, V(5.5f, 0), role: UnitRole.Claimant);
        _world.Commands.Enqueue(Command.Attack(enemyClaimant.Id, ally.Id));
        Run(31); // the hit lands
        _world.Commands.Enqueue(Command.Stop(enemyClaimant.Id));
        Run(LevySystem.CallForHelpTicks + 1);

        Unit levy = Levy(TeamId.Team1, V(0, 0));
        Unit enemyLevy = Unit(TeamId.Team2, V(0, -5));
        _match.Step();

        Assert.That(TargetOf(levy), Is.EqualTo(enemyLevy.Id), "the attack is too old to count");
    }

    // ---------------- Chasing and returning ----------------

    [Test]
    public void A_Levy_gives_up_a_chase_past_its_leash_and_walks_on_without_turning_back()
    {
        Unit levy = Levy(TeamId.Team1, V(10, 0));
        levy.Stats.SetBase(StatId.MoveSpeed, 3);
        Unit runner = Unit(TeamId.Team2, V(14, 3));
        runner.Stats.SetBase(StatId.MoveSpeed, 9);
        _match.Step();
        Assert.That(TargetOf(levy), Is.EqualTo(runner.Id));

        _world.Commands.Enqueue(Command.Move(runner.Id, V(28, 25)));
        int gaveUp = -1;
        for (int i = 0; i < 300 && gaveUp < 0; i++)
        {
            _match.Step();
            if (levy.Order.Type == OrderType.Move) gaveUp = i;
        }

        Assert.That(gaveUp, Is.GreaterThan(0), "it stopped chasing");
        Assert.That(levy.Brain.Waypoint, Is.GreaterThanOrEqualTo(1), "heading on down the lane");
        Assert.That(levy.Order.Point.X, Is.GreaterThan(levy.Position.X - 0.01f), "never back toward its own base");
    }

    [Test]
    public void A_Levy_keeps_to_its_lane_whoever_stands_beside_it()
    {
        Unit levy = Levy(TeamId.Team1, V(10, 5f));
        Unit off = Unit(TeamId.Team2, V(10, LevySystem.LaneReach + 0.5f), role: UnitRole.Claimant);
        Run(LevySystem.ScanTicks + 1);
        Assert.That(TargetOf(levy), Is.EqualTo(UnitId.None), "three metres off, but not in the lane");
        off.Position = V(levy.Position.X, LevySystem.LaneReach - 0.5f);
        Run(LevySystem.ScanTicks + 1);
        Assert.That(TargetOf(levy), Is.EqualTo(off.Id));
        off.Position = V(levy.Position.X, LevySystem.LaneReach + 0.5f);
        _match.Step();
        Assert.That(TargetOf(levy), Is.EqualTo(UnitId.None), "let go the moment it has left");
        Assert.That(levy.Order.Type, Is.EqualTo(OrderType.Move), "and on down the lane");
    }

    [Test]
    public void After_killing_its_target_a_Levy_takes_the_next_one_at_once_or_walks_on()
    {
        Unit levy = Levy(TeamId.Team1, V(0, 0), damage: 400f);
        Unit first = Unit(TeamId.Team2, V(1.5f, 0));
        Unit second = Unit(TeamId.Team2, V(0, 3));

        for (int i = 0; i < 60 && !first.IsDead && first.IsAlive; i++) _match.Step();
        _match.Step();
        _match.Step();
        Assert.That(TargetOf(levy), Is.EqualTo(second.Id), "no waiting for the next look-around");

        for (int i = 0; i < 90 && second.IsAlive; i++) _match.Step();
        _match.Step();
        Assert.That(levy.Order.Type, Is.EqualTo(OrderType.Move));
    }

    [Test]
    public void The_dead_and_the_brainless_are_left_alone()
    {
        Unit plain = Unit(TeamId.Team1, V(0, 0));
        Unit(TeamId.Team2, V(0, 2));

        _match.Step();

        Assert.That(plain.Order.Type, Is.EqualTo(OrderType.None), "no brain, no orders");
    }

    // ---------------- Whole fights ----------------

    [Test]
    public void Two_waves_meet_in_the_lane_the_bigger_one_wins_and_marches_on()
    {
        var reds = new List<Unit>();
        for (int i = 0; i < 4; i++) reds.Add(Levy(TeamId.Team1, V(-i * 1.2f, 0)));
        var blues = new List<Unit>();
        for (int i = 0; i < 2; i++) blues.Add(Levy(TeamId.Team2, V(30, 30 - i * 1.2f)));

        long allocatedAfterWarmup = 0;
        for (int tick = 0; tick < 1200; tick++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            _match.Step();
            if (tick > 30) allocatedAfterWarmup += GC.GetAllocatedBytesForCurrentThread() - before;
        }

        int redsAlive = reds.FindAll(u => u.IsAlive).Count;
        Assert.That(blues.TrueForAll(u => !u.IsAlive), Is.True, "the smaller wave died");
        Assert.That(redsAlive, Is.InRange(1, 4));
        foreach (Unit r in reds)
            if (r.IsAlive) Assert.That(Vec2.Distance(r.Position, V(30, 30)), Is.LessThan(3f), "survivors reached the far end");
        Assert.That(allocatedAfterWarmup, Is.EqualTo(0), "Levy brains must not allocate");
    }

    [Test]
    public void Levy_fights_are_deterministic()
    {
        ulong Run()
        {
            SetUp();
            for (int i = 0; i < 3; i++) Levy(TeamId.Team1, V(-i * 1.2f, 0.3f * i));
            for (int i = 0; i < 3; i++) Levy(TeamId.Team2, V(30 - 0.3f * i, 30 - i * 1.2f));
            Unit(TeamId.Team2, V(15, 1), role: UnitRole.Claimant);
            for (int i = 0; i < 900; i++) _match.Step();
            return new StateHasher().Hash(_world);
        }

        ulong first = Run();
        ulong second = Run();
        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public void One_not_reached_yet_is_let_go_for_one_nearer_but_not_one_already_fought()
    {
        Unit mine = Levy(TeamId.Team1, V(10, 0), 1f), far = Levy(TeamId.Team2, V(16, 0), 1f);
        far.Stats.SetBase(StatId.MoveSpeed, 0);
        Run(LevySystem.ScanTicks + 1);
        Assert.That(TargetOf(mine), Is.EqualTo(far.Id));
        Unit near = Levy(TeamId.Team2, V(13.5f, 1), 1f);
        near.Stats.SetBase(StatId.MoveSpeed, 0);
        Run(LevySystem.ScanTicks + 1);
        Assert.That(TargetOf(mine), Is.EqualTo(near.Id));
        Run(30); // there
        Unit nearer = Levy(TeamId.Team2, mine.Position + V(0, -0.9f), 1f);
        Run(LevySystem.ScanTicks + 1);
        Assert.That((nearer.IsAlive, TargetOf(mine)), Is.EqualTo((true, near.Id)));
    }

    [Test]
    public void On_its_way_to_a_structure_it_is_not_drawn_off_by_a_Levy()
    {
        Unit mine = Levy(TeamId.Team1, V(10, 0), 1f), bulwark = Unit(TeamId.Team2, V(17, 0), 0f, UnitRole.Structure);
        mine.Stats.SetBase(StatId.MoveSpeed, 1);
        Run(LevySystem.ScanTicks + 1);
        Assert.That(TargetOf(mine), Is.EqualTo(bulwark.Id));
        Levy(TeamId.Team2, V(12, 3), 1f).Stats.SetBase(StatId.MoveSpeed, 0);
        Run(LevySystem.ScanTicks + 1);
        Assert.That(TargetOf(mine), Is.EqualTo(bulwark.Id));
    }
}
