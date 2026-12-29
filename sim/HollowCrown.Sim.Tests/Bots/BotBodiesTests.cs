using System;
using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>What a bot does with a second body: it stands behind whom the first strikes at.</summary>
public class BotBodiesTests
{
    private sealed class Surrounds : IBot
    {
        private readonly UnitId _foe;
        public Surrounds(UnitId unit, UnitId foe) => (Unit, _foe) = (unit, foe);
        public UnitId Unit { get; }
        public int ReactionTicks => 0;
        public void Think(BotContext context)
        {
            for (int i = 0; i < context.Perception.Count; i++)
                if (context.Perception[i].Id == _foe) BotBodies.Surround(context, context.Me, context.Perception[i]);
        }
    }

    [TestCase(3f, OrderType.Move)]
    [TestCase(4.8f, OrderType.Move)]
    [TestCase(5.4f, OrderType.None)]
    public void Fen_goes_round_only_once_Odo_has_come_to_the_fight(float away, OrderType told)
    {
        MatchConfig config = MatchConfig.Standard(1, 4);
        (config.Team1, config.Team2) = (new[] { "claimant.odo" }, new[] { "claimant.grael" });
        MatchSession s = MatchFactory.Create(MatchFactoryTests.Content(), config);
        Unit odo = s.Team1[0], fen = odo.BodyAt(1)!, foe = s.Team2[0];
        odo.Position = MatchFactoryTests.Content().Map.Objectives.Single(o => o.Kind == ObjectiveKind.Crown).Position;
        fen.Position = odo.Position + new Vec2(0f, 1f);
        foe.Position = odo.Position + new Vec2(away, 0f);
        var driver = new BotDriver(s.World, new IBot[] { new Surrounds(odo.Id, foe.Id) });
        for (int i = 0; i < 12 && fen.Order.Type == OrderType.None; i++)
        {
            driver.Think();
            s.Match.Step();
        }
        Assert.That((fen.Order.Type, odo.Order.Type), Is.EqualTo((told, OrderType.None)));
        if (told == OrderType.Move) Assert.That(Vec2.Distance(fen.Order.Point, foe.Position + new Vec2(foe.Radius + BotBodies.Behind, 0f)), Is.LessThan(0.1f), "beyond the foe");
    }

    [TestCase(1f)]
    [TestCase(-1f)]
    public void The_Dukes_other_two_go_to_either_side_each_to_its_own(float side)
    {
        MatchConfig config = MatchConfig.Standard(1, 4);
        (config.Team1, config.Team2) = (new[] { "claimant.duke" }, new[] { "claimant.grael" });
        MatchSession s = MatchFactory.Create(MatchFactoryTests.Content(), config);
        Unit head = s.Team1[0], belly = head.BodyAt(1)!, boots = head.BodyAt(2)!, foe = s.Team2[0];
        head.Position = MatchFactoryTests.Content().Map.Objectives.Single(o => o.Kind == ObjectiveKind.Crown).Position;
        (belly.Position, boots.Position) = (head.Position + new Vec2(0f, side), head.Position + new Vec2(0f, -side));
        foe.Position = head.Position + new Vec2(3f, 0f);
        var driver = new BotDriver(s.World, new IBot[] { new Surrounds(head.Id, foe.Id) });
        for (int i = 0; i < 12 && boots.Order.Type == OrderType.None; i++)
        {
            driver.Think();
            s.Match.Step();
        }
        float off = foe.Radius + BotBodies.Behind;
        Assert.That(Vec2.Distance(belly.Order.Point, foe.Position + new Vec2(0.5f, 0.8660254f * side) * off), Is.LessThan(0.1f));
        Assert.That(Vec2.Distance(boots.Order.Point, foe.Position + new Vec2(0.5f, -0.8660254f * side) * off), Is.LessThan(0.1f));
        for (int i = 0; i < 90; i++)
        {
            driver.Think();
            s.Match.Step();
        }
        Assert.That((belly.Order.Type, boots.Order.Type, belly.Order.Target), Is.EqualTo((OrderType.Attack, OrderType.Attack, foe.Id)));
    }

    [TestCase(3f, 0f, true)]
    [TestCase(3f, 0.4f, true)]
    [TestCase(3f, 0.6f, false)]
    [TestCase(-0.3f, 0f, false)]
    [TestCase(6.3f, 0f, false)]
    public void Between_them_is_on_the_line_and_past_neither_end(float x, float y, bool between)
    {
        var target = new Sighting(new UnitId(3, 1), TeamId.Team2, UnitRole.Claimant, BrainKind.None, null, new Vec2(x, y), 0.5f, 1f, 1f, 1f, false, 1, true, 0);
        Assert.That(BotBodies.IsBetween(Vec2.Zero, new Vec2(6f, 0f), in target), Is.EqualTo(between));
    }
}
