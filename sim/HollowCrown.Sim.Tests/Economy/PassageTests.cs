using System;
using System.IO;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Economy;

/// <summary>The third playtest: "not that long of a walk, or make a portal". The servants' passages (docs/BLUEPRINT.md §13).</summary>
public class PassageTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly int Wait = (int)SimInfo.SecondsToTicks(Content.Economy.PassageSeconds);

    private sealed class Rig
    {
        public readonly MatchSession Session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        public readonly OwnHud Hud = new OwnHud(Content, Wire);
        private readonly Snapshot _snapshot = new Snapshot();
        public Unit Me => Session.Team1[0];
        public Unit Foe => Session.Team2[0];
        public Passage Way(TeamId team, string lane = "moat") => Content.Map.Passages.Single(p => p.Team == team && p.Lane == lane);
        public Unit Keeper(Passage p)
        {
            foreach (Unit u in Session.World.Units) if (u.Brain.Kind == BrainKind.Bulwark && p.IsKeptBy(u.Team, u.Brain.Lane?.Id, u.Brain.Tier)) return u;
            throw new InvalidOperationException();
        }

        public void Step(int ticks = 1)
        {
            for (int i = 0; i < ticks; i++)
            {
                Session.Match.Step();
                _snapshot.Capture(Session.World, Me.Team, Wire);
                Assert.That(Hud.Update(_snapshot, Me.Id), Is.True);
            }
        }
    }

    /// <summary>Its keeper falls, and before it the one in front, or it could not be hurt.</summary>
    private static void Shut(MatchSession session, Passage way)
    {
        for (int tier = 1; tier <= Passage.KeeperTier; tier++)
        {
            foreach (Unit u in session.World.Units)
                if (u.Brain.Kind == BrainKind.Bulwark && u.Team == way.Team && u.Brain.Lane?.Id == way.Lane && u.Brain.Tier == tier) session.World.Combat.Deal(null, u, DamageType.True, 1e6f);
            session.Match.Step();
            session.Match.Step();
        }
    }

    [TestCase("moat")]
    [TestCase("orchard")]
    public void Who_stands_at_the_door_comes_out_beside_the_Bulwark(string lane)
    {
        var rig = new Rig();
        Passage way = rig.Way(TeamId.Team1, lane);
        rig.Me.Position = way.Door + new Vec2(1.5f, 0f);
        rig.Step(Wait - 1);
        Assert.That(rig.Me.Position, Is.EqualTo(way.Door + new Vec2(1.5f, 0f)));
        Assert.That((rig.Hud.Channel, rig.Hud.ChannelShare), Is.EqualTo((HudChannel.Passage, (Wait - 1) / (float)Wait)));
        rig.Step();
        Assert.That(Vec2.Distance(rig.Me.Position, way.Exit), Is.LessThan(0.01f));
        Assert.That((rig.Hud.Channel, rig.Me.DoorSinceTick), Is.EqualTo((HudChannel.None, 0L)));
        Assert.That(Vec2.Distance(way.Exit, rig.Keeper(way).Position), Is.LessThan(rig.Keeper(way).Stats.Get(StatId.AttackRange)), "it watches over whoever comes out");
        rig.Step(3 * Wait);
        Assert.That(Vec2.Distance(rig.Me.Position, way.Exit), Is.LessThan(0.01f), "there is no way back in");
    }

    [Test]
    public void Whoever_walks_by_is_not_taken()
    {
        var rig = new Rig();
        Passage way = rig.Way(TeamId.Team1);
        rig.Me.Position = way.Door - new Vec2(0f, 4f);
        rig.Session.World.Commands.Enqueue(Command.Move(rig.Me.Id, way.Door + new Vec2(0f, 4f)));
        bool at = false;
        for (int i = 0; i < 120; i++)
        {
            rig.Step();
            at |= way.IsAtDoor(rig.Me.Position);
        }
        Assert.That(at, Is.True);
        Assert.That(Vec2.Distance(rig.Me.Position, way.Door), Is.EqualTo(4f).Within(0.5f));
    }

    [Test]
    public void A_blow_a_stun_and_death_make_him_begin_again()
    {
        var rig = new Rig();
        Passage way = rig.Way(TeamId.Team1);
        rig.Me.Position = way.Door;
        rig.Step(Wait - 5);
        rig.Session.World.Combat.Deal(rig.Foe, rig.Me, DamageType.True, 1f);
        rig.Step(Wait - 2);
        Assert.That(rig.Me.Position, Is.EqualTo(way.Door), "hurt: from the beginning");
        Assert.That(rig.Hud.ChannelShare, Is.InRange(0.9f, 0.99f), "and the bar says so");
        rig.Me.Statuses.Add(StatusKind.Stun, default, rig.Foe.Id, rig.Session.World.Tick, 10, 0f);
        rig.Step(5);
        Assert.That((rig.Me.Position, rig.Me.DoorSinceTick, rig.Hud.Channel), Is.EqualTo((way.Door, 0L, HudChannel.None)));
        rig.Step(Wait + 8);
        Assert.That(rig.Me.Position, Is.EqualTo(way.Exit));

        rig.Me.Position = way.Door;
        rig.Step(3);
        rig.Session.World.Combat.Deal(rig.Foe, rig.Me, DamageType.True, 1e6f);
        rig.Step(Wait + 3);
        Assert.That(rig.Me.Position, Is.Not.EqualTo(way.Exit));
    }

    [Test]
    public void It_is_for_ones_own_side_and_shut_once_its_keeper_has_fallen()
    {
        var rig = new Rig();
        Passage theirs = rig.Way(TeamId.Team2), way = rig.Way(TeamId.Team1), other = rig.Way(TeamId.Team1, "orchard");
        rig.Me.Stats.SetBase(StatId.MaxHealth, 1e6f);
        rig.Me.RestoreFullHealth();
        rig.Me.Position = theirs.Door;
        rig.Step(2 * Wait);
        Assert.That(Vec2.Distance(rig.Me.Position, theirs.Door), Is.LessThan(1f), "the enemy's door stays shut to him");
        Assert.That(rig.Hud.Channel, Is.EqualTo(HudChannel.None), "and nothing says otherwise");

        Unit levy = rig.Session.World.Units.Spawn(TeamId.Team1, other.Door, 0.4f);
        levy.Stats.SetBase(StatId.MaxHealth, 100);
        levy.RestoreFullHealth();
        Shut(rig.Session, way);
        rig.Me.Position = way.Door;
        rig.Step(2 * Wait);
        Assert.That((rig.Me.Position, rig.Hud.Channel), Is.EqualTo((way.Door, HudChannel.None)), "shut");
        Assert.That(levy.Position, Is.EqualTo(other.Door), "nor is it for Levies");
        rig.Me.Position = other.Door + new Vec2(0f, 1f);
        rig.Step(Wait);
        Assert.That(Vec2.Distance(rig.Me.Position, other.Exit), Is.LessThan(0.01f), "the other is still open");
    }

    [Test]
    public void An_order_from_before_does_not_send_him_back()
    {
        var rig = new Rig();
        Passage way = rig.Way(TeamId.Team1);
        rig.Me.Stats.SetBase(StatId.MoveSpeed, 0f);
        rig.Me.Position = way.Door;
        rig.Session.World.Commands.Enqueue(Command.Move(rig.Me.Id, way.Door - new Vec2(0f, 5f)));
        rig.Step(3);
        Assume.That(rig.Me.Order.Type, Is.EqualTo(OrderType.Move));
        rig.Step(Wait);
        Assert.That((Vec2.Distance(rig.Me.Position, way.Exit) < 0.01f, rig.Me.Order.Type), Is.EqualTo((true, OrderType.None)));
    }

    [Test]
    public void How_long_he_has_stood_there_is_part_of_the_match_and_of_nobody_else()
    {
        var rig = new Rig();
        rig.Me.Position = rig.Way(TeamId.Team1).Door;
        rig.Step(3);
        Unit me = rig.Me;
        Assume.That(me.DoorSinceTick, Is.GreaterThan(0));
        ulong before = new StateHasher().Hash(rig.Session.World);
        typeof(Unit).GetProperty(nameof(Unit.DoorSinceTick))!.SetValue(me, me.DoorSinceTick + 1);
        Assert.That(new StateHasher().Hash(rig.Session.World), Is.Not.EqualTo(before), "two worlds that go on differently hash differently");

        rig.Session.World.Units.Despawn(me.Id);
        Unit next = rig.Session.World.Units.Spawn(TeamId.Team1, new Vec2(30f, 64f), 0.4f);
        for (int i = 0; i < 1000 && !ReferenceEquals(next, me); i++) next = rig.Session.World.Units.Spawn(TeamId.Team1, new Vec2(30f, 64f), 0.4f);
        Assume.That(next, Is.SameAs(me), "the same place in the pool");
        Assert.That(next.DoorSinceTick, Is.Zero);
    }

    private sealed class Once : IBot
    {
        public Action<BotContext> Run = _ => { };
        public Once(UnitId unit) { Unit = unit; }
        public UnitId Unit { get; }
        public int ReactionTicks => 0;
        public void Think(BotContext context) => Run(context);
    }

    [Test]
    public void Bots_take_it_when_it_is_the_shorter_way_and_know_when_it_is_shut()
    {
        var (session, _) = BotMatchTests.Seat(1, seed: 3);
        Unit me = session.Team1[0];
        Passage way = Content.Map.Passages.Single(p => p.Team == TeamId.Team1 && p.Lane == "moat");
        var bot = new Once(me.Id);
        var driver = new BotDriver(session.World, new IBot[] { bot });
        Vec2 Goal(Vec2 from, Vec2 to)
        {
            me.Position = from;
            me.Order = UnitOrder.None;
            bot.Run = c => BotSkills.Travel(c, to);
            session.Match.Step();
            driver.Think();
            session.Match.Step();
            return me.Order.Point;
        }
        Vec2 home = Content.Map.Spawns.Single(s => s.Team == TeamId.Team1).Position, front = new Vec2(110f, 156f), middle = new Vec2(110f, 64f);
        Assert.That(Goal(home, front), Is.EqualTo(way.Door));
        Assert.That(Goal(home, middle), Is.EqualTo(middle), "straight on is shorter");
        Assert.That(Goal(way.Exit, front), Is.EqualTo(front), "he is there already");
        Passage theirs = Content.Map.Passages.Single(p => p.Team == TeamId.Team2 && p.Lane == "moat");
        Assert.That(Goal(theirs.Door - new Vec2(4f, 0f), theirs.Exit), Is.EqualTo(theirs.Exit), "the enemy's is not for him");
        Shut(session, way);
        Assert.That(Goal(home, front), Is.EqualTo(front), "shut");
    }

    // ---------------- The map's side ----------------

    private static string Court()
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "content/maps/hollow_court.json"))) dir = dir.Parent;
        return File.ReadAllText(Path.Combine(dir.FullName, "content/maps/hollow_court.json"));
    }

    [TestCase("\"door\": [7, 73]", "\"door\": [7, 90]", "is not walkable")]
    [TestCase("\"door\": [7, 73]", "\"door\": [5, 65]", "in a fountain")]
    [TestCase("\"door\": [7, 73]", "\"door\": [8, 73]", "no mirrored passage")]
    [TestCase("\"exit\": [52, 29.7]", "\"exit\": [40, 36]", "no Bulwark of tier 2 keeps it")]
    [TestCase("\"exit\": [52, 29.7]", "\"exit\": [40, 22]", "is not walkable")]
    [TestCase("\"lane\": \"orchard\", \"door\": [7", "\"lane\": \"garden\", \"door\": [7", "no Bulwark of tier 2 keeps it")]
    public void A_passage_that_cannot_work_is_refused(string from, string to, string why)
    {
        string court = Court();
        Assert.That(court, Does.Contain(from));
        Assert.That(MapLoader.Load(court).Passages, Has.Count.EqualTo(4));
        var e = Assert.Throws<ContentException>(() => MapLoader.Load(court.Replace(from, to)))!;
        Assert.That(string.Join("\n", e.Errors), Does.Contain(why));
    }

    [Test]
    public void Its_keeper_is_found_among_the_Bulwarks_as_the_news_lists_them()
    {
        MatchSession session = new Rig().Session;
        var news = new MatchNews();
        news.Update(session.World);
        foreach (Passage p in Content.Map.Passages)
        {
            BulwarkNews keeper = news.Bulwark(Content.Map.KeeperOf(p));
            Assert.That((keeper.Team, keeper.Lane!.Id, keeper.Tier), Is.EqualTo((p.Team, p.Lane, 2)));
        }
        Assert.That(Content.Map.KeeperOf(new Passage(TeamId.Team1, "nowhere", Vec2.Zero, Vec2.Zero)), Is.EqualTo(-1));
    }
}
