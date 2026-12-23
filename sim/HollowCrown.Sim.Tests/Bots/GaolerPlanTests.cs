using System;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// The team brain and the Gaoler (docs/BLUEPRINT.md §6.1, §13): the news lists the pits, their timers and who is
/// sieging; the brain sends its healthy Claimants to the pit on its side when it is not outnumbered; Hard bots take
/// it. The Gaoler here first appears at 20 s, not 8 minutes.
/// </summary>
public class GaolerPlanTests
{
    private const long Second = 30;
    private const long GaolerAt = 20 * Second;

    private static GameContent? _early;

    internal static GameContent EarlyGaoler() => _early ??= GameContent.Load(path =>
    {
        string text = MatchFactoryTests.Read(path);
        if (!path.EndsWith("camps.json", StringComparison.Ordinal)) return text;
        const string from = "\"gaoler\": { \"camp\": \"hollow.gaoler\", \"firstSpawn\": 480";
        Assert.That(text, Does.Contain(from));
        return text.Replace(from, "\"gaoler\": { \"camp\": \"hollow.gaoler\", \"firstSpawn\": 20");
    });

    private sealed class Rig
    {
        public readonly MatchSession Session;
        public readonly World World;
        public readonly BotDriver Driver;
        public readonly IBot[] Bots;

        public Rig(BotProfile? profile = null)
        {
            GameContent content = EarlyGaoler();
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

        /// <summary>Team1 ahead: one of Team2 dead (21 s at level 7), so Team1 may start the Gaoler and Team2 may not.</summary>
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
        Assert.That(news.Pit(0).Position, Is.Not.EqualTo(news.Pit(1).Position));
        Assert.That(news.Alive(TeamId.Team1), Is.EqualTo(5));

        rig.RunTo(GaolerAt + 1);
        Assert.That(news.Pit(0).Up, Is.True);
        Assert.That(news.Pit(0).NextSpawnTick, Is.EqualTo(0));
        Assert.That(rig.World.Units.TryGet(news.Pit(0).Gaoler, out Unit? gaoler), Is.True);
        Assert.That(Vec2.Distance(gaoler!.Position, news.Pit(0).Position), Is.LessThan(0.01f));

        rig.Kill(rig.Session.Team2[0]);
        rig.World.Combat.Deal(rig.Session.Team1[0], gaoler, DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        Assert.That(news.Pit(0).Up, Is.False);
        Assert.That(news.Pit(0).NextSpawnTick, Is.GreaterThan(rig.World.Tick), "the respawn timer is public");
        Assert.That(news.Alive(TeamId.Team2), Is.EqualTo(4), "the scoreboard shows who is dead");
        Assert.That(news.SiegeUntilTick(TeamId.Team1), Is.GreaterThan(rig.World.Tick), "the siege is announced");
        Assert.That(news.SiegeUntilTick(TeamId.Team2), Is.EqualTo(0));
    }

    [Test]
    public void Until_shortly_before_it_appears_everyone_holds_a_lane()
    {
        var rig = new Rig();
        rig.RunTo(GaolerAt - TeamBrain.GaolerLeadTicks - 1);
        foreach (Unit u in rig.Session.Team1) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane));
    }

    [Test]
    public void When_it_is_up_and_the_team_is_ahead_the_healthy_go_to_the_pit_nearest_them_and_stay_with_it()
    {
        var rig = new Rig().Ahead();
        MatchNews news = rig.Driver.News;
        rig.Step();
        Assert.That(news.Pit(0).Position.X, Is.EqualTo(news.Pit(1).Position.X), "both pits sit on the centre line, as far from either Throne");
        foreach (Unit u in rig.Session.Team1) u.Position = news.Pit(1).Position + new Vec2(-8, 0);
        foreach (Unit u in rig.Session.Team2) u.Position = news.Pit(0).Position + new Vec2(8, 0);
        rig.RunTo(GaolerAt + 2);
        foreach (Unit u in rig.Session.Team1) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Gaoler), u.ToString());
        Assert.That(rig.Driver.Brain(TeamId.Team1).GaolerPit, Is.EqualTo(1), "the pit nearer its people");
        Assert.That(rig.Driver.Brain(TeamId.Team2).GaolerPit, Is.EqualTo(-1), "the team behind does not");

        foreach (Unit u in rig.Session.Team1) u.Position = news.Pit(0).Position + new Vec2(-8, 0);
        rig.Step();
        Assert.That(rig.Driver.Brain(TeamId.Team1).GaolerPit, Is.EqualTo(1), "once committed it does not switch pits");
    }

    [Test]
    public void Even_or_behind_it_leaves_the_Gaoler_alone()
    {
        var rig = new Rig();
        rig.RunTo(GaolerAt + 2);
        foreach (Unit u in rig.Session.Team1.Concat(rig.Session.Team2)) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane), "five against five");
        rig.Kill(rig.Session.Team1[0]);
        rig.Step();
        foreach (Unit u in rig.Session.Team1) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane), "four against five");
        foreach (Unit u in rig.Session.Team2) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Gaoler), "five against four: ahead");
    }

    [Test]
    public void Committed_it_holds_while_at_most_one_down_but_not_two()
    {
        var rig = new Rig().Ahead(); // five against four until the dead one is back at 21 s
        rig.RunTo(GaolerAt + 2);
        rig.Kill(rig.Session.Team1[0]);
        rig.Kill(rig.Session.Team1[1]);
        rig.Step();
        Assert.That(rig.DutyOf(rig.Session.Team1[2]), Is.EqualTo(Duty.Gaoler), "three against four, already at it");
        rig.RunTo(22 * Second);
        Assert.That(rig.Driver.News.Alive(TeamId.Team2), Is.EqualTo(5), "the enemy's fifth is back");
        foreach (Unit u in rig.Session.Team1) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane), "three healthy against five");
    }

    [Test]
    public void Three_healthy_are_too_few_to_start_it_even_ahead()
    {
        var rig = new Rig();
        rig.RunTo(GaolerAt - TeamBrain.GaolerLeadTicks - 2);
        for (int i = 0; i < 2; i++) rig.Kill(rig.Session.Team1[i]);
        for (int i = 0; i < 3; i++) rig.Kill(rig.Session.Team2[i]);
        rig.RunTo(GaolerAt + 2);
        foreach (Unit u in rig.Session.Team1) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane), "three against two");
    }

    [Test]
    public void A_bot_alone_at_the_pit_waits_for_two_more_before_it_starts()
    {
        var rig = new Rig(BotProfile.Hard.TakingTheGaoler()).Ahead();
        rig.RunTo(GaolerAt - TeamBrain.GaolerLeadTicks + 2);
        int chosen = rig.Driver.Brain(TeamId.Team1).GaolerPit;
        Vec2 pit = rig.Driver.News.Pit(chosen).Position;
        var home = new Vec2(8, 55); // beside the Throne, some 80 m from either pit
        foreach (Unit u in rig.Session.Team1) u.Position = home; // the others start from far away
        Unit first = rig.Session.Team1[0];
        first.Position = pit + new Vec2(-6, 0);
        rig.RunTo(GaolerAt + 3 * Second); // time enough to walk up and swing, were it to start alone
        Assert.That(rig.Driver.Brain(TeamId.Team1).GaolerPit, Is.EqualTo(chosen), "still the same pit");
        Assert.That(Vec2.Distance(rig.Session.Team1[1].Position, pit), Is.GreaterThan(TakeGaolerRadius), "the others are not there yet");
        rig.World.Units.TryGet(rig.Driver.News.Pit(chosen).Gaoler, out Unit? gaoler);
        Assert.That(gaoler!.Health, Is.EqualTo(gaoler.Stats.Get(StatId.MaxHealth)), "alone, it waits");
        Assert.That(Vec2.Distance(first.Position, pit), Is.LessThan(TakeGaolerRadius), "beside the pit");
        rig.RunTo(GaolerAt + 60 * Second);
        Assert.That(rig.World.SiegeUntilTick(TeamId.Team1), Is.GreaterThan(0), "once the others arrive they take it");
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

    [Test]
    public void Below_level_six_on_average_it_waits()
    {
        var rig = new Rig().Ahead();
        MatchSession fresh = MatchFactory.Create(EarlyGaoler(), MatchConfig.Standard(5, 3)); // level 1
        fresh.World.Combat.Deal(null, fresh.Team2[4], DamageType.True, 1e6f); // ahead too (6 s dead at level 1: enough)
        var driver = new BotDriver(fresh.World, Array.Empty<IBot>());
        while (fresh.World.Tick < GaolerAt + 2) { driver.Think(); fresh.Match.Step(); }
        Assert.That(fresh.Team1.All(u => driver.Brain(TeamId.Team1).DutyOf(u.Id) == Duty.Lane), "level 1: no chance");
        rig.RunTo(GaolerAt + 2);
        Assert.That(rig.Session.Team1.All(u => rig.DutyOf(u) == Duty.Gaoler), "level 7: go");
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
        Assert.That(rig.DutyOf(rig.Session.Team1[0]), Is.EqualTo(Duty.Gaoler));
    }

    [Test]
    public void While_its_siege_lasts_it_pushes_instead()
    {
        var rig = new Rig().Ahead();
        rig.RunTo(GaolerAt + 2);
        MatchNews news = rig.Driver.News;
        int taken = rig.Driver.Brain(TeamId.Team1).GaolerPit;
        rig.World.Units.TryGet(news.Pit(taken).Gaoler, out Unit? gaoler);
        rig.World.Combat.Deal(rig.Session.Team1[0], gaoler!, DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        Assert.That(rig.World.IsSieging(TeamId.Team1), Is.True);
        int other = 1 - taken;
        foreach (Unit u in rig.Session.Team1) u.Position = news.Pit(other).Position + new Vec2(-6, 0);
        rig.RunTo(rig.World.Tick + Second);
        Assert.That(news.Pit(other).Up, Is.True);
        foreach (Unit u in rig.Session.Team1) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane), "the other pit's Gaoler can wait");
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
                return text.Replace("\"gaoler\": { \"camp\": \"hollow.gaoler\", \"firstSpawn\": 480", "\"gaoler\": { \"camp\": \"hollow.gaoler\", \"firstSpawn\": 5");
            return text;
        });
        MatchConfig config = MatchConfig.Standard(5, 3);
        MatchSession s = MatchFactory.Create(both, config);
        Ready(s);
        s.World.Combat.Deal(null, s.Team2[4], DamageType.True, 1e6f); // ahead: dead 21 s at level 7
        var driver = new BotDriver(s.World, Array.Empty<IBot>());
        while (s.World.Tick < 8 * Second) { driver.Think(); s.Match.Step(); }
        Assert.That(s.Team1.All(u => driver.Brain(TeamId.Team1).DutyOf(u.Id) == Duty.Gaoler), "the Gaoler first");
        while (s.World.Tick < 11 * Second) { driver.Think(); s.Match.Step(); }
        Assert.That(s.Team1.All(u => driver.Brain(TeamId.Team1).DutyOf(u.Id) == Duty.Contest), "then the crown");
    }

    [Test]
    public void Ready_Hard_bots_kill_it_together_and_win_the_siege()
    {
        var rig = new Rig(BotProfile.Hard.TakingTheGaoler()).Ahead();
        rig.RunTo(GaolerAt + 120 * Second);
        Assert.That(rig.World.SiegeUntilTick(TeamId.Team1), Is.GreaterThan(0), "five level-7 Claimants kill it within two minutes");
        Assert.That(rig.Session.Team1.Count(u => u.IsAlive), Is.EqualTo(5), "together, nobody dies to it");
    }

    /// <summary>
    /// With the real timings, Hard taking the Gaoler against Medium: the Hard team goes for it only when ahead and once
    /// its healthy Claimants average level 6, and the Medium team never does. Measured with these bots: about level 4 at 8:00 and 6 at 16:00,
    /// so the Gaoler waits half the game (a pacing finding for the owner, in BLUEPRINT). Whether the attempt then lands
    /// depends on the enemy; the kill itself is the test above. Plays the real early game: slow in Debug, so FullMatch.
    /// </summary>
    [Category(BotMatchTests.FullMatch)]
    [Test]
    public void With_real_timings_Hard_bots_go_for_the_Gaoler_only_once_ready_and_Medium_bots_never_do()
    {
        const long MaxMinutes = 25;
        GameContent content = MatchFactoryTests.Content();
        MatchConfig config = MatchConfig.Standard(5, 3);
        MatchSession s = MatchFactory.Create(content, config);
        IBot[] bots = BotMatch.Seat(s, content, config,
            (u, seat, phase) => new UtilityBot(u, seat, phase, u.Team == TeamId.Team1 ? BotProfile.Hard.TakingTheGaoler() : BotProfile.Medium));
        var driver = new BotDriver(s.World, bots);
        long firstTry = 0;
        while (!s.World.IsOver && s.World.Tick < MaxMinutes * 60 * Second)
        {
            driver.Think();
            s.Match.Step();
            if (firstTry != 0 || driver.Brain(TeamId.Team1).GaolerPit < 0) continue;
            firstTry = s.World.Tick;
            var ready = s.Team1.Where(u => u.IsAlive && (u.Health / u.Stats.Get(StatId.MaxHealth)) >= TeamBrain.GatherAbove).ToArray();
            Assert.That(ready.Average(u => u.Stats.Level), Is.GreaterThanOrEqualTo(TeamBrain.GaolerReadyLevel), "only once ready");
            Assert.That(driver.News.Alive(TeamId.Team1), Is.GreaterThan(driver.News.Alive(TeamId.Team2)), "only when ahead");
        }
        TestContext.Progress.WriteLine($"Hard went for the Gaoler at {firstTry / 1800.0:F2} min");
        Assert.That(firstTry, Is.InRange(8 * 60 * Second, MaxMinutes * 60 * Second), "it does go, once it is up and the team is ready");
        Assert.That(s.World.SiegeUntilTick(TeamId.Team2), Is.EqualTo(0), "Medium never took it");
    }

    [Test]
    [TestCase(BotTier.Medium)]
    [TestCase(BotTier.Hard)]
    public void Bots_as_shipped_never_touch_it(BotTier tier)
    {
        // Medium does not follow the plan; Hard does, but no tier takes the Gaoler yet (it cost Hard games).
        var rig = new Rig(BotProfile.For(tier)).Ahead();
        rig.RunTo(GaolerAt + 60 * Second);
        Assert.That(rig.World.SiegeUntilTick(TeamId.Team1), Is.EqualTo(0));
        foreach (Unit u in rig.Session.Team1)
        {
            Vec2 pit0 = rig.Driver.News.Pit(0).Position, pit1 = rig.Driver.News.Pit(1).Position;
            Assert.That(Math.Min(Vec2.Distance(u.Position, pit0), Vec2.Distance(u.Position, pit1)), Is.GreaterThan(TakeGaolerRadius), u.ToString());
        }
    }
}
