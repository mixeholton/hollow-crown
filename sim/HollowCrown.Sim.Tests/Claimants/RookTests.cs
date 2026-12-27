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

/// <summary>Rook, the Siege Engineer: a ballista stance with huge reach, rooted, and helpless while it sets up or packs (docs/BLUEPRINT.md §13).</summary>
public class RookTests
{
    private const int Recoil = 2;
    private const int Deploy = AbilitySlots.Ultimate;

    private World _world = null!;
    private Match _match = null!;
    private Unit _rook = null!;
    private float _range;
    private float _damage;

    private static Vec2 V(float x, float y) => new Vec2(x, y);
    private static long Ticks(float seconds) => SimInfo.SecondsToTicks(seconds);

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 3);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
            new ProjectileSystem(), new DeathSystem(),
        });
        _rook = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.rook"), TeamId.Team1, V(10, 10));
        _rook.Stats.Level = 6;
        _rook.Abilities.Learn(Recoil);
        _rook.Abilities.Learn(Deploy);
        _range = _rook.Stats.Get(StatId.AttackRange);
        _damage = _rook.Stats.Get(StatId.AttackDamage);
    }

    private Unit Target(Vec2 at)
    {
        Unit u = _world.Units.Spawn(TeamId.Team2, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 50000);
        u.RestoreFullHealth();
        u.RespawnPoint = at;
        return u;
    }

    private void Run(long ticks)
    {
        for (long i = 0; i < ticks; i++) _match.Step();
    }

    /// <summary>Presses Deploy and steps until the toggle has landed; returns the tick it landed on.</summary>
    private long Toggle()
    {
        bool was = _rook.BallistaDeployed;
        long ready = _rook.BallistaReadyTick;
        _world.Commands.Enqueue(Command.Cast(_rook.Id, Deploy, _rook.Position, UnitId.None));
        for (int i = 0; i < 30 && _rook.BallistaDeployed == was && _rook.BallistaReadyTick == ready; i++) _match.Step();
        Assert.That(_rook.BallistaDeployed, Is.Not.EqualTo(was), "the toggle landed");
        return _world.Tick;
    }

    /// <summary>Steps to <paramref name="tick"/>; true if Rook never began an attack wind-up on the way.</summary>
    private bool QuietUntil(long tick)
    {
        bool quiet = true;
        while (_world.Tick < tick)
        {
            _match.Step();
            if (_rook.AutoAttack.WindupLeft > 0f) quiet = false;
        }
        return quiet;
    }

    [Test]
    public void Deployed_she_reaches_farther_and_hits_harder_but_cannot_shoot_while_setting_up()
    {
        Unit far = Target(V(17.5f, 10)); // 7.5 m: out of her normal 5 m reach
        long deployed = Toggle();
        Assert.That(_rook.Stats.Get(StatId.AttackRange), Is.EqualTo(_range + 3f), "a Bulwark's own 8 m, no more");
        Assert.That(_rook.Stats.Get(StatId.AttackDamage), Is.EqualTo(_damage * 1.25f).Within(0.01f), "+25% at rank 1");

        _world.Commands.Enqueue(Command.Attack(_rook.Id, far.Id));
        float health = far.Health;
        Assert.That(QuietUntil(deployed + Ticks(0.5f) - 1), Is.True, "no shot even starts during the 0.5 s set-up");

        for (int i = 0; i < 90 && far.Health == health; i++) _match.Step();
        Assert.That(far.Health, Is.LessThan(health), "then a 7.5 m shot lands");
        Assert.That((_rook.Position - V(10, 10)).Length, Is.LessThan(0.01f), "without taking a step toward it");
    }

    [Test]
    public void Setting_up_on_a_walk_forgets_the_walk_and_on_an_attack_keeps_the_attack()
    {
        _world.Commands.Enqueue(Command.Move(_rook.Id, V(20, 10)));
        Run(3);
        Toggle();
        Assert.That(_rook.Order.Type, Is.EqualTo(OrderType.None), "or she would walk off once packed");

        Run(Ticks(2));
        Toggle();
        Run(Ticks(2));
        _world.Commands.Enqueue(Command.Attack(_rook.Id, Target(V(14, 10)).Id));
        Run(3);
        Toggle();
        Assert.That((_rook.BallistaDeployed, _rook.Order.Type), Is.EqualTo((true, OrderType.Attack)));
    }

    [Test]
    public void Deployed_she_is_rooted_even_against_her_own_dash()
    {
        Toggle();
        _world.Commands.Enqueue(Command.Move(_rook.Id, V(20, 10)));
        Run(Ticks(1));
        Assert.That((_rook.Position - V(10, 10)).Length, Is.LessThan(0.01f), "a move order does not budge her");

        _world.Commands.Enqueue(Command.Cast(_rook.Id, Recoil, V(10, 16), UnitId.None));
        Run(Ticks(1));
        Assert.That((_rook.Position - V(10, 10)).Length, Is.LessThan(0.01f), "nor does Recoil");
    }

    [Test]
    public void Packing_drops_the_bonuses_at_once_and_leaves_her_helpless_for_a_moment()
    {
        Unit near = Target(V(13, 10));
        Toggle();
        Run(Ticks(1));
        long packed = Toggle();
        Assert.That(_rook.Stats.Get(StatId.AttackRange), Is.EqualTo(_range));
        Assert.That(_rook.Stats.Get(StatId.AttackDamage), Is.EqualTo(_damage));

        _world.Commands.Enqueue(Command.Attack(_rook.Id, near.Id));
        float health = near.Health;
        Assert.That(QuietUntil(packed + Ticks(1.25f) - 1), Is.True, "no shot even starts while packing");
        Assert.That(_rook.CanMove(_world.Tick), Is.False);
        _match.Step();
        Assert.That(_rook.CanMove(_world.Tick), Is.True, "mobile again after 1.25 s");
        for (int i = 0; i < 60 && near.Health == health; i++) _match.Step();
        Assert.That(near.Health, Is.LessThan(health));
    }

    [Test]
    public void Pressing_again_while_packing_does_nothing()
    {
        Toggle();
        Run(Ticks(1));
        long packed = Toggle();
        Run(Ticks(1.05f)); // the 1 s cooldown is up; the 1.25 s pack is not
        _world.Commands.Enqueue(Command.Cast(_rook.Id, Deploy, _rook.Position, UnitId.None));
        Run(5);
        Assert.That(_rook.BallistaDeployed, Is.False);
        Assert.That(_rook.BallistaReadyTick, Is.EqualTo(packed + Ticks(1.25f)));
    }

    [Test]
    public void Death_packs_the_ballista_and_she_respawns_mobile()
    {
        Toggle();
        _world.Combat.Deal(null, _rook, DamageType.True, 1e6f);
        _match.Step();
        Assert.That(_rook.BallistaDeployed, Is.False);
        Assert.That(_rook.Stats.Get(StatId.AttackRange), Is.EqualTo(_range));
        Run(Ticks(30));
        Assert.That(_rook.IsDead, Is.False);
        Assert.That(_rook.CanMove(_world.Tick), Is.True);
        Assert.That(_rook.CanAttack(_world.Tick), Is.True);
    }

    [Test]
    public void Negative_times_are_content_errors()
    {
        const string abilities = """
        { "schema": 1, "abilities": [ { "id": "d", "targeting": { "type": "Self" }, "cooldown": 1,
          "effects": [ { "type": "Deploy", "setupSeconds": -1, "packSeconds": 1, "range": 5, "damage": 0.2 } ] } ] }
        """;
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        string all = string.Join("\n", Assert.Throws<ContentException>(() => AbilityLibrary.Load(abilities, registry))!.Errors);
        Assert.That(all, Does.Contain("setupSeconds and packSeconds cannot be negative"));
    }

    [Test]
    public void The_ballista_is_deterministic_and_allocation_free()
    {
        ulong Play()
        {
            SetUp();
            Unit far = Target(V(18, 11));
            long allocated = 0;
            for (int i = 0; i < 900; i++)
            {
                if (i == 10 || i == 400 || i == 700) _world.Commands.Enqueue(Command.Cast(_rook.Id, Deploy, _rook.Position, UnitId.None));
                if (i == 40 || i == 720) _world.Commands.Enqueue(Command.Attack(_rook.Id, far.Id));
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
