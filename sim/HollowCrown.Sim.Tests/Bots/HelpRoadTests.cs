using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// The hunter comes out of the camps to help a road (docs/BLUEPRINT.md §6.1). Real content and map; only the hunter's bot
/// plays. An ally and an enemy stand on the Orchard road, out of every Bulwark's reach, and the hunter in the Hollows.
/// </summary>
public class HelpRoadTests
{
    private const int Second = 30;
    private static readonly Vec2 Road = new Vec2(104, 9), Hollows = new Vec2(81.5f, 41);

    private MatchSession _s = null!;
    private BotDriver _driver = null!;
    private UtilityBot _bot = null!;
    private Unit _me = null!, _ally = null!, _enemy = null!;

    private void Begin(BotProfile? profile = null, ClaimantRole role = ClaimantRole.Jungle, GameContent? other = null)
    {
        GameContent content = other ?? MatchFactoryTests.Content();
        MatchConfig config = MatchConfig.Standard(5, 3);
        _s = MatchFactory.Create(content, config);
        ClaimantRole Of(int i) => content.Claimants.Get(config.Team1[i]).Role;
        int seat = Enumerable.Range(0, 5).First(i => Of(i) == role);
        _me = _s.Team1[seat];
        _ally = _s.Team1[Enumerable.Range(0, 5).First(i => i != seat && Of(i) != ClaimantRole.Jungle)];
        _enemy = _s.Team2[0];
        _bot = (UtilityBot)BotMatch.Seat(_s, content, config, (u, st, phase) => new UtilityBot(u, st, phase, profile ?? BotProfile.Hard)).First(b => b.Unit == _me.Id);
        _driver = new BotDriver(_s.World, new IBot[] { _bot });
        _me.Position = Hollows;
        Meet(Road);
    }

    private void Meet(Vec2 at)
    {
        _enemy.Position = at;
        _ally.Position = at - new Vec2(6, 0);
    }

    private static void Hurt(World w, Unit u, float to) => w.Combat.Deal(null, u, DamageType.True, u.Health - to * u.Stats.Get(StatId.MaxHealth));

    private void Play(float seconds)
    {
        for (int i = 0; i < seconds * Second; i++) Step();
    }

    private void Step()
    {
        _driver.Think();
        _s.Match.Step();
    }

    private string? Does => _bot.Reasoner.Current?.Name;

    [Test]
    public void It_comes_out_and_stands_in_the_enemys_way_home_before_it_strikes()
    {
        Begin();
        Play(1.5f);
        Assert.That((Does, _bot.Reasoner.CurrentTarget), Is.EqualTo(("help a road", _enemy.Id)));
        float whole = _enemy.Health;
        for (int i = 0; i < 20 * Second && _enemy.Health >= whole; i++) Step();
        TestContext.Out.WriteLine($"{_s.World.Tick / 30f:F1} s: at {_me.Position} against {_enemy.Position}");
        Assert.That(_enemy.Health, Is.LessThan(whole), "and strikes it");
        Assert.That(_me.Position.X, Is.GreaterThan(_enemy.Position.X + 1f), "from the side its Throne is on");
    }

    [TestCase("nobody beside the enemy")]
    [TestCase("nobody but itself beside the enemy")]
    [TestCase("only the dead beside the enemy")]
    [TestCase("nobody sees the enemy")]
    [TestCase("under the enemy's Bulwark")]
    [TestCase("out of its Bulwark's reach, but only just")]
    [TestCase("too far away")]
    [TestCase("wounded itself")]
    [TestCase("three healthy ones against two")]
    [TestCase("it is told to keep to the camps")]
    [TestCase("it is not the hunter")]
    [TestCase("a Levy, not a Claimant")]
    public void It_does_not_come_when(string what)
    {
        Begin(what == "it is told to keep to the camps" ? BotProfile.Hard.KeepingToCamps() : null, what == "it is not the hunter" ? ClaimantRole.Mid : ClaimantRole.Jungle);
        World w = _s.World;
        switch (what)
        {
            case "nobody beside the enemy": _ally.Position = Road - new Vec2(10.5f, 0); break; // still in sight of it
            case "nobody but itself beside the enemy": _ally.Position = Road - new Vec2(10.5f, 0); _me.Position = Road + new Vec2(8.7f, 0); Hurt(w, _enemy, 0.5f); break;
            case "only the dead beside the enemy": w.Combat.Deal(null, _ally, DamageType.True, 1e6f); Watch(Road - new Vec2(10.5f, 0)); break;
            case "nobody sees the enemy": _ally.Position = _ally.RespawnPoint; break;
            case "under the enemy's Bulwark": Meet(new Vec2(137, 10)); _me.Position = new Vec2(110, 35); break;
            case "out of its Bulwark's reach, but only just": Meet(new Vec2(126, 9)); _me.Position = new Vec2(110, 35); break;
            case "too far away": _me.Position = new Vec2(80.5f, 87); break;
            case "wounded itself": Hurt(w, _me, 0.48f); _me.Stats.SetBase(StatId.HealthRegen, 0f); break;
            case "three healthy ones against two":
                Hurt(w, _ally, 0.3f);
                _s.Team2[1].Position = Road + new Vec2(2, 1);
                _s.Team2[2].Position = Road + new Vec2(3, -1);
                break;
            case "a Levy, not a Claimant": _enemy.Role = UnitRole.Expendable; break;
        }
        for (int i = 0; i < 3 * Second; i++)
        {
            Step();
            Assert.That(Does, Is.Not.EqualTo("help a road"), $"tick {w.Tick}");
        }
        if (what != "nobody sees the enemy") Assert.That(Sees(_enemy), Is.True, "for no want of seeing it");
    }

    /// <summary>Another ally, too far off to be helped, but near enough to see.</summary>
    private void Watch(Vec2 at) => _s.Team1.First(u => u != _me && u != _ally).Position = at;

    private bool Sees(Unit u) => _s.World.Vision!.Sees(TeamId.Team1, u.Position);

    [Test]
    public void For_a_road_near_by_it_goes_even_from_a_camp()
    {
        Begin();
        Meet(new Vec2(110, 156)); // the other road, out of its reach, while it waits for its camps
        while (_s.World.Tick < 91 * Second) Step();
        _me.Position = _s.World.Camps.First(c => c.Id == "west_ravens").Position - new Vec2(3, 0);
        _me.RestoreFullHealth();
        Play(1.5f);
        Assert.That(Does, Is.EqualTo("clear a camp"));
        foreach (Unit u in new[] { _ally, _enemy }) u.RestoreFullHealth();
        Meet(Road);
        Play(1);
        Assert.That(Does, Is.EqualTo("help a road"));
    }

    [Test]
    public void After_a_visit_it_keeps_to_its_camps_for_a_while()
    {
        Begin();
        Play(1.5f);
        Assert.That(Does, Is.EqualTo("help a road"));
        void Again()
        {
            _me.Position = Hollows;
            Meet(Road);
            foreach (Unit u in new[] { _me, _ally, _enemy }) u.RestoreFullHealth();
        }
        _ally.Position = _ally.RespawnPoint;
        Play(5);
        Assert.That(Does, Is.Not.EqualTo("help a road"));
        Again();
        for (int i = 0; i < 5 * Second; i++)
        {
            Step();
            Assert.That(Does, Is.Not.EqualTo("help a road"));
        }
        _ally.Position = _ally.RespawnPoint;
        Play(31);
        Again();
        Play(1.5f);
        Assert.That(Does, Is.EqualTo("help a road"), "and then it comes again");
    }

    [Test]
    public void While_its_team_wants_it_at_a_pit_it_goes_there_and_nowhere_else()
    {
        Begin();
        Meet(new Vec2(110, 156)); // out of its reach
        foreach (Unit u in _s.Team1) global::HollowCrown.Sim.Economy.EconomySystem.GrantExperience(u, global::HollowCrown.Sim.Economy.Progression.TotalExperienceFor(6));
        while (_s.World.Tick < 287 * Second) Step(); // the Hound comes at 300 s, and a party is sent a quarter of a minute before
        foreach (Unit u in _s.Team1.Concat(_s.Team2)) u.RestoreFullHealth();
        _me.Position = new Vec2(103, 36);
        Meet(Road);
        for (int i = 0; i < 3 * Second; i++)
        {
            Step();
            if (i < Second) continue;
            Assert.That(_driver.Brain(TeamId.Team1).DutyOf(_me.Id), Is.EqualTo(Duty.Monster));
            Assert.That(Does, Is.EqualTo("take the monster"));
        }
        Assert.That(Sees(_enemy), Is.True);
    }

    [Test]
    public void It_breaks_off_a_visit_when_its_team_gathers_for_the_crown()
    {
        Begin(other: TeamBrainTests.EarlyCrown()); // at 40 s, and they gather from 10 s on
        Meet(new Vec2(110, 156));
        while (_s.World.Tick < 8 * Second) Step();
        _me.Position = new Vec2(103, 34);
        Meet(Road);
        Hurt(_s.World, _enemy, 0.35f);
        Play(1.5f);
        Assert.That(Does, Is.EqualTo("help a road"));
        while (_s.World.Tick < 11 * Second) Step();
        Assert.That(_driver.Brain(TeamId.Team1).DutyOf(_me.Id), Is.EqualTo(Duty.Contest));
        Assert.That(Does, Is.EqualTo("contest the crown"));
    }

    [Test]
    public void The_nearer_and_the_more_wounded_comes_first()
    {
        foreach (bool wounded in new[] { false, true })
        {
            Begin();
            Unit other = _s.Team2[1], friend = _s.Team1.First(u => u != _me && u != _ally);
            _me.Position = new Vec2(103, 40);
            Vec2 middle = new Vec2(102, 64); // as far from its Bulwark
            (other.Position, friend.Position) = (middle, middle - new Vec2(6, 0));
            if (wounded) Hurt(_s.World, _enemy, 0.35f);
            Play(1);
            Assert.That((Does, _bot.Reasoner.CurrentTarget), Is.EqualTo(("help a road", wounded ? _enemy.Id : other.Id)));
        }
    }
}
