using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Commands;

/// <summary>A player points a place out to the team (docs/BLUEPRINT.md §3, Pings).</summary>
public class TeamPingsTests
{
    private MatchSession _s = null!;
    private Unit _me = null!;

    [SetUp]
    public void SetUp()
    {
        _s = MatchFactory.Create(MatchFactoryTests.Content(), MatchConfig.Standard(3, 3));
        _me = _s.Team1[1];
        _s.Match.Step();
    }

    /// <summary>Whether the match took it.</summary>
    private bool Ping(Unit by, Vec2 at, PingKind kind = PingKind.Here) => Give(Command.Ping(by.Id, at, kind));

    private bool Give(Command command)
    {
        long refused = _s.World.Commands.Rejected;
        _s.World.Commands.Enqueue(command);
        _s.Match.Step();
        return _s.World.Commands.Rejected == refused;
    }

    [Test]
    public void It_says_who_where_what_and_when_and_changes_no_order()
    {
        Vec2 goes = new Vec2(30, 64);
        Assert.That(Give(Command.Move(_me.Id, goes)), Is.True);
        Assert.That(Ping(_me, new Vec2(100, 50), PingKind.Danger), Is.True);
        TeamPing p = _s.World.Pings[_me.Seat];
        Assert.That((p.Unit, p.Team, p.Kind, p.At, p.Tick), Is.EqualTo((_me.Id, TeamId.Team1, PingKind.Danger, new Vec2(100, 50), _s.World.Tick)));
        Assert.That((_me.Order.Type, _me.Order.Point), Is.EqualTo((OrderType.Move, goes)));
        for (int i = 0; i < _s.World.Pings.Count; i++) Assert.That(_s.World.Pings[i].Tick > 0, Is.EqualTo(i == _me.Seat));
        Assert.That(Ping(_me, new Vec2(20, 20)), Is.True);
        Assert.That((_s.World.Pings[_me.Seat].At, _s.World.Pings[_me.Seat].Kind), Is.EqualTo((new Vec2(20, 20), PingKind.Here)), "the last one stands");
    }

    [Test]
    public void The_fallen_may_ping()
    {
        _s.World.Combat.Deal(null, _me, HollowCrown.Sim.Combat.DamageType.True, 100_000f);
        _s.Match.Step();
        Assert.That(_me.IsDead, Is.True);
        Assert.That(Ping(_me, new Vec2(100, 50)), Is.True);
    }

    [Test]
    public void No_more_than_four_in_ten_seconds()
    {
        long first = _s.World.Tick + 1;
        for (int i = 0; i < TeamPings.Burst; i++) Assert.That(Ping(_me, new Vec2(100 + i, 50)), Is.True, $"{i}");
        Assert.That(Ping(_me, new Vec2(1, 1)), Is.False);
        Assert.That(_s.World.Pings[_me.Seat].At, Is.EqualTo(new Vec2(103, 50)), "the refused one is not told");
        Assert.That(Ping(_s.Team1[0], new Vec2(1, 1)), Is.True, "each has its own");
        while (_s.World.Tick < first + TeamPings.BurstTicks - 2) _s.Match.Step();
        Assert.That(Ping(_me, new Vec2(1, 1)), Is.False, "a tick too early");
        Assert.That(Ping(_me, new Vec2(2, 2)), Is.True, "ten seconds after the first");
        Assert.That(Ping(_me, new Vec2(3, 3)), Is.True, "and after the second");
    }

    [Test]
    public void Nonsense_is_refused()
    {
        Assert.That(Ping(_me, new Vec2(float.NaN, 5)), Is.False);
        Assert.That(Ping(_me, new Vec2(5, 5), (PingKind)2), Is.False);
        Assert.That(Ping(_me, new Vec2(5, 5), (PingKind)(-1 & 0xff)), Is.False);
        foreach (Unit u in _s.World.Units)
        {
            if (u.Role == UnitRole.Claimant) continue;
            Assert.That(Ping(u, new Vec2(5, 5)), Is.False, "only who has a seat");
            break;
        }
        for (int i = 0; i < _s.World.Pings.Count; i++) Assert.That(_s.World.Pings[i].Tick, Is.Zero);
    }
}
