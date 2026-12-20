using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Kesh, the Turncloak: hides inside an allied Levy; killing the wave is the counter (docs/BLUEPRINT.md §13).</summary>
public class KeshTests
{
    private const int Turncloak = 2;
    private static readonly Lane Road = new Lane("road", new[] { new Vec2(5, 10), new Vec2(55, 10) });

    private World _world = null!;
    private Match _match = null!;
    private Unit _kesh = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 8);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new LevySystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
            new HideSystem(), new DeathSystem(),
        });
        _kesh = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.kesh"), TeamId.Team1, V(10, 12));
        for (int slot = 0; slot < 3; slot++) _kesh.Abilities.Learn(slot);
    }

    private Unit Levy(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.4f);
        u.Role = UnitRole.Expendable;
        u.Stats.SetBase(StatId.MaxHealth, 400);
        u.Stats.SetBase(StatId.MoveSpeed, 3);
        u.Stats.SetBase(StatId.AttackDamage, 10);
        u.Stats.SetBase(StatId.AttackSpeed, 1);
        u.Stats.SetBase(StatId.AttackRange, 1);
        u.RestoreFullHealth();
        u.Brain.AssignLevy(Road, team);
        return u;
    }

    private Unit Enemy(Vec2 at)
    {
        Unit u = _world.Units.Spawn(TeamId.Team2, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 2000);
        u.RestoreFullHealth();
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private Unit Hide()
    {
        Unit host = Levy(TeamId.Team1, V(11, 10));
        _world.Commands.Enqueue(Command.Cast(_kesh.Id, Turncloak, host.Position, host.Id));
        _match.Step();
        Assert.That(_kesh.Hidden.IsActive, Is.True, "inside");
        return host;
    }

    [Test]
    public void Inside_a_Levy_he_travels_with_it_and_nothing_can_touch_him()
    {
        Unit host = Hide();
        Unit foe = Enemy(V(13, 12));
        Run(30);
        Assert.That(_kesh.Position, Is.EqualTo(host.Position), "rides along the lane");
        Assert.That(host.Position.X, Is.GreaterThan(11.5f));

        Assert.That(_world.Combat.Deal(foe, _kesh, DamageType.True, 100f).HealthLost, Is.EqualTo(0f));
        long rejected = _world.Commands.Rejected;
        _world.Commands.Enqueue(Command.Attack(foe.Id, _kesh.Id));
        _match.Step();
        Assert.That(_world.Commands.Rejected, Is.EqualTo(rejected + 1), "cannot be attacked");
        Assert.That(EffectTargets.Matches(TeamId.Team2, _kesh, Affects.Enemies), Is.False, "no effect reaches him");
        Assert.That(HollowCrown.Sim.Ai.Targeting.IsHostile(_world, foe, _kesh), Is.False, "bots and Levies ignore him");
    }

    [Test]
    public void The_enemy_cannot_see_him_inside_but_his_team_can()
    {
        _world.Vision = VisionGrid.Build(MapLoader.Load("""
            { "schema": 1, "id": "field", "size": [60, 20], "symmetry": "Point",
              "boundary": [[0, 0], [60, 0], [60, 20], [0, 20]], "walls": [], "brush": [],
              "lanes": [ { "id": "road", "waypoints": [[5, 10], [55, 10]] } ],
              "spawns": [ { "team": "Team1", "position": [1, 10], "radius": 1 }, { "team": "Team2", "position": [59, 10], "radius": 1 } ],
              "structures": [ { "kind": "Throne", "team": "Team1", "position": [2, 10] }, { "kind": "Throne", "team": "Team2", "position": [58, 10] } ],
              "camps": [], "objectives": [] }
            """));
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new CastingSystem(), new HideSystem(), new VisionSystem() });
        Unit foe = Enemy(V(14, 12));
        foe.SightRange = 10;
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team2, _kesh), Is.True, "in plain sight first");

        Hide();
        Run(VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team2, _kesh), Is.False);
        Assert.That(_world.CanSee(TeamId.Team1, _kesh), Is.True);
    }

    [Test]
    public void Any_order_bursts_him_out_hurting_and_slowing_enemies_around_the_Levy()
    {
        Unit host = Hide();
        Unit near = Enemy(V(12.5f, 10));
        Unit far = Enemy(V(20, 10));
        Run(15);

        _world.Commands.Enqueue(Command.Attack(_kesh.Id, near.Id));
        _match.Step();

        Assert.That(_kesh.Hidden.IsActive, Is.False);
        Assert.That(_kesh.IsInvulnerable, Is.False);
        Assert.That(Vec2.Distance(_kesh.Position, host.Position), Is.LessThan(1e-3f), "out of the Levy he was in");
        Assert.That(near.Health, Is.LessThan(2000f));
        Assert.That(near.Statuses.Has(StatusKind.Slow, _world.Tick + 1), Is.True);
        Assert.That(far.Health, Is.EqualTo(2000f));
        Assert.That(_kesh.Order.Type, Is.EqualTo(OrderType.Attack), "and goes on with what he was told");
    }

    [Test]
    public void Killing_the_host_throws_him_out_stunned_and_time_running_out_bursts_him()
    {
        Unit host = Hide();
        Unit foe = Enemy(V(12.5f, 10));
        Run(10);
        _world.Combat.Deal(foe, host, DamageType.True, 1e6f);
        _match.Step();
        Assert.That(_kesh.Hidden.IsActive, Is.False);
        Assert.That(_kesh.Statuses.Has(StatusKind.Stun, _world.Tick + 1), Is.True, "exposed");
        Assert.That(foe.Health, Is.EqualTo(2000f), "no burst damage when exposed");

        Run((int)SimInfo.SecondsToTicks(18)); // cooldown
        Unit second = Hide();
        long entered = _world.Tick;
        while (_kesh.Hidden.IsActive && _world.Tick < entered + 400) _match.Step();
        Assert.That(_world.Tick - entered, Is.EqualTo(SimInfo.SecondsToTicks(6) - 1), "out when the 6 s are up");
        Assert.That(_kesh.Statuses.Has(StatusKind.Stun, _world.Tick + 1), Is.False);
        Assert.That(second.IsDead, Is.False);
    }

    [Test]
    public void Only_an_allied_Levy_can_hide_him()
    {
        Unit enemyLevy = Levy(TeamId.Team2, V(11, 10));
        Unit allyClaimant = _world.Units.Spawn(TeamId.Team1, V(11, 13), 0.5f);
        allyClaimant.Role = UnitRole.Claimant;
        allyClaimant.Stats.SetBase(StatId.MaxHealth, 500);
        allyClaimant.RestoreFullHealth();

        _world.Commands.Enqueue(Command.Cast(_kesh.Id, Turncloak, enemyLevy.Position, enemyLevy.Id));
        Run(3);
        Assert.That(_kesh.Hidden.IsActive, Is.False);
        _world.Commands.Enqueue(Command.Cast(_kesh.Id, Turncloak, allyClaimant.Position, allyClaimant.Id));
        Run(3);
        Assert.That(_kesh.Hidden.IsActive, Is.False);
    }

    [Test]
    public void Hiding_is_deterministic_and_allocation_free()
    {
        ulong Play()
        {
            SetUp();
            Unit foe = Enemy(V(25, 12));
            long allocated = 0;
            for (int i = 0; i < 1500; i++)
            {
                if (i % 600 == 0)
                {
                    Unit host = Levy(TeamId.Team1, _kesh.Position + V(1, -1));
                    _world.Commands.Enqueue(Command.Cast(_kesh.Id, Turncloak, host.Position, host.Id));
                }
                if (i % 600 == 90) _world.Commands.Enqueue(Command.Attack(_kesh.Id, foe.Id));
                long before = GC.GetAllocatedBytesForCurrentThread();
                _match.Step();
                if (i > 5 && i % 600 != 0) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Assert.That(allocated, Is.EqualTo(0));
            return new StateHasher().Hash(_world);
        }

        ulong first = Play();
        ulong second = Play();
        Assert.That(second, Is.EqualTo(first));
    }
}
