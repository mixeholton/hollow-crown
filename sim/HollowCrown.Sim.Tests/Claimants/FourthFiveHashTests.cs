using System;
using System.Reflection;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>What the fourth five brought into the world is in its hash, so that a replay that goes another way there is found out.</summary>
public class FourthFiveHashTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static ulong Hash(Action<Unit> change)
    {
        var world = new World(8, seed: 7);
        Unit unit = world.Units.Spawn(TeamId.Team1, new Vec2(20, 20), 0.5f);
        change(unit);
        return new StateHasher().Hash(world);
    }

    private static Action<Unit> With(Func<Unit, object> state, params (string Property, object Value)[] set) => u =>
    {
        object s = state(u);
        foreach ((string property, object value) in set) s.GetType().GetProperty(property, Any)!.SetValue(s, value);
    };

    /// <summary>One thing washed off, of a tub that goes cold twelve seconds after <paramref name="tick"/>.</summary>
    private static Action<Unit> Tub(long tick, StatusKind kind, float magnitude, long expires, DamageType type, int interval, int times = 1) => u =>
    {
        u.ApplyStatus(kind, default, UnitId.None, 0, expires, magnitude, type, interval);
        StatusInstance s = u.Statuses.At(0);
        for (int i = 0; i < times; i++) typeof(TubState).GetMethod("Add", Any)!.Invoke(u.Tub, new object[] { s, tick });
        u.Statuses.GetType().GetMethod("Clear", Any)!.Invoke(u.Statuses, null);
    };

    [Test]
    public void Each_of_it_changes_the_hash()
    {
        UnitId one = new UnitId(3, 1), two = new UnitId(4, 1), later = new UnitId(3, 2);
        Vec2 here = new Vec2(5, 5), there = new Vec2(5, 6);
        Action<Unit> Clay(string property, object value) => With(u => u.Plates, ("Most", 2), ("Every", 420L), ("Count", 1), (property, value));
        Action<Unit> Blade(string property, object value) => With(u => u.Blade, ("Edge", new Edge(0.3f, 8, 45, 75)), (property, value));
        Action<Unit> Cut(string property, object value) => With(u => u.Wound, ("ClosesAt", 90L), ("By", one), ("PerMetre", 10f), (property, value));
        Action<Unit> dirty = Tub(5, StatusKind.Slow, 0.3f, 60, DamageType.Magic, 1);
        var pairs = new (string What, Action<Unit> A, Action<Unit> B)[]
        {
            ("plates", _ => { }, Clay("Count", 1)),
            ("how many", Clay("Count", 1), Clay("Count", 2)),
            ("the most", Clay("Most", 2), Clay("Most", 3)),
            ("how often", Clay("Every", 420L), Clay("Every", 300L)),
            ("the next", Clay("NextAt", 9L), Clay("NextAt", 10L)),
            ("who broke the last", Clay("BrokenBy", one), Clay("BrokenBy", two)),
            ("and which life of its", Clay("BrokenBy", one), Clay("BrokenBy", later)),
            ("until when it swallows", Clay("BrokenUntil", 9L), Clay("BrokenUntil", 10L)),
            ("an edge", _ => { }, Blade("Share", 1f)),
            ("how much of it", Blade("Share", 1f), Blade("Share", 0.9f)),
            ("the last blow", Blade("LastBlowAt", 3L), Blade("LastBlowAt", 4L)),
            ("how long it holds", Blade("HeldUntil", 3L), Blade("HeldUntil", 4L)),
            ("blows to blunt it", Blade("Edge", new Edge(0.3f, 8, 45, 75)), Blade("Edge", new Edge(0.3f, 9, 45, 75))),
            ("its rest", Blade("Edge", new Edge(0.3f, 8, 45, 75)), Blade("Edge", new Edge(0.3f, 8, 46, 75))),
            ("its grinding", Blade("Edge", new Edge(0.3f, 8, 45, 75)), Blade("Edge", new Edge(0.3f, 8, 45, 76))),
            ("a wound", _ => { }, Cut("By", one)),
            ("whose", Cut("By", one), Cut("By", two)),
            ("and which life of his", Cut("By", one), Cut("By", later)),
            ("how deep", Cut("PerMetre", 10f), Cut("PerMetre", 11f)),
            ("when it closes", Cut("ClosesAt", 90L), Cut("ClosesAt", 91L)),
            ("how long it was to last", Cut("Lasts", 90L), Cut("Lasts", 91L)),
            ("how far it walked", Cut("Walked", 0.1f), Cut("Walked", 0.2f)),
            ("from where", Cut("LastPlace", here), Cut("LastPlace", there)),
            ("a full tub", _ => { }, dirty),
            ("what in it", dirty, Tub(5, StatusKind.Root, 0.3f, 60, DamageType.Magic, 1)),
            ("how strong", dirty, Tub(5, StatusKind.Slow, 0.4f, 60, DamageType.Magic, 1)),
            ("for how long", dirty, Tub(5, StatusKind.Slow, 0.3f, 61, DamageType.Magic, 1)),
            ("of what kind", dirty, Tub(5, StatusKind.Slow, 0.3f, 60, DamageType.Physical, 1)),
            ("how often it hurts", dirty, Tub(5, StatusKind.Slow, 0.3f, 60, DamageType.Magic, 2)),
            ("when it goes cold", dirty, Tub(6, StatusKind.Slow, 0.3f, 61, DamageType.Magic, 1)),
            ("how much is in it", dirty, Tub(5, StatusKind.Slow, 0.3f, 60, DamageType.Magic, 1, times: 2)),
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
}
