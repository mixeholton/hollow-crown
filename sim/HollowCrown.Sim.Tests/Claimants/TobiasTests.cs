using System;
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

/// <summary>Tobias, the Bellringer: blows ring up in his cracked bell until he lets them out (docs/BLUEPRINT.md §13).</summary>
public class TobiasTests
{
    private const int Hymn = 1, Toll = 2;
    private World _world = null!;
    private Match _match = null!;
    private Unit _tobias = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 7);
        _match = new Match(_world, new ISimSystem[] { new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new PealSystem(), new DeathSystem() });
        _tobias = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.tobias"), TeamId.Team1, V(10, 10));
        for (int slot = 0; slot < 3; slot++) _tobias.Abilities.Learn(slot);
    }

    private float Most => _tobias.Peal.Cap * _tobias.Stats.Get(StatId.MaxHealth);

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 5000);
        u.RestoreFullHealth();
        return u;
    }

    private void Cast(int slot, int ticks = 10)
    {
        _world.Commands.Enqueue(Command.Cast(_tobias.Id, slot, _tobias.Position, _tobias.Id));
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private bool Stunned(Unit u) => u.Statuses.Has(StatusKind.Stun, _world.Tick);

    [Test]
    public void A_blow_rings_the_bell_by_its_share_after_armour_whether_a_shield_takes_it_or_not()
    {
        Unit foe = Spawn(TeamId.Team2, V(12, 10));
        DamageResult first = _world.Combat.Deal(foe, _tobias, DamageType.Physical, 100);
        Assert.That(first.Mitigated, Is.LessThan(90f), "his armour");
        Assert.That(_tobias.Peal.Stored, Is.EqualTo(first.Mitigated * _tobias.Peal.Ratio).Within(1e-3f));
        float before = _tobias.Peal.Stored;
        _tobias.Shields.Add(_world.NewModifierSource(), 1000, 10_000);
        DamageResult second = _world.Combat.Deal(foe, _tobias, DamageType.True, 50);
        Assert.That(second.HealthLost, Is.Zero);
        Assert.That(_tobias.Peal.Stored, Is.EqualTo(before + 50 * _tobias.Peal.Ratio).Within(1e-3f));
    }

    [Test]
    public void It_holds_no_more_than_its_cap_and_friends_nobody_and_other_Claimants_do_not_ring_it()
    {
        Unit foe = Spawn(TeamId.Team2, V(12, 10)), friend = Spawn(TeamId.Team1, V(9, 10));
        _world.Combat.Deal(friend, _tobias, DamageType.True, 50);
        _world.Combat.Deal(null, _tobias, DamageType.True, 50);
        Assert.That(_tobias.Peal.Stored, Is.Zero);
        for (int i = 0; i < 5; i++) _world.Combat.Deal(foe, _tobias, DamageType.True, 120);
        Assert.That(_tobias.Peal.Stored, Is.EqualTo(Most).Within(1e-3f));
        Assert.That(_tobias.Peal.IsFull(_tobias.Stats.Get(StatId.MaxHealth)), Is.True);
        _world.Combat.Deal(foe, friend, DamageType.True, 100);
        Assert.That(friend.Peal.Stored, Is.Zero, "nobody else has a bell");
        Assert.That(friend.Peal.IsFull(5000), Is.False);
    }

    [Test]
    public void The_toll_lets_out_all_of_it_on_each_enemy_near_and_a_full_bell_stuns()
    {
        Unit near = Spawn(TeamId.Team2, V(12, 10)), other = Spawn(TeamId.Team2, V(10, 12)), far = Spawn(TeamId.Team2, V(16, 10)), friend = Spawn(TeamId.Team1, V(9, 10));
        Cast(Toll);
        float empty = 5000 - near.Health;
        Assert.That(empty, Is.GreaterThan(0f), "even an empty bell hurts a little");
        Assert.That(Stunned(near), Is.False);

        SetUp();
        near = Spawn(TeamId.Team2, V(12, 10));
        other = Spawn(TeamId.Team2, V(10, 12));
        far = Spawn(TeamId.Team2, V(16, 10));
        friend = Spawn(TeamId.Team1, V(9, 10));
        for (int i = 0; i < 5; i++) _world.Combat.Deal(near, _tobias, DamageType.True, 100);
        float stored = _tobias.Peal.Stored;
        Assert.That(stored, Is.EqualTo(Most).Within(1e-3f));
        Cast(Toll);
        Assert.That(5000 - near.Health, Is.EqualTo(empty + stored * 0.65f).Within(0.1f), "rank 1 lets out 65%");
        Assert.That(5000 - other.Health, Is.EqualTo(5000 - near.Health).Within(0.1f), "each in full");
        Assert.That((Stunned(near), Stunned(other), Stunned(far), Stunned(friend)), Is.EqualTo((true, true, false, false)));
        Assert.That((far.Health, friend.Health), Is.EqualTo((5000f, 5000f)));
        Assert.That(_tobias.Peal.Stored, Is.Zero);
    }

    [Test]
    public void A_bell_not_quite_full_hurts_but_does_not_stun()
    {
        Unit foe = Spawn(TeamId.Team2, V(12, 10));
        _world.Combat.Deal(foe, _tobias, DamageType.True, 0.9f * Most / _tobias.Peal.Ratio);
        Cast(Toll);
        Assert.That(_tobias.Peal.Stored, Is.Zero);
        Assert.That(5000 - foe.Health, Is.GreaterThan(100f));
        Assert.That(Stunned(foe), Is.False);
    }

    [Test]
    public void Left_alone_for_five_seconds_it_dies_away_and_a_new_blow_holds_it()
    {
        Unit foe = Spawn(TeamId.Team2, V(12, 10));
        _world.Combat.Deal(foe, _tobias, DamageType.True, 200);
        float stored = _tobias.Peal.Stored;
        for (int i = 0; i < SimInfo.SecondsToTicks(PealSystem.FadeDelaySeconds) - 1; i++) _match.Step();
        Assert.That(_tobias.Peal.Stored, Is.EqualTo(stored), "not yet");
        for (int i = 0; i < 15; i++) _match.Step();
        float half = stored - PealSystem.FadePerSecond * Most * 0.5f;
        Assert.That(_tobias.Peal.Stored, Is.EqualTo(half).Within(PealSystem.FadePerSecond * Most / 25f));
        _world.Combat.Deal(foe, _tobias, DamageType.True, 1);
        float held = _tobias.Peal.Stored;
        for (int i = 0; i < 60; i++) _match.Step();
        Assert.That(_tobias.Peal.Stored, Is.EqualTo(held));
        for (int i = 0; i < 300; i++) _match.Step();
        Assert.That((_tobias.Peal.Stored, _tobias.Peal.RungAtTick), Is.EqualTo((0f, 0L)));
    }

    [Test]
    public void Dying_silences_it_but_he_keeps_the_bell()
    {
        Unit foe = Spawn(TeamId.Team2, V(12, 10));
        _world.Combat.Deal(foe, _tobias, DamageType.True, 100_000);
        _match.Step();
        Assert.That(_tobias.Peal.Stored, Is.Zero);
        Assert.That(_tobias.Peal.Ratio, Is.GreaterThan(0f));
    }

    [Test]
    public void His_hymn_shields_the_allies_around_him()
    {
        Unit friend = Spawn(TeamId.Team1, V(13, 10)), far = Spawn(TeamId.Team1, V(16, 10));
        Cast(Hymn, 2);
        Assert.That(_tobias.Shields.Total, Is.GreaterThan(0f));
        Assert.That(friend.Shields.Total, Is.EqualTo(_tobias.Shields.Total));
        Assert.That(far.Shields.Total, Is.Zero);
    }
}
