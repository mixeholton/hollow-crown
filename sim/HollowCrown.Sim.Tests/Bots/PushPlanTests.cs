using System;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// Team coordinator (d): once the laning phase is over (two outer Bulwarks down, either side's), the team groups on
/// one lane and pushes it together (docs/BLUEPRINT.md §6.1). Real content and map.
/// </summary>
public class PushPlanTests
{
    private const long Second = 30;

    private sealed class Rig
    {
        public readonly MatchSession Session;
        public readonly World World;
        public readonly BotDriver Driver;
        public readonly IBot[] Bots;

        public Rig(BotProfile? profile = null, GameContent? content = null)
        {
            content ??= MatchFactoryTests.Content();
            MatchConfig config = MatchConfig.Standard(5, 3);
            Session = MatchFactory.Create(content, config);
            World = Session.World;
            Bots = profile == null ? Array.Empty<IBot>()
                : BotMatch.Seat(Session, content, config, (u, seat, phase) => u.Team == TeamId.Team1 ? new UtilityBot(u, seat, phase, profile) : null!)
                    .Where(b => b != null).ToArray();
            Driver = new BotDriver(World, Bots);
        }

        public void RunTo(long tick)
        {
            while (World.Tick < tick && !World.IsOver)
            {
                Driver.Think();
                Session.Match.Step();
            }
        }

        public void Step() => RunTo(World.Tick + 1);

        public Duty DutyOf(Unit u) => Driver.Brain(u.Team).DutyOf(u.Id);

        /// <summary>Knocks down <paramref name="team"/>'s Bulwark of <paramref name="tier"/> on the lane at <paramref name="lane"/> in the news.</summary>
        public void Fell(TeamId team, int lane, int tier)
        {
            MatchNews news = Driver.News;
            if (news.BulwarkCount == 0) Step();
            Lane target = news.Lane(lane);
            for (int i = 0; i < news.BulwarkCount; i++)
            {
                BulwarkNews b = news.Bulwark(i);
                if (b.Team != team || b.Lane != target || b.Tier != tier) continue;
                Assert.That(World.Units.TryGet(b.Id, out Unit? u), Is.True, "standing");
                World.Combat.Deal(null, u!, DamageType.True, 1e7f);
            }
            Step();
            Step();
        }
    }

    [Test]
    public void The_news_lists_every_Bulwark_by_team_lane_and_tier_and_which_have_fallen()
    {
        var rig = new Rig();
        rig.Step();
        MatchNews news = rig.Driver.News;
        Assert.That(news.LaneCount, Is.EqualTo(3));
        Assert.That(news.BulwarkCount, Is.EqualTo(22));
        foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
        for (int lane = 0; lane < 3; lane++)
        for (int tier = 1; tier <= 3; tier++)
            Assert.That(Enumerable.Range(0, 22).Count(i => news.Bulwark(i).Team == team && news.Bulwark(i).Lane == news.Lane(lane) && news.Bulwark(i).Tier == tier),
                Is.EqualTo(1), $"{team} lane {lane} tier {tier}");
        Assert.That(Enumerable.Range(0, 22).Where(i => news.Bulwark(i).Lane == null).Select(i => (news.Bulwark(i).Team, news.Bulwark(i).Tier)),
            Is.EquivalentTo(new[] { (TeamId.Team1, 4), (TeamId.Team1, 4), (TeamId.Team2, 4), (TeamId.Team2, 4) }), "the Thrones' guards");
        Assert.That(Enumerable.Range(0, 22).All(i => news.Bulwark(i).Standing));

        rig.Fell(TeamId.Team2, 1, 1);
        Assert.That(Enumerable.Range(0, 22).Count(i => !news.Bulwark(i).Standing), Is.EqualTo(1), "a fall is announced");
        Assert.That(news.Fallen(TeamId.Team2, 1), Is.EqualTo(1));
        Assert.That(news.Fallen(TeamId.Team2, 0), Is.EqualTo(0));
        Assert.That(news.OuterFallen, Is.EqualTo(1));
    }

    [Test]
    public void While_fewer_than_two_outer_Bulwarks_are_down_everyone_holds_a_lane()
    {
        var rig = new Rig();
        rig.Fell(TeamId.Team2, 0, 1);
        rig.Fell(TeamId.Team2, 0, 2); // an inner one is not an outer one
        foreach (Unit u in rig.Session.Team1.Concat(rig.Session.Team2)) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane));
        Assert.That(rig.Driver.Brain(TeamId.Team1).PushLane, Is.EqualTo(-1));
    }

    [Test]
    public void Two_outer_Bulwarks_down_and_the_team_ahead_on_Bulwarks_groups_on_the_lane_most_broken_open()
    {
        var rig = new Rig();
        rig.Fell(TeamId.Team2, 0, 1);
        rig.Fell(TeamId.Team2, 2, 1);
        foreach (Unit u in rig.Session.Team1) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Push), u.ToString());
        foreach (Unit u in rig.Session.Team2) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane), "the team behind holds its lanes");
        Assert.That(rig.Driver.Brain(TeamId.Team2).PushLane, Is.EqualTo(-1));

        rig.Fell(TeamId.Team2, 1, 1);
        rig.Fell(TeamId.Team2, 1, 2);
        Assert.That(rig.Driver.Brain(TeamId.Team1).PushLane, Is.EqualTo(1), "two down beats one");
    }

    [Test]
    public void The_news_knows_what_the_rules_protect_as_the_way_to_the_Throne_opens()
    {
        var rig = new Rig();
        rig.Step();
        MatchNews news = rig.Driver.News;
        void Same(string what, bool open)
        {
            Assert.That((news.HasOpenLane(TeamId.Team2), news.HasOpenLane(TeamId.Team1)), Is.EqualTo((open, false)), what);
            for (int i = 0; i < news.BulwarkCount; i++)
                if (rig.World.Units.TryGet(news.Bulwark(i).Id, out Unit? u) && !u!.IsDead) Assert.That(news.BulwarkProtected(i), Is.EqualTo(u.IsInvulnerable), what + ", " + u);
            foreach (Unit u in rig.World.Units)
                if (u.Brain.Kind == BrainKind.Throne) Assert.That(news.ThroneProtected(u.Team), Is.EqualTo(u.IsInvulnerable), what + ", " + u);
        }
        Same("at the start", false);
        rig.Fell(TeamId.Team2, 1, 1);
        rig.Fell(TeamId.Team2, 1, 2);
        Same("one left on the lane", false);
        rig.Fell(TeamId.Team2, 1, 3);
        Same("a lane open", true);
        int[] guards = Enumerable.Range(0, news.BulwarkCount).Where(i => news.Bulwark(i).Lane == null && news.Bulwark(i).Team == TeamId.Team2).ToArray();
        foreach (int g in guards)
        {
            Assert.That(news.ThroneProtected(TeamId.Team2), Is.True, "a guard stands");
            Assert.That(rig.World.Units.TryGet(news.Bulwark(g).Id, out Unit? u), Is.True);
            rig.World.Combat.Deal(null, u!, DamageType.True, 1e7f);
            rig.Step();
            rig.Step();
            Same("guard down", true);
        }
        Assert.That(news.ThroneProtected(TeamId.Team2), Is.True, "the knight stands");
        Assert.That(rig.World.Units.TryGet(rig.World.Knights[1].Unit, out Unit? knight), Is.True);
        rig.World.Combat.Deal(null, knight!, DamageType.True, 1e7f);
        rig.Step();
        rig.Step();
        Same("the knight down", true);
        Assert.That(news.ThroneProtected(TeamId.Team2), Is.False);
        Assert.That(news.OuterFallen, Is.EqualTo(1), "guards are no outer Bulwarks");
    }

    /// <summary>Team 2's middle lane is open, and Team 1 has lost as many Bulwarks: neither is ahead.</summary>
    private static Rig Open(BotProfile? profile = null, GameContent? content = null)
    {
        Rig rig = profile == null ? new Rig(content: content) : new Rig(profile, content: content);
        for (int tier = 1; tier <= 3; tier++) rig.Fell(TeamId.Team2, 1, tier);
        rig.Fell(TeamId.Team1, 0, 1);
        rig.Fell(TeamId.Team1, 2, 1);
        rig.Fell(TeamId.Team1, 0, 2);
        return rig;
    }

    [Test]
    public void With_a_lane_open_and_nobody_missing_the_team_goes_to_finish_it()
    {
        Rig rig = Open();
        TeamBrain one = rig.Driver.Brain(TeamId.Team1), two = rig.Driver.Brain(TeamId.Team2);
        Assert.That((one.Finishing, one.PushLane, two.Finishing, two.PushLane), Is.EqualTo((true, 1, false, -1)));
        Assert.That(rig.Session.Team1.All(u => rig.DutyOf(u) == Duty.Push));

        rig.World.Combat.Deal(null, rig.Session.Team1[3], DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        Assert.That((one.Finishing, one.PushLane), Is.EqualTo((false, -1)), "one short: it waits");
        rig.World.Combat.Deal(null, rig.Session.Team2[3], DamageType.True, 1e6f);
        rig.Step();
        rig.Step();
        Assert.That((one.Finishing, one.PushLane), Is.EqualTo((true, 1)), "even again");
    }

    [Test]
    public void One_open_lane_is_enough_though_every_other_Bulwark_stands()
    {
        var rig = new Rig();
        rig.Fell(TeamId.Team2, 2, 1);
        rig.Fell(TeamId.Team2, 2, 2);
        Assert.That(rig.Driver.Brain(TeamId.Team1).PushLane, Is.EqualTo(-1), "the laning phase");
        rig.Fell(TeamId.Team2, 2, 3);
        Assert.That(rig.Driver.Brain(TeamId.Team1).PushLane, Is.EqualTo(2));
        Assert.That(rig.Session.Team1.All(u => rig.DutyOf(u) == Duty.Push));
    }

    [Test]
    public void Finishing_comes_before_the_crown()
    {
        Rig rig = Open(content: TeamBrainTests.EarlyCrown());
        rig.RunTo(rig.Driver.News.CrownSpawnTick - TeamBrain.GatherLeadTicks + 1);
        TeamBrain one = rig.Driver.Brain(TeamId.Team1);
        if (rig.Driver.News.Alive(TeamId.Team1) < rig.Driver.News.Alive(TeamId.Team2)) Assert.Inconclusive("somebody fell");
        Assert.That((one.Finishing, one.PushLane, one.Claimer.IsNone), Is.EqualTo((true, 1, true)));
        Assert.That(rig.Session.Team1.Any(u => rig.DutyOf(u) == Duty.Contest), Is.False);
        Assert.That(rig.Session.Team2.Any(u => rig.DutyOf(u) == Duty.Contest), Is.True, "the others go for it");
    }

    [Test]
    public void When_the_lane_opens_the_claim_and_the_Gaoler_are_let_go()
    {
        var rig = new Rig(content: TeamBrainTests.EarlyCrown());
        rig.RunTo(rig.Driver.News.CrownSpawnTick == long.MaxValue ? 2 : 0);
        rig.RunTo(rig.Driver.News.CrownSpawnTick + 3);
        TeamBrain one = rig.Driver.Brain(TeamId.Team1);
        Assert.That(one.Claimer.IsNone, Is.False, "somebody has the job");
        for (int tier = 1; tier <= 3; tier++) rig.Fell(TeamId.Team2, 1, tier);
        Assert.That((one.Finishing, one.Claimer), Is.EqualTo((true, UnitId.None)));

        rig = new Rig(content: GaolerPlanTests.EarlyGaoler());
        foreach (Unit u in rig.Session.Team1) global::HollowCrown.Sim.Economy.EconomySystem.GrantExperience(u, global::HollowCrown.Sim.Economy.Progression.TotalExperienceFor(7));
        rig.Step();
        rig.World.Combat.Deal(null, rig.Session.Team2[4], DamageType.True, 1e6f); // ahead, as the Gaoler plan wants
        rig.RunTo(20 * Second + 2);
        one = rig.Driver.Brain(TeamId.Team1);
        Assert.That(one.MonsterPit, Is.GreaterThanOrEqualTo(0));
        for (int tier = 1; tier <= 3; tier++) rig.Fell(TeamId.Team2, 1, tier);
        Assert.That((one.Finishing, one.MonsterPit), Is.EqualTo((true, -1)));
    }

    [Test]
    public void Whoever_is_too_wounded_to_be_told_does_not_go_along()
    {
        Rig rig = Open(BotProfile.Hard);
        Unit wounded = rig.Session.Team1[3]; // of the bottom lane
        Lane own = rig.Driver.News.Lane(2), push = rig.Driver.News.Lane(1);
        wounded.Position = own.Waypoints[2]; // out of the base
        float full = wounded.Stats.Get(StatId.MaxHealth);
        for (int i = 0; i < 20 * Second; i++)
        {
            float over = wounded.Health - 0.48f * full; // above where it goes home, below where it is told to push
            if (over > 0f) rig.World.Combat.Deal(null, wounded, DamageType.True, over);
            rig.Step();
        }
        Assert.That(wounded.IsDead, Is.False);
        Assert.That(rig.DutyOf(wounded), Is.EqualTo(Duty.Lane));
        Assert.That(rig.DutyOf(rig.Session.Team1[2]), Is.EqualTo(Duty.Push));
        Assert.That(Geometry.DistanceToPolyline(wounded.Position, push.Waypoints), Is.GreaterThan(20f), $"it stays on its own lane, at {wounded.Position}");
    }

    [Test]
    public void Bots_of_every_profile_go_together_when_the_lane_is_open([Values(BotTier.Easy, BotTier.Medium, BotTier.Hard)] BotTier tier)
    {
        Rig rig = Open(BotProfile.For(tier));
        rig.RunTo(rig.World.Tick + 50 * Second);
        Lane lane = rig.Driver.News.Lane(1);
        int there = rig.Session.Team1.Count(u => !u.IsDead && Geometry.DistanceToPolyline(u.Position, lane.Waypoints) < 10f);
        Assert.That(there, Is.GreaterThanOrEqualTo(4), string.Join(" ", rig.Session.Team1.Select(u => u.Position)));
    }

    [Test]
    public void Even_on_Bulwarks_nobody_groups()
    {
        var rig = new Rig();
        rig.Fell(TeamId.Team2, 0, 1);
        rig.Fell(TeamId.Team1, 2, 1); // the laning phase is over, but neither is ahead
        foreach (Unit u in rig.Session.Team1.Concat(rig.Session.Team2)) Assert.That(rig.DutyOf(u), Is.EqualTo(Duty.Lane), u.ToString());
        rig.Fell(TeamId.Team2, 0, 2);
        Assert.That(rig.Driver.Brain(TeamId.Team1).PushLane, Is.EqualTo(0), "one ahead: it groups where it is ahead");
        Assert.That(rig.Driver.Brain(TeamId.Team2).PushLane, Is.EqualTo(-1));
    }

    [Test]
    public void A_tie_keeps_the_lane_it_is_pushing_even_against_the_middle()
    {
        var rig = new Rig();
        rig.Step();
        int middle = Enumerable.Range(0, 3).OrderBy(i => Math.Abs(rig.Driver.News.Lane(i).Waypoints.Average(p => p.Y) - 55f)).First();
        int side = middle == 2 ? 1 : 2;
        rig.Fell(TeamId.Team2, side, 1);
        rig.Fell(TeamId.Team2, side, 2);
        rig.Fell(TeamId.Team2, middle, 1);
        Assert.That(rig.Driver.Brain(TeamId.Team1).PushLane, Is.EqualTo(side));
        rig.Fell(TeamId.Team2, middle, 2);
        Assert.That(rig.Driver.Brain(TeamId.Team1).PushLane, Is.EqualTo(side), "two down each: it stays where it is");
    }

    [Test]
    public void The_wounded_stay_out_of_the_push()
    {
        var rig = new Rig();
        Unit wounded = rig.Session.Team1[2];
        rig.Fell(TeamId.Team2, 0, 1);
        wounded.Position = new Vec2(60, 55); // out of the fountain
        rig.World.Combat.Deal(null, wounded, DamageType.True, wounded.Stats.Get(StatId.MaxHealth) * 0.6f);
        rig.Fell(TeamId.Team2, 2, 1);
        Assert.That(rig.DutyOf(wounded), Is.EqualTo(Duty.Lane));
        Assert.That(rig.DutyOf(rig.Session.Team1[0]), Is.EqualTo(Duty.Push));
    }

    [Test]
    public void The_crown_comes_before_the_push()
    {
        var rig = new Rig(content: TeamBrainTests.EarlyCrown()); // the crown at 40 s
        rig.Fell(TeamId.Team2, 0, 1);
        rig.Fell(TeamId.Team2, 2, 1);
        Assert.That(rig.DutyOf(rig.Session.Team1[0]), Is.EqualTo(Duty.Push));
        long gather = rig.Driver.News.CrownSpawnTick - TeamBrain.GatherLeadTicks;
        rig.RunTo(gather + 1);
        Assert.That(rig.Session.Team1.Select(rig.DutyOf).OrderBy(d => d), Is.EqualTo(new[] { Duty.Lane, Duty.Contest, Duty.Contest, Duty.Contest, Duty.Contest }), "the crown first");
        Assert.That(rig.Driver.Brain(TeamId.Team1).PushLane, Is.EqualTo(-1));
        for (int tier = 1; tier <= 3; tier++) rig.Fell(TeamId.Team2, 1, tier);
        Assert.That((rig.Driver.Brain(TeamId.Team1).Finishing, rig.Driver.Brain(TeamId.Team1).Gathering), Is.EqualTo((true, false)), "but not before an open lane");
    }

    [Test]
    public void The_Gaoler_comes_before_the_push()
    {
        var rig = new Rig(content: GaolerPlanTests.EarlyGaoler()); // the Gaoler at 20 s
        foreach (Unit u in rig.Session.Team1.Concat(rig.Session.Team2))
            global::HollowCrown.Sim.Economy.EconomySystem.GrantExperience(u, global::HollowCrown.Sim.Economy.Progression.TotalExperienceFor(7));
        rig.Fell(TeamId.Team2, 0, 1);
        rig.Fell(TeamId.Team2, 2, 1);
        Assert.That(rig.DutyOf(rig.Session.Team1[0]), Is.EqualTo(Duty.Push));
        rig.RunTo(20 * Second + 2);
        Assert.That(rig.Driver.Brain(TeamId.Team1).MonsterPit, Is.GreaterThanOrEqualTo(0));
        Assert.That(rig.Session.Team1.Count(u => rig.DutyOf(u) == Duty.Monster), Is.EqualTo(4), "the Gaoler first");
        Assert.That(rig.Driver.Brain(TeamId.Team1).PushLane, Is.EqualTo(-1));
    }

    [Test]
    public void Grouping_bots_gather_behind_their_front_Levy_on_the_push_lane()
    {
        var rig = new Rig(BotProfile.Hard.Grouping());
        rig.RunTo(60 * Second);
        rig.Fell(TeamId.Team2, 0, 1);
        rig.Fell(TeamId.Team2, 2, 1);
        Lane lane = rig.Driver.News.Lane(rig.Driver.Brain(TeamId.Team1).PushLane);
        rig.RunTo(rig.World.Tick + 40 * Second);
        Vec2[] at = rig.Session.Team1.Where(u => u.IsAlive).Select(u => u.Position).ToArray();
        Assert.That(at.Length, Is.GreaterThanOrEqualTo(4));
        var centre = new Vec2(at.Average(p => p.X), at.Average(p => p.Y));
        foreach (Vec2 p in at) Assert.That(Vec2.Distance(p, centre), Is.LessThan(12f), "together");
        float toLane = Geometry.DistanceToPolyline(centre, lane.Waypoints);
        Assert.That(toLane, Is.LessThan(8f), "on the push lane");
    }

    [Test]
    public void Bots_whose_profile_does_not_group_keep_their_own_lanes()
    {
        var rig = new Rig(BotProfile.Hard);
        rig.RunTo(60 * Second);
        rig.Fell(TeamId.Team2, 0, 1);
        rig.Fell(TeamId.Team2, 2, 1);
        rig.RunTo(rig.World.Tick + 40 * Second);
        Vec2[] at = rig.Session.Team1.Where(u => u.IsAlive).Select(u => u.Position).ToArray();
        float spread = at.Max(p => p.Y) - at.Min(p => p.Y);
        Assert.That(spread, Is.GreaterThan(30f), "still top, middle and bottom");
    }
}
