using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Gawen, the Longbowman: the further away he looses, the harder it hits (docs/BLUEPRINT.md §13).</summary>
public class GawenTests
{
    [TestCase(0f, 1f)]
    [TestCase(3f, 1f)]
    [TestCase(4f, 1.07f)]
    [TestCase(6f, 1.21f)]
    [TestCase(6.9f, 1.273f)]
    [TestCase(7f, 1.28f)]
    [TestCase(20f, 1.28f)]
    public void Each_metre_beyond_three_adds_seven_percent_up_to_the_most(float metres, float times) =>
        Assert.That(ClaimantCatalogueTests.Roster().Get("claimant.gawen").LongShot.Multiplier(metres), Is.EqualTo(times).Within(1e-4f));

    [Test]
    public void Nobody_else_gains_by_standing_back() => Assert.That(default(LongShot).Multiplier(50f), Is.EqualTo(1f));

    /// <summary>One arrow at a foe <paramref name="edge"/> metres away, who steps back <paramref name="then"/> more while it flies.</summary>
    private static float Shot(float edge, float then = 0f)
    {
        var world = new World(8, seed: 7);
        var match = new Match(world, new ISimSystem[] { new CommandSystem(), new MovementSystem(), new AttackSystem(), new ProjectileSystem() });
        Unit gawen = ClaimantSetup.Spawn(world, ClaimantCatalogueTests.Roster().Get("claimant.gawen"), TeamId.Team1, new Vec2(10, 10));
        Unit foe = world.Units.Spawn(TeamId.Team2, new Vec2(10 + edge + gawen.Radius + 0.5f, 10), 0.5f);
        foe.Stats.SetBase(StatId.MaxHealth, 5000);
        foe.RestoreFullHealth();
        world.Commands.Enqueue(Command.Attack(gawen.Id, foe.Id));
        bool stepped = false;
        for (int i = 0; i < 90 && foe.Health == 5000f; i++)
        {
            match.Step();
            if (stepped || world.Projectiles.Count == 0) continue;
            foe.Position += new Vec2(then, 0);
            stepped = true;
        }
        return (5000f - foe.Health) / gawen.Stats.Get(StatId.AttackDamage);
    }

    [Test]
    public void An_arrow_hits_by_the_distance_from_edge_to_edge_when_it_left_the_bow()
    {
        Assert.That(Shot(2f), Is.EqualTo(1f).Within(1e-3f));
        Assert.That(Shot(5f), Is.EqualTo(1.14f).Within(1e-3f));
        Assert.That(Shot(5.9f), Is.EqualTo(1.203f).Within(1e-3f));
        Assert.That(Shot(5f, then: 2f), Is.EqualTo(1.14f).Within(1e-3f), "not by where it lands");
    }
}
