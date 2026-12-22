using System.IO;
using System.Linq;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Claimants;
using HollowCrown.Sim.Tests.Core;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Economy;

/// <summary>
/// What a Claimant's fall pays (docs/BLUEPRINT.md §2.2). With Claimants as a match spawns them: until M7 the tests of
/// kill gold gave their stand-ins a bounty by hand, and no one saw that in a match a Claimant had none.
/// </summary>
public class KillRewardTests
{
    private static readonly EconomyRules Rules = new EconomyRules { KillGold = 300, AssistGold = 150, KillExperiencePerLevel = 40f };

    private World _world = null!;
    private Match _match = null!;
    private Unit[] _ours = null!;
    private Unit _victim = null!;

    [SetUp]
    public void SetUp() => Build(Rules);

    private void Build(EconomyRules? rules)
    {
        _world = new World(unitCapacity: 32, seed: 1);
        _match = new Match(_world, new ISimSystem[] { new StatusSystem(), new EconomySystem(rules), new DeathSystem() });
        string[] picks = { "claimant.vesper", "claimant.wren", "claimant.brakka", "claimant.kesh" };
        _ours = picks.Select((p, i) => Claimant(p, TeamId.Team1, new Vec2(10, 10 + i))).ToArray();
        _victim = Claimant("claimant.rook", TeamId.Team2, new Vec2(14, 10));
        Step(1);
    }

    private Unit Claimant(string id, TeamId team, Vec2 at) =>
        ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get(id), team, at);

    private Unit Levy(TeamId team)
    {
        Unit u = _world.Units.Spawn(team, new Vec2(12, 12), 0.4f);
        u.Stats.SetBase(Sim.Stats.StatId.MaxHealth, 300);
        u.RestoreFullHealth();
        return u;
    }

    private void Step(long ticks)
    {
        for (long i = 0; i < ticks; i++) _match.Step();
    }

    private void Hit(Unit by, Unit on) => _world.Combat.Deal(by, on, DamageType.True, 1f);

    private void Kill(Unit? by, Unit on)
    {
        Assert.That(_world.Combat.Deal(by, on, DamageType.True, 1e6f).Killed, Is.True);
        Step(1);
    }

    private int[] Gold => _ours.Select(u => u.Gold).ToArray();
    private float[] Experience => _ours.Select(u => u.Experience).ToArray();

    [Test]
    public void The_killer_gets_the_kill_gold_once()
    {
        Kill(_ours[0], _victim);
        Step(100);
        Assert.That(Gold, Is.EqualTo(new[] { 300, 0, 0, 0 }));
        Assert.That(_victim.Gold, Is.Zero);
    }

    [TestCase(1, 150)]
    [TestCase(2, 75)]
    [TestCase(3, 50)]
    public void The_helpers_share_the_assist_gold(int helpers, int each)
    {
        for (int i = 1; i <= helpers; i++) Hit(_ours[i], _victim);
        Kill(_ours[0], _victim);
        Assert.That(Gold, Is.EqualTo(Enumerable.Range(0, 4).Select(i => i == 0 ? 300 : i <= helpers ? each : 0)));
    }

    [Test]
    public void Four_helpers_get_a_share_rounded_down()
    {
        Unit fifth = Claimant("claimant.sorrel", TeamId.Team1, new Vec2(10, 20));
        Hit(fifth, _victim);
        for (int i = 1; i < 4; i++) Hit(_ours[i], _victim);
        Kill(_ours[0], _victim);
        Assert.That(fifth.Gold, Is.EqualTo(37));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void A_Levys_blow_pays_the_Claimant_the_score_names_and_the_dead_too(bool alive)
    {
        Hit(_ours[1], _victim);
        Step(5);
        Hit(_ours[2], _victim);
        if (!alive) Kill(null, _ours[2]);
        Kill(Levy(TeamId.Team1), _victim);
        Assert.That(_world.Score.Kills(_ours[2].Seat), Is.EqualTo(1));
        Assert.That(Gold, Is.EqualTo(new[] { 0, 150, 300, 0 }));
    }

    [Test]
    public void A_fall_no_Claimant_had_a_hand_in_pays_no_gold_but_whoever_was_near_learns_from_it()
    {
        Kill(Levy(TeamId.Team1), _victim);
        Assert.That(Gold, Is.All.Zero);
        Assert.That(Experience, Is.All.EqualTo(10f));
    }

    [Test]
    public void With_no_blow_at_all_and_no_ones_hand_in_it_a_fall_pays_nothing()
    {
        Kill(null, _victim);
        Assert.That(Gold, Is.All.Zero);
        Assert.That(Experience, Is.All.Zero);
    }

    [Test]
    public void A_monsters_blow_after_a_Claimants_pays_the_Claimants_team()
    {
        Hit(_ours[0], _victim);
        Kill(Levy(TeamId.Neutral), _victim);
        Assert.That(Gold[0], Is.EqualTo(300));
        Assert.That(Experience, Is.All.EqualTo(10f));
    }

    [Test]
    public void Experience_grows_with_the_victims_level_and_is_shared_by_those_near_and_the_killer_anywhere()
    {
        EconomySystem.GrantExperience(_victim, Progression.TotalExperienceFor(6));
        _ours[0].Position = new Vec2(90, 90);
        _ours[1].Position = new Vec2(90, 80); // helped, but is not there
        Hit(_ours[1], _victim);
        Kill(_ours[0], _victim);
        Assert.That(Experience, Is.EqualTo(new[] { 80f, 0f, 80f, 80f }));
    }

    [Test]
    public void Two_who_kill_each_other_in_one_tick_are_both_paid()
    {
        _world.Combat.Deal(_ours[0], _victim, DamageType.True, 1e6f);
        Kill(_victim, _ours[0]);
        Assert.That((_ours[0].Gold, _victim.Gold), Is.EqualTo((300, 300)));
    }

    [Test]
    public void Without_rules_a_Claimants_fall_pays_nothing()
    {
        Build(null);
        Kill(_ours[0], _victim);
        Assert.That(Gold, Is.All.Zero);
        Assert.That(Experience, Is.All.Zero);
    }

    [Test]
    public void Paying_allocates_nothing()
    {
        Assert.That(Allocations.Fewest(() =>
        {
            Hit(_ours[1], _victim);
            _world.Combat.Deal(_ours[0], _victim, DamageType.True, 1e6f);
            Step(1500);
        }), Is.Zero);
        Assert.That(_ours[1].Gold, Is.EqualTo(3 * 150));
    }

    [TestCase("killGold")]
    [TestCase("assistGold")]
    [TestCase("killExperiencePerLevel")]
    public void A_negative_reward_is_an_error(string name)
    {
        string json = "{ \"schema\": 1, \"recallSeconds\": 8, \"fountainRestorePerSecond\": 0.2, \"" + name + "\": -1 }";
        Assert.That(Assert.Throws<ContentException>(() => EconomyRules.Load(json))!.Errors, Has.One.Contains("kill rewards"));
    }

    [Test]
    public void In_a_real_match_kills_pay_what_the_content_says()
    {
        var match = new LiveMatch(seed: 6);
        MatchScore score = match.World.Score;
        EconomyRules rules = Setup.MatchFactoryTests.Content().Economy;
        Assert.That(rules.KillGold, Is.Positive);
        Assert.That(rules.AssistGold, Is.Positive);
        Assert.That(rules.KillExperiencePerLevel, Is.Positive);
        int seen = 0;
        for (int i = 0; i < 12 * 60 * 30 && seen == 0; i++)
        {
            var gold = Enumerable.Range(0, 10).Select(s => match.World.Units.TryGet(score.UnitAt(s), out Unit? u) ? u!.Gold : 0).ToArray();
            match.Step(1);
            if (score.FallCount == 0 || score.Recent(0).Killer == MatchScore.NoSeat) continue;
            Fall fall = score.Recent(score.RecentFalls - 1);
            if (fall.Tick != match.World.Tick - 1 && fall.Tick != match.World.Tick) continue;
            int kills = Enumerable.Range(0, score.RecentFalls).Count(f => score.Recent(f).Tick == fall.Tick && score.Recent(f).Killer == fall.Killer);
            Assert.That(match.World.Units.TryGet(score.UnitAt(fall.Killer), out Unit? killer), Is.True);
            Assert.That(killer!.Gold - gold[fall.Killer], Is.InRange(kills * rules.KillGold, kills * rules.KillGold + 50), "and perhaps a second's income or a Levy");
            seen++;
        }
        Assert.That(seen, Is.EqualTo(1));
    }
}
