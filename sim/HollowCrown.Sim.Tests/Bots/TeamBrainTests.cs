using System;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// The team brain (docs/BLUEPRINT.md §6.1): one per team, it reads the public match news and its own team and gives
/// each Claimant a duty. First duties: contest the Hollow Crown and claim it. The crown here appears at 40 s, not 20
/// minutes, so a test need not play a whole early game.
/// </summary>
public class TeamBrainTests
{
    private const long Second = 30;
    private const long CrownAt = 40 * Second;

    private static GameContent? _early;

    /// <summary>The standard content with the crown appearing at 40 s.</summary>
    internal static GameContent EarlyCrown() => _early ??= GameContent.Load(path =>
    {
        string text = MatchFactoryTests.Read(path);
        if (!path.EndsWith("crown.json", StringComparison.Ordinal)) return text;
        Assert.That(text, Does.Contain("\"spawnSeconds\": 1200"));
        return text.Replace("\"spawnSeconds\": 1200", "\"spawnSeconds\": 40");
    });

    private sealed class Rig
    {
        public readonly MatchSession Session;
        public readonly World World;
        public readonly BotDriver Driver;
        public readonly IBot[] Bots;

        /// <param name="only">Seat a bot for this one Claimant of Team 1 (by index) and nobody else.</param>
        public Rig(BotProfile? profile = null, bool bots = true, int only = -1)
        {
            GameContent content = EarlyCrown();
            MatchConfig config = MatchConfig.Standard(5, 3);
            Session = MatchFactory.Create(content, config);
            World = Session.World;
            Bots = bots ? BotMatch.Seat(Session, content, config, (u, seat, phase) => new UtilityBot(u, seat, phase, profile ?? BotProfile.Hard)) : Array.Empty<IBot>();
            if (only >= 0) Bots = Bots.Where(b => b.Unit == Session.Team1[only].Id).ToArray();
            Driver = new BotDriver(World, Bots);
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

        public TeamBrain Brain1 => Driver.Brain(TeamId.Team1);
    }

    // ---------------- The news ----------------

    [Test]
    public void The_news_tells_every_team_when_and_where_the_crown_appears_and_who_wears_it()
    {
        var rig = new Rig(bots: false);
        rig.Step();
        MatchNews news = rig.Driver.News;
        CrownState crown = rig.World.Crown!;
        Assert.That(news.HasCrown, Is.True);
        Assert.That(news.CrownStatus, Is.EqualTo(CrownStatus.Absent));
        Assert.That(news.CrownSpawnTick, Is.EqualTo(CrownAt));
        Assert.That(news.CrownPosition, Is.EqualTo(crown.Dais));

        rig.RunTo(CrownAt + 1);
        Assert.That(news.CrownStatus, Is.EqualTo(CrownStatus.OnGround));
        Assert.That(news.CrownHolder, Is.EqualTo(TeamId.Neutral));

        Unit grael = rig.Session.Team2[0];
        grael.Position = crown.Dais;
        rig.World.Commands.Enqueue(HollowCrown.Sim.Commands.Command.Claim(grael.Id));
        rig.RunTo(rig.World.Tick + 4 * Second);
        Assert.That(news.CrownStatus, Is.EqualTo(CrownStatus.Carried));
        Assert.That(news.CrownHolder, Is.EqualTo(TeamId.Team2));
        Assert.That(news.CrownCarrier, Is.EqualTo(grael.Id));
        grael.Position = crown.Dais + new Vec2(3, 0);
        rig.Step();
        Assert.That(news.CrownPosition, Is.EqualTo(grael.Position), "the Crowned one is seen by all, so the crown is where they are");
    }

    // ---------------- Duties ----------------

    private static Duty DutyOf(Rig rig, Unit u) => rig.Brain1.DutyOf(u.Id);

    [Test]
    public void Until_half_a_minute_before_the_crown_everyone_holds_a_lane()
    {
        var rig = new Rig(bots: false);
        rig.RunTo(CrownAt - TeamBrain.GatherLeadTicks - 1);
        foreach (Unit u in rig.Session.Team1) Assert.That(DutyOf(rig, u), Is.EqualTo(Duty.Lane), u.ToString());
    }

    [Test]
    public void Half_a_minute_before_it_the_healthy_gather_and_the_wounded_do_not()
    {
        var rig = new Rig(bots: false);
        Unit wounded = rig.Session.Team1[2];
        rig.RunTo(CrownAt - TeamBrain.GatherLeadTicks - 2);
        wounded.Position = rig.World.Crown!.Dais; // out of the fountain, which would heal it
        rig.World.Combat.Deal(null, wounded, DamageType.True, wounded.Stats.Get(StatId.MaxHealth) * 0.6f);
        rig.RunTo(CrownAt - TeamBrain.GatherLeadTicks + 1);
        foreach (Unit u in rig.Session.Team1)
            Assert.That(DutyOf(rig, u), Is.EqualTo(u == wounded ? Duty.Lane : Duty.Contest), u.ToString());
    }

    [Test]
    public void The_four_nearest_go_and_whoever_is_farthest_holds_the_lanes_until_it_is_much_nearer()
    {
        var rig = new Rig(bots: false);
        Vec2 dais = rig.World.Crown!.Dais;
        rig.RunTo(CrownAt - TeamBrain.GatherLeadTicks - 1);
        for (int i = 0; i < 5; i++) rig.Session.Team1[i].Position = dais + new Vec2(-10 - 2 * i, 0);
        rig.RunTo(CrownAt - TeamBrain.GatherLeadTicks + 1);
        Assert.That(rig.Session.Team1.Select(u => DutyOf(rig, u)), Is.EqualTo(new[] { Duty.Contest, Duty.Contest, Duty.Contest, Duty.Contest, Duty.Lane }));
        rig.Session.Team1[4].Position = dais + new Vec2(-9, 0); // nearer now, but the others are on their way
        rig.Step();
        Assert.That(DutyOf(rig, rig.Session.Team1[4]), Is.EqualTo(Duty.Lane));
        rig.Session.Team1[3].Position = dais + new Vec2(-60, 0);
        rig.Step();
        Assert.That((DutyOf(rig, rig.Session.Team1[3]), DutyOf(rig, rig.Session.Team1[4])), Is.EqualTo((Duty.Lane, Duty.Contest)), "this far apart they change places");
    }

    [Test]
    public void A_team_that_is_a_Claimant_short_stays_home_but_one_already_there_stays_until_two_are_missing()
    {
        var rig = new Rig(bots: false);
        rig.RunTo(CrownAt - TeamBrain.GatherLeadTicks - 2);
        rig.World.Combat.Deal(null, rig.Session.Team1[0], DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        rig.Step();
        Assert.That((rig.Brain1.Gathering, rig.Driver.Brain(TeamId.Team2).Gathering), Is.EqualTo((false, true)), "four against five");

        rig = new Rig(bots: false);
        rig.RunTo(CrownAt - TeamBrain.GatherLeadTicks + 1);
        Assert.That(rig.Brain1.Gathering, Is.True);
        rig.World.Combat.Deal(null, rig.Session.Team1[0], DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        Assert.That(rig.Brain1.Gathering, Is.True, "one missing: they stay");
        rig.World.Combat.Deal(null, rig.Session.Team1[1], DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        Assert.That(rig.Brain1.Gathering, Is.False, "two missing: home");
        foreach (Unit u in rig.Session.Team1) Assert.That(DutyOf(rig, u), Is.EqualTo(Duty.Lane));
    }

    [Test]
    public void Once_it_is_on_the_ground_the_nearest_healthy_one_claims_and_keeps_the_job()
    {
        var rig = new Rig(bots: false);
        Vec2 dais = rig.World.Crown!.Dais;
        Unit near = rig.Session.Team1[1], other = rig.Session.Team1[3];
        rig.RunTo(CrownAt - 10);
        near.Position = dais + new Vec2(-3, 0);
        other.Position = dais + new Vec2(-6, 0);
        rig.RunTo(CrownAt + 2);
        Assert.That(DutyOf(rig, near), Is.EqualTo(Duty.Claim));
        Assert.That(rig.Session.Team1.Count(u => DutyOf(rig, u) == Duty.Claim), Is.EqualTo(1), "one claimer");
        Assert.That(DutyOf(rig, other), Is.EqualTo(Duty.Contest));

        other.Position = dais + new Vec2(-1, 0); // now nearer: the job does not hop
        rig.Step();
        Assert.That(DutyOf(rig, near), Is.EqualTo(Duty.Claim), "no dithering over who claims");
        foreach (int i in new[] { 0, 2, 4 }) rig.Session.Team1[i].Position = dais + new Vec2(-8 - i, 0);
        near.Position = dais + new Vec2(-25, 0); // thrown back, farther than any other
        rig.Step();
        Assert.That(DutyOf(rig, near), Is.EqualTo(Duty.Claim), "still the claimer");
        Assert.That(rig.Session.Team1.Count(u => DutyOf(rig, u) is Duty.Claim or Duty.Contest), Is.EqualTo(TeamBrain.CrownParty), "and one of the four, not a fifth");

        rig.World.Combat.Deal(null, near, DamageType.True, near.Health - near.Stats.Get(StatId.MaxHealth) * 0.3f);
        rig.Step();
        Assert.That(DutyOf(rig, near), Is.Not.EqualTo(Duty.Claim), "too hurt to channel");
        Assert.That(DutyOf(rig, other), Is.EqualTo(Duty.Claim), "the next nearest takes over");
    }

    [Test]
    public void A_Claimant_a_person_plays_is_never_given_the_crown_to_claim()
    {
        var rig = new Rig(bots: false);
        Vec2 dais = rig.World.Crown!.Dais;
        Unit person = rig.Session.Team1[1], bot = rig.Session.Team1[3];
        rig.Driver.SetHeld(person.Id, true);
        rig.RunTo(CrownAt - 10);
        person.Position = dais + new Vec2(-1, 0); // the nearest, and healthy
        bot.Position = dais + new Vec2(-6, 0);
        rig.RunTo(CrownAt + 2);
        Assert.That(DutyOf(rig, person), Is.EqualTo(Duty.Lane), "no duty for someone no bot plays");
        Assert.That(DutyOf(rig, bot), Is.EqualTo(Duty.Claim), "the nearest the brain commands claims");
        Assert.That(rig.Session.Team1.Count(u => DutyOf(rig, u) is Duty.Claim or Duty.Contest), Is.EqualTo(4), "all four bots go: the person counts as one more");

        rig.Driver.SetHeld(person.Id, false); // the person left: a bot plays the seat again
        rig.World.Combat.Deal(null, bot, DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        Assert.That(DutyOf(rig, person), Is.EqualTo(Duty.Claim));
    }

    [Test]
    public void A_dead_claimer_is_replaced()
    {
        var rig = new Rig(bots: false);
        rig.RunTo(CrownAt + 2);
        Unit claimer = rig.Session.Team1.Single(u => DutyOf(rig, u) == Duty.Claim);
        rig.World.Combat.Deal(null, claimer, DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        Assert.That(rig.Session.Team1.Count(u => u != claimer && DutyOf(rig, u) == Duty.Claim), Is.EqualTo(1));
        Assert.That(DutyOf(rig, claimer), Is.EqualTo(Duty.Lane), "the dead have no duty but the default");
    }

    [Test]
    public void Once_anyone_wears_it_everyone_goes_back_to_the_lanes()
    {
        foreach (TeamId wearer in new[] { TeamId.Team1, TeamId.Team2 })
        {
            var rig = new Rig(bots: false);
            rig.RunTo(CrownAt + 2);
            Unit taker = rig.Session.Team(wearer)[0];
            taker.Position = rig.World.Crown!.Dais;
            rig.World.Commands.Enqueue(HollowCrown.Sim.Commands.Command.Claim(taker.Id));
            rig.RunTo(rig.World.Tick + 4 * Second);
            Assert.That(rig.World.Crown.Status, Is.EqualTo(CrownStatus.Carried));
            foreach (Unit u in rig.Session.Team1) Assert.That(DutyOf(rig, u), Is.EqualTo(Duty.Lane), $"{wearer} wears it: {u}");
        }
    }

    [Test]
    public void Planning_allocates_nothing()
    {
        var rig = new Rig(bots: false);
        rig.RunTo(CrownAt + 5);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 60; i++) rig.Driver.Think();
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
    }

    // ---------------- Bots that follow the plan ----------------

    [TestCase(BotTier.Easy)]
    [TestCase(BotTier.Medium)]
    [TestCase(BotTier.Hard)]
    public void Bots_of_every_tier_go_and_take_it(BotTier tier)
    {
        var rig = new Rig(BotProfile.For(tier));
        rig.RunTo(CrownAt);
        float gathered = rig.Session.Team1.Concat(rig.Session.Team2).Count(u => Vec2.Distance(u.Position, rig.World.Crown!.Dais) < 15f);
        Assert.That(gathered, Is.GreaterThanOrEqualTo(4), "they gathered for it");
        while (rig.World.Tick < CrownAt + 90 * Second && rig.World.Crown!.Status != CrownStatus.Carried) rig.Step();
        Assert.That(rig.World.Crown!.Status, Is.EqualTo(CrownStatus.Carried), "someone took it, however hard they fought over it");
        rig.Step();
        Assert.That(rig.Session.Team1.Any(u => rig.Brain1.DutyOf(u.Id) is Duty.Contest or Duty.Claim), Is.False, "and the lanes have their people again");
    }

    [Test]
    public void A_contesting_bot_attacks_an_enemy_Claimant_on_the_dais_even_at_full_health()
    {
        // A focused bot's ordinary fight thinks little of an unhurt enemy; clearing the dais must not depend on it.
        var rig = new Rig(only: 0);
        Unit me = rig.Session.Team1[0], foe = rig.Session.Team2[0];
        Vec2 dais = rig.World.Crown!.Dais;
        rig.RunTo(CrownAt - 2 * Second);
        me.Position = dais + new Vec2(-3, 0);
        foe.Position = dais + new Vec2(2, 0);
        foe.RestoreFullHealth();
        rig.RunTo(CrownAt + 1 * Second);

        Assert.That(rig.Brain1.DutyOf(me.Id), Is.EqualTo(Duty.Claim));
        Assert.That(me.Order.Type, Is.EqualTo(OrderType.Attack).Or.EqualTo(OrderType.Cast), "it goes for the foe");
        Assert.That(me.Order.Type == OrderType.Attack ? me.Order.Target : foe.Id, Is.EqualTo(foe.Id));
    }

    [Test]
    public void The_claimer_does_not_channel_with_an_enemy_Claimant_beside_it_and_does_once_it_is_gone()
    {
        var rig = new Rig(only: 0);
        Unit me = rig.Session.Team1[0], foe = rig.Session.Team2[0];
        Vec2 dais = rig.World.Crown!.Dais;
        rig.RunTo(CrownAt - 2 * Second);
        me.SkillPoints = 0;
        me.Position = dais + new Vec2(-1, 0);
        foe.Position = dais + new Vec2(1.5f, 0); // brainless: it never hits, but the bot cannot know that
        rig.RunTo(CrownAt + 2 * Second);
        Assert.That(rig.Brain1.DutyOf(me.Id), Is.EqualTo(Duty.Claim));
        Assert.That(me.Order.Type, Is.Not.EqualTo(OrderType.Claim), "a hit would break the channel");

        foe.Position = foe.RespawnPoint;
        rig.RunTo(rig.World.Tick + 5 * Second);
        Assert.That(rig.World.Crown.Status, Is.EqualTo(CrownStatus.Carried));
        Assert.That(rig.World.Crown.Carrier, Is.EqualTo(me.Id));
    }

    [Test]
    public void Bots_told_to_leave_the_objectives_leave_it_lying()
    {
        foreach (BotTier tier in new[] { BotTier.Easy, BotTier.Medium, BotTier.Hard })
            Assert.That(BotProfile.For(tier).TakesObjectives, Is.True, tier.ToString());
        var rig = new Rig(BotProfile.Hard.LeavingObjectives());
        while (rig.World.Tick < CrownAt + 60 * Second)
        {
            rig.Step();
            Assert.That(rig.Session.Team1.Any(u => u.Order.Type == OrderType.Claim), Is.False, "nobody goes for it");
        }
        Assert.That(rig.World.Crown!.Status, Is.EqualTo(CrownStatus.OnGround));
        Assert.That(rig.Session.Team1.Any(u => rig.Brain1.DutyOf(u.Id) is Duty.Contest or Duty.Claim), Is.True, "the brain calls for it: the bots decline");
    }
}
