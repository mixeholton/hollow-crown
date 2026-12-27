using System;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>Bots go by the pings of the person they play with (docs/BLUEPRINT.md §6.1). A person has the first seat of Team 1; the others are bots, and Team 2 stands still.</summary>
public class HeedPingsTests
{
    private const int Second = 30;
    private static readonly Vec2 Place = new Vec2(70, 64);

    private MatchSession _s = null!;
    private BotDriver _driver = null!;
    private UtilityBot[] _bots = null!;
    private Unit _person = null!;

    private void Begin(GameContent? other = null)
    {
        GameContent content = other ?? MatchFactoryTests.Content();
        MatchConfig config = MatchConfig.Standard(5, 3);
        _s = MatchFactory.Create(content, config);
        _person = _s.Team1[0];
        _bots = BotMatch.Seat(_s, content, config, (u, st, phase) => new UtilityBot(u, st, phase, BotProfile.Hard)).Cast<UtilityBot>()
            .Where(b => _s.Team1.Skip(1).Any(u => u.Id == b.Unit)).ToArray();
        _driver = new BotDriver(_s.World, _bots);
        _driver.SetHeld(_person.Id, true);
        _person.Position = new Vec2(60, 64);
        for (int i = 1; i < 5; i++) _s.Team1[i].Position = new Vec2(20 + 8 * i, 64);
        foreach (Unit u in _s.Team2) u.Position = new Vec2(210, 64);
    }

    private void Step()
    {
        _driver.Think();
        _s.Match.Step();
    }

    private void Play(float seconds)
    {
        for (int i = 0; i < seconds * Second; i++) Step();
    }

    private void Ping(Vec2 at, PingKind kind = PingKind.Here, Unit? by = null) => _s.World.Commands.Enqueue(Command.Ping((by ?? _person).Id, at, kind));

    private TeamBrain Brain => _driver.Brain(TeamId.Team1);
    private Unit[] Called => _s.Team1.Where(u => Brain.DutyOf(u.Id) == Duty.Heed).ToArray();
    private static void Hurt(World w, Unit u, float to) => w.Combat.Deal(null, u, DamageType.True, u.Health - to * u.Stats.Get(StatId.MaxHealth));

    [Test]
    public void Called_the_three_nearest_healthy_ones_come_and_stay_till_it_is_over()
    {
        Begin();
        Play(2);
        Assert.That(Called, Is.Empty);
        Hurt(_s.World, _s.Team1[4], 0.3f); // the nearest, but no use
        Ping(Place);
        Play(1.5f);
        Assert.That(Called, Is.EquivalentTo(new[] { _s.Team1[1], _s.Team1[2], _s.Team1[3] }), "and not the person");
        foreach (UtilityBot b in _bots.Where(b => b.Unit != _s.Team1[4].Id)) Assert.That(b.Reasoner.Current?.Name, Is.EqualTo("come when called"));
        Play(7.5f);
        TestContext.Out.WriteLine(string.Join(" ", Called.Select(u => $"{u.Archetype} {Vec2.Distance(u.Position, Place):F1}")));
        Assert.That(Called.Count(u => Vec2.Distance(u.Position, Place) < 6f), Is.GreaterThanOrEqualTo(2));
        Play(4);
        Assert.That((Called.Length, Brain.IsCalling(_s.World.Tick)), Is.EqualTo((0, false)), "twelve seconds after the ping they go on with their own");
    }

    [Test]
    public void Whoever_is_too_far_away_holds_its_lane()
    {
        Begin();
        Ping(new Vec2(20 + 8 * 2 + TeamBrain.HeedReach + 7, 64)); // the third and fourth are in reach
        Play(1.5f);
        Assert.That(Called, Is.EquivalentTo(new[] { _s.Team1[3], _s.Team1[4] }));
    }

    [Test]
    public void The_other_side_does_not_hear_it()
    {
        Begin();
        Ping(Place, by: _s.Team2[0]);
        Play(1);
        Assert.That((Called.Length, Brain.IsCalling(_s.World.Tick), _driver.Brain(TeamId.Team2).IsCalling(_s.World.Tick)), Is.EqualTo((0, false, true)));
        Ping(Place, PingKind.Danger, by: _s.Team2[0]);
        Play(1);
        Assert.That((Brain.IsDangerous(Place, _s.World.Tick), _driver.Brain(TeamId.Team2).IsDangerous(Place, _s.World.Tick)), Is.EqualTo((false, true)));
    }

    [Test]
    public void The_last_call_is_the_one_that_counts()
    {
        Begin();
        Ping(Place);
        Play(1);
        Ping(new Vec2(40, 64));
        Play(1);
        Assert.That(Brain.CalledTo, Is.EqualTo(new Vec2(40, 64)));
        Play(10.5f);
        Assert.That(Brain.IsCalling(_s.World.Tick), Is.True, "twelve seconds from the last one");
    }

    [Test]
    public void Warned_those_near_the_place_leave_it_and_the_others_go_on()
    {
        Begin();
        Play(1);
        Unit near = _s.Team1[2], far = _s.Team1[4];
        near.Position = new Vec2(100, 64);
        far.Position = new Vec2(100 - TeamBrain.DangerRadius - 15, 64);
        Ping(new Vec2(125, 64)); // both go that way
        Play(0.7f);
        Assert.That(near.Position.X, Is.GreaterThan(100.5f));
        Ping(new Vec2(102, 64), PingKind.Danger);
        Play(0.7f);
        string? Does(Unit u) => _bots.First(b => b.Unit == u.Id).Reasoner.Current?.Name;
        Assert.That((Does(near), Does(far) == "keep away"), Is.EqualTo(("keep away", false)));
        float x = near.Position.X;
        Play(1);
        Assert.That(near.Position.X, Is.LessThan(x - 2f), "towards home");
        Play(4);
        Assert.That(Brain.IsDangerous(new Vec2(102, 64), _s.World.Tick), Is.False);
        Play(0.5f);
        Assert.That(Does(near), Is.Not.EqualTo("keep away"));
    }

    [Test]
    public void A_warning_ends_a_call_to_the_same_place_and_a_new_call_the_warning()
    {
        Begin();
        Ping(Place);
        Play(1);
        Ping(new Vec2(150, 20), PingKind.Danger);
        Play(1);
        Assert.That(Brain.IsCalling(_s.World.Tick), Is.True, "elsewhere");
        Ping(Place + new Vec2(3, 0), PingKind.Danger);
        Play(1);
        Assert.That((Brain.IsCalling(_s.World.Tick), Called.Length), Is.EqualTo((false, 0)));
        Ping(Place);
        Play(1);
        Assert.That((Brain.IsCalling(_s.World.Tick), Called.Length), Is.EqualTo((true, 3)));
    }

    [Test]
    public void Called_to_an_enemy_they_strike_it_from_farther_than_they_would_by_themselves()
    {
        Begin();
        Play(1);
        Unit foe = _s.Team2[0];
        var open = new Vec2(105, 64); // no Bulwark reaches there
        foe.Position = open + new Vec2(9.4f, 0); // they pick a fight within eight metres
        for (int i = 1; i < 5; i++) _s.Team1[i].Position = open - new Vec2(0.1f * i, 0);
        Ping(open);
        float whole = foe.Health;
        Play(5);
        Assert.That(foe.Health, Is.LessThan(whole));
    }

    [Test]
    public void Called_under_an_enemy_Bulwark_they_do_not_run_after_whoever_stands_there()
    {
        Begin();
        Play(1);
        Unit foe = _s.Team2[0], bulwark = System.Linq.Enumerable.First(Units(), u => u.Brain.Kind == BrainKind.Bulwark && u.Team == TeamId.Team2 && Vec2.Distance(u.Position, new Vec2(139, 64)) < 1f);
        foe.Position = bulwark.Position - new Vec2(2, 0);
        foe.RespawnPoint = foe.Position;
        var place = new Vec2(bulwark.Position.X - 11.4f, 64);
        for (int i = 1; i < 5; i++) _s.Team1[i].Position = place - new Vec2(0.1f * i, 0);
        Ping(place);
        float whole = foe.Health;
        Play(4);
        Assert.That(foe.Health, Is.EqualTo(whole));
    }

    private System.Collections.Generic.IEnumerable<Unit> Units()
    {
        foreach (Unit u in _s.World.Units) yield return u;
    }

    /// <summary>The Hound up at 5 s; the levels here are far below what the team would try it at by itself.</summary>
    [Test]
    public void Called_to_a_great_monster_that_is_up_they_strike_it_with_the_person()
    {
        Begin(GameContent.Load(path => MatchFactoryTests.Read(path).Replace("\"hound\": { \"firstSpawn\": 300", "\"hound\": { \"firstSpawn\": 5")));
        Play(8);
        MonsterPit pit = Enumerable.Range(0, _driver.News.PitCount).Select(i => _driver.News.Pit(i)).First(p => p.Up);
        Assert.That(_s.World.Units.TryGet(pit.Monster, out Unit? hound), Is.True);
        for (int i = 0; i < 5; i++) _s.Team1[i].Position = pit.Position + new Vec2(7 + i, 0);
        Play(1);
        Assert.That(hound!.Health, Is.EqualTo(hound.Stats.Get(StatId.MaxHealth)), "not by themselves");
        for (int i = 0; i < 5; i++) _s.Team1[i].Position = pit.Position + new Vec2(7 + i, 0);
        Ping(pit.Position + new Vec2(2, 1));
        float whole = hound.Health;
        Play(4);
        Assert.That(hound.Health, Is.LessThan(whole));
    }

    [Test]
    public void Whoever_takes_the_Crown_is_left_at_it_and_the_others_come()
    {
        Begin(TeamBrainTests.EarlyCrown());
        Vec2 dais = _s.World.Crown!.Dais;
        Play(39);
        _person.Position = dais + new Vec2(-20, 0);
        for (int i = 1; i < 5; i++) _s.Team1[i].Position = dais + new Vec2(-1 - 3 * i, 0);
        for (int i = 0; i < 1.2f * Second && Brain.DutyOf(_s.Team1[1].Id) != Duty.Claim; i++) Step();
        Assert.That(Brain.DutyOf(_s.Team1[1].Id), Is.EqualTo(Duty.Claim));
        Ping(dais);
        Play(0.2f);
        Assert.That(_s.Team1.Select(u => Brain.DutyOf(u.Id)), Is.EqualTo(new[] { Duty.Lane, Duty.Claim, Duty.Heed, Duty.Heed, Duty.Heed }));
    }

    [Test]
    public void Before_the_first_ping_nobody_calls_or_warns()
    {
        var brain = new TeamBrain(TeamId.Team1, 8);
        brain.Hear(new TeamPings());
        Assert.That((brain.IsCalling(0), brain.IsCalling(100), brain.IsDangerous(Vec2.Zero, 0)), Is.EqualTo((false, false, false)));
    }
}
