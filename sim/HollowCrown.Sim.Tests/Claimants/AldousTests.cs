using System.Linq;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Aldous, the Alchemist: his acid eats armor and resist, and what is eaten burns harder (docs/BLUEPRINT.md §13).</summary>
public class AldousTests
{
    private const int Vitriol = 0, Pot = 1, Fumes = 2, Regia = 3;
    private World _world = null!;
    private Match _match = null!;
    private Unit _aldous = null!, _foe = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 7);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new ProjectileSystem(), new AreaSystem(), new DeathSystem(),
        });
        _aldous = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.aldous"), TeamId.Team1, new Vec2(10, 10));
        EconomySystem.GrantExperience(_aldous, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < 4; slot++) _aldous.Abilities.Learn(slot);
        _foe = Spawn(TeamId.Team2, new Vec2(15, 10));
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 5000);
        u.Stats.SetBase(StatId.Armor, 100);
        u.Stats.SetBase(StatId.Resist, 100);
        u.RestoreFullHealth();
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    /// <summary>One splash of acid on the foe, healing at tick 1000.</summary>
    private void Splash() => typeof(CorrosionState).GetMethod("Splash", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
        .Invoke(_foe.Corrosion, new object[] { 0.03f, 10, 1000L });

    private void Cast(int slot, Vec2 at) => _world.Commands.Enqueue(Command.Cast(_aldous.Id, slot, at, UnitId.None));

    [Test]
    public void Each_moment_in_the_acid_eats_more_of_armor_and_resist_until_it_is_left_alone()
    {
        Unit friend = Spawn(TeamId.Team1, new Vec2(15, 11));
        Cast(Vitriol, _foe.Position);
        Run(20);
        int early = _foe.Corrosion.Splashes;
        Assert.That(early, Is.InRange(1, 2));
        Run(60);
        Assert.That(_foe.Corrosion.Splashes, Is.GreaterThan(early));
        Assert.That(friend.Corrosion.Splashes, Is.Zero);
        float left = _foe.Corrosion.Left;
        Assert.That(left, Is.EqualTo(1f - 0.03f * _foe.Corrosion.Splashes).Within(1e-5f));
        Assert.That(CombatService.MitigationMultiplier(_foe, DamageType.Physical), Is.EqualTo(CombatService.Mitigation(100 * left)).Within(1e-5f));
        Assert.That(CombatService.MitigationMultiplier(_foe, DamageType.Magic), Is.EqualTo(CombatService.Mitigation(100 * left)).Within(1e-5f));
        Assert.That(CombatService.MitigationMultiplier(_foe, DamageType.True), Is.EqualTo(1f));
        Run(30 + 3 * 30 + 2);
        Assert.That((_foe.Corrosion.Splashes, _foe.Corrosion.Left), Is.EqualTo((0, 1f)), "it heals");
    }

    [Test]
    public void It_heals_on_the_tick_it_says()
    {
        typeof(CorrosionState).GetMethod("Splash", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .Invoke(_foe.Corrosion, new object[] { 0.03f, 10, _world.Tick + 5 });
        Run(4);
        Assert.That(_foe.Corrosion.Splashes, Is.EqualTo(1));
        Run(2);
        Assert.That(_foe.Corrosion.Splashes, Is.Zero);
    }

    [Test]
    public void Who_only_threw_the_acid_has_helped_with_the_kill()
    {
        GameContent content = MatchFactoryTests.Content();
        MatchSession session = MatchFactory.Create(content, new MatchConfig
            { Team1 = new[] { "claimant.aldous", "claimant.quill", "claimant.sorrel" }, Team2 = new[] { "claimant.brakka", "claimant.rook", "claimant.wren" } });
        for (int i = 0; i < 3; i++) session.Match.Step();
        Unit aldous = session.Team1[0], quill = session.Team1[1], foe = session.Team2[0];
        foreach (IEffect effect in content.Abilities.Get("aldous.vitriol").Effects.OfType<SpawnAreaEffect>().SelectMany(e => e.OnPulse).OfType<CorrodeEffect>())
            effect.Apply(new EffectContext(session.World, aldous, 1, foe.Position, foe));
        Assume.That(foe.Corrosion.Splashes, Is.EqualTo(1));
        session.World.Combat.Deal(quill, foe, DamageType.True, 1e6f);
        for (int i = 0; i < 2; i++) session.Match.Step();
        Assert.That((session.World.Score.Kills(quill.Seat), session.World.Score.Assists(aldous.Seat), session.World.Score.Assists(session.Team1[2].Seat)), Is.EqualTo((1, 1, 0)));
    }

    [Test]
    public void It_eats_no_more_than_its_most_and_nothing_of_a_defence_below_zero()
    {
        for (int i = 0; i < 15; i++) Splash();
        Assert.That(_foe.Corrosion.Splashes, Is.EqualTo(10));
        _foe.Stats.SetBase(StatId.Armor, -20);
        Assert.That(CombatService.MitigationMultiplier(_foe, DamageType.Physical), Is.EqualTo(CombatService.Mitigation(-20)).Within(1e-6f));
    }

    [Test]
    public void Fire_burns_harder_where_the_acid_has_been()
    {
        Cast(Pot, _foe.Position);
        Run(25);
        float clean = 5000f - _foe.Health;
        Assert.That(clean, Is.GreaterThan(0f));

        SetUp();
        for (int i = 0; i < 10; i++) Splash();
        Cast(Pot, _foe.Position);
        Run(25);
        float eaten = 5000f - _foe.Health;
        Assert.That(eaten / clean, Is.EqualTo(1.5f * CombatService.Mitigation(70) / CombatService.Mitigation(100)).Within(1e-3f), "half as much again, and less resist");
        Assert.That(_foe.Corrosion.Splashes, Is.EqualTo(10), "the acid stays");
    }

    [Test]
    public void The_fumes_hold_who_comes_near_him()
    {
        Unit near = Spawn(TeamId.Team2, new Vec2(12, 10));
        Cast(Fumes, _aldous.Position);
        Run(40);
        Assert.That((near.Statuses.Has(StatusKind.Slow, _world.Tick), near.Corrosion.Splashes > 0), Is.EqualTo((true, true)));
        Assert.That((_foe.Statuses.Has(StatusKind.Slow, _world.Tick), _foe.Corrosion.Splashes), Is.EqualTo((false, 0)));
    }

    [Test]
    public void The_royal_water_is_worse_each_moment_one_stays()
    {
        Cast(Regia, _foe.Position);
        Run(60);
        float first = 5000f - _foe.Health;
        Run(45);
        float second = 5000f - _foe.Health - first;
        Run(45);
        float third = 5000f - _foe.Health - first - second;
        Assert.That(third, Is.GreaterThan(1.1f * second));
    }

    [Test]
    public void Death_washes_the_acid_off()
    {
        Splash();
        _foe.Role = UnitRole.Claimant;
        _world.Combat.Deal(null, _foe, DamageType.True, 1e6f);
        Run(1);
        Assert.That(_foe.Corrosion.Splashes, Is.Zero);
    }
}
