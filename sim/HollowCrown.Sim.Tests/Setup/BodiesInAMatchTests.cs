using System;
using System.Linq;
using HollowCrown.Harness;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Setup;

/// <summary>Two bodies in a whole match: one person to everything that counts persons.</summary>
public class BodiesInAMatchTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private static MatchSession Session(string foe = "claimant.quill")
    {
        MatchConfig config = MatchConfig.Standard(1, 5);
        (config.Team1, config.Team2) = (new[] { "claimant.odo" }, new[] { foe });
        return MatchFactory.Create(Content, config);
    }

    private static void Step(MatchSession s, int ticks) { for (int i = 0; i < ticks; i++) s.Match.Step(); }

    [Test]
    public void They_earn_as_one()
    {
        MatchSession s = Session();
        Unit me = s.Team1[0], fen = me.BodyAt(1)!, foe = s.Team2[0];
        Step(s, 90 * SimInfo.TicksPerSecond);
        Assert.That((fen.Gold, me.Gold, me.Stats.Level), Is.EqualTo((foe.Gold, foe.Gold, foe.Stats.Level)), "what comes of itself comes once");
        Unit wolf = s.World.Units.Spawn(TeamId.Neutral, new Vec2(60f, 60f), 0.4f);
        (wolf.GoldBounty, wolf.ExperienceBounty) = (50, 60);
        wolf.Stats.SetBase(Sim.Stats.StatId.MaxHealth, 10);
        wolf.RestoreFullHealth();
        (me.Position, fen.Position) = (new Vec2(56f, 60f), new Vec2(61f, 60f));
        int gold = me.Gold;
        float xp = me.Experience;
        s.World.Combat.Deal(fen, wolf, DamageType.True, 100f);
        Step(s, 1);
        Assert.That((me.Gold - gold, me.Experience - xp), Is.EqualTo((50, 60f)), "Fen's blow is his player's");
    }

    [TestCase(true, true)]
    [TestCase(false, true)]
    [TestCase(false, false)]
    public void Experience_is_theirs_if_Fen_strikes_from_anywhere_or_stands_near(bool strikes, bool near)
    {
        MatchSession s = Session();
        Unit me = s.Team1[0], fen = me.BodyAt(1)!, foe = s.Team2[0];
        Step(s, 3);
        Unit fallen = s.World.Units.Spawn(TeamId.Team2, new Vec2(100f, 64f), 0.4f);
        fallen.ExperienceBounty = 60;
        fallen.Role = UnitRole.Expendable;
        fallen.Stats.SetBase(Sim.Stats.StatId.MaxHealth, 10);
        fallen.RestoreFullHealth();
        float far = Progression.ExperienceShareRange + 3f;
        (me.Position, fen.Position) = (new Vec2(100f - far, 64f), new Vec2(100f - far + (strikes || !near ? 0f : 6f), 64f));
        Unit mate = s.World.Units.Spawn(TeamId.Team1, new Vec2(100f, 64f), 0.4f);
        float xp = me.Experience;
        s.World.Combat.Deal(strikes ? fen : mate, fallen, DamageType.True, 100f);
        Step(s, 1);
        Assert.That(me.Experience - xp, Is.EqualTo(strikes || near ? 60f : 0f));
    }

    [Test]
    public void At_the_fountain_each_mends_who_stands_in_it()
    {
        MatchSession one = Session(foe: "claimant.odo");
        Unit both = one.Team1[0], alone = one.Team2[0];
        Step(one, 5);
        alone.BodyAt(1)!.Position = alone.Position + (new Vec2(115f, 64f) - alone.Position).Normalized * 8.5f; // Fen outside
        foreach (Unit u in new[] { both, both.BodyAt(1)!, alone, alone.BodyAt(1)! }) one.World.Combat.Deal(null, u, DamageType.True, 300f);
        both.AddResource(-200f);
        alone.AddResource(-200f);
        Step(one, 40);
        Unit within = both.BodyAt(1)!, without = alone.BodyAt(1)!;
        Assert.That(both.Health, Is.GreaterThan(both.MaxHealth - 300f + 10f));
        Assert.That(both.Health, Is.EqualTo(alone.Health).Within(0.01f));
        Assert.That(within.Health, Is.GreaterThan(within.MaxHealth - 300f + 10f));
        Assert.That(without.Health, Is.LessThan(without.MaxHealth - 300f + 5f), "it mends by itself, and no more");
        Assert.That(both.Resource, Is.EqualTo(alone.Resource).Within(0.01f), "one mana, filled once");
    }

    [Test]
    public void Going_home_Odo_takes_Fen_with_him_and_a_blow_on_Fen_stops_it()
    {
        MatchSession s = Session();
        Unit me = s.Team1[0], fen = me.BodyAt(1)!;
        Vec2 home = me.Position;
        (me.Position, fen.Position) = (new Vec2(100f, 64f), new Vec2(103f, 64f));
        Step(s, 3);
        s.World.Commands.Enqueue(Command.Recall(me.Id));
        Step(s, 60);
        Assert.That(me.RecallStartTick > 0, Is.True);
        s.World.Combat.Deal(s.Team2[0], fen, DamageType.True, 5f);
        Step(s, 2);
        Assert.That(me.RecallStartTick > 0, Is.False, "one health, one blow");
        s.World.Commands.Enqueue(Command.Recall(me.Id));
        Step(s, 12 * SimInfo.TicksPerSecond);
        Assert.That((Vec2.Distance(me.Position, home) < 1f, Vec2.Distance(fen.Position, home) < 4f), Is.EqualTo((true, true)));
    }

    [Test]
    public void Through_a_passage_goes_who_stands_at_its_door_and_the_other_after_him()
    {
        MatchSession s = Session();
        Unit me = s.Team1[0], fen = me.BodyAt(1)!;
        Sim.Maps.Passage way = s.World.Passages.First(p => p.Team == TeamId.Team1);
        me.Position = way.Door;
        fen.Position = way.Door + (new Vec2(115f, 64f) - way.Door).Normalized * 3f;
        for (int i = 0; i < 10 * SimInfo.TicksPerSecond && Vec2.Distance(me.Position, way.Exit) > 1f; i++) Step(s, 1);
        Assert.That(Vec2.Distance(me.Position, way.Exit), Is.LessThan(1f));
        Step(s, 5);
        Assert.That(Vec2.Distance(fen.Position, me.Position), Is.LessThan(3f));
    }

    /// <summary>Bots play them against others for a quarter of an hour: they saw, they surround, and nobody is counted twice.</summary>
    [Test]
    public void Bots_play_them_and_the_score_knows_ten_players()
    {
        MatchConfig config = MatchConfig.Standard(5, 21);
        string[] team = config.Team1.ToArray();
        int seat = Array.FindIndex(team, id => Content.Claimants.Get(id).Role == Content.Claimants.Get("claimant.odo").Role);
        team[seat] = "claimant.odo";
        config.Team1 = team;
        MatchSession s = MatchFactory.Create(Content, config);
        var driver = new BotDriver(s.World, BotMatch.Utilities(s, Content, config));
        Unit me = s.Team1[seat], fen = me.BodyAt(1)!;
        int around = 0, sawn = 0, left = 0;
        long ready = 0;
        while (s.World.Tick < 15 * 1800 && !s.World.IsOver)
        {
            driver.Think();
            s.Match.Step();
            Assert.That(fen.IsDead, Is.EqualTo(me.IsDead));
            left = !me.IsDead && Vec2.Distance(me.Position, fen.Position) > BodySystem.LeftBehind * me.BodyReach + 0.2f ? left + 1 : 0;
            if (left > 1) Assert.Fail( // for one tick Odo is home, and Fen not yet
                $"tick {s.World.Tick}: {Vec2.Distance(me.Position, fen.Position)} m apart");
            if (me.Abilities[0].ReadyAtTick > ready && ready > 0) sawn++;
            ready = Math.Max(1, me.Abilities[0].ReadyAtTick);
            if (Vec2.Distance(me.Position, fen.Position) is > 2f and < 6f) around++;
        }
        TestContext.Progress.WriteLine($"sawn {sawn}, around {around}, {s.World.Score.Kills(seat)}/{s.World.Score.Deaths(seat)}/{s.World.Score.Assists(seat)}");
        Assert.That((sawn > 15, around > 300, me.Stats.Level >= 6), Is.EqualTo((true, true, true)), $"sawn {sawn}, around {around}, level {me.Stats.Level}");
        int kills = Enumerable.Range(0, 5).Sum(i => s.World.Score.Kills(i)), fallen = Enumerable.Range(5, 5).Sum(i => s.World.Score.Deaths(i));
        Assert.That(kills, Is.LessThanOrEqualTo(fallen), "no fall is two");
        Assert.That(s.World.Commands.Rejected, Is.LessThan(s.World.Tick / 12), "blows at Levies that fell meanwhile, two a second between ten bots");
    }
}
