using System;
using System.IO;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Economy;

public class IncomeAndRecallTests
{
    private static string ContentPath(string relative)
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null);
        return Path.Combine(dir!.FullName, "content", relative);
    }

    private static EconomyRules Rules() => EconomyRules.Load(File.ReadAllText(ContentPath("economy/economy.json")));
    private static Vec2 V(float x, float y) => new Vec2(x, y);

    private World _world = null!;
    private Match _match = null!;
    private RecallSystem _recall = null!;

    [SetUp]
    public void SetUp()
    {
        EconomyRules rules = Rules();
        _world = new World(32, seed: 5);
        _recall = new RecallSystem(rules);
        _match = new Match(_world, new ISimSystem[]
        {
            new CommandSystem(), new MovementSystem(), new EconomySystem(), new IncomeSystem(rules), _recall, new DeathSystem(),
        });
    }

    private Unit Hero(Vec2 at, Vec2 home, TeamId team = TeamId.Team1)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.MoveSpeed, 5);
        u.RestoreFullHealth();
        u.RespawnPoint = home;
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    [Test]
    public void Bad_economy_content_reports_every_error()
    {
        string all = string.Join("\n", Assert.Throws<ContentException>(() => EconomyRules.Load("""
            { "schema": 1, "startingGold": -5, "recallSeconds": 0, "tax": 3 }
            """))!.Errors);
        Assert.That(all, Does.Contain("gold values must not be negative"));
        Assert.That(all, Does.Contain("recallSeconds must be positive"));
        Assert.That(all, Does.Contain("tax"));
    }

    [Test]
    public void Claimants_start_with_gold_and_earn_more_each_second_from_the_start_time_even_dead()
    {
        EconomyRules rules = Rules();
        Unit hero = Hero(V(0, 0), V(0, 0));
        Unit levy = Hero(V(5, 0), V(5, 0));
        levy.Role = UnitRole.Expendable;

        _match.Step();
        Assert.That(hero.Gold, Is.EqualTo(rules.StartingGold));
        Assert.That(levy.Gold, Is.EqualTo(0), "Claimants only");

        long from = SimInfo.SecondsToTicks(rules.PassiveGoldFromSeconds);
        while (_world.Tick < from - 1) _match.Step();
        Assert.That(hero.Gold, Is.EqualTo(rules.StartingGold), "nothing before the start time");

        _world.Combat.Deal(null, hero, DamageType.True, 1e6f);
        Run(1 + SimInfo.TicksPerSecond * 5); // level-1 respawn takes 6 s
        Assert.That(hero.IsDead, Is.True);
        Assert.That(hero.Gold, Is.EqualTo(rules.StartingGold + 6 * rules.PassiveGoldPerSecond), "the start second and five more, while dead");
    }

    [Test]
    public void Recall_sends_a_Claimant_home_after_its_channel()
    {
        Unit hero = Hero(V(40, 0), V(0, 0));
        _world.Commands.Enqueue(Command.Recall(hero.Id));
        Run((int)_recall.ChannelTicks);
        Assert.That(hero.Position, Is.EqualTo(V(0, 0)), "home exactly at the end of the channel");
        Assert.That(hero.Order.Type, Is.EqualTo(OrderType.None));

        Unit other = Hero(V(40, 0), V(0, 0));
        _world.Commands.Enqueue(Command.Recall(other.Id));
        Run((int)_recall.ChannelTicks - 1);
        Assert.That(other.Position, Is.EqualTo(V(40, 0)), "one tick short: still out");
    }

    [Test]
    public void Damage_a_stun_or_moving_breaks_a_recall()
    {
        Unit hero = Hero(V(40, 0), V(0, 0));
        Unit enemy = Hero(V(45, 0), V(80, 0), TeamId.Team2);

        _world.Commands.Enqueue(Command.Recall(hero.Id));
        Run(60);
        _world.Combat.Deal(enemy, hero, DamageType.Physical, 1f);
        Run((int)_recall.ChannelTicks);
        Assert.That(hero.Position, Is.EqualTo(V(40, 0)), "hurt: stays out");

        _world.Commands.Enqueue(Command.Recall(hero.Id));
        Run(60);
        hero.ApplyStatus(StatusKind.Stun, _world.NewModifierSource(), enemy.Id, _world.Tick, 5, 0f, DamageType.True, 0);
        Run((int)_recall.ChannelTicks);
        Assert.That(hero.Position, Is.EqualTo(V(40, 0)), "stunned: stays out");

        _world.Commands.Enqueue(Command.Recall(hero.Id));
        Run(60);
        _world.Commands.Enqueue(Command.Move(hero.Id, V(41, 0)));
        Run((int)_recall.ChannelTicks);
        Assert.That(Vec2.Distance(hero.Position, V(41, 0)), Is.LessThan(1e-3f), "moved instead");

        _world.Commands.Enqueue(Command.Recall(hero.Id));
        Run(60);
        _world.Commands.Enqueue(Command.Recall(hero.Id)); // pressing again does not restart it
        Run((int)_recall.ChannelTicks - 60);
        Assert.That(hero.Position, Is.EqualTo(V(0, 0)));
    }

    [Test]
    public void Income_and_recall_are_deterministic_and_allocation_free()
    {
        ulong Play()
        {
            SetUp();
            Unit hero = Hero(V(40, 0), V(0, 0));
            long allocated = 0;
            for (int i = 0; i < 3000; i++)
            {
                if (i % 400 == 0) _world.Commands.Enqueue(Command.Recall(hero.Id));
                if (i % 400 == 300) _world.Commands.Enqueue(Command.Move(hero.Id, V(40, 0)));
                long before = GC.GetAllocatedBytesForCurrentThread();
                _match.Step();
                if (i > 5) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Assert.That(allocated, Is.EqualTo(0));
            return new StateHasher().Hash(_world);
        }

        ulong first = Play();
        ulong second = Play();
        Assert.That(second, Is.EqualTo(first));
    }
}
