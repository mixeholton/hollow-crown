using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Ysolt, the Stargazer: she foretells an enemy's harm, and if it comes true the stars answer (docs/BLUEPRINT.md §13).</summary>
public class YsoltTests
{
    private const int Foretell = 1;
    private World _world = null!;
    private Match _match = null!;
    private Unit _ysolt = null!, _foe = null!, _friend = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 7);
        _match = new Match(_world, new ISimSystem[] { new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new ProphecySystem(), new DeathSystem() });
        _ysolt = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.ysolt"), TeamId.Team1, new Vec2(10, 10));
        _ysolt.Abilities.Learn(Foretell);
        _foe = Spawn(TeamId.Team2, new Vec2(14, 10));
        _friend = Spawn(TeamId.Team1, new Vec2(13, 12));
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, 4);
        u.RestoreFullHealth();
        return u;
    }

    private long Speak()
    {
        _world.Commands.Enqueue(Command.Cast(_ysolt.Id, Foretell, _foe.Position, _foe.Id));
        _match.Step();
        Assert.That(_foe.Prophecy.IsActive, Is.True);
        Assert.That((_foe.Prophecy.Seer, _foe.Prophecy.Owed, _foe.Prophecy.Lost), Is.EqualTo((_ysolt.Id, 150f, 0f)), "15% of its health");
        return _world.Tick;
    }

    private bool Has(StatusKind kind) => _foe.Statuses.Has(kind, _world.Tick + 1);

    [Test]
    public void Whoever_does_the_harm_it_comes_true_the_moment_it_is_done()
    {
        Speak();
        _world.Combat.Deal(_friend, _foe, DamageType.True, 120);
        _match.Step();
        Assert.That((_foe.Prophecy.IsActive, _foe.Prophecy.Lost, Has(StatusKind.Stun)), Is.EqualTo((true, 120f, false)));
        _world.Combat.Deal(null, _foe, DamageType.True, 80);
        _match.Step();
        Assert.That(_foe.Prophecy.IsActive, Is.False);
        Assert.That(Has(StatusKind.Stun), Is.True);
        Assert.That(_foe.Health, Is.EqualTo(800f - 90f).Within(0.1f), "the stars' own 90, on no resistance");
        for (int i = 0; i < 150; i++) _match.Step();
        Assert.That(_foe.Health, Is.EqualTo(710f).Within(0.1f), "once");
        Assert.That(Has(StatusKind.Slow), Is.False, "and nothing for the time running out");
    }

    [Test]
    public void What_a_shield_takes_does_not_count_and_time_runs_out_after_four_seconds()
    {
        long spoken = Speak();
        _foe.Shields.Add(_world.NewModifierSource(), 150, 10_000);
        _world.Combat.Deal(_friend, _foe, DamageType.True, 290);
        Assert.That(_foe.Prophecy.Lost, Is.EqualTo(140f));
        while (_world.Tick < spoken + SimInfo.SecondsToTicks(4) - 2) _match.Step();
        Assert.That((_foe.Prophecy.IsActive, Has(StatusKind.Slow)), Is.EqualTo((true, false)));
        _match.Step();
        Assert.That((_foe.Prophecy.IsActive, Has(StatusKind.Slow), Has(StatusKind.Stun)), Is.EqualTo((false, true, false)));
        Assert.That(_foe.Health, Is.EqualTo(860f));
    }

    [Test]
    public void It_can_still_come_true_on_the_last_tick()
    {
        long spoken = Speak();
        while (_world.Tick < spoken + SimInfo.SecondsToTicks(4) - 2) _match.Step();
        _world.Combat.Deal(_friend, _foe, DamageType.True, 150); // to the point
        _match.Step();
        Assert.That(Has(StatusKind.Stun), Is.True);
    }

    [Test]
    public void A_new_one_starts_the_count_again()
    {
        Speak();
        _world.Combat.Deal(_friend, _foe, DamageType.True, 100);
        _ysolt = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.ysolt"), TeamId.Team1, new Vec2(10, 8)); // another seer
        _ysolt.Abilities.Learn(Foretell);
        Speak();
        _world.Combat.Deal(_friend, _foe, DamageType.True, 100);
        _match.Step();
        Assert.That(_foe.Prophecy.IsActive, Is.True);
    }

    [Test]
    public void It_dies_with_its_victim_and_outlives_her_death_but_not_her_leaving()
    {
        Speak();
        _world.Combat.Deal(_friend, _foe, DamageType.True, 5000);
        _match.Step();
        Assert.That((_foe.IsDead, _foe.Prophecy.IsActive), Is.EqualTo((true, false)));

        SetUp();
        Speak();
        _world.Combat.Deal(null, _ysolt, DamageType.True, 5000);
        _match.Step();
        Assert.That(_ysolt.IsDead, Is.True);
        _world.Combat.Deal(_friend, _foe, DamageType.True, 200);
        _match.Step();
        Assert.That(Has(StatusKind.Stun), Is.True, "what is said is said");

        SetUp();
        Speak();
        _world.Units.Despawn(_ysolt.Id);
        _world.Combat.Deal(_friend, _foe, DamageType.True, 200);
        _match.Step();
        Assert.That((_foe.Prophecy.IsActive, Has(StatusKind.Stun)), Is.EqualTo((false, false)));
    }
}
