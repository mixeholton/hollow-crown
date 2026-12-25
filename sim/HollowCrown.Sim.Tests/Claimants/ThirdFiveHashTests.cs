using System;
using System.Reflection;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>What the third five brought into the world is in its hash, so that a replay that goes another way there is found out.</summary>
public class ThirdFiveHashTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly MarkHourEffect Hour = (MarkHourEffect)ClaimantCatalogueTests.Abilities().Get("lambert.mark_the_hour").Effects[0];

    private static ulong Hash(Action<World, Unit> change)
    {
        var world = new World(8, seed: 7);
        Unit unit = world.Units.Spawn(TeamId.Team1, new Vec2(20, 20), 0.5f);
        change(world, unit);
        return new StateHasher().Hash(world);
    }

    private static void Mark(Unit u, UnitId by, int rank, long at, Vec2 place) =>
        typeof(HourState).GetMethod("Mark", Any)!.Invoke(u.Hour, new object[] { by, Hour, rank, at, place });

    /// <summary>Struck so many times on that one, the last at that tick.</summary>
    private static void Strike(Unit u, UnitId target, int times, long tick, long all = 0)
    {
        typeof(BlowState).GetProperty("Rota", Any)!.SetValue(u.Blows, new BlowRota(new AbilityDefinition?[3], true, 120));
        for (int i = 0; i < times; i++) typeof(BlowState).GetMethod("Take", Any)!.Invoke(u.Blows, new object[] { target, tick });
        typeof(BlowState).GetProperty("AllUntil", Any)!.SetValue(u.Blows, all);
    }

    [Test]
    public void Each_of_it_changes_the_hash()
    {
        UnitId one = new UnitId(3, 1), two = new UnitId(4, 1);
        Vec2 here = new Vec2(5, 5), there = new Vec2(5, 6), east = new Vec2(1, 0);
        void Shot(World w, Unit u, bool returns) => w.Projectiles.SpawnLine(u, east, 20f, 9f, 0.8f, 1, Affects.Enemies, 1, Array.Empty<IEffect>(), "lambert.pendulum", 0f, returns);
        void Soot(World w, Unit u, bool dark) => w.Areas.Spawn(u, here, 3f, Affects.Enemies, 1, 0, 0, 30, 90, Array.Empty<IEffect>(), dark: dark);
        void Hang(World w, TeamId team, bool cloth) => w.Terrain.Raise(null, here, east, 5f, 0.4f, 90, team, cloth);
        var pairs = new (string What, Action<World, Unit> A, Action<World, Unit> B)[]
        {
            ("a marked hour", (_, _) => { }, (_, u) => Mark(u, one, 1, 75, here)),
            ("whose", (_, u) => Mark(u, one, 1, 75, here), (_, u) => Mark(u, two, 1, 75, here)),
            ("its rank", (_, u) => Mark(u, one, 1, 75, here), (_, u) => Mark(u, one, 2, 75, here)),
            ("when it strikes", (_, u) => Mark(u, one, 1, 75, here), (_, u) => Mark(u, one, 1, 76, here)),
            ("where to", (_, u) => Mark(u, one, 1, 75, here), (_, u) => Mark(u, one, 1, 75, there)),
            ("a rota", (_, _) => { }, (_, u) => Strike(u, one, 0, 0)),
            ("which blow is next", (_, u) => Strike(u, one, 1, 9), (_, u) => Strike(u, one, 2, 9)),
            ("on whom", (_, u) => Strike(u, one, 1, 9), (_, u) => Strike(u, two, 1, 9)),
            ("until when", (_, u) => Strike(u, one, 1, 9), (_, u) => Strike(u, one, 1, 10)),
            ("all at once", (_, u) => Strike(u, one, 1, 9), (_, u) => Strike(u, one, 1, 9, 90)),
            ("a shot that comes back", (w, u) => Shot(w, u, false), (w, u) => Shot(w, u, true)),
            ("darkness", (w, u) => Soot(w, u, false), (w, u) => Soot(w, u, true)),
            ("cloth", (w, _) => Hang(w, TeamId.Team1, false), (w, _) => Hang(w, TeamId.Team1, true)),
            ("whose cloth", (w, _) => Hang(w, TeamId.Team1, true), (w, _) => Hang(w, TeamId.Team2, true)),
        };
        Assert.Multiple(() =>
        {
            foreach ((string what, Action<World, Unit> a, Action<World, Unit> b) in pairs)
            {
                ulong first = Hash(a), again = Hash(a), other = Hash(b);
                Assert.That(again, Is.EqualTo(first), what);
                Assert.That(other, Is.Not.EqualTo(first), what);
            }
        });
    }
}
