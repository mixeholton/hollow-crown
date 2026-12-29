using System;
using System.Reflection;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>What the ninth five brought into the world is in its hash, and leaves a slot with the unit that had it.</summary>
public class NinthFiveHashTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static ulong Hash(Action<Unit> change)
    {
        var world = new World(8, seed: 7);
        change(world.Units.Spawn(TeamId.Team1, new Vec2(20, 20), 0.5f));
        return new StateHasher().Hash(world);
    }

    private static Action<Unit> With(Func<Unit, object> state, params (string Property, object Value)[] set) => u =>
    {
        object s = state(u);
        foreach ((string property, object value) in set) s.GetType().GetProperty(property, Any)!.SetValue(s, value);
    };

    private static readonly Posting Watch = new Posting(5, 24, 0.04f, 2f);
    private static readonly Tides Sea = new Tides(180, 1.25f, 0.2f, 0.01f);

    [Test]
    public void Each_of_it_changes_the_hash()
    {
        UnitId one = new UnitId(3, 1), two = new UnitId(4, 1), later = new UnitId(3, 2);
        Action<Unit> Post(string property, object value) => With(u => u.Post, ("Rule", Watch), (property, value));
        Action<Unit> Round(string property, object value) => With(u => u.Round, ("Sooner", 24L), (property, value));
        Action<Unit> Tide(string property, object value) => With(u => u.Tide, ("Rule", Sea), (property, value));
        var pairs = new (string What, Action<Unit> A, Action<Unit> B)[]
        {
            ("who stands watch", _ => { }, Post("Watches", 0)),
            ("where", Post("Place", new Vec2(1f, 0f)), Post("Place", new Vec2(1f, 1f))),
            ("and there", Post("Place", new Vec2(1f, 0f)), Post("Place", new Vec2(0f, 0f))),
            ("how many watches", Post("Watches", 1), Post("Watches", 2)),
            ("since when", Post("Since", 3L), Post("Since", 4L)),
            ("who goes the round", _ => { }, Round("ForgottenAt", 0L)),
            ("to whom last", Round("Last", one), Round("Last", two)),
            ("and which life of theirs", Round("Last", one), Round("Last", later)),
            ("until when he knows it", Round("ForgottenAt", 3L), Round("ForgottenAt", 4L)),
            ("the last post", Round("ExpressUntil", 3L), Round("ExpressUntil", 4L)),
            ("who has a tide", _ => { }, Tide("TurnsAt", 0L)),
            ("which", Tide("IsFlood", false), Tide("IsFlood", true)),
            ("until when", Tide("TurnsAt", 3L), Tide("TurnsAt", 4L)),
            ("what it changed", Tide("Source", new ModifierSource(3)), Tide("Source", new ModifierSource(4))),
        };
        Assert.Multiple(() =>
        {
            foreach ((string what, Action<Unit> a, Action<Unit> b) in pairs)
            {
                ulong first = Hash(a), again = Hash(a), other = Hash(b);
                Assert.That(again, Is.EqualTo(first), what);
                Assert.That(other, Is.Not.EqualTo(first), what);
            }
        });
    }

    [Test]
    public void Nothing_of_it_is_left_in_a_unit_that_comes_after()
    {
        var world = new World(1, seed: 7);
        Unit unit = world.Units.Spawn(TeamId.Team1, new Vec2(20, 20), 0.5f);
        With(u => u.Post, ("Rule", Watch), ("Place", new Vec2(1f, 1f)), ("Watches", 3), ("Since", 9L))(unit);
        With(u => u.Round, ("Sooner", 24L), ("Last", new UnitId(3, 1)), ("ForgottenAt", 90L), ("ExpressUntil", 90L))(unit);
        With(u => u.Tide, ("Rule", Sea), ("IsFlood", true), ("TurnsAt", 90L), ("Source", new ModifierSource(3)))(unit);
        world.Units.Despawn(unit.Id);
        Unit next = world.Units.Spawn(TeamId.Team2, new Vec2(20, 20), 0.5f);
        Assert.That(next.Id.Index, Is.EqualTo(unit.Id.Index));
        Assert.That((next.Post.Rule.IsAny, next.Post.Place, next.Post.Watches, next.Post.Since), Is.EqualTo((false, Vec2.Zero, 0, 0L)));
        Assert.That((next.Round.Sooner, next.Round.Last, next.Round.ForgottenAt, next.Round.ExpressUntil), Is.EqualTo((0L, UnitId.None, 0L, 0L)));
        Assert.That((next.Tide.Rule.IsAny, next.Tide.IsFlood, next.Tide.TurnsAt, next.Tide.Source), Is.EqualTo((false, false, 0L, default(ModifierSource))));
    }
}
