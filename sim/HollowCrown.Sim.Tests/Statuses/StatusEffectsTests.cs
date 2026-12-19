using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Statuses;

public class StatusEffectsTests
{
    private World _world = null!;
    private Match _match = null!;
    private Unit _hero = null!;
    private CastingPhaseHook _casting = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 16, seed: 1);
        _casting = new CastingPhaseHook();
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), _casting, new MovementSystem(), new AttackSystem(), new StatusSystem() });
        _hero = Spawn(TeamId.Team1, Vec2.Zero);
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, 3); // 0.1 m per tick
        u.Stats.SetBase(StatId.AttackDamage, 50);
        u.Stats.SetBase(StatId.AttackSpeed, 1);
        u.Stats.SetBase(StatId.AttackRange, 1.5f);
        u.RestoreFullHealth();
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private bool Apply(Unit u, StatusKind kind, float seconds, float magnitude = 0f, DamageType type = DamageType.True, float interval = 0f) =>
        u.ApplyStatus(kind, _world.NewModifierSource(), UnitId.None, _world.Tick, SimInfo.SecondsToTicks(seconds), magnitude, type,
            SimInfo.SecondsToTicks(interval));

    private void WalkNorth(Unit u) => _world.Commands.Enqueue(Command.Move(u.Id, new Vec2(u.Position.X, 100)));

    [Test]
    public void Stun_stops_walking_for_exactly_its_duration_and_keeps_the_order()
    {
        WalkNorth(_hero);
        Run(1);
        float y0 = _hero.Position.Y;

        _casting.Next = () => Apply(_hero, StatusKind.Stun, 1f); // applied mid-tick, as a real cast would be
        Run(30); // the stun's 30 ticks, including the one it landed on
        Assert.That(_casting.Next, Is.Null);
        Assert.That(_hero.Position.Y, Is.EqualTo(y0));
        Assert.That(_hero.Order.Type, Is.EqualTo(OrderType.Move));

        Run(1);
        Assert.That(_hero.Position.Y, Is.EqualTo(y0 + 0.1f).Within(1e-4f));
    }

    [Test]
    public void Stun_cancels_the_wind_up_and_blocks_attacks_and_casting()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(1.5f, 0));
        _world.Commands.Enqueue(Command.Attack(_hero.Id, enemy.Id));
        Run(3);
        Assert.That(_hero.AutoAttack.IsWindingUp, Is.True);

        Apply(_hero, StatusKind.Stun, 2f);
        Assert.That(_hero.CanCast(_world.Tick), Is.False);
        Run(60);
        Assert.That(enemy.Health, Is.EqualTo(1000f));
        Assert.That(_hero.CanCast(_world.Tick), Is.True);

        Run(10); // cooldown already over; 8-tick wind-up lands
        Assert.That(enemy.Health, Is.LessThan(1000f));
    }

    [Test]
    public void Root_stops_walking_but_not_attacking_or_casting()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(1.5f, 0));
        _world.Commands.Enqueue(Command.Attack(_hero.Id, enemy.Id));
        Apply(_hero, StatusKind.Root, 2f);
        Assert.That(_hero.CanCast(_world.Tick), Is.True);
        Run(10);
        Assert.That(enemy.Health, Is.LessThan(1000f));

        Unit walker = Spawn(TeamId.Team1, new Vec2(5, 0));
        WalkNorth(walker);
        Apply(walker, StatusKind.Root, 1f);
        Run(20);
        Assert.That(walker.Position, Is.EqualTo(new Vec2(5, 0)));
    }

    [Test]
    public void Silence_blocks_only_casting()
    {
        Apply(_hero, StatusKind.Silence, 1f);
        Assert.That(_hero.CanCast(_world.Tick), Is.False);
        Assert.That(_hero.CanMove(_world.Tick), Is.True);
        Assert.That(_hero.CanAttack(_world.Tick), Is.True);
        WalkNorth(_hero);
        Run(10);
        Assert.That(_hero.Position.Y, Is.GreaterThan(0f));
    }

    [Test]
    public void Knock_up_blocks_moving_attacking_and_casting()
    {
        Apply(_hero, StatusKind.KnockUp, 0.5f);
        long t = _world.Tick;
        Assert.That(_hero.CanMove(t) || _hero.CanAttack(t) || _hero.CanCast(t), Is.False);
        Assert.That(_hero.CanMove(t + 15), Is.True);
    }

    [Test]
    public void Only_the_strongest_slow_counts()
    {
        WalkNorth(_hero);
        Run(1);
        Apply(_hero, StatusKind.Slow, 1f, magnitude: 0.5f);
        Apply(_hero, StatusKind.Slow, 2f, magnitude: 0.3f);
        Apply(_hero, StatusKind.Slow, 2f, magnitude: 0.2f);

        float y = _hero.Position.Y;
        Run(10);
        Assert.That(_hero.Position.Y - y, Is.EqualTo(10 * 0.05f).Within(1e-4f)); // 50%, not 100%

        Run(20); // 50% slow has ended
        y = _hero.Position.Y;
        Run(10);
        Assert.That(_hero.Position.Y - y, Is.EqualTo(10 * 0.07f).Within(1e-4f)); // 30%
    }

    [Test]
    public void Slow_magnitude_is_clamped_to_full_stop()
    {
        Apply(_hero, StatusKind.Slow, 1f, magnitude: 1.7f);
        Assert.That(_hero.MoveSpeed(_world.Tick), Is.Zero);
    }

    [Test]
    public void Stun_root_and_knock_up_end_a_dash_but_not_a_knockback()
    {
        foreach (StatusKind kind in new[] { StatusKind.Stun, StatusKind.Root, StatusKind.KnockUp })
        {
            Unit u = Spawn(TeamId.Team1, new Vec2(0, -5));
            u.Displacement.Start(DisplacementKind.Dash, new Vec2(1, 0), 10, 5);
            Apply(u, kind, 0.5f);
            Assert.That(u.Displacement.IsActive, Is.False, kind.ToString());

            Unit v = Spawn(TeamId.Team1, new Vec2(0, 5));
            v.Displacement.Start(DisplacementKind.Knockback, new Vec2(1, 0), 10, 5);
            Apply(v, kind, 0.5f);
            Assert.That(v.Displacement.Kind, Is.EqualTo(DisplacementKind.Knockback), kind.ToString());

            _world.Units.Despawn(u.Id);
            _world.Units.Despawn(v.Id);
        }
    }

    [Test]
    public void Rooted_unit_cannot_dash()
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        IEffect dash = AbilityLibrary.Load(
            "{ \"schema\": 1, \"abilities\": [ { \"id\": \"t.dash\", \"targeting\": { \"type\": \"Point\", \"range\": 9 }, \"cooldown\": 1, " +
            "\"effects\": [ { \"type\": \"Dash\", \"distance\": 3, \"speed\": 30 } ] } ] }", registry).Get("t.dash").Effects[0];

        Apply(_hero, StatusKind.Root, 1f);
        dash.Apply(new EffectContext(_world, _hero, 1, new Vec2(5, 0), null));
        Assert.That(_hero.Displacement.IsActive, Is.False);
    }

    [Test]
    public void Damage_over_time_pulses_on_its_beat_with_mitigation_and_credits_the_caster()
    {
        Unit caster = Spawn(TeamId.Team2, new Vec2(9, 9));
        _hero.Stats.SetBase(StatId.Resist, 100); // magic damage halved
        var hits = new List<(Unit? Source, float Amount)>();
        _world.Combat.AddHook(new RecordingHook(hits));

        _hero.ApplyStatus(StatusKind.DamageOverTime, _world.NewModifierSource(), caster.Id, _world.Tick,
            SimInfo.SecondsToTicks(3f), 40f, DamageType.Magic, SimInfo.SecondsToTicks(1f));

        Run(29);
        Assert.That(_hero.Health, Is.EqualTo(1000f));
        Run(1);
        Assert.That(_hero.Health, Is.EqualTo(980f).Within(1e-3f));
        Run(100);
        Assert.That(_hero.Health, Is.EqualTo(940f).Within(1e-3f)); // pulses at 1, 2 and 3 s
        Assert.That(hits, Has.Count.EqualTo(3));
        Assert.That(hits[0].Source, Is.SameAs(caster));
        Assert.That(_hero.Statuses.Count, Is.Zero);
    }

    [Test]
    public void Damage_over_time_stops_on_a_dead_unit()
    {
        Apply(_hero, StatusKind.DamageOverTime, 10f, magnitude: 400f, interval: 1f);
        Run(400);
        Assert.That(_hero.Health, Is.EqualTo(0f));
    }

    [Test]
    public void Statuses_are_removed_when_they_end_and_by_source()
    {
        Apply(_hero, StatusKind.Stun, 1f);
        var source = _world.NewModifierSource();
        _hero.ApplyStatus(StatusKind.Silence, source, UnitId.None, _world.Tick, 300);
        Run(30);
        Assert.That(_hero.Statuses.Count, Is.EqualTo(1));
        Assert.That(_hero.Statuses.RemoveSource(source), Is.EqualTo(1));
        Assert.That(_hero.CanCast(_world.Tick), Is.True);
    }

    [Test]
    public void Bad_applications_are_refused_and_a_full_list_counts_drops()
    {
        Assert.That(Apply(_hero, StatusKind.Stun, 0f), Is.False);
        Assert.That(Apply(_hero, StatusKind.Slow, 1f, magnitude: float.NaN), Is.False);
        Assert.That(Apply(_hero, StatusKind.DamageOverTime, 1f, magnitude: 0f), Is.False);

        for (int i = 0; i < StatusList.Capacity; i++) Assert.That(Apply(_hero, StatusKind.Slow, 5f, 0.1f), Is.True);
        Assert.That(Apply(_hero, StatusKind.Stun, 5f), Is.False);
        Assert.That(_hero.Statuses.Dropped, Is.EqualTo(1));
    }

    [Test]
    public void Despawn_clears_statuses_and_they_are_part_of_the_state_hash()
    {
        var hasher = new StateHasher();
        ulong before = hasher.Hash(_world);
        Apply(_hero, StatusKind.Root, 1f);
        Assert.That(hasher.Hash(_world), Is.Not.EqualTo(before));

        _world.Units.Despawn(_hero.Id);
        Assert.That(_hero.Statuses.Count, Is.Zero);
    }

    [Test]
    public void Statuses_allocate_nothing()
    {
        Unit enemy = Spawn(TeamId.Team2, new Vec2(1.5f, 0));
        enemy.Stats.SetBase(StatId.MaxHealth, 1e9f);
        enemy.RestoreFullHealth();
        _world.Commands.Enqueue(Command.Attack(_hero.Id, enemy.Id));
        Run(5);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 300; i++)
        {
            StatusKind kind = (StatusKind)(i % 6);
            Apply(i % 2 == 0 ? _hero : enemy, kind, 0.3f, magnitude: 5f, interval: 0.1f);
            Run(2);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
    }

    /// <summary>Runs one action in the Casting phase of the next tick, where real abilities apply statuses.</summary>
    private sealed class CastingPhaseHook : ISimSystem
    {
        public Action? Next;
        public SimPhase Phase => SimPhase.Casting;
        public string Name => "test-casting";

        public void Tick(World world)
        {
            Action? action = Next;
            Next = null;
            action?.Invoke();
        }
    }

    private sealed class RecordingHook : IDamageHook
    {
        private readonly List<(Unit? Source, float Amount)> _hits;
        public RecordingHook(List<(Unit? Source, float Amount)> hits) => _hits = hits;
        public void BeforeMitigation(ref DamageInfo damage) { }
        public void AfterMitigation(ref DamageInfo damage) => _hits.Add((damage.Source, damage.Amount));
    }
}
