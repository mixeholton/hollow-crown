using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Structures;

/// <summary>The Empty Harness before each Throne (the owner's note: "Make a knight who protects the crown which shall be killed first").</summary>
public class KnightTests
{
    private const int Second = SimInfo.TicksPerSecond;
    private MatchSession _session = null!;
    private World _world = null!;

    [SetUp]
    public void SetUp()
    {
        _session = MatchFactory.Create(MatchFactoryTests.Content(), MatchConfig.Standard(1, 1));
        _world = _session.World;
    }

    private KnightState State(TeamId team) => _world.Knights.Single(k => k.Team == team);
    private Unit Knight(TeamId team) => _world.Units.TryGet(State(team).Unit, out Unit? u) ? u : throw new AssertionException("it has gone");

    private Unit Throne(TeamId team)
    {
        foreach (Unit u in _world.Units) if (u.Brain.Kind == BrainKind.Throne && u.Team == team) return u;
        throw new AssertionException("no Throne");
    }

    private void Run(double seconds)
    {
        for (int i = 0; i < seconds * Second; i++) _session.Match.Step();
    }

    private void Fell(Unit unit) => _world.Combat.Deal(null, unit, DamageType.True, 1e7f);

    /// <summary>Opens the king's road of <paramref name="team"/>, and strikes the Throne's guards down too if asked.</summary>
    private void Open(TeamId team, bool guards)
    {
        for (int tier = 1; tier <= (guards ? 4 : 3); tier++)
        {
            foreach (Unit u in _world.Units)
                if (u.Brain.Kind == BrainKind.Bulwark && u.Team == team && u.Brain.Tier == tier && (u.Brain.Lane == null || u.Brain.Lane.Id == "kings_road")) Fell(u);
            _session.Match.Step();
        }
    }

    /// <summary>The one Claimant of Team 2, made to last, at <paramref name="at"/>.</summary>
    private Unit Foe(Vec2 at)
    {
        Unit foe = _session.Team2[0];
        foe.Stats.SetBase(StatId.MaxHealth, 100000f);
        foe.RestoreFullHealth();
        foe.Position = at;
        return foe;
    }

    [Test]
    public void Each_stands_in_its_gate_between_the_guards_with_a_wall_on_either_hand()
    {
        Assert.That(_world.Knights.Select(k => k.Team), Is.EqualTo(new[] { TeamId.Team1, TeamId.Team2 }));
        var map = MatchFactoryTests.Content().Map;
        Assert.That(Vec2.Distance(map.Mirror(State(TeamId.Team1).Home), State(TeamId.Team2).Home), Is.LessThan(1e-3f));
        Vec2 home = State(TeamId.Team1).Home, throne = Throne(TeamId.Team1).Position;
        Assert.That((home.Y, home.X > throne.X + 3f), Is.EqualTo((throne.Y, true)), "before the Throne");
        foreach (var guard in map.Structures.Where(s => s.Team == TeamId.Team1 && s.Lane.Length == 0 && s.Kind == global::HollowCrown.Sim.Maps.StructureKind.Bulwark)) Assert.That(home.X, Is.LessThan(guard.Position.X - 1f), "and behind its gateposts");
        foreach (float side in new[] { -6f, 6f })
        {
            Assert.That(map.IsWalkable(new Vec2(throne.X, throne.Y + side)), Is.False, "a wall beside the Throne");
            Assert.That(map.IsWalkable(new Vec2(home.X, home.Y + side / 2f)), Is.True, "the gate is wide enough for a fight");
        }
        Run(2);
        Assert.That(Vec2.Distance(Knight(TeamId.Team1).Position, home), Is.LessThan(KnightSystem.HomeReach));
    }

    [Test]
    public void It_cannot_be_hurt_until_a_road_is_open_and_the_Throne_not_until_it_and_the_guards_have_fallen()
    {
        Run(0.1);
        Unit knight = Knight(TeamId.Team2), throne = Throne(TeamId.Team2);
        Assert.That((knight.IsInvulnerable, throne.IsInvulnerable), Is.EqualTo((true, true)));
        Open(TeamId.Team2, guards: false);
        Assert.That((knight.IsInvulnerable, throne.IsInvulnerable, Knight(TeamId.Team1).IsInvulnerable), Is.EqualTo((false, true, true)), "each side for itself");
        Open(TeamId.Team2, guards: true);
        Assert.That(throne.IsInvulnerable, Is.True, "the knight still stands");
        Fell(knight);
        _session.Match.Step();
        Assert.That(throne.IsInvulnerable, Is.False);
    }

    [Test]
    public void Fallen_it_gets_up_after_five_minutes_grown_and_the_Throne_is_safe_again()
    {
        Run(0.1);
        float young = Knight(TeamId.Team2).Stats.Get(StatId.MaxHealth);
        Open(TeamId.Team2, guards: true);
        Fell(Knight(TeamId.Team2));
        Run(0.1);
        long back = State(TeamId.Team2).NextSpawnTick;
        Assert.That(back - _world.Tick, Is.EqualTo(300 * Second).Within(3));
        var news = new MatchNews();
        news.Update(_world);
        Assert.That((news.KnightStands(TeamId.Team2), news.KnightBackAt(TeamId.Team2), news.ThroneProtected(TeamId.Team2)), Is.EqualTo((false, back, false)));
        Assert.That((news.KnightStands(TeamId.Team1), news.KnightBackAt(TeamId.Team1)), Is.EqualTo((true, 0L)));
        foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
        {
            var told = SnapshotNewsTests.Told(_world, team);
            Assert.That((told.KnightStands(TeamId.Team1), told.KnightStands(TeamId.Team2), told.KnightBackAt(TeamId.Team2)), Is.EqualTo((true, false, back)), "both teams are told");
        }
        while (_world.Tick < back - 1 && !_world.IsOver) _session.Match.Step();
        Assert.That(KnightState.IsUp(_world, State(TeamId.Team2)), Is.False);
        Run(0.1);
        Assert.That(_world.IsOver, Is.False);
        Assert.That((KnightState.IsUp(_world, State(TeamId.Team2)), Throne(TeamId.Team2).IsInvulnerable, State(TeamId.Team2).NextSpawnTick), Is.EqualTo((true, true, 0L)));
        Assert.That(Knight(TeamId.Team2).Stats.Get(StatId.MaxHealth), Is.EqualTo(young + 5 * 90f).Within(1f), "five minutes stronger");
        Assert.That(Knight(TeamId.Team1).Stats.Get(StatId.MaxHealth), Is.EqualTo(young + 5 * 90f).Within(1f), "and so is the one that never fell");
        Assert.That(Knight(TeamId.Team1).Health, Is.EqualTo(young + 5 * 90f).Within(1f));
    }

    [Test]
    public void It_strikes_who_comes_near_lets_go_of_who_leaves_and_walks_back()
    {
        Run(0.1);
        Vec2 home = State(TeamId.Team1).Home;
        Unit foe = Foe(home + new Vec2(KnightSystem.Watch + 1.5f, 0f));
        Run(1);
        Assert.That(Knight(TeamId.Team1).Order.Type, Is.Not.EqualTo(OrderType.Attack), "not yet near enough");
        foe.Position = home + new Vec2(6f, 0f);
        float health = foe.Health;
        Run(3);
        Assert.That(Knight(TeamId.Team1).Order.Target, Is.EqualTo(foe.Id));
        Assert.That(foe.LastAttacker == Knight(TeamId.Team1).Id || foe.Health < health - 200f, Is.True, "it has come and struck");
        Assert.That(Vec2.Distance(Knight(TeamId.Team1).Position, home), Is.GreaterThan(1f));
        foe.Position = home + new Vec2(KnightSystem.Leash + 1f, 0f);
        Run(4);
        Assert.That(Knight(TeamId.Team1).Order.Type, Is.EqualTo(OrderType.None));
        Assert.That(Vec2.Distance(Knight(TeamId.Team1).Position, home), Is.LessThanOrEqualTo(KnightSystem.HomeReach));
    }

    [Test]
    public void It_turns_from_a_Levy_on_the_Claimant_who_strikes_it_and_mends_itself_when_left_alone()
    {
        Run(0.1);
        Open(TeamId.Team1, guards: false);
        Vec2 home = State(TeamId.Team1).Home;
        Unit knight = Knight(TeamId.Team1), foe = Foe(home + new Vec2(5f, 2f));
        Unit levy = _world.Units.Spawn(TeamId.Team2, home + new Vec2(5f, -2f), 0.4f);
        levy.Stats.SetBase(StatId.MaxHealth, 100000f);
        levy.RestoreFullHealth();
        Run(0.5);
        Assert.That(knight.Order.Target, Is.EqualTo(levy.Id), "Levies before Claimants");
        _world.Combat.Deal(foe, knight, DamageType.True, 1000f);
        Run(0.4);
        Assert.That(knight.Order.Target, Is.EqualTo(foe.Id));
        Fell(levy);
        foe.Position = new Vec2(110f, 64f);
        float hurt = knight.Health;
        Run(5);
        Assert.That(knight.Health, Is.EqualTo(hurt), "not at once");
        Run(6);
        Assert.That(knight.Health, Is.EqualTo(knight.Stats.Get(StatId.MaxHealth)));
    }

    [Test]
    public void It_turns_from_a_Levy_on_whoever_hurts_a_Claimant_of_its_own_beside_it()
    {
        Run(0.1);
        Vec2 home = State(TeamId.Team1).Home;
        Unit knight = Knight(TeamId.Team1), foe = Foe(home + new Vec2(5f, 2f)), friend = _session.Team1[0];
        Unit levy = _world.Units.Spawn(TeamId.Team2, home + new Vec2(5f, -2f), 0.4f);
        levy.Stats.SetBase(StatId.MaxHealth, 100000f);
        levy.RestoreFullHealth();
        Run(0.5);
        Assert.That(knight.Order.Target, Is.EqualTo(levy.Id));
        friend.Position = home + new Vec2(1f, 2f);
        _world.Combat.Deal(foe, friend, DamageType.True, 10f);
        Run(0.4);
        Assert.That(knight.Order.Target, Is.EqualTo(foe.Id));
    }

    [Test]
    public void The_hash_knows_when_it_gets_up()
    {
        ulong before = new StateHasher().Hash(_world);
        typeof(KnightState).GetProperty(nameof(KnightState.NextSpawnTick))!.SetValue(State(TeamId.Team1), 5L);
        Assert.That(new StateHasher().Hash(_world), Is.Not.EqualTo(before));
    }

    [TestCase("\"respawn\": 300", "\"respawn\": 0", "the knight needs")]
    [TestCase("\"gold\": 0, \"sight\": 14", "\"gold\": 0, \"sight\": 14, \"moveSpeed\": 3", "only the knight has")]
    public void What_only_the_knight_may_have_and_must(string from, string to, string error)
    {
        string json = MatchFactoryTests.Read("structures/structures.json");
        Assert.That(json, Does.Contain(from));
        Assert.That(Assert.Throws<ContentException>(() => StructureCatalogue.Load(json.Replace(from, to)))!.Message, Does.Contain(error));
    }
}
