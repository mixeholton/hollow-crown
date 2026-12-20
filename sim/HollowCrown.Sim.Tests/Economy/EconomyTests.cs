using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Economy;

public class EconomyTests
{
    private World _world = null!;
    private Match _match = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(unitCapacity: 32, seed: 1);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
            new EconomySystem(), new DeathSystem(),
        });
    }

    private Unit Claimant(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 600, perLevel: 100);
        u.Stats.SetBase(StatId.MaxResource, 300, perLevel: 50);
        u.RestoreFullHealth();
        u.RestoreFullResource();
        u.GoldBounty = 300;
        u.ExperienceBounty = 400;
        return u;
    }

    private Unit Levy(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.4f);
        u.Stats.SetBase(StatId.MaxHealth, 300);
        u.RestoreFullHealth();
        u.GoldBounty = 20;
        u.ExperienceBounty = 60;
        return u;
    }

    private void Kill(Unit victim, Unit? killer) => _world.Combat.Deal(killer, victim, DamageType.True, 1e6f);

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    // ---------------- Experience table ----------------

    [Test]
    public void Experience_table_starts_at_280_and_grows_by_100_per_level()
    {
        Assert.That(Progression.TotalExperienceFor(1), Is.EqualTo(0f));
        Assert.That(Progression.TotalExperienceFor(2), Is.EqualTo(280f));
        Assert.That(Progression.TotalExperienceFor(3), Is.EqualTo(660f));
        Assert.That(Progression.TotalExperienceFor(18), Is.EqualTo(18_360f));
        Assert.That(Progression.LevelFor(279.9f), Is.EqualTo(1));
        Assert.That(Progression.LevelFor(280f), Is.EqualTo(2));
        Assert.That(Progression.LevelFor(1e9f), Is.EqualTo(18));
    }

    [Test]
    public void Rank_limits_follow_level()
    {
        Assert.That(Progression.MaxRankAt(0, 1), Is.EqualTo(1));
        Assert.That(Progression.MaxRankAt(0, 2), Is.EqualTo(1));
        Assert.That(Progression.MaxRankAt(0, 3), Is.EqualTo(2));
        Assert.That(Progression.MaxRankAt(2, 9), Is.EqualTo(5));
        Assert.That(Progression.MaxRankAt(AbilitySlots.Ultimate, 5), Is.EqualTo(0));
        Assert.That(Progression.MaxRankAt(AbilitySlots.Ultimate, 6), Is.EqualTo(1));
        Assert.That(Progression.MaxRankAt(AbilitySlots.Ultimate, 11), Is.EqualTo(2));
        Assert.That(Progression.MaxRankAt(AbilitySlots.Ultimate, 18), Is.EqualTo(3));
        Assert.That(Progression.MaxRankAt(4, 18), Is.EqualTo(0), "spare slots do not take skill points");
    }

    // ---------------- Kill rewards ----------------

    [Test]
    public void Claimant_killer_gets_the_gold_and_shares_experience_with_nearby_allies()
    {
        Unit killer = Claimant(TeamId.Team1, Vec2.Zero);
        Unit nearAlly = Claimant(TeamId.Team1, new Vec2(5, 0));
        Unit farAlly = Claimant(TeamId.Team1, new Vec2(40, 0));
        Unit nearEnemy = Claimant(TeamId.Team2, new Vec2(3, 3));
        Unit victim = Claimant(TeamId.Team2, new Vec2(2, 0));

        Kill(victim, killer);
        Run(1);

        Assert.That(killer.Gold, Is.EqualTo(300));
        Assert.That(nearAlly.Gold, Is.Zero);
        Assert.That(killer.Experience, Is.EqualTo(200f));
        Assert.That(nearAlly.Experience, Is.EqualTo(200f));
        Assert.That(farAlly.Experience, Is.Zero);
        Assert.That(nearEnemy.Experience, Is.Zero);
    }

    [Test]
    public void A_claimant_killer_out_of_range_still_shares_the_experience()
    {
        Unit sniper = Claimant(TeamId.Team1, new Vec2(-50, 0));
        Unit ally = Claimant(TeamId.Team1, new Vec2(1, 0));
        Unit victim = Levy(TeamId.Team2, Vec2.Zero);
        Kill(victim, sniper);
        Run(1);
        Assert.That(sniper.Experience, Is.EqualTo(30f));
        Assert.That(ally.Experience, Is.EqualTo(30f));
    }

    [Test]
    public void Levy_killed_by_a_bulwark_pays_no_gold_but_nearby_claimants_get_experience()
    {
        Unit bulwark = _world.Units.Spawn(TeamId.Team1, new Vec2(0, 5), 1.5f);
        bulwark.Role = UnitRole.Structure;
        Unit claimant = Claimant(TeamId.Team1, new Vec2(3, 0));
        Unit levy = Levy(TeamId.Team2, Vec2.Zero);

        Kill(levy, bulwark);
        Run(1);

        Assert.That(claimant.Gold, Is.Zero);
        Assert.That(bulwark.Gold, Is.Zero);
        Assert.That(claimant.Experience, Is.EqualTo(60f));
    }

    [Test]
    public void A_kill_with_no_killer_pays_nothing()
    {
        Unit claimant = Claimant(TeamId.Team1, new Vec2(1, 0));
        Unit levy = Levy(TeamId.Team2, Vec2.Zero);
        Kill(levy, null);
        Run(1);
        Assert.That(claimant.Gold, Is.Zero);
        Assert.That(claimant.Experience, Is.Zero);
    }

    [Test]
    public void Rewards_are_paid_exactly_once_even_for_a_ruin_that_stays_dead()
    {
        Unit claimant = Claimant(TeamId.Team1, new Vec2(1, 0));
        Unit bulwark = _world.Units.Spawn(TeamId.Team2, Vec2.Zero, 1.5f);
        bulwark.Role = UnitRole.Structure;
        bulwark.Stats.SetBase(StatId.MaxHealth, 3000);
        bulwark.RestoreFullHealth();
        bulwark.GoldBounty = 250;
        bulwark.ExperienceBounty = 100;

        Kill(bulwark, claimant);
        Run(300);

        Assert.That(claimant.Gold, Is.EqualTo(250));
        Assert.That(claimant.Experience, Is.EqualTo(100f));
    }

    [Test]
    public void Dead_claimants_get_no_share()
    {
        Unit killer = Claimant(TeamId.Team1, Vec2.Zero);
        Unit deadAlly = Claimant(TeamId.Team1, new Vec2(1, 0));
        Kill(deadAlly, null);
        Run(1);
        Unit victim = Levy(TeamId.Team2, new Vec2(2, 0));
        Kill(victim, killer);
        Run(1);
        Assert.That(killer.Experience, Is.EqualTo(60f));
        Assert.That(deadAlly.Experience, Is.Zero);
    }

    // ---------------- Levelling ----------------

    [Test]
    public void Levelling_up_raises_stats_grants_skill_points_and_fills_the_growth()
    {
        Unit hero = Claimant(TeamId.Team1, Vec2.Zero);
        _world.Combat.Deal(null, hero, DamageType.True, 100); // 500 / 600

        EconomySystem.GrantExperience(hero, 660f); // straight to level 3

        Assert.That(hero.Stats.Level, Is.EqualTo(3));
        Assert.That(hero.SkillPoints, Is.EqualTo(2));
        Assert.That(hero.Stats.Get(StatId.MaxHealth), Is.EqualTo(800f));
        Assert.That(hero.Health, Is.EqualTo(700f), "gained the 200 max health as current health too");
        Assert.That(hero.Resource, Is.EqualTo(400f));
    }

    [Test]
    public void Level_stops_at_18_while_experience_keeps_counting()
    {
        Unit hero = Claimant(TeamId.Team1, Vec2.Zero);
        EconomySystem.GrantExperience(hero, 50_000f);
        Assert.That(hero.Stats.Level, Is.EqualTo(18));
        Assert.That(hero.SkillPoints, Is.EqualTo(17));
        Assert.That(hero.Experience, Is.EqualTo(50_000f));
    }

    [Test]
    public void Kill_experience_levels_the_killer_up()
    {
        Unit killer = Claimant(TeamId.Team1, Vec2.Zero);
        Unit victim = Claimant(TeamId.Team2, new Vec2(2, 0));
        Kill(victim, killer);
        Run(1);
        Assert.That(killer.Stats.Level, Is.EqualTo(2));
    }

    // ---------------- LevelUp command ----------------

    private Unit HeroWithKit()
    {
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        AbilityLibrary library = AbilityLibrary.Load("""
            { "schema": 1, "abilities": [
              { "id": "kit.basic", "maxRank": 5, "targeting": { "type": "Self" }, "cooldown": 1, "effects": [ { "type": "Heal", "amount": 1 } ] },
              { "id": "kit.ult", "maxRank": 3, "targeting": { "type": "Self" }, "cooldown": 1, "effects": [ { "type": "Heal", "amount": 1 } ] }
            ] }
            """, registry);
        Unit hero = Claimant(TeamId.Team1, Vec2.Zero);
        hero.Abilities.Assign(0, library.Get("kit.basic"));
        hero.Abilities.Assign(AbilitySlots.Ultimate, library.Get("kit.ult"));
        hero.Abilities.Assign(4, library.Get("kit.basic"));
        return hero;
    }

    private bool LevelUp(Unit hero, int slot)
    {
        long rejected = _world.Commands.Rejected;
        _world.Commands.Enqueue(Command.LevelUp(hero.Id, slot));
        Run(1);
        return _world.Commands.Rejected == rejected;
    }

    [Test]
    public void LevelUp_spends_a_point_within_the_rank_limit()
    {
        Unit hero = HeroWithKit();
        hero.SkillPoints = 3;

        Assert.That(LevelUp(hero, 0), Is.True);
        Assert.That(hero.Abilities[0].Rank, Is.EqualTo(1));
        Assert.That(hero.SkillPoints, Is.EqualTo(2));

        Assert.That(LevelUp(hero, 0), Is.False, "rank 2 needs level 3");
        Assert.That(LevelUp(hero, AbilitySlots.Ultimate), Is.False, "ultimate needs level 6");
        Assert.That(LevelUp(hero, 4), Is.False, "spare slots take no points");
        Assert.That(LevelUp(hero, 1), Is.False, "empty slot");
        Assert.That(hero.SkillPoints, Is.EqualTo(2));

        EconomySystem.GrantExperience(hero, Progression.TotalExperienceFor(6));
        Assert.That(LevelUp(hero, AbilitySlots.Ultimate), Is.True);
        Assert.That(LevelUp(hero, AbilitySlots.Ultimate), Is.False, "second rank needs level 11");
    }

    [Test]
    public void LevelUp_needs_a_skill_point_but_works_while_dead()
    {
        Unit hero = HeroWithKit();
        Assert.That(LevelUp(hero, 0), Is.False);

        hero.SkillPoints = 1;
        Kill(hero, null);
        Run(1);
        Assert.That(LevelUp(hero, 0), Is.True);
    }

    // ---------------- Regeneration ----------------

    [Test]
    public void Health_and_resource_regenerate_per_second_up_to_their_maximum()
    {
        Unit hero = Claimant(TeamId.Team1, Vec2.Zero);
        hero.Stats.SetBase(StatId.HealthRegen, 6);
        hero.Stats.SetBase(StatId.ResourceRegen, 9);
        _world.Combat.Deal(null, hero, DamageType.True, 100);
        hero.AddResource(-100);

        Run(30);
        Assert.That(hero.Health, Is.EqualTo(506f).Within(1e-3f));
        Assert.That(hero.Resource, Is.EqualTo(209f).Within(1e-3f));

        Run(30 * 60);
        Assert.That(hero.Health, Is.EqualTo(600f));
        Assert.That(hero.Resource, Is.EqualTo(300f));
    }

    [Test]
    public void The_dead_do_not_regenerate()
    {
        Unit hero = Claimant(TeamId.Team1, Vec2.Zero);
        hero.Stats.SetBase(StatId.HealthRegen, 50);
        Kill(hero, null);
        Run(60);
        Assert.That(hero.Health, Is.EqualTo(0f));
    }

    // ---------------- Hashing and allocations ----------------

    [Test]
    public void Economy_state_is_part_of_the_state_hash()
    {
        Unit hero = Claimant(TeamId.Team1, Vec2.Zero);
        var hasher = new StateHasher();
        ulong a = hasher.Hash(_world);
        EconomySystem.GrantExperience(hero, 10);
        ulong b = hasher.Hash(_world);
        hero.SkillPoints = 4;
        Assert.That(new[] { a, b, hasher.Hash(_world) }, Is.Unique);
    }

    [Test]
    public void Kills_levelling_and_regen_allocate_nothing()
    {
        Unit hero = Claimant(TeamId.Team1, Vec2.Zero);
        hero.Stats.SetBase(StatId.HealthRegen, 5);
        Claimant(TeamId.Team1, new Vec2(2, 0));
        Kill(Levy(TeamId.Team2, new Vec2(1, 1)), hero);
        Run(5);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 200; i++)
        {
            Kill(Levy(TeamId.Team2, new Vec2(1, 1)), hero);
            Run(3);
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
        Assert.That(hero.Gold, Is.EqualTo(201 * 20));
    }
}
