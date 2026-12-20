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
/// Whole matches played by Dummy bots (docs/BLUEPRINT.md §6). The full matches are slow in Debug, so they carry the
/// FullMatch category: the default test run skips them and tools/verify.sh runs them in Release.
/// </summary>
public class BotMatchTests
{
    public const string FullMatch = "FullMatch";
    private const long Minute = 1800;

    private static (MatchSession Session, IBot[] Bots) Seat(int size, ulong seed)
    {
        GameContent content = MatchFactoryTests.Content();
        MatchConfig config = MatchConfig.Standard(size, seed);
        MatchSession s = MatchFactory.Create(content, config);
        return (s, BotMatch.Dummies(s, content, config));
    }

    [Test]
    public void In_the_first_ninety_seconds_every_bot_shops_learns_and_walks_out()
    {
        var (s, bots) = Seat(5, seed: 4);
        BotMatch.Run(s, bots, 90 * 30);
        foreach (Unit u in s.Team1.Concat(s.Team2))
        {
            Assert.That(Enumerable.Range(0, HollowCrown.Sim.Items.Inventory.Slots).Any(i => u.Regalia[i] != null), Is.True, $"{u} bought something");
            Assert.That(u.SkillPoints, Is.EqualTo(0), $"{u} spent its points");
            Assert.That(Vec2.Distance(u.Position, u.RespawnPoint), Is.GreaterThan(20f), $"{u} left the fountain");
        }
    }

    [Test]
    public void A_bot_will_not_fight_under_an_enemy_Bulwark_without_a_Levy_to_tank() => UnderTheTower(withLevy: false);

    [Test]
    public void With_an_allied_Levy_taking_the_shots_it_will() => UnderTheTower(withLevy: true);

    private static void UnderTheTower(bool withLevy)
    {
        var (s, bots) = Seat(1, seed: 4);
        World world = s.World;
        Unit me = s.Team1[0];
        Unit tower = All(world).Where(u => u.Brain.Kind == BrainKind.Bulwark && u.Team == TeamId.Team2)
            .OrderBy(u => Vec2.Distance(u.Position, All(world).First(t => t.Brain.Kind == BrainKind.Throne && t.Team == TeamId.Team1).Position))
            .First(); // Team 2's Bulwark nearest Team 1: an outer one
        float reach = tower.Stats.Get(StatId.AttackRange) + tower.Radius;
        Vec2 away = (me.RespawnPoint - tower.Position).Normalized;
        Unit bait = world.Units.Spawn(TeamId.Team2, tower.Position + away * (reach - 1f), 0.5f); // a weak enemy under the tower
        bait.Stats.SetBase(StatId.MaxHealth, 5000);
        bait.RestoreFullHealth();
        bait.Role = UnitRole.Claimant;
        me.Position = tower.Position + away * (reach + 3f); // the bait is in its aggro range, the tower is not
        if (withLevy)
        {
            Unit levy = world.Units.Spawn(TeamId.Team1, tower.Position + away * (reach - 2f), 0.5f);
            levy.Stats.SetBase(StatId.MaxHealth, 1e6f);
            levy.RestoreFullHealth();
            levy.Brain.AssignLevy(All(world).First(u => u.Brain.Kind == BrainKind.Bulwark && u.Brain.Lane != null).Brain.Lane!, TeamId.Team1);
        }

        var mine = new BotDriver(world, new[] { bots.First(b => b.Unit == me.Id) });
        bool wentForIt = false;
        for (int i = 0; i < 5 * 30; i++)
        {
            mine.Think();
            s.Match.Step();
            if (me.Order.Target == bait.Id || me.Order.Target == tower.Id) wentForIt = true;
        }
        if (withLevy) Assert.That(wentForIt, Is.True, "a Levy under the tower makes the bait and the tower fair game");
        else
        {
            Assert.That(wentForIt, Is.False, "never goes for what the tower covers");
            Assert.That(bait.Health, Is.EqualTo(5000f), "the bait is left alone");
        }
    }

    [Category(FullMatch)]
    [TestCase(1)]
    [TestCase(3)]
    [TestCase(5)]
    public void Dummy_bots_play_a_whole_match_to_a_winner(int size)
    {
        var (s, bots) = Seat(size, seed: 3);
        World world = s.World;
        long allocated = 0;
        var driver = new BotDriver(world, bots);
        while (!world.IsOver && world.Tick < 45 * Minute)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            driver.Think();
            s.Match.Step();
            if (world.Tick > 2 * Minute) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            if (world.Tick % 300 == 0) CheckInvariants(world);
        }

        int levels = s.Team1.Concat(s.Team2).Sum(u => u.Stats.Level);
        TestContext.Progress.WriteLine($"{size}v{size}: {world.Result} at {world.EndTick / 1800.0:F1} min, average level {levels / (2.0 * size):F1}");
        Assert.That(world.Result, Is.EqualTo(MatchResult.Team1Won).Or.EqualTo(MatchResult.Team2Won), "a Throne fell inside 45 minutes");
        Assert.That(world.EndTick, Is.GreaterThan(10 * Minute), "not a walkover");
        Assert.That(allocated, Is.EqualTo(0), "bots and sim allocate nothing once the match is running");
    }

    [Category(FullMatch)]
    [Test]
    public void A_bot_match_replays_exactly()
    {
        (MatchResult, long, ulong) Play()
        {
            var (s, bots) = Seat(1, seed: 9);
            MatchResult r = BotMatch.Run(s, bots, 45 * Minute);
            return (r, s.World.EndTick, new StateHasher().Hash(s.World));
        }

        var first = Play();
        var second = Play();
        Assert.That(second, Is.EqualTo(first));
        Assert.That(first.Item1, Is.Not.EqualTo(MatchResult.Ongoing));
    }

    private static System.Collections.Generic.List<Unit> All(World world)
    {
        var all = new System.Collections.Generic.List<Unit>();
        foreach (Unit u in world.Units) all.Add(u);
        return all;
    }

    private static void CheckInvariants(World world)
    {
        foreach (Unit u in world.Units)
        {
            Assert.That(u.Position.IsFinite, Is.True, $"{u} position");
            Assert.That(u.Health, Is.InRange(0f, u.Stats.Get(StatId.MaxHealth) + 0.01f), $"{u} health");
            Assert.That(float.IsFinite(u.Resource), Is.True);
            if (u.Role == UnitRole.Claimant && !u.IsDead && !u.Displacement.IsActive)
                Assert.That(world.Navigation!.IsOpen(u.Position), Is.True, $"{u} stands in a wall at tick {world.Tick}");
        }
    }
}
