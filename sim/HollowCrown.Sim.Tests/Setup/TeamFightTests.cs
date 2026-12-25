using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Setup;

/// <summary>M8: the fight that never ends, which the client is measured by (docs/BLUEPRINT.md §11.1 9).</summary>
public class TeamFightTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private static (MatchSession Session, TeamFight Fight, BotDriver Driver) Begin(ulong seed = 1)
    {
        var config = MatchConfig.Standard(5, seed);
        var fight = new TeamFight(Content);
        MatchSession session = MatchFactory.Create(Content, config, fight);
        IBot[] bots = BotMatch.Seat(session, Content, config, (unit, seat, phase) => new UtilityBot(unit, seat, phase, BotProfile.Hard));
        return (session, fight, new BotDriver(session.World, bots));
    }

    [Test]
    public void Everybody_is_grown_and_has_shopped_before_it_begins()
    {
        var (session, fight, driver) = Begin();
        while (session.World.Tick < TeamFight.StartsAt - 1) { driver.Think(); session.Match.Step(); }
        foreach (Unit u in session.Team1.Concat(session.Team2))
        {
            Assert.That(u.Stats.Level, Is.EqualTo(18), u.Archetype);
            Assert.That(u.Abilities[AbilitySlots.Ultimate].Rank, Is.EqualTo(3), u.Archetype);
            Assert.That(Vec2.Distance(u.Position, fight.Middle), Is.GreaterThan(TeamFight.Farthest), "not there yet");
        }
        Assert.That(session.Team1.Concat(session.Team2).Average(u => u.Regalia.Count), Is.GreaterThan(4));
    }

    [Test]
    public void For_a_minute_there_is_always_as_much_to_see()
    {
        var (session, fight, driver) = Begin();
        World world = session.World;
        while (world.Tick < TeamFight.StartsAt) { driver.Think(); session.Match.Step(); }
        var there = new List<int>();
        var levies = new List<int>();
        int casts = 0, ultimates = 0, shots = 0;
        var seen = new HashSet<(UnitId, long)>();
        for (int t = 0; t < 60 * 30; t++)
        {
            driver.Think();
            session.Match.Step();
            var near = new List<Unit>();
            foreach (Unit u in world.Units) if (!u.IsDead && Vec2.Distance(u.Position, fight.Middle) <= TeamFight.Farthest + 1f) near.Add(u);
            there.Add(near.Count(u => u.Role == UnitRole.Claimant));
            levies.Add(near.Count(u => u.Role == UnitRole.Expendable));
            shots = Math.Max(shots, world.Projectiles.Count);
            foreach (Unit u in session.Team1.Concat(session.Team2))
                if (u.Act.Kind == UnitActKind.Cast && seen.Add((u.Id, u.Act.BeganAtTick)))
                {
                    casts++;
                    if (u.Act.Slot == AbilitySlots.Ultimate) ultimates++;
                }
        }
        TestContext.Out.WriteLine($"Claimants {there.Min()} to {there.Max()}, mean {there.Average():0.0}; Levies {levies.Min()} to {levies.Max()}, mean {levies.Average():0.0}; {casts} casts, {ultimates} ultimates; at most {shots} shots in the air; {world.Result}");
        Assert.That(there.Average(), Is.GreaterThan(9));
        Assert.That(levies.Skip(150).Average(), Is.GreaterThan(12));
        Assert.That((casts > 200, ultimates > 30), Is.EqualTo((true, true)));
        Assert.That(world.IsOver, Is.False);
    }

    [Test]
    public void Whoever_falls_is_back_in_the_fight_at_once()
    {
        var (session, fight, driver) = Begin();
        while (session.World.Tick < TeamFight.StartsAt) { driver.Think(); session.Match.Step(); }
        Unit fallen = session.Team2[3];
        session.World.Combat.Deal(null, fallen, global::HollowCrown.Sim.Combat.DamageType.True, 1e6f);
        Assert.That(fallen.IsDead, Is.True);
        for (int i = 0; i < 3; i++) session.Match.Step();
        Assert.That(fallen.IsDead, Is.False);
        Assert.That(Vec2.Distance(fallen.Position, fight.Middle), Is.LessThan(TeamFight.Farthest));
    }

    [Test]
    public void A_server_told_to_plays_it_and_never_records_it()
    {
        foreach (bool asked in new[] { true, false })
        {
            var server = new MatchServer(Content, MatchConfig.Standard(1, 3), new global::HollowCrown.Sim.Tests.Server.MatchServerTests.MemoryTransport(), new ServerOptions { Bots = null, RecordReplay = true, Fight = asked });
            server.Tick();
            server.Tick();
            Assert.That((server.Session.Team1[0].Stats.Level, server.Recording == null), Is.EqualTo((asked ? 18 : 1, asked)));
        }
    }

    [Test]
    public void The_server_plays_it_when_asked_and_records_nothing_of_it()
    {
        Assert.That(Program.MatchOptions(Program.Parse(Array.Empty<string>())).Fight, Is.False);
        Assert.That(Program.MatchOptions(Program.Parse(new[] { "--fight" })).Fight, Is.True);
        Assert.Throws<ArgumentException>(() => Program.Parse(new[] { "--fight", "--replay", "a.hcr" }));
    }
}
