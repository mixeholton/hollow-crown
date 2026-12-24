using System;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Vision;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// Reaction time is a delay on perception, not on execution (docs/BLUEPRINT.md §6.2): a bot with a reaction of
/// d ticks sees its team's perception as it was d ticks ago.
/// </summary>
public class PerceptionHistoryTests
{
    private World _world = null!;
    private Match _match = null!;
    private PerceptionHistory _history = null!;
    private Unit _scout = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(64, seed: 1) { Vision = VisionGrid.Build(MapLoader.Load(VisionTests.Small)) };
        _match = new Match(_world, new ISimSystem[] { new VisionSystem() });
        _history = new PerceptionHistory(TeamId.Team1, _world.Units.Capacity, depth: 12);
        _scout = Add(TeamId.Team1, new Vec2(5, 10), sight: 8);
    }

    private Unit Add(TeamId team, Vec2 at, float sight = 0f)
    {
        Unit u = _world.Units.Spawn(team, at, 0.4f);
        u.Role = UnitRole.Claimant;
        u.SightRange = sight;
        u.Stats.SetBase(StatId.MaxHealth, 500);
        u.RestoreFullHealth();
        return u;
    }

    private void Tick()
    {
        _match.Step();
        _history.Update(_world);
    }

    private static bool Sees(TeamPerception p, Unit u)
    {
        for (int i = 0; i < p.Count; i++) if (p[i].Id == u.Id && p[i].Visible) return true;
        return false;
    }

    [Test]
    public void No_delay_is_the_live_perception()
    {
        Tick();
        Assert.That(_history.Ago(0), Is.SameAs(_history.Live));
        Assert.That(_history.Ago(0).Tick, Is.EqualTo(_world.Tick));
    }

    [Test]
    public void An_enemy_walking_into_view_appears_d_ticks_later_for_a_bot_with_a_d_tick_reaction()
    {
        for (int i = 0; i < 20; i++) Tick();
        Unit enemy = Add(TeamId.Team2, new Vec2(9, 10));
        long liveSeen = -1, delayedSeen = -1;
        for (int i = 0; i < 30; i++)
        {
            Tick();
            if (liveSeen < 0 && Sees(_history.Live, enemy)) liveSeen = _world.Tick;
            if (delayedSeen < 0 && Sees(_history.Ago(8), enemy)) delayedSeen = _world.Tick;
        }
        Assert.That(liveSeen, Is.GreaterThan(0));
        Assert.That(delayedSeen - liveSeen, Is.EqualTo(8));
        Assert.That(_history.Ago(8).Tick, Is.EqualTo(_world.Tick - 8), "the frame is the one from eight ticks ago");
    }

    [Test]
    public void It_keeps_what_it_saw_so_an_enemy_that_left_is_still_there_for_the_slow()
    {
        Unit enemy = Add(TeamId.Team2, new Vec2(9, 10));
        for (int i = 0; i < 20; i++) Tick();
        enemy.Position = new Vec2(9, 11); // moves a metre
        Tick();
        Tick();
        Tick();
        Assert.That(Find(_history.Live, enemy).Position.Y, Is.EqualTo(11f));
        Assert.That(Find(_history.Ago(12), enemy).Position.Y, Is.EqualTo(10f), "twelve ticks ago it stood a metre back");
    }

    private static Sighting Find(TeamPerception p, Unit u)
    {
        for (int i = 0; i < p.Count; i++) if (p[i].Id == u.Id) return p[i];
        throw new InvalidOperationException($"{u} is not in the perception");
    }

    [Test]
    public void Early_in_a_match_the_slow_see_the_oldest_frame_there_is()
    {
        Tick();
        Tick();
        Assert.That(_history.Ago(12).Tick, Is.EqualTo(1), "only two frames so far");
    }

    [Test]
    public void It_goes_by_tick_not_by_frame_count_when_updates_are_skipped()
    {
        Tick();
        for (int i = 0; i < 5; i++) _match.Step(); // ticks pass with no update
        Tick();
        Tick();
        Assert.That(_history.Ago(3).Tick, Is.EqualTo(1), "the newest frame at least three ticks old");
    }

    [Test]
    public void It_cannot_be_asked_for_more_than_it_keeps()
    {
        Tick();
        Assert.Throws<ArgumentOutOfRangeException>(() => _history.Ago(13));
        Assert.Throws<ArgumentOutOfRangeException>(() => _history.Ago(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PerceptionHistory(TeamId.Team1, 64, depth: -1));
    }

    [Test]
    public void Updating_allocates_nothing()
    {
        for (int i = 0; i < 5; i++) Add(TeamId.Team2, new Vec2(6 + i, 10));
        for (int i = 0; i < 20; i++) Tick();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) Tick();
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.EqualTo(0));
    }

    /// <summary>What a bot that aims ahead goes by: how one in sight walks, and nothing of one that is thrown or was out of sight.</summary>
    [Test]
    public void It_knows_how_whoever_is_in_sight_walks()
    {
        Unit enemy = Add(TeamId.Team2, new Vec2(9, 10));
        Vec2 Moved(int ago)
        {
            TeamPerception p = _history.Ago(ago);
            for (int i = 0; i < p.Count; i++) if (p[i].Id == enemy.Id) return p[i].Moved;
            throw new InvalidOperationException("not known");
        }
        Tick();
        Assert.That(Moved(0), Is.EqualTo(Vec2.Zero), "only just seen");
        for (int i = 0; i < 4; i++)
        {
            enemy.Position += new Vec2(0f, 0.15f);
            Tick();
            Assert.That(Vec2.Distance(Moved(0), new Vec2(0f, 0.15f)), Is.LessThan(1e-4f));
        }
        Tick();
        Assert.That(Moved(0), Is.EqualTo(Vec2.Zero), "it stands");
        Assert.That(Vec2.Distance(Moved(2), new Vec2(0f, 0.15f)), Is.LessThan(1e-4f), "whoever sees late sees it walk still");
        enemy.Position -= new Vec2(0f, 1f);
        Tick();
        Assert.That(Moved(0), Is.EqualTo(Vec2.Zero), "nobody walks a metre in a tick");

        Vec2 near = enemy.Position;
        enemy.Position = new Vec2(18, 10); // out of the scout's sight, and back
        for (int i = 0; i < 60; i++) Tick(); // so long that the way, over the time, would pass for a walk
        Assert.That(Sees(_history.Live, enemy), Is.False);
        enemy.Position = near + new Vec2(0f, 0.3f);
        for (int i = 0; i < 10 && !Sees(_history.Live, enemy); i++) Tick();
        Assert.That(Sees(_history.Live, enemy), Is.True);
        Assert.That(Moved(0), Is.EqualTo(Vec2.Zero), "what it did in the dark is not known");

        enemy.Position += new Vec2(0f, 0.3f);
        _match.Step(); // a tick nobody looked at
        Tick();
        Assert.That(Vec2.Distance(Moved(0), new Vec2(0f, 0.15f)), Is.LessThan(1e-4f), "metres a tick, not metres since the last look");
    }
}
