using System;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// The team brain and the great monsters (docs/BLUEPRINT.md §6.1, §13): the news lists the pits, their timers and who
/// is sieging; the brain sends a party to the nearest pit worth it when it is not outnumbered; bots of every tier take
/// it. The Gaoler here first appears at 20 s, not 10 minutes, and the Hound when a test says so.
/// </summary>
public class GaolerPlanTests
{
    private const long Second = 30;
    private const long GaolerAt = 20 * Second;

    private static GameContent? _early, _earlyBoth;

    internal static GameContent EarlyGaoler() => _early ??= Early(20, 300);
    /// <summary>The Gaoler and the Hound at 20 s.</summary>
    private static GameContent EarlyBoth() => _earlyBoth ??= Early(20, 20);

    private static GameContent Early(int gaoler, int hound) => GameContent.Load(path =>
    {
        string text = MatchFactoryTests.Read(path);
        if (!path.EndsWith("camps.json", StringComparison.Ordinal)) return text;
        const string first = "\"gaoler\": { \"firstSpawn\": ", second = "\"hound\": { \"firstSpawn\": ";
        Assert.That(text, Does.Contain(first + "600").And.Contain(second + "300"));
        return text.Replace(first + "600", first + gaoler).Replace(second + "300", second + hound);
    });

    private sealed class Rig
    {
        public readonly MatchSession Session;
        public readonly World World;
        public readonly BotDriver Driver;
        public readonly IBot[] Bots;

        public Rig(BotProfile? profile = null, GameContent? with = null)
        {
            GameContent content = with ?? EarlyGaoler();
            MatchConfig config = MatchConfig.Standard(5, 3);
            Session = MatchFactory.Create(content, config);
            World = Session.World;
            IBot[] bots = profile == null ? Array.Empty<IBot>()
                : BotMatch.Seat(Session, content, config, (u, seat, phase) => u.Team == TeamId.Team1 ? new UtilityBot(u, seat, phase, profile) : null!)
                    .Where(b => b != null).ToArray();
            Driver = new BotDriver(World, bots);
            Bots = bots;
            Ready(Session);
        }

        public void Step()
        {
            Driver.Think();
            Session.Match.Step();
        }

        public void RunTo(long tick)
        {
            while (World.Tick < tick && !World.IsOver) Step();
        }

        public Duty DutyOf(Unit u) => Driver.Brain(u.Team).DutyOf(u.Id);

        public void Kill(Unit u) => World.Combat.Deal(null, u, DamageType.True, 1e6f);

        /// <summary>Team1 ahead: one of Team2 dead (21 s at level 7), so Team1 may start a monster and Team2 may not.</summary>
        public Rig Ahead()
        {
            Kill(Session.Team2[4]);
            return this;
        }
    }

    [Test]
    public void The_news_lists_both_pits_their_timers_the_siege_and_who_is_alive()
    {
        var rig = new Rig();
        rig.Step();
        MatchNews news = rig.Driver.News;
        Assert.That(news.PitCount, Is.EqualTo(2));
        Assert.That(news.Pit(0).Up, Is.False);
        Assert.That(news.Pit(0).NextSpawnTick, Is.EqualTo(GaolerAt));
        Assert.That((news.Pit(0).Kind, news.Pit(1).Kind), Is.EqualTo((GreatMonster.Gaoler, GreatMonster.Hound)));
        Assert.That(news.Pit(1).NextSpawnTick, Is.EqualTo(300 * Second));
        Assert.That(news.Pit(0).Position, Is.Not.EqualTo(news.Pit(1).Position));
        Assert.That(news.Alive(TeamId.Team1), Is.EqualTo(5));

        rig.RunTo(GaolerAt + 1);
        Assert.That(news.Pit(0).Up, Is.True);
        Assert.That(news.Pit(0).NextSpawnTick, Is.EqualTo(0));
        Assert.That(rig.World.Units.TryGet(news.Pit(0).Monster, out Unit? gaoler), Is.True);
        Assert.That(Vec2.Distance(gaoler!.Position, news.Pit(0).Position), Is.LessThan(0.01f));

        rig.Kill(rig.Session.Team2[0]);
        rig.World.Combat.Deal(rig.Session.Team1[0], gaoler, DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        Assert.That(news.Pit(0).Up, Is.False);
        Assert.That(news.Pit(0).NextSpawnTick, Is.GreaterThan(rig.World.Tick), "the respawn timer is public");
        Assert.That(news.Alive(TeamId.Team2), Is.EqualTo(4), "the scoreboard shows who is dead");
        Assert.That(news.Boons(TeamId.Team1).UntilLast, Is.GreaterThan(rig.World.Tick), "what he gave is announced");
        Assert.That((news.Boons(TeamId.Team1).Gaolers, news.Boons(TeamId.Team2).Gaolers, news.Boons(TeamId.Team2).UntilLast), Is.EqualTo((1, 0, 0L)));
    }

    [Test]
    public void Until_shortly_before_it_appears_everyone_holds_a_lane()
    {
        var rig = new Rig();
        rig.RunTo(GaolerAt - TeamBrain.MonsterLeadTicks - 1);
        foreach (Unit u in rig.Session.Team1) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane));
    }

    [Test]
    public void The_healthy_nearest_the_pit_go_and_stay_with_it_while_the_others_hold_the_lanes()
    {
        var rig = new Rig(with: EarlyBoth());
        MatchNews news = rig.Driver.News;
        rig.Step();
        Assert.That(news.Pit(0).Position.X, Is.EqualTo(news.Pit(1).Position.X), "both pits sit on the centre line, as far from either Throne");
        for (int i = 0; i < 5; i++)
        {
            rig.Session.Team1[i].Position = news.Pit(1).Position - new Vec2(0, 8 + i); // along the way between the pits
            rig.Session.Team2[i].Position = news.Pit(0).Position + new Vec2(0, 8 + i);
        }
        rig.RunTo(GaolerAt + 2);
        TeamBrain one = rig.Driver.Brain(TeamId.Team1), two = rig.Driver.Brain(TeamId.Team2);
        Assert.That((one.MonsterPit, two.MonsterPit), Is.EqualTo((1, 0)), "each the pit nearer its people");
        Assert.That(rig.Session.Team1.Select(rig.DutyOf), Is.EqualTo(new[] { Duty.Monster, Duty.Monster, Duty.Monster, Duty.Lane, Duty.Lane }), "three for the Hound");
        Assert.That(rig.Session.Team2.Select(rig.DutyOf), Is.EqualTo(new[] { Duty.Monster, Duty.Monster, Duty.Monster, Duty.Monster, Duty.Lane }), "four for the Gaoler");

        foreach (Unit u in rig.Session.Team1) u.Position = news.Pit(0).Position + new Vec2(-8, 0);
        rig.Step();
        Assert.That(one.MonsterPit, Is.EqualTo(1), "once committed it does not switch pits");
    }

    [Test]
    public void A_Claimant_short_it_leaves_the_monsters_alone_and_a_person_counts_but_is_not_sent()
    {
        var rig = new Rig();
        rig.Driver.SetHeld(rig.Session.Team2[0].Id, true);
        rig.RunTo(GaolerAt - TeamBrain.MonsterLeadTicks - 3);
        rig.Kill(rig.Session.Team1[0]);
        rig.RunTo(GaolerAt - TeamBrain.MonsterLeadTicks + 1);
        foreach (Unit u in rig.Session.Team1) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane), "four against five");
        Assert.That(rig.DutyOf(rig.Session.Team2[0]), Is.EqualTo(Duty.Lane), "nobody sends the person");
        Assert.That(rig.Session.Team2.Count(u => rig.DutyOf(u) == Duty.Monster), Is.EqualTo(4), "the bots go");
        rig.World.Combat.Deal(null, rig.Session.Team2[1], DamageType.True, 1e6f);
        rig.World.Combat.Deal(null, rig.Session.Team1[1], DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        Assert.That(rig.Session.Team2.Count(u => rig.DutyOf(u) == Duty.Monster), Is.EqualTo(3), "three bots and a person: still at it");

        rig = new Rig();
        rig.Driver.SetHeld(rig.Session.Team2[0].Id, true);
        rig.RunTo(GaolerAt - TeamBrain.MonsterLeadTicks - 3);
        rig.Kill(rig.Session.Team1[0]);
        rig.Kill(rig.Session.Team2[1]);
        rig.RunTo(GaolerAt - TeamBrain.MonsterLeadTicks + 1);
        Assert.That(rig.Session.Team2.Count(u => rig.DutyOf(u) == Duty.Monster), Is.EqualTo(3), "and they may set out: with the person they are four");
    }

    [Test]
    public void Committed_it_holds_while_at_most_one_down_but_not_two()
    {
        var rig = new Rig().Ahead(); // five against four until the dead one is back at 21 s
        rig.RunTo(GaolerAt + 2);
        rig.Kill(rig.Session.Team1[0]);
        rig.Kill(rig.Session.Team1[1]);
        rig.Step();
        Assert.That(rig.DutyOf(rig.Session.Team1[2]), Is.EqualTo(Duty.Monster), "three against four, already at it");
        rig.RunTo(22 * Second);
        Assert.That(rig.Driver.News.Alive(TeamId.Team2), Is.EqualTo(5), "the enemy's fifth is back");
        foreach (Unit u in rig.Session.Team1) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane), "three healthy against five");
    }

    [Test]
    public void Three_healthy_are_too_few_to_start_it_even_ahead()
    {
        var rig = new Rig();
        rig.RunTo(GaolerAt - TeamBrain.MonsterLeadTicks - 2);
        for (int i = 0; i < 2; i++) rig.Kill(rig.Session.Team1[i]);
        for (int i = 0; i < 3; i++) rig.Kill(rig.Session.Team2[i]);
        rig.RunTo(GaolerAt + 2);
        foreach (Unit u in rig.Session.Team1) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane), "three against two");
    }

    [Test]
    public void A_bot_alone_at_the_pit_waits_for_two_more_before_it_starts()
    {
        var rig = new Rig(BotProfile.Hard).Ahead();
        rig.RunTo(GaolerAt - TeamBrain.MonsterLeadTicks + 2);
        int chosen = rig.Driver.Brain(TeamId.Team1).MonsterPit;
        Vec2 pit = rig.Driver.News.Pit(chosen).Position;
        var home = new Vec2(8, 64); // beside the Throne, some 100 m from either pit
        rig.World.Passages = Array.Empty<Sim.Maps.Passage>(); // or they would be there too soon
        foreach (Unit u in rig.Session.Team1) u.Position = home; // the others start from far away
        Unit first = rig.Session.Team1[0];
        first.Position = pit + new Vec2(-6, 0);
        rig.RunTo(GaolerAt + 3 * Second); // time enough to walk up and swing, were it to start alone
        Assert.That(rig.Driver.Brain(TeamId.Team1).MonsterPit, Is.EqualTo(chosen), "still the same pit");
        Assert.That(Vec2.Distance(rig.Session.Team1[1].Position, pit), Is.GreaterThan(TakeGaolerRadius), "the others are not there yet");
        rig.World.Units.TryGet(rig.Driver.News.Pit(chosen).Monster, out Unit? gaoler);
        Assert.That(gaoler!.Health, Is.EqualTo(gaoler.Stats.Get(StatId.MaxHealth)), "alone, it waits");
        Assert.That(Vec2.Distance(first.Position, pit), Is.LessThan(TakeGaolerRadius), "beside the pit");
        rig.RunTo(GaolerAt + 60 * Second);
        Assert.That(rig.World.Boons!.Gaolers(TeamId.Team1), Is.GreaterThan(0), "once the others arrive they take it");
    }

    private const float TakeGaolerRadius = 10f;

    /// <summary>Level 7 for everyone, at full health: ready for the Gaoler (it wants a mean of 6).</summary>
    static void Ready(MatchSession session)
    {
        foreach (Unit u in session.Team1.Concat(session.Team2))
        {
            global::HollowCrown.Sim.Economy.EconomySystem.GrantExperience(u, global::HollowCrown.Sim.Economy.Progression.TotalExperienceFor(7));
            u.RestoreFullHealth();
        }
    }

    [TestCase(3, false, false)]
    [TestCase(4, false, true)]
    [TestCase(5, false, true)]
    [TestCase(6, true, true)]
    public void It_waits_for_the_level_each_monster_takes(int level, bool gaoler, bool hound)
    {
        MatchSession fresh = MatchFactory.Create(EarlyBoth(), MatchConfig.Standard(5, 3)); // level 1
        foreach (Unit u in fresh.Team1) global::HollowCrown.Sim.Economy.EconomySystem.GrantExperience(u, global::HollowCrown.Sim.Economy.Progression.TotalExperienceFor(level));
        var driver = new BotDriver(fresh.World, Array.Empty<IBot>());
        foreach (int pit in new[] { 0, 1 }) // beside each in turn, the other out of the question: too far
        {
            driver.Think();
            foreach (Unit u in fresh.Team1) u.Position = driver.News.Pit(pit).Position + new Vec2(-8, 0);
            while (fresh.World.Tick < GaolerAt + 2 + pit) { driver.Think(); fresh.Match.Step(); }
            driver.Think();
            int chosen = driver.Brain(TeamId.Team1).MonsterPit;
            if (pit == 0) Assert.That(chosen, Is.EqualTo(gaoler ? 0 : hound ? 1 : -1), "beside the Gaoler; the farther Hound if he is too strong");
        }
        Assert.That(driver.Brain(TeamId.Team1).MonsterPit >= 0, Is.EqualTo(hound));
        Assert.That((TeamBrain.ReadyLevel(GreatMonster.Gaoler), TeamBrain.ReadyLevel(GreatMonster.Hound)), Is.EqualTo((6f, 4f)));
    }

    [Test]
    public void The_wounded_stay_out_of_it()
    {
        var rig = new Rig().Ahead();
        Unit wounded = rig.Session.Team1[4];
        rig.RunTo(GaolerAt - 5);
        wounded.Position = rig.Driver.News.Pit(0).Position + new Vec2(0, 6); // out of the fountain
        rig.World.Combat.Deal(null, wounded, DamageType.True, wounded.Stats.Get(StatId.MaxHealth) * 0.6f);
        rig.RunTo(GaolerAt + 2);
        Assert.That(rig.DutyOf(wounded), Is.EqualTo(Duty.Lane));
        Assert.That(rig.DutyOf(rig.Session.Team1[0]), Is.EqualTo(Duty.Monster));
    }

    [Test]
    public void While_its_siege_lasts_the_next_Gaoler_can_wait_but_not_the_Hound()
    {
        var rig = new Rig(with: Early(20, 40)).Ahead();
        rig.RunTo(GaolerAt + 2);
        MatchNews news = rig.Driver.News;
        Assert.That(rig.Driver.Brain(TeamId.Team1).MonsterPit, Is.EqualTo(0));
        rig.World.Units.TryGet(news.Pit(0).Monster, out Unit? gaoler);
        rig.World.Combat.Deal(rig.Session.Team1[0], gaoler!, DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        Assert.That(news.Boons(TeamId.Team1).UntilLast, Is.GreaterThan(rig.World.Tick));
        news.SetPit(0, true, 0, gaoler!.Id, 0, false); // were he back already
        rig.Driver.Brain(TeamId.Team1).Plan(rig.World.Tick, rig.Driver.Perception(TeamId.Team1), news);
        Assert.That(rig.Driver.Brain(TeamId.Team1).MonsterPit, Is.EqualTo(-1));
        rig.Kill(rig.Session.Team2[4]);
        rig.RunTo(40 * Second + 2);
        Assert.That(rig.Driver.Brain(TeamId.Team1).MonsterPit, Is.EqualTo(1), "the Hound's gift adds to it");
    }

    [Test]
    public void The_crown_comes_first()
    {
        // The Gaoler at 20 s and the crown at 40 s: half a minute before the crown, the Gaoler is forgotten.
        GameContent both = GameContent.Load(path =>
        {
            string text = MatchFactoryTests.Read(path);
            if (path.EndsWith("crown.json", StringComparison.Ordinal)) return text.Replace("\"spawnSeconds\": 1200", "\"spawnSeconds\": 40");
            if (path.EndsWith("camps.json", StringComparison.Ordinal))
                return text.Replace("\"gaoler\": { \"firstSpawn\": 600", "\"gaoler\": { \"firstSpawn\": 5");
            return text;
        });
        MatchConfig config = MatchConfig.Standard(5, 3);
        MatchSession s = MatchFactory.Create(both, config);
        Ready(s);
        s.World.Combat.Deal(null, s.Team2[4], DamageType.True, 1e6f); // ahead: dead 21 s at level 7
        var driver = new BotDriver(s.World, Array.Empty<IBot>());
        while (s.World.Tick < 8 * Second) { driver.Think(); s.Match.Step(); }
        Assert.That(s.Team1.Count(u => driver.Brain(TeamId.Team1).DutyOf(u.Id) == Duty.Monster), Is.EqualTo(4), "the Gaoler first");
        while (s.World.Tick < 11 * Second) { driver.Think(); s.Match.Step(); }
        Assert.That(s.Team1.Count(u => driver.Brain(TeamId.Team1).DutyOf(u.Id) == Duty.Contest), Is.EqualTo(4), "then the crown");
    }

    [TestCase(BotTier.Easy)]
    [TestCase(BotTier.Medium)]
    [TestCase(BotTier.Hard)]
    public void Ready_bots_of_every_tier_kill_it_together_and_win_the_siege(BotTier tier)
    {
        var rig = new Rig(BotProfile.For(tier)).Ahead();
        rig.RunTo(GaolerAt + 120 * Second);
        Assert.That(rig.World.Boons!.Gaolers(TeamId.Team1), Is.GreaterThan(0), "four level-7 Claimants kill it within two minutes");
        Assert.That(rig.Session.Team1.Count(u => u.IsAlive), Is.EqualTo(5), "together, nobody dies to it");
    }

    /// <summary>
    /// With the real timings, Hard against Hard: each team goes for a monster only once it is ready and nobody is missing,
    /// and by 20 minutes the Hound follows somebody. Plays the real early game: slow in Debug, so FullMatch.
    /// </summary>
    [Category(BotMatchTests.FullMatch)]
    [Test]
    public void With_real_timings_bots_go_only_once_ready_and_the_Hound_falls_early()
    {
        GameContent content = MatchFactoryTests.Content();
        MatchConfig config = MatchConfig.Standard(5, 3);
        MatchSession s = MatchFactory.Create(content, config);
        var driver = new BotDriver(s.World, BotMatch.Utilities(s, content, config, BotProfile.Hard));
        var was = new[] { -1, -1, -1 };
        long first = 0;
        while (!s.World.IsOver && s.World.Tick < 20 * 60 * Second && first == 0)
        {
            driver.Think();
            foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
            {
                TeamBrain brain = driver.Brain(team);
                if (was[(int)team] < 0 && brain.MonsterPit >= 0)
                {
                    var ready = s.Team(team).Where(u => !u.IsDead && u.Health / u.Stats.Get(StatId.MaxHealth) >= TeamBrain.GatherAbove).ToArray();
                    Assert.That(ready.Average(u => u.Stats.Level), Is.GreaterThanOrEqualTo(TeamBrain.ReadyLevel(driver.News.Pit(brain.MonsterPit).Kind)), "only once ready");
                    Assert.That(s.Team(team).Count(u => !u.IsDead), Is.GreaterThanOrEqualTo(driver.News.Alive(team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1)), "only when nobody is missing");
                }
                was[(int)team] = brain.MonsterPit;
            }
            s.Match.Step();
            if (s.World.Boons!.Hounds(TeamId.Team1) + s.World.Boons.Hounds(TeamId.Team2) > 0) first = s.World.Tick;
        }
        TestContext.Progress.WriteLine($"the Hound fell at {first / 1800.0:F2} min");
        Assert.That(first, Is.InRange(5 * 60 * Second, 20 * 60 * Second));
    }

    [Test]
    public void Bots_told_to_leave_the_objectives_never_touch_it()
    {
        var rig = new Rig(BotProfile.Hard.LeavingObjectives()).Ahead();
        rig.RunTo(GaolerAt + 60 * Second);
        Assert.That(rig.World.Boons!.Gaolers(TeamId.Team1), Is.EqualTo(0));
        foreach (Unit u in rig.Session.Team1)
        {
            Vec2 pit0 = rig.Driver.News.Pit(0).Position, pit1 = rig.Driver.News.Pit(1).Position;
            Assert.That(Math.Min(Vec2.Distance(u.Position, pit0), Vec2.Distance(u.Position, pit1)), Is.GreaterThan(TakeGaolerRadius), u.ToString());
        }
    }
}
