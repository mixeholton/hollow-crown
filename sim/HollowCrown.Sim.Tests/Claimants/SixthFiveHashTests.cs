using System;
using System.Reflection;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>What the sixth five brought into the world is in its hash, so that a replay that goes another way there is found out.</summary>
public class SixthFiveHashTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static ulong Hash(Action<Unit> change, Action<World, Unit>? more = null)
    {
        var world = new World(8, seed: 7);
        Unit unit = world.Units.Spawn(TeamId.Team1, new Vec2(20, 20), 0.5f);
        change(unit);
        more?.Invoke(world, unit);
        return new StateHasher().Hash(world);
    }

    private static Action<Unit> With(Func<Unit, object> state, params (string Property, object Value)[] set) => u =>
    {
        object s = state(u);
        foreach ((string property, object value) in set) s.GetType().GetProperty(property, Any)!.SetValue(s, value);
    };

    [Test]
    public void Each_of_it_changes_the_hash()
    {
        UnitId one = new UnitId(3, 1), two = new UnitId(4, 1), later = new UnitId(3, 2);
        Action<Unit> Cask(string property, object value) => With(u => u.Cask, ("Share", 0.3f), (property, value));
        Action<Unit> Trod(string property, object value) => With(u => u.Furrow, ("LastAt", 9L), ("By", one), (property, value));
        Action<Unit> Notes(OrganNote a, OrganNote b, OrganNote c) => With(u => u.Chord, ("First", a), ("Second", b), ("Third", c));
        Action<Unit> Nails(string property, object value) => With(u => u.Spring, ("Share", 0.45f), (property, value));
        var pairs = new (string What, Action<Unit> A, Action<Unit> B)[]
        {
            ("a cask", _ => { }, Cask("Pool", 0f)),
            ("how much runs in", Cask("Share", 0.3f), Cask("Share", 0.4f)),
            ("how long it lasts", Cask("LastsTicks", 150L), Cask("LastsTicks", 151L)),
            ("how much when it is open", Cask("WideShare", 0.6f), Cask("WideShare", 0.7f)),
            ("until when", Cask("WideUntil", 3L), Cask("WideUntil", 4L)),
            ("what is in it", Cask("Pool", 30f), Cask("Pool", 31f)),
            ("each drip", Cask("PerDrip", 3f), Cask("PerDrip", 4f)),
            ("the next", Cask("NextAt", 3L), Cask("NextAt", 4L)),
            ("whose doing", Cask("By", one), Cask("By", two)),
            ("and which life of theirs", Cask("By", one), Cask("By", later)),
            ("a furrow", _ => { }, Trod("NextAt", 0L)),
            ("when", Trod("LastAt", 9L), Trod("LastAt", 10L)),
            ("when it works again", Trod("NextAt", 9L), Trod("NextAt", 10L)),
            ("whose furrow", Trod("By", one), Trod("By", two)),
            ("and which life of his", Trod("By", one), Trod("By", later)),
            ("a note", _ => { }, Notes(OrganNote.Low, OrganNote.None, OrganNote.None)),
            ("which", Notes(OrganNote.Low, OrganNote.None, OrganNote.None), Notes(OrganNote.Middle, OrganNote.None, OrganNote.None)),
            ("their order", Notes(OrganNote.Low, OrganNote.Middle, OrganNote.High), Notes(OrganNote.Middle, OrganNote.Low, OrganNote.High)),
            ("the last", Notes(OrganNote.Low, OrganNote.Middle, OrganNote.High), Notes(OrganNote.Low, OrganNote.Middle, OrganNote.Low)),
            ("nails", _ => { }, Nails("Reach", 0f)),
            ("how much they keep", Nails("Share", 0.45f), Nails("Share", 0.5f)),
            ("how far they spring", Nails("Reach", 4f), Nails("Reach", 5f)),
            ("how often", Nails("Most", 1), Nails("Most", 3)),
            ("how much of it for a while", Nails("MoreShare", 0.7f), Nails("MoreShare", 0.8f)),
            ("for how long", Nails("MoreUntil", 3L), Nails("MoreUntil", 4L)),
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
    public void A_nail_that_has_sprung_or_will_is_another()
    {
        ulong Flying(int springs, bool sprung) => Hash(_ => { }, (world, unit) =>
        {
            world.Projectiles.SpawnHoming(unit, unit, 20f, global::HollowCrown.Sim.Combat.DamageType.Physical, 50f, springs);
            foreach (var p in world.Projectiles) p.GetType().GetProperty("HasSprung", Any)!.SetValue(p, sprung);
        });
        Assert.That(new[] { Flying(0, false), Flying(1, false), Flying(0, true), Flying(1, true) }, Is.Unique);
    }
}
