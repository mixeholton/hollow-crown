using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Jungle;

/// <summary>The great monsters: their kinds, when each comes, and what it gives whoever puts it down (docs/BLUEPRINT.md §13).</summary>
public class BoonsTests
{
    private const TeamId One = TeamId.Team1, Two = TeamId.Team2;
    private const int Ember = 0, Barrow = 1, Thorn = 2, Gale = 3, Moor = 4, Rams = 0, Lashes = 1, Keys = 2;

    private static readonly MapDefinition Map = MapLoader.Load(MatchFactoryTests.Read("maps/hollow_court.json"));
    private static readonly NavGrid Grid = NavGrid.Build(Map);
    private static string Json => MatchFactoryTests.Read("monsters/camps.json");
    private static Vec2 V(float x, float y) => new Vec2(x, y);
    private static long Ticks(float s) => SimInfo.SecondsToTicks(s);

    private World _world = null!;
    private Match _match = null!;

    [SetUp]
    public void SetUp() => Begin(2, Json);

    private void Begin(ulong seed, string json)
    {
        _world = new World(400, seed) { Navigation = Grid };
        CampSystem.Setup(_world, Map, MonsterCatalogue.Load(json));
        _match = new Match(_world, new ISimSystem[] { new EconomySystem(), new DeathSystem(), new CampSystem() });
    }

    private CampState HoundPit => _world.Camps.Single(c => c.Great == GreatMonster.Hound);
    private CampState GaolerPit => _world.Camps.Single(c => c.Great == GreatMonster.Gaoler);

    private void RunTo(long tick)
    {
        while (_world.Tick < tick) _match.Step();
    }

    private Unit Monster(CampState pit)
    {
        while (!CampSystem.AnyAlive(_world, pit)) _match.Step();
        Assert.That(_world.Units.TryGet(pit.Members[0], out Unit? u), Is.True);
        return u!;
    }

    private static void Make(CampState pit, int kind, bool elder)
    {
        typeof(CampState).GetProperty(nameof(CampState.Kind))!.SetValue(pit, kind);
        typeof(CampState).GetProperty(nameof(CampState.IsElder))!.SetValue(pit, elder);
    }

    /// <summary>Waits for the next one, takes it for one of this kind, and has it felled by this hand.</summary>
    private void Fell(CampState pit, Unit? by, int kind, bool elder = false)
    {
        Unit monster = Monster(pit);
        Make(pit, kind, elder);
        _world.Combat.Deal(by, monster, DamageType.True, 1e6f);
        _match.Step();
    }

    private Unit Hero(TeamId team = One)
    {
        Unit u = _world.Units.Spawn(team, V(10, 55), 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 1000f);
        u.Stats.SetBase(StatId.AttackDamage, 100f);
        u.Stats.SetBase(StatId.AbilityPower, 50f);
        u.Stats.SetBase(StatId.MoveSpeed, 6f);
        u.Stats.SetBase(StatId.AttackSpeed, 1f);
        u.RestoreFullHealth();
        return u;
    }

    private static float[] Of(Unit u) => new[]
    {
        StatId.AttackDamage, StatId.AbilityPower, StatId.MaxHealth, StatId.Armor, StatId.Resist, StatId.AttackSpeed, StatId.AbilityHaste, StatId.HealthRegen, StatId.ResourceRegen, StatId.MoveSpeed,
    }.Select(u.Stats.Get).ToArray();

    // ---------------- When they come, and which ----------------

    [TestCase(ObjectiveKind.Hound, GreatMonster.Hound, "hound.0", 300, 150)]
    [TestCase(ObjectiveKind.Gaoler, GreatMonster.Gaoler, "gaoler.0", 600, 210)]
    public void Each_great_monster_has_its_pit_its_time_and_its_return(ObjectiveKind kind, GreatMonster great, string id, int first, int respawn)
    {
        CampState pit = _world.Camps.Find(c => c.Id == id)!;
        Assert.That((pit.Great, _world.Camps.Find(c => c.Id == "west_wolves")!.Great), Is.EqualTo((great, GreatMonster.None)));
        Assert.That(pit.NextSpawnTick, Is.EqualTo(Ticks(first)));
        string announced = pit.Definition.Members[0].Monster.Id;
        RunTo(Ticks(first) - 1);
        Assert.That(CampSystem.AnyAlive(_world, pit), Is.False);
        _match.Step();
        Unit monster = Monster(pit);
        Assert.That((_world.Tick, monster.Archetype, monster.Team), Is.EqualTo((Ticks(first), announced, TeamId.Neutral)), "it is what was called out");
        Assert.That(monster.Position, Is.EqualTo(Map.Objectives.Single(o => o.Kind == kind).Position));
        MonsterDefinition d = pit.Definition.Members[0].Monster;
        Assert.That(monster.Stats.Get(StatId.MaxHealth), Is.EqualTo(d.MaxHealth + d.HealthPerMinute * (first / 60)));
        Assert.That(Grid.IsOpen(monster.Position), Is.True, "the pit is walkable");

        _world.Combat.Deal(null, monster, DamageType.True, 1e6f);
        _match.Step();
        long died = _world.Tick;
        Assert.That(pit.NextSpawnTick, Is.EqualTo(died + Ticks(respawn)));
        RunTo(died + Ticks(respawn) - 1);
        Assert.That(CampSystem.AnyAlive(_world, pit), Is.False);
        _match.Step();
        Assert.That(CampSystem.AnyAlive(_world, pit), Is.True);
    }

    [Test]
    public void Every_kind_comes_before_one_comes_again_and_never_the_same_twice_running()
    {
        var orders = new HashSet<string>();
        for (ulong seed = 1; seed <= 24; seed++)
        {
            Begin(seed, Json);
            foreach (CampState pit in new[] { HoundPit, GaolerPit })
            {
                var came = new List<int>();
                for (int i = 0; i < 3 * pit.Kinds; i++)
                {
                    came.Add(pit.Kind);
                    _world.Combat.Deal(null, Monster(pit), DamageType.True, 1e6f);
                    _match.Step();
                }
                for (int round = 0; round < 3; round++)
                    Assert.That(came.Skip(round * pit.Kinds).Take(pit.Kinds), Is.EquivalentTo(Enumerable.Range(0, pit.Kinds)), $"seed {seed}: {string.Join(" ", came)}");
                Assert.That(came.Zip(came.Skip(1)).Any(p => p.First == p.Second), Is.False, string.Join(" ", came));
                if (pit.Great == GreatMonster.Hound) orders.Add(string.Join(" ", came.Take(5)));
            }
        }
        Assert.That(orders.Count, Is.GreaterThan(6), "another match, another order");
        Assert.That(orders.Select(o => o[0]).Distinct().Count(), Is.GreaterThan(2), "and another first");
        Assert.That(orders.Any(o => o[0] == '0'), Is.True, "whichever");
    }

    [Test]
    public void An_ordinary_camp_draws_nothing()
    {
        CampState wolves = _world.Camps.First(c => c.Great == GreatMonster.None);
        while (!CampSystem.AnyAlive(_world, wolves)) _match.Step();
        ulong was = _world.Rng.State;
        foreach (UnitId id in wolves.Members)
            if (_world.Units.TryGet(id, out Unit? u)) _world.Combat.Deal(null, u!, DamageType.True, 1e6f);
        _match.Step();
        Assert.That((CampSystem.AnyAlive(_world, wolves), wolves.NextSpawnTick > _world.Tick, _world.Rng.State), Is.EqualTo((false, true, was)));
    }

    [Test]
    public void The_same_seed_brings_the_same_kinds()
    {
        int[] Kinds()
        {
            Begin(5, Json);
            return Enumerable.Range(0, 6).Select(_ =>
            {
                int kind = HoundPit.Kind;
                Fell(HoundPit, null, kind);
                return kind;
            }).ToArray();
        }
        int[] first = Kinds();
        Assert.That(Kinds(), Is.EqualTo(first));
    }

    [TestCase(GreatMonster.Hound, 1500, 1.6f, 1.3f)]
    [TestCase(GreatMonster.Gaoler, 1800, 1.4f, 1.25f)]
    public void From_a_certain_time_on_an_elder_comes_harder_to_kill(GreatMonster great, int from, float health, float damage)
    {
        CampState pit = great == GreatMonster.Hound ? HoundPit : GaolerPit;
        bool any = false;
        while (_world.Tick < Ticks(from + 600))
        {
            Unit monster = Monster(pit);
            MonsterDefinition d = pit.Definition.Members[0].Monster;
            int minutes = (int)(_world.Tick / Ticks(60));
            bool elder = _world.Tick >= Ticks(from);
            any |= elder;
            Assert.That(pit.IsElder, Is.EqualTo(elder), $"at {_world.Tick / Ticks(1)} s");
            Assert.That(monster.Stats.Get(StatId.MaxHealth), Is.EqualTo((d.MaxHealth + d.HealthPerMinute * minutes) * (elder ? health : 1f)).Within(0.1f));
            Assert.That(monster.Health, Is.EqualTo(monster.Stats.Get(StatId.MaxHealth)));
            Assert.That(monster.Stats.Get(StatId.AttackDamage), Is.EqualTo((d.AttackDamage + d.DamagePerMinute * minutes) * (elder ? damage : 1f)).Within(0.01f));
            _world.Combat.Deal(null, monster, DamageType.True, 1e6f);
            _match.Step();
        }
        Assert.That(any, Is.True);
        Assert.That(_world.Camps.Where(c => c.Great == GreatMonster.None).Any(c => c.IsElder), Is.False);

        Begin(2, Json.Replace($"\"elder\": {{ \"from\": {from}", $"\"elder\": {{ \"from\": {(great == GreatMonster.Hound ? 300 : 600)}"));
        Assert.That((great == GreatMonster.Hound ? HoundPit : GaolerPit).IsElder, Is.True, "from that very second");
    }

    // ---------------- What the Hounds give ----------------

    [Test]
    public void Each_kind_of_Hound_gives_its_killers_team_something_else_for_the_rest_of_the_match()
    {
        Unit killer = Hero(), friend = Hero(), dead = Hero(), foe = Hero(Two), levy = Hero();
        levy.Role = UnitRole.Expendable;
        float[] none = Of(killer);
        _world.Combat.Deal(null, friend, DamageType.True, 600f);
        RunTo(Ticks(300));
        _world.Combat.Deal(null, dead, DamageType.True, 1e6f);
        Fell(HoundPit, killer, Ember);
        float[] all = { 105f, 52.5f, 1000f, 0f, 0f, 1f, 0f, 0f, 0f, 6f };
        foreach (Unit u in new[] { killer, friend, dead }) Assert.That(Of(u), Is.EqualTo(all).Within(0.01f), "living or dead");
        Assert.That((Of(foe), Of(levy)), Is.EqualTo((none, none)), "nor is it for the Levies");

        Monster(HoundPit);
        _world.Combat.Deal(null, dead, DamageType.True, 1e6f); // again: it was up meanwhile
        Fell(HoundPit, killer, Barrow);
        all[2] = 1050f;
        Assert.That(Of(friend), Is.EqualTo(all).Within(0.01f));
        Assert.That((friend.Health, killer.Health), Is.EqualTo((450f, 1050f)), "what it gains is full");
        Assert.That((dead.IsDead, dead.Health), Is.EqualTo((true, 0f)), "and wakes nobody");

        Fell(HoundPit, killer, Thorn);
        all[3] = all[4] = 6f;
        Assert.That(Of(killer), Is.EqualTo(all).Within(0.01f));
        Fell(HoundPit, killer, Ember);
        (all[0], all[1]) = (110f, 55f);
        Assert.That(Of(killer), Is.EqualTo(all).Within(0.01f), "a second of a kind adds to the first and does not multiply it");
        Assert.That((_world.Boons!.Hounds(One), _world.Boons.Hounds(One, Ember), _world.Boons.Hounds(One, Thorn), _world.Boons.Hounds(One, Gale), _world.Boons.Hounds(Two)), Is.EqualTo((4, 2, 1, 0, 0)));

        Fell(HoundPit, killer, Gale);
        (all[5], all[6]) = (1.06f, 5f);
        (all[0], all[1], all[2], all[9]) = (118f, 59f, 1130f, 6.2f);
        Assert.That(Of(killer), Is.EqualTo(all).Within(0.01f), "five are a pack, and that gives more on top");
        Fell(HoundPit, killer, Moor);
        (all[7], all[8]) = (1.8f, 1.4f);
        Assert.That(Of(killer), Is.EqualTo(all).Within(0.01f), "once");
        Assert.That(Of(foe), Is.EqualTo(none));
        RunTo(_world.Tick + Ticks(200));
        Assert.That(Of(killer), Is.EqualTo(all).Within(0.01f), "for good");
        Assert.That(_world.IsSieging(One), Is.False, "that is the Gaoler's");
    }

    [Test]
    public void An_old_Hound_counts_for_two_and_seven_of_a_kind_are_the_most()
    {
        Unit killer = Hero(Two);
        Fell(HoundPit, killer, Barrow, elder: true);
        Assert.That((_world.Boons!.Hounds(Two, Barrow), killer.Stats.Get(StatId.MaxHealth)), Is.EqualTo((2, 1100f)));
        Fell(HoundPit, killer, Moor);
        Fell(HoundPit, killer, Moor);
        Assert.That(killer.Stats.Get(StatId.AttackDamage), Is.EqualTo(100f), "four are no pack");
        Fell(HoundPit, killer, Barrow, elder: true);
        Assert.That(killer.Stats.Get(StatId.AttackDamage), Is.EqualTo(108f).Within(0.01f));
        for (int i = 0; i < 3; i++) Fell(HoundPit, killer, Barrow, elder: true);
        Assert.That(_world.Boons.Hounds(Two, Barrow), Is.EqualTo(Boons.MostCounted));
        Assert.That(killer.Stats.Get(StatId.MaxHealth), Is.EqualTo(1000f * (1f + 7 * 0.05f + 0.08f)).Within(0.1f));
    }

    // ---------------- What the Gaolers give ----------------

    [Test]
    public void Each_kind_of_Gaoler_gives_its_killers_team_something_else_for_three_minutes()
    {
        Unit killer = Hero(), friend = Hero(), foe = Hero(Two);
        float[] none = Of(killer);
        Fell(GaolerPit, killer, Rams);
        long felled = _world.Tick;
        Assert.That((_world.SiegeUntilTick(One), _world.IsSieging(One), _world.IsSieging(Two)), Is.EqualTo((felled + Ticks(180), true, false)));
        Assert.That((_world.Boons!.Until(One, Rams), _world.Boons.Until(One, Lashes), _world.Boons.Gaolers(One), _world.Boons.Gaolers(Two)), Is.EqualTo((felled + Ticks(180), 0L, 1, 0)));
        Assert.That(Of(killer), Is.EqualTo(none));
        Assert.That(killer.Gold, Is.EqualTo(300));
        RunTo(felled + Ticks(180));
        Assert.That(_world.IsSieging(One), Is.True, "lasts through its last tick");
        _match.Step();
        Assert.That((_world.IsSieging(One), _world.Boons.Until(One, Rams)), Is.EqualTo((false, 0L)));

        Fell(GaolerPit, killer, Lashes);
        felled = _world.Tick;
        Assert.That((friend.Stats.Get(StatId.AttackDamage), friend.Stats.Get(StatId.AbilityPower)), Is.EqualTo((112f, 56f)));
        Assert.That((_world.IsSieging(One), Of(foe)), Is.EqualTo((false, none)));
        RunTo(felled + Ticks(180) - 1);
        Assert.That(friend.Stats.Get(StatId.AttackDamage), Is.EqualTo(112f).Within(0.01f));
        RunTo(felled + Ticks(180));
        Assert.That(Of(friend), Is.EqualTo(none), "and then it is over");
    }

    [Test]
    public void From_the_third_Gaoler_on_all_of_it_comes_at_once_and_an_old_one_lasts_longer()
    {
        Unit killer = Hero();
        Fell(GaolerPit, killer, Keys);
        Assert.That((killer.Stats.Get(StatId.MoveSpeed), killer.Stats.Get(StatId.AbilityHaste)), Is.EqualTo((6.4f, 15f)));
        Fell(GaolerPit, killer, Keys, elder: true);
        long felled = _world.Tick;
        Assert.That((_world.Boons!.Until(One, Keys), _world.Boons.Until(One, Lashes)), Is.EqualTo((felled + Ticks(270), 0L)));
        Fell(GaolerPit, killer, Keys);
        felled = _world.Tick;
        for (int kind = 0; kind < 3; kind++) Assert.That(_world.Boons.Until(One, kind), Is.EqualTo(felled + Ticks(180)));
        Assert.That((_world.IsSieging(One), killer.Stats.Get(StatId.AttackDamage), killer.Stats.Get(StatId.MoveSpeed)), Is.EqualTo((true, 112f, 6.4f)));
        Fell(GaolerPit, killer, Rams);
        Assert.That((_world.Boons.Gaolers(One), _world.Boons.Until(One, Lashes)), Is.EqualTo((4, _world.Tick + Ticks(180))), "and every one after it");
        for (int i = 0; i < 5; i++) Fell(GaolerPit, killer, Rams);
        Assert.That(_world.Boons.Gaolers(One), Is.EqualTo(Boons.MostCounted));
    }

    /// <summary>As the game's, but one that lasts gives health, and no number of Gaolers gives more.</summary>
    [Test]
    public void Health_that_runs_out_is_cut_off_and_without_a_many_every_Gaoler_gives_his_own()
    {
        Begin(2, Json.Replace("\"percentStats\": { \"attackDamage\": 0.12, \"abilityPower\": 0.12 }", "\"percentStats\": { \"maxHealth\": 0.12 }")
            .Replace("\"lasts\": 270 },\n    \"many\": { \"from\": 3 } }", "\"lasts\": 270 } }"));
        Assert.That(_world.Boons!.Gaoler.ManyFrom, Is.Zero);
        Unit whole = Hero(), hurt = Hero();
        Fell(GaolerPit, whole, Lashes);
        _world.Combat.Deal(null, hurt, DamageType.True, 620f);
        Assert.That((whole.Health, hurt.Health, _world.IsSieging(One)), Is.EqualTo((1120f, 500f, false)));
        RunTo(_world.Boons.Until(One, Lashes));
        Assert.That((whole.Health, hurt.Health, hurt.Stats.Get(StatId.MaxHealth)), Is.EqualTo((1000f, 500f, 1000f)));
    }

    [Test]
    public void One_felled_while_the_last_ones_gift_still_works_never_shortens_it()
    {
        Begin(2, Json.Replace("\"firstSpawn\": 600, \"respawn\": 210", "\"firstSpawn\": 600, \"respawn\": 20"));
        Unit killer = Hero();
        Fell(GaolerPit, killer, Lashes, elder: true);
        long until = _world.Tick + Ticks(270);
        Fell(GaolerPit, killer, Lashes);
        Assert.That(_world.Boons!.Until(One, Lashes), Is.EqualTo(until));
        Assert.That(killer.Stats.Get(StatId.AttackDamage), Is.EqualTo(112f).Within(0.01f), "nor adds to it");

        Begin(2, Json.Replace("\"firstSpawn\": 600, \"respawn\": 210", "\"firstSpawn\": 600, \"respawn\": 20"));
        killer = Hero();
        Fell(GaolerPit, killer, Rams, elder: true);
        Fell(GaolerPit, killer, Keys);
        var news = new BoonNews();
        news.Read(_world.Boons, One);
        Assert.That((news.UntilLast, news.Until(Keys) < news.UntilLast), Is.EqualTo((news.Until(Rams), true)), "the longest of them");
    }

    [Test]
    public void One_that_nobody_killed_gives_nobody_anything()
    {
        Unit one = Hero(), two = Hero(Two);
        float[] none = Of(one);
        Fell(HoundPit, null, Ember);
        Fell(GaolerPit, null, Rams);
        foreach (TeamId team in new[] { One, Two })
            Assert.That((_world.SiegeUntilTick(team), _world.Boons!.Hounds(team), _world.Boons.Gaolers(team)), Is.EqualTo((0L, 0, 0)));
        Assert.That((Of(one), Of(two)), Is.EqualTo((none, none)));
    }

    [Test]
    public void A_besieging_teams_Levies_deal_double_damage_to_structures_and_nothing_else_changes()
    {
        Unit Plain(TeamId team, UnitRole role)
        {
            Unit u = _world.Units.Spawn(team, V(20, 20), 0.4f);
            u.Role = role;
            u.Stats.SetBase(StatId.MaxHealth, 100_000);
            u.RestoreFullHealth();
            if (role == UnitRole.Expendable) u.Brain.AssignLevy(new Lane("l", new[] { V(20, 20), V(21, 20) }), team);
            return u;
        }
        Unit ownLevy = Plain(One, UnitRole.Expendable), enemyLevy = Plain(Two, UnitRole.Expendable), hero = Hero();
        Unit enemyTower = Plain(Two, UnitRole.Structure), ownTower = Plain(One, UnitRole.Structure);
        float Hit(Unit source, Unit target) => _world.Combat.Deal(source, target, DamageType.True, 100f).HealthLost;

        Assert.That(Hit(ownLevy, enemyTower), Is.EqualTo(100f).Within(1e-3f), "before the Gaoler falls");
        Fell(GaolerPit, hero, Rams);
        Assert.That(Hit(ownLevy, enemyTower), Is.EqualTo(100f * CombatService.SiegeStructureMultiplier).Within(1e-3f));
        Assert.That(Hit(hero, enemyTower), Is.EqualTo(100f).Within(1e-3f), "Claimants get no battering ram");
        Assert.That(Hit(ownLevy, enemyLevy), Is.EqualTo(100f).Within(1e-3f), "only structures");
        Assert.That(Hit(enemyLevy, ownTower), Is.EqualTo(100f).Within(1e-3f), "the other team is not besieging");
        RunTo(_world.SiegeUntilTick(One) + 1);
        Assert.That(Hit(ownLevy, enemyTower), Is.EqualTo(100f).Within(1e-3f), "over after three minutes");
    }

    // ---------------- Who knows of it ----------------

    [Test]
    public void Both_teams_are_told_which_comes_next_and_what_either_has()
    {
        PublicNews told = Net.SnapshotNewsTests.Told(_world, Two);
        Assert.That((told.Pit(0).Which, told.Pit(1).Which, told.Pit(0).IsElder), Is.EqualTo((GaolerPit.Kind, HoundPit.Kind, false)), "from the first minute");
        Unit killer = Hero();
        Fell(HoundPit, killer, Moor, elder: true);
        Fell(GaolerPit, killer, Lashes);
        Make(GaolerPit, Keys, elder: true);
        Unit hound = Monster(HoundPit);
        foreach (TeamId team in new[] { One, Two })
        {
            told = Net.SnapshotNewsTests.Told(_world, team);
            BoonNews has = told.Boons(One), not = told.Boons(Two);
            Assert.That((has.Hounds(Moor), has.Hounds(Ember), has.AllHounds, has.Gaolers, has.Until(Lashes), has.Until(Rams), has.UntilLast),
                Is.EqualTo((2, 0, 2, 1, _world.Boons!.Until(One, Lashes), 0L, _world.Boons.Until(One, Lashes))));
            Assert.That((not.AllHounds, not.Gaolers, not.UntilLast), Is.EqualTo((0, 0, 0L)));
            Assert.That((told.Pit(0).Up, told.Pit(0).Monster, told.Pit(0).Which, told.Pit(0).IsElder), Is.EqualTo((false, UnitId.None, Keys, true)));
            Assert.That((told.Pit(1).Up, told.Pit(1).Monster, told.Pit(1).Which), Is.EqualTo((true, hound.Id, HoundPit.Kind)));
        }
    }

    [TestCase("a Hound")]
    [TestCase("another kind of Hound")]
    [TestCase("a Gaoler")]
    [TestCase("another kind of Gaoler")]
    [TestCase("which comes next")]
    [TestCase("an elder next")]
    public void The_state_hash_knows(string what)
    {
        ulong Hash(bool changed)
        {
            Begin(3, Json);
            Unit killer = Hero(Two);
            if (what == "which comes next" || what == "an elder next")
            {
                Make(HoundPit, what == "which comes next" && changed ? 1 : 0, what == "an elder next" && changed);
                return new StateHasher().Hash(_world);
            }
            CampState pit = what.EndsWith("Gaoler") ? GaolerPit : HoundPit;
            bool any = what.StartsWith("a ");
            Fell(pit, any && !changed ? null : killer, any || !changed ? 1 : 2); // no siege, which has a mark of its own
            killer.Stats.RemoveSource(_world.Boons!.Source); // told apart by what is remembered alone
            typeof(Unit).GetProperty(nameof(Unit.Gold))!.SetValue(killer, 0);
            typeof(Unit).GetProperty(nameof(Unit.Experience))!.SetValue(killer, 0f);
            return new StateHasher().Hash(_world);
        }
        ulong was = Hash(false);
        Assert.That(Hash(false), Is.EqualTo(was));
        Assert.That(Hash(true), Is.Not.EqualTo(was));
    }

    // ---------------- Content ----------------

    [TestCase("\"respawn\": 0, \"kinds\": [ { \"camp\": \"c\", \"stats\": { \"armor\": 1 } } ]", "respawn must be positive")]
    [TestCase("\"respawn\": 9, \"lasts\": -1, \"kinds\": [ { \"camp\": \"c\", \"stats\": { \"armor\": 1 } } ]", "lasts must not be negative")]
    [TestCase("\"respawn\": 9, \"kinds\": []", "kinds must be 1 to 5")]
    [TestCase("\"respawn\": 9, \"kinds\": [ { \"camp\": \"nowhere\", \"stats\": { \"armor\": 1 } } ]", "unknown camp 'nowhere'")]
    [TestCase("\"respawn\": 9, \"kinds\": [ { \"camp\": \"two\", \"stats\": { \"armor\": 1 } } ]", "'two' must be one monster alone")]
    [TestCase("\"respawn\": 9, \"kinds\": [ { \"camp\": \"c\" } ]", "a kind must give something")]
    [TestCase("\"respawn\": 9, \"kinds\": [ { \"camp\": \"c\", \"siege\": true } ]", "a siege must end")]
    [TestCase("\"respawn\": 9, \"kinds\": [ { \"camp\": \"c\", \"stats\": { \"luck\": 1, \"armor\": 1 } } ]", "unknown stat \"luck\"")]
    [TestCase("\"respawn\": 9, KINDS, \"elder\": { \"from\": 0 }", "from must be positive")]
    [TestCase("\"respawn\": 9, KINDS, \"elder\": { \"from\": 5, \"health\": 0.5 }", "no weaker")]
    [TestCase("\"respawn\": 9, KINDS, \"elder\": { \"from\": 5, \"damage\": 0.5 }", "no weaker")]
    [TestCase("\"respawn\": 9, KINDS, \"elder\": { \"from\": 5, \"gifts\": 0 }", "worth no less")]
    [TestCase("\"respawn\": 9, \"lasts\": 7, KINDS, \"elder\": { \"from\": 5, \"lasts\": 6 }", "worth no less")]
    [TestCase("\"respawn\": 9, KINDS, \"elder\": { \"from\": 5, \"lasts\": 6 }", "lasts is for a pit whose boons end")]
    [TestCase("\"respawn\": 9, KINDS, \"many\": { \"from\": 1, \"stats\": { \"armor\": 1 } }", "from must be 2 to 7")]
    [TestCase("\"respawn\": 9, KINDS, \"many\": { \"from\": 3 }", "says what many give for good")]
    [TestCase("\"respawn\": 9, \"lasts\": 7, KINDS, \"many\": { \"from\": 3, \"stats\": { \"armor\": 1 } }", "every kind's boon at once, and no other")]
    public void Errors_in_a_pit_are_reported(string pit, string error)
    {
        string Text(string rules) => """
            { "schema": 1,
              "monsters": [ { "id": "m", "radius": 1, "health": 5, "damage": 1, "attackSpeed": 1, "attackRange": 1, "moveSpeed": 1 } ],
              "camps": [ { "id": "c", "members": [ { "monster": "m", "offset": [0, 0] } ] },
                         { "id": "two", "members": [ { "monster": "m", "offset": [0, 0] }, { "monster": "m", "offset": [1, 0] } ] } ],
              "hound": { "firstSpawn": 600, 
            """ + rules.Replace("KINDS", "\"kinds\": [ { \"camp\": \"c\", \"stats\": { \"armor\": 1 } } ]") + " } }";
        Assert.DoesNotThrow(() => MonsterCatalogue.Load(Text("\"respawn\": 9, KINDS")));
        string[] all = Assert.Throws<ContentException>(() => MonsterCatalogue.Load(Text(pit)))!.Errors.ToArray();
        Assert.That(all, Has.Length.EqualTo(1).And.Some.Contain(error), string.Join("\n", all));
    }

    [Test]
    public void A_map_with_a_pit_and_no_kind_for_it_is_an_error()
    {
        string json = Json.Substring(0, Json.IndexOf("\"gaoler\":", StringComparison.Ordinal)).TrimEnd().TrimEnd(',') + " }";
        string[] all = Assert.Throws<ContentException>(() => CampSystem.Setup(new World(16, 1), Map, MonsterCatalogue.Load(json)))!.Errors.ToArray();
        Assert.That(all, Is.EquivalentTo(new[] { "map has a Gaoler pit but the monster catalogue names no kind of Gaoler", "map has a Hound pit but the monster catalogue names no kind of Hound" }));
    }

    [Test]
    public void What_has_run_out_costs_no_memory()
    {
        Unit killer = Hero();
        Fell(HoundPit, killer, Ember);
        Fell(GaolerPit, killer, Lashes);
        long least = long.MaxValue;
        for (int run = 0; run < 5; run++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1_000; i++) _match.Step();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.That(least, Is.Zero);
    }
}
