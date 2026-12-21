using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Commands;

/// <summary>
/// Attack-move (docs/BLUEPRINT.md §6 feel, item 4): walk to a point and fight what comes into attack range on the way,
/// nearest first; a target that gets away past the leash is dropped and the walk goes on; at the point the order ends.
/// </summary>
public class AttackMoveTests
{
    private World _world = null!;
    private Match _match = null!;
    private Unit _hero = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 16, seed: 1);
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new AttackMoveSystem(), new MovementSystem(), new AttackSystem() });
        _hero = Spawn(TeamId.Team1, Vec2.Zero);
    }

    private Unit Spawn(TeamId team, Vec2 at, float health = 10_000)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, health);
        u.Stats.SetBase(StatId.AttackDamage, 50);
        u.Stats.SetBase(StatId.AttackSpeed, 1f);
        u.Stats.SetBase(StatId.AttackRange, 1.5f);
        u.Stats.SetBase(StatId.MoveSpeed, 3f);
        u.RestoreFullHealth();
        return u;
    }

    private void AttackMove(Vec2 point)
    {
        _world.Commands.Enqueue(Command.AttackMove(_hero.Id, point));
        _match.Step();
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    [Test]
    public void The_command_gives_an_attack_move_order_to_the_point_with_no_target_yet()
    {
        AttackMove(new Vec2(20, 0));

        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.AttackMove));
        Assert.That(_hero.Order.Point, Is.EqualTo(new Vec2(20, 0)));
        Assert.That(_hero.Order.Target, Is.EqualTo(UnitId.None));
        Assert.That(_world.Commands.Rejected, Is.Zero);
    }

    [Test]
    public void A_non_finite_point_or_a_dead_unit_is_refused()
    {
        _world.Commands.Enqueue(Command.AttackMove(_hero.Id, new Vec2(float.NaN, 0)));
        _match.Step();
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.None));

        _world.Combat.Deal(null, _hero, DamageType.True, 1e6f);
        Assert.That(_hero.IsDead, Is.True);
        _world.Commands.Enqueue(Command.AttackMove(_hero.Id, new Vec2(5, 0)));
        _match.Step();
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.None));
        Assert.That(_world.Commands.Rejected, Is.EqualTo(2));
    }

    [Test]
    public void With_nothing_on_the_way_it_walks_to_the_point_like_a_move_and_ends_there()
    {
        AttackMove(new Vec2(6, 0));
        Run(3 * SimInfo.TicksPerSecond); // 6 m at 3 m/s: 2 s

        Assert.That(_hero.Position, Is.EqualTo(new Vec2(6, 0)));
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.None));
    }

    [Test]
    public void It_stops_for_an_enemy_in_attack_range_fights_it_and_walks_on_when_it_falls()
    {
        Unit levy = Spawn(TeamId.Team2, new Vec2(8, 0), health: 100); // two hits
        AttackMove(new Vec2(16, 0));

        long acquired = -1;
        for (int i = 0; i < 10 * SimInfo.TicksPerSecond && acquired < 0; i++)
        {
            _match.Step();
            if (_hero.Order.Target == levy.Id) acquired = _world.Tick;
        }
        Assert.That(acquired, Is.GreaterThan(0), "it took the Levy as its target");
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.AttackMove), "still an attack-move");
        Assert.That(_hero.EdgeDistanceTo(levy), Is.LessThanOrEqualTo(1.5f + 0.01f), "taken once in attack range, not before");
        Assert.That(_hero.EdgeDistanceTo(levy), Is.GreaterThan(1.5f - 0.2f), "and not walked past it");

        Run(4 * SimInfo.TicksPerSecond);
        Assert.That(levy.IsDead || levy.Health <= 0f, Is.True, "fought to the end");
        Run(5 * SimInfo.TicksPerSecond);
        Assert.That(_hero.Position, Is.EqualTo(new Vec2(16, 0)), "then on to the point");
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.None));
    }

    [Test]
    public void It_takes_the_nearest_enemy_body_first()
    {
        Unit far = Spawn(TeamId.Team2, new Vec2(0, 2.4f));
        Unit near = Spawn(TeamId.Team2, new Vec2(0, -2.2f));
        AttackMove(new Vec2(20, 0));

        Assert.That(_hero.Order.Target, Is.EqualTo(near.Id));
        Assert.That(far.Id, Is.Not.EqualTo(near.Id));
    }

    [Test]
    public void Allies_and_enemies_out_of_attack_range_are_left_alone()
    {
        // Dead, hidden and invulnerable units are excluded by Targeting's rule, which the brains share.
        Spawn(TeamId.Team1, new Vec2(1.5f, 0));                  // an ally
        Spawn(TeamId.Team2, new Vec2(0, -4f));                   // edge 3 m away: out of 1.5 m range
        AttackMove(new Vec2(-20, 0));

        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.AttackMove));
        Assert.That(_hero.Order.Target, Is.EqualTo(UnitId.None));
    }

    [Test]
    public void Neutral_monsters_are_fair_game_for_a_player_unlike_the_brains()
    {
        Unit wolf = Spawn(TeamId.Neutral, new Vec2(2, 0));
        AttackMove(new Vec2(20, 0));

        Assert.That(_hero.Order.Target, Is.EqualTo(wolf.Id));
    }

    [Test]
    public void A_target_that_gets_past_the_leash_is_dropped_and_the_walk_goes_on()
    {
        Unit runner = Spawn(TeamId.Team2, new Vec2(2, 0));
        runner.Stats.SetBase(StatId.MoveSpeed, 10f);
        AttackMove(new Vec2(-20, 0));
        Assert.That(_hero.Order.Target, Is.EqualTo(runner.Id));

        _world.Commands.Enqueue(Command.Move(runner.Id, new Vec2(40, 0)));
        long dropped = -1;
        for (int i = 0; i < 3 * SimInfo.TicksPerSecond && dropped < 0; i++)
        {
            _match.Step();
            if (_hero.Order.Target == UnitId.None) dropped = _world.Tick;
        }
        Assert.That(dropped, Is.GreaterThan(0), "dropped");
        Assert.That(_hero.EdgeDistanceTo(runner), Is.GreaterThan(1.5f + AttackMoveSystem.LeashMargin), "only once past the leash");
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.AttackMove));
        Assert.That(_hero.Order.Point, Is.EqualTo(new Vec2(-20, 0)));

        Run(10 * SimInfo.TicksPerSecond);
        Assert.That(_hero.Position, Is.EqualTo(new Vec2(-20, 0)), "the walk went on");
    }

    /// <summary>Lands a killing blow on one unit in the casting phase, between the AI phase and the attacks: someone else's spell.</summary>
    private sealed class Smite : ISimSystem
    {
        public Unit? Victim;
        public SimPhase Phase => SimPhase.Casting;
        public string Name => "smite";

        public void Tick(World world)
        {
            if (Victim == null) return;
            world.Combat.Deal(null, Victim, DamageType.True, 1e6f);
            Victim = null;
        }
    }

    [Test]
    public void A_target_felled_by_another_hand_between_the_brains_and_the_blows_still_leaves_the_walk_to_go_on()
    {
        var smite = new Smite();
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new AttackMoveSystem(), smite, new MovementSystem(), new AttackSystem() });
        Unit levy = Spawn(TeamId.Team2, new Vec2(1.5f, 0));
        AttackMove(new Vec2(12, 0));
        Assert.That(_hero.Order.Target, Is.EqualTo(levy.Id));

        smite.Victim = levy;
        _match.Step();
        Assert.That(levy.IsDead, Is.True);
        Assert.That((_hero.Order.Type, _hero.Order.Target), Is.EqualTo((OrderType.AttackMove, UnitId.None)), "the attack-move goes on without it");
        Run(5 * SimInfo.TicksPerSecond);
        Assert.That(_hero.Position, Is.EqualTo(new Vec2(12, 0)));
    }

    [Test]
    public void A_move_command_ends_the_attack_move()
    {
        Spawn(TeamId.Team2, new Vec2(2, 0));
        AttackMove(new Vec2(20, 0));
        _world.Commands.Enqueue(Command.Move(_hero.Id, new Vec2(-5, 0)));
        _match.Step();

        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.Move));
        Assert.That(_hero.Order.Target, Is.EqualTo(UnitId.None));
    }
}
