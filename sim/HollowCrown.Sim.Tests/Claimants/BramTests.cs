using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Bram, the Tanner: small blows are lost in his hide, great ones go through (docs/BLUEPRINT.md §13).</summary>
public class BramTests
{
    private const int Beam = 0, Cure = 1, Hooks = 2, Bark = 3;
    private World _world = null!;
    private Match _match = null!;
    private Unit _bram = null!, _foe = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 7);
        _match = new Match(_world, new ISimSystem[] { new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AreaSystem(), new DeathSystem() });
        _bram = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.bram"), TeamId.Team1, new Vec2(10, 10));
        _foe = Spawn(TeamId.Team2, new Vec2(12, 10));
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 5000);
        u.Stats.SetBase(StatId.Armor, 50);
        u.RestoreFullHealth();
        return u;
    }

    private void Cast(int slot, Vec2 at, int ticks)
    {
        if (_bram.Stats.Level < 6) EconomySystem.GrantExperience(_bram, Progression.TotalExperienceFor(6));
        _bram.Abilities.Learn(slot);
        _world.Commands.Enqueue(Command.Cast(_bram.Id, slot, at, UnitId.None));
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private float Through(float blow, DamageType type = DamageType.Physical, Unit? by = null)
    {
        _bram.RestoreFullHealth();
        return _world.Combat.Deal(by ?? _foe, _bram, type, blow).Mitigated;
    }

    [Test]
    public void Every_physical_blow_loses_the_same_points_but_never_more_than_its_share()
    {
        float armour = CombatService.Mitigation(_bram.Stats.Get(StatId.Armor));
        Hide hide = _bram.Hide;
        Assume.That(hide.Flat, Is.GreaterThan(0f));
        Assert.That(Through(200), Is.EqualTo(200 * armour - hide.Flat).Within(1e-3f));
        Assert.That(Through(100), Is.EqualTo(100 * armour - hide.Flat).Within(1e-3f));
        Assert.That(Through(10), Is.EqualTo(10 * armour * (1f - hide.Most)).Within(1e-3f), "a small one keeps the rest of itself");
        EconomySystem.GrantExperience(_bram, Progression.TotalExperienceFor(9));
        armour = CombatService.Mitigation(_bram.Stats.Get(StatId.Armor));
        Assert.That(Through(200), Is.EqualTo(200 * armour - hide.Flat - 8 * hide.PerLevel).Within(1e-3f), "it thickens");
    }

    [Test]
    public void Magic_and_true_damage_and_what_nobody_deals_go_through_and_nobody_else_has_one()
    {
        float ward = CombatService.Mitigation(_bram.Stats.Get(StatId.Resist)), armour = CombatService.Mitigation(_bram.Stats.Get(StatId.Armor));
        Assert.That(Through(100, DamageType.Magic), Is.EqualTo(100 * ward).Within(1e-3f));
        Assert.That(Through(100, DamageType.True), Is.EqualTo(100).Within(1e-3f));
        _bram.RestoreFullHealth();
        Assert.That(_world.Combat.Deal(null, _bram, DamageType.Physical, 100).Mitigated, Is.EqualTo(100 * armour).Within(1e-3f));
        Assert.That(Through(100, by: Spawn(TeamId.Team1, new Vec2(9, 10))), Is.EqualTo(100 * armour).Within(1e-3f), "nor against his own");
        Assert.That(_world.Combat.Deal(_bram, _foe, DamageType.Physical, 100).Mitigated, Is.EqualTo(100 * CombatService.Mitigation(50)).Within(1e-3f));
    }

    [Test]
    public void The_beam_sweeps_all_before_him_and_none_behind()
    {
        Unit second = Spawn(TeamId.Team2, new Vec2(13.5f, 10.5f)), behind = Spawn(TeamId.Team2, new Vec2(8, 10)), beyond = Spawn(TeamId.Team2, new Vec2(16, 10));
        Cast(Beam, new Vec2(14, 10), 12);
        Assert.That((_foe.Health < 5000f, second.Health < 5000f, behind.Health, beyond.Health), Is.EqualTo((true, true, 5000f, 5000f)));
        Assert.That(_foe.Statuses.Has(StatusKind.Slow, _world.Tick), Is.True);
    }

    [Test]
    public void The_cure_mends_and_hardens_him_for_a_while()
    {
        _world.Combat.Deal(_foe, _bram, DamageType.True, 300);
        EconomySystem.GrantExperience(_bram, Progression.TotalExperienceFor(6));
        float health = _bram.Health, armour = _bram.Stats.Get(StatId.Armor), ward = _bram.Stats.Get(StatId.Resist);
        Cast(Cure, _bram.Position, 2);
        Assert.That(_bram.Health, Is.GreaterThan(health + 40f));
        Assert.That((_bram.Stats.Get(StatId.Armor), _bram.Stats.Get(StatId.Resist)), Is.EqualTo((armour + 15f, ward + 15f)));
        for (int i = 0; i < 4 * 30; i++) _match.Step();
        Assert.That((_bram.Stats.Get(StatId.Armor), _bram.Stats.Get(StatId.Resist)), Is.EqualTo((armour, ward)));
    }

    [Test]
    public void The_hooks_hurt_and_hold_whoever_stays_on_them()
    {
        Unit off = Spawn(TeamId.Team2, new Vec2(12, 16));
        Cast(Hooks, _foe.Position, 25);
        float early = 5000f - _foe.Health;
        Assert.That((early > 0f, off.Health), Is.EqualTo((true, 5000f)));
        Assert.That(_foe.Statuses.Has(StatusKind.Slow, _world.Tick), Is.True);
        for (int i = 0; i < 60; i++) _match.Step();
        Assert.That(5000f - _foe.Health, Is.GreaterThan(3f * early), "the longer the worse");
    }

    [Test]
    public void Stripped_of_their_bark_they_stand_stunned_and_soft()
    {
        Unit far = Spawn(TeamId.Team2, new Vec2(10, 16));
        Cast(Bark, _bram.Position, 14);
        Assert.That(_foe.Statuses.Has(StatusKind.Stun, _world.Tick), Is.True);
        Assert.That((_foe.Stats.Get(StatId.Armor), far.Stats.Get(StatId.Armor), _bram.Stats.Get(StatId.Armor) > 30f), Is.EqualTo((35f, 50f, true)));
        for (int i = 0; i < 5 * 30; i++) _match.Step();
        Assert.That(_foe.Stats.Get(StatId.Armor), Is.EqualTo(50f));
    }
}
