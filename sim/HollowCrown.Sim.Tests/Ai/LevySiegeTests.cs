using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Ai;

/// <summary>The owner, 2026-12-24: "the lane creatures should always have a target that can be hit; if the Throne is not to be had, the closest Bulwark".</summary>
public class LevySiegeTests
{
    private MatchSession _session = null!;

    [SetUp]
    public void SetUp() => _session = MatchFactory.Create(MatchFactoryTests.Content(), MatchConfig.Standard(1, 3));

    private Unit[] Structures(Func<Unit, bool> which) =>
        All().Where(u => u.Role == UnitRole.Structure && u.Team == TeamId.Team2 && which(u)).ToArray();

    private List<Unit> All()
    {
        var all = new List<Unit>();
        foreach (Unit u in _session.World.Units) all.Add(u);
        return all;
    }

    private void Fell(Unit u)
    {
        _session.World.Combat.Deal(null, u, DamageType.True, 1e7f);
        _session.Match.Step();
        Assume.That(u.IsDead, Is.True);
    }

    [TestCase("moat")]
    [TestCase("orchard")]
    [TestCase("kings_road")]
    public void With_one_guard_down_a_wave_goes_for_the_other_and_then_for_the_Throne(string lane)
    {
        foreach (Unit b in Structures(u => u.Brain.Lane?.Id == lane).OrderBy(u => u.Brain.Tier)) Fell(b);
        Unit[] guards = Structures(u => u.Brain.Kind == BrainKind.Bulwark && u.Brain.Lane == null);
        Unit throne = Structures(u => u.Brain.Kind == BrainKind.Throne).Single();
        Assume.That(guards, Has.Length.EqualTo(2));
        // The one at this lane's end falls first (either, for the lane in the middle).
        Unit first = guards.OrderBy(g => Vec2.Distance(g.Position, End(lane))).First(), second = guards.Single(g => g != first);
        Fell(first);
        Assert.That(StruckBy(second, lane), Is.True, "the other guard, wherever it stands");
        Fell(second);
        Assert.That(StruckBy(throne, lane), Is.True, "nothing is left before the Throne");
        foreach (Unit u in All())
            if (u.Brain.Kind == BrainKind.Levy && !u.IsDead && u.Team == TeamId.Team1 && Vec2.Distance(u.Position, throne.Position) < 12f)
                Assert.That(u.Order.Type, Is.Not.EqualTo(OrderType.None), "nobody stands about");
    }

    /// <summary>A Levy of the moat's wave set down in the enemy's base, far from its lane, with every Bulwark of that lane down.</summary>
    private Unit InTheBase(Vec2 at)
    {
        foreach (Unit b in Structures(u => u.Brain.Lane?.Id == "moat").OrderBy(u => u.Brain.Tier)) Fell(b);
        Unit? levy = null;
        while (levy == null)
        {
            _session.Match.Step();
            levy = All().FirstOrDefault(u => u.Brain.Kind == BrainKind.Levy && u.Team == TeamId.Team1 && u.Brain.Lane?.Id == "moat");
        }
        levy.Position = at;
        levy.Order = UnitOrder.None;
        levy.Stats.SetBase(StatId.MaxHealth, 1e6f);
        levy.RestoreFullHealth();
        return levy;
    }

    [Test]
    public void In_the_base_it_turns_on_a_defender_however_far_from_its_lane()
    {
        var by = new Vec2(209f, 58f);
        Unit levy = InTheBase(by), foe = _session.Team2[0];
        for (int t = 0; t < 40; t++)
        {
            (levy.Position, foe.Position) = (by, by + new Vec2(-1.5f, 0f));
            StepWithoutTheirWaves();
            if (levy.Order.Type == OrderType.Attack && levy.Order.Target == foe.Id) Assert.Pass();
        }
        Assert.Fail($"{levy.Order.Type} {levy.Order.Target}");
    }

    [Test]
    public void On_the_way_to_a_guard_that_falls_it_turns_to_the_other_at_once()
    {
        Unit levy = InTheBase(new Vec2(210f, 68f));
        Unit[] guards = Structures(u => u.Brain.Kind == BrainKind.Bulwark && u.Brain.Lane == null);
        _session.Team2[0].Position = new Vec2(110f, 64f);
        levy.Stats.SetBase(StatId.MoveSpeed, 0f); // it goes nowhere: only where it means to go counts
        for (int t = 0; t < 2 * LevySystem.ScanTicks; t++) StepWithoutTheirWaves();
        Unit first = guards.Single(g => levy.Order.Type == OrderType.Move && levy.Order.Point == g.Position), other = guards.Single(g => g != first);
        Fell(first);
        for (int t = 0; t < 2 * LevySystem.ScanTicks; t++) StepWithoutTheirWaves();
        Assert.That((levy.Order.Type, levy.Order.Point), Is.EqualTo((OrderType.Move, other.Position)));
    }

    private static Vec2 End(string lane) => MatchFactoryTests.Content().Map.Lanes.Single(l => l.Id == lane).Waypoints.Last();

    private void StepWithoutTheirWaves()
    {
        foreach (Unit u in All())
            if (u.Brain.Kind == BrainKind.Levy && u.Team == TeamId.Team2 && !u.IsDead) _session.World.Combat.Deal(null, u, DamageType.True, 1e6f);
        _session.Match.Step();
    }

    /// <summary>Whether within four minutes a Levy of that lane strikes it; the enemy's own waves are taken out of the way.</summary>
    private bool StruckBy(Unit structure, string lane)
    {
        for (int t = 0; t < 240 * SimInfo.TicksPerSecond; t++)
        {
            StepWithoutTheirWaves();
            if (_session.World.Units.TryGet(structure.LastAttacker, out Unit? by) && by.Brain.Kind == BrainKind.Levy && by.Brain.Lane?.Id == lane) return true;
        }
        return false;
    }
}
