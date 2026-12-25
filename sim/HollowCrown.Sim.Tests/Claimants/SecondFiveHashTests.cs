using System;
using System.Reflection;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>What the second five brought into the world is in its hash, so that a replay that goes another way there is found out.</summary>
public class SecondFiveHashTests
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static void Set(Unit u, string property, object value) => typeof(Unit).GetProperty(property, Any)!.SetValue(u, value);

    private static void Splash(Unit u, float share, int times, long heals, int most = 10)
    {
        for (int i = 0; i < times; i++) typeof(CorrosionState).GetMethod("Splash", Any)!.Invoke(u.Corrosion, new object[] { share, most, heals });
    }

    private static object Summoned(SummonKind kind, UnitId owner, long end, UnitId quarry)
    {
        object state = new SummonState();
        foreach ((string name, object value) in new[] { ("Kind", (object)kind), ("Owner", owner), ("EndTick", end), ("Quarry", quarry) })
            typeof(SummonState).GetProperty(name, Any)!.SetValue(state, value);
        return state;
    }

    private static ulong Hash(Action<World, Unit> change)
    {
        var world = new World(8, seed: 7);
        Unit unit = world.Units.Spawn(TeamId.Team1, new Vec2(20, 20), 0.5f);
        change(world, unit);
        return new StateHasher().Hash(world);
    }

    [Test]
    public void Each_of_it_changes_the_hash()
    {
        UnitId one = new UnitId(3, 1), two = new UnitId(4, 1);
        void Shot(World w, Unit u, float leap) => w.Projectiles.SpawnLine(u, new Vec2(1, 0), 20f, 9f, 0.8f, 1, Affects.Enemies, 1, Array.Empty<IEffect>(), "perrin.shaft_of_light", leap);
        var pairs = new (string What, Action<World, Unit> A, Action<World, Unit> B)[]
        {
            ("leech", (_, _) => { }, (_, u) => Set(u, "Leech", 0.1f)),
            ("the hide's points", (_, u) => Set(u, "Hide", new Hide(5, 1, 0.3f)), (_, u) => Set(u, "Hide", new Hide(6, 1, 0.3f))),
            ("a level's", (_, u) => Set(u, "Hide", new Hide(5, 1, 0.3f)), (_, u) => Set(u, "Hide", new Hide(5, 2, 0.3f))),
            ("its share", (_, u) => Set(u, "Hide", new Hide(5, 1, 0.3f)), (_, u) => Set(u, "Hide", new Hide(5, 1, 0.4f))),
            ("splashes", (_, u) => Splash(u, 0.03f, 1, 90), (_, u) => Splash(u, 0.03f, 2, 90)),
            ("what each eats", (_, u) => Splash(u, 0.03f, 1, 90), (_, u) => Splash(u, 0.04f, 1, 90)),
            ("the most there can be", (_, u) => Splash(u, 0.03f, 1, 90), (_, u) => Splash(u, 0.03f, 1, 90, 12)),
            ("when it heals", (_, u) => Splash(u, 0.03f, 1, 90), (_, u) => Splash(u, 0.03f, 1, 91)),
            ("the kind of creature", (_, u) => Set(u, "Summon", Summoned(SummonKind.Rat, one, 90, two)), (_, u) => Set(u, "Summon", Summoned(SummonKind.Glass, one, 90, two))),
            ("whose", (_, u) => Set(u, "Summon", Summoned(SummonKind.Rat, one, 90, two)), (_, u) => Set(u, "Summon", Summoned(SummonKind.Rat, two, 90, two))),
            ("until when", (_, u) => Set(u, "Summon", Summoned(SummonKind.Rat, one, 90, two)), (_, u) => Set(u, "Summon", Summoned(SummonKind.Rat, one, 91, two))),
            ("at whom", (_, u) => Set(u, "Summon", Summoned(SummonKind.Rat, one, 90, two)), (_, u) => Set(u, "Summon", Summoned(SummonKind.Rat, one, 90, one))),
            ("a beam that leaps", (w, u) => Shot(w, u, 0f), (w, u) => Shot(w, u, 7f)),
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
