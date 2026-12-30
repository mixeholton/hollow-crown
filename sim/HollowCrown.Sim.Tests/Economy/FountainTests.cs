using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Economy;

/// <summary>A Claimant in its own fountain regains 20% of its max health and resource a second (docs/BLUEPRINT.md §13).</summary>
public class FountainTests
{
    private World _world = null!;
    private Match _match = null!;
    private Vec2 _home;  // Team 1's fountain, radius 4
    private Vec2 _away;  // Team 2's

    [SetUp]
    public void SetUp()
    {
        MapDefinition map = MatchFactoryTests.Content().Map;
        _home = map.Spawns[0].Team == TeamId.Team1 ? map.Spawns[0].Position : map.Spawns[1].Position;
        _away = map.Spawns[0].Team == TeamId.Team1 ? map.Spawns[1].Position : map.Spawns[0].Position;
        _world = new World(16, seed: 2);
        _match = new Match(_world, new ISimSystem[] { new FountainSystem(MatchFactoryTests.Content().Economy, map) });
    }

    private Unit Wounded(TeamId team, Vec2 at, UnitRole role = UnitRole.Claimant)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Role = role;
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MaxResource, 400);
        u.RestoreFullHealth();
        _world.Combat.Deal(null, u, HollowCrown.Sim.Combat.DamageType.True, 900f);
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    [Test]
    public void Home_restores_a_fifth_of_health_and_resource_each_second()
    {
        Unit u = Wounded(TeamId.Team1, _home + new Vec2(3.5f, 0));
        Run((int)SimInfo.TicksPerSecond);
        Assert.That(u.Health, Is.EqualTo(100f + 200f).Within(0.5f));
        Assert.That(u.Resource, Is.EqualTo(80f).Within(0.5f));
        Run((int)SimInfo.TicksPerSecond * 5);
        Assert.That(u.Health, Is.EqualTo(1000f), "never past the maximum");
        Assert.That(u.Resource, Is.EqualTo(400f));
    }

    [Test]
    public void An_enemy_in_it_burns_whatever_its_armor_and_one_just_outside_or_a_structure_does_not()
    {
        Unit intruder = Wounded(TeamId.Team2, _home + new Vec2(3.5f, 0)), levy = Wounded(TeamId.Team2, _home + new Vec2(-1, 0), UnitRole.Expendable);
        Unit beast = Wounded(TeamId.Neutral, _away), outside = Wounded(TeamId.Team2, _home + new Vec2(4.2f, 0)), stone = Wounded(TeamId.Team2, _home, UnitRole.Structure);
        foreach (Unit u in new[] { intruder, levy, beast, outside, stone }) u.RestoreFullHealth();
        intruder.Stats.SetBase(StatId.Armor, 200f);
        Run((int)SimInfo.TicksPerSecond);
        Assert.That(new[] { intruder.Health, levy.Health, beast.Health, outside.Health, stone.Health }, Is.EqualTo(new[] { 700f, 700f, 700f, 1000f, 1000f }).Within(0.5f), "three tenths a second");
        Run((int)SimInfo.TicksPerSecond * 3);
        Assert.That((intruder.IsDead, outside.IsDead), Is.EqualTo((true, false)));
    }

    [Test]
    public void Outside_the_circle_enemies_and_Levies_get_nothing()
    {
        Unit outside = Wounded(TeamId.Team1, _home + new Vec2(4.2f, 0));
        Unit levy = Wounded(TeamId.Team1, _home + new Vec2(0, 1), UnitRole.Expendable);
        Unit enemyHome = Wounded(TeamId.Team2, _away);
        Run((int)SimInfo.TicksPerSecond);
        Assert.That(outside.Health, Is.EqualTo(100f));
        Assert.That(levy.Health, Is.EqualTo(100f), "Claimants only");
        Assert.That(enemyHome.Health, Is.GreaterThan(100f), "each team's own fountain works for it");
    }

    [Test]
    public void A_rate_outside_zero_to_one_is_a_content_error()
    {
        const string json = """{ "schema": 1, "recallSeconds": 8, "fountainRestorePerSecond": 1.5 }""";
        string all = string.Join("\n", Assert.Throws<ContentException>(() => EconomyRules.Load(json))!.Errors);
        Assert.That(all, Does.Contain("fountainRestorePerSecond must be above 0 and at most 1"));
    }

    [Test]
    public void The_fountain_allocates_nothing()
    {
        Wounded(TeamId.Team1, _home);
        Run(2);
        long before = GC.GetAllocatedBytesForCurrentThread();
        Run(60);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
    }
}
