using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>What bots make of the keep round the Throne: the fountain that burns, the knight in the gate, and where the roads leave the base.</summary>
public class BotKeepTests
{
    private MatchSession _session = null!;
    private BotDriver _driver = null!;
    private readonly List<LaneSeat> _seats = new();

    [SetUp]
    public void SetUp()
    {
        MatchConfig config = MatchConfig.Standard(1, 3);
        _session = MatchFactory.Create(MatchFactoryTests.Content(), config);
        _seats.Clear();
        IBot[] bots = BotMatch.Seat(_session, MatchFactoryTests.Content(), config, (u, seat, phase) =>
        {
            _seats.Add(seat);
            return u.Team == TeamId.Team1 ? new UtilityBot(u, seat, phase, BotProfile.Hard) : null!;
        }).Where(b => b != null).ToArray();
        _driver = new BotDriver(_session.World, bots);
    }

    private static Vec2 Fountain(TeamId team) => MatchFactoryTests.Content().Map.Spawns.Single(s => s.Team == team).Position;

    private void Step()
    {
        _driver.Think();
        _session.Match.Step();
    }

    /// <summary>Whether the bot of Team 1 goes for a wounded enemy who stands still at <paramref name="at"/>, 5.5 m from it.</summary>
    private bool GoesFor(Vec2 at)
    {
        Unit bot = _session.Team1[0], foe = _session.Team2[0];
        for (int tier = 1; tier <= 4; tier++) // so that nothing but the fountain keeps it away
        {
            foreach (Unit u in _session.World.Units)
                if (u.Team == TeamId.Team2 && (u.Brain.Kind == BrainKind.Bulwark && u.Brain.Tier == tier || tier == 4 && u.Brain.Kind == BrainKind.Knight)) _session.World.Combat.Deal(null, u, DamageType.True, 1e7f);
            _session.Match.Step();
        }
        bot.Position = at + new Vec2(0f, -5.5f);
        for (int t = 0; t < 60; t++)
        {
            foe.Position = at;
            foe.RestoreFullHealth();
            _session.World.Combat.Deal(null, foe, DamageType.True, foe.MaxHealth * 0.7f);
            bot.RestoreFullHealth();
            Step();
            if (bot.Order.Type == OrderType.Attack && bot.Order.Target == foe.Id) return true;
        }
        return false;
    }

    [Test]
    public void Nobody_is_followed_into_the_enemy_s_fountain()
    {
        LaneSeat red = _seats[0], blue = _seats[1];
        Vec2 theirs = Fountain(TeamId.Team2), ours = Fountain(TeamId.Team1);
        Assert.That((red.Burns(theirs), red.Burns(theirs + new Vec2(0f, 4.4f)), red.Burns(theirs + new Vec2(0f, 4.6f)), red.Burns(ours)), Is.EqualTo((true, true, false, false)));
        Assert.That((blue.Burns(ours), blue.Burns(theirs)), Is.EqualTo((true, false)), "each side for itself");
        Assert.That(GoesFor(theirs), Is.False);
        SetUp();
        Assert.That(GoesFor(theirs + new Vec2(0f, -9f)), Is.True, "beside it they are fair game");
    }

    [Test]
    public void The_place_to_gather_on_a_road_is_out_of_the_base()
    {
        foreach (LaneSeat seat in _seats)
            foreach (Lane lane in MatchFactoryTests.Content().Map.Lanes)
            {
                Vec2 at = seat.Outside(lane);
                Assert.That(Vec2.Distance(at, seat.Fountain), Is.GreaterThanOrEqualTo(LaneSeat.BaseReach), lane.Id);
                Assert.That(Vec2.Distance(at, seat.Fountain), Is.LessThanOrEqualTo(Vec2.Distance(at, Fountain(seat == _seats[0] ? TeamId.Team2 : TeamId.Team1)) + 0.01f), lane.Id + ": not past the middle");
            }
    }
}
