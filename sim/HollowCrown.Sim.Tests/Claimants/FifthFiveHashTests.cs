using System;
using System.Linq;
using System.Reflection;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>What the fifth five brought into the world is in its hash, so that a replay that goes another way there is found out.</summary>
public class FifthFiveHashTests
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

    [Test]
    public void Each_of_it_changes_the_hash()
    {
        UnitId one = new UnitId(3, 1), two = new UnitId(4, 1), later = new UnitId(3, 2);
        var bees = Setup.MatchFactoryTests.Content().Abilities.Get("agnes.guards").Effects.OfType<SwarmEffect>().Single();
        Burial rule = Setup.MatchFactoryTests.Content().Claimants.Get("claimant.wilmot").Burial!;
        Action<Unit> Iron(string property, object value) => With(u => u.Heat, ("Rule", new Heat(5, 150)), (property, value));
        Action<Unit> Tied(string property, object value) => With(u => u.Thread, ("Until", 90L), ("Other", one), ("Weaver", one), (property, value));
        Action<Unit> Bees(string property, object value) => With(u => u.Swarm, ("Until", 90L), ("Effect", bees), ("Beekeeper", one), (property, value));
        Action<Unit> Grave(string property, object value) => u =>
        {
            object s = new SummonState();
            foreach ((string p, object v) in new[] { ("Kind", (object)SummonKind.Grave), (property, value) }) s.GetType().GetProperty(p, Any)!.SetValue(s, v);
            typeof(Unit).GetProperty("Summon", Any)!.SetValue(u, s);
        };
        var pairs = new (string What, Action<Unit> A, Action<Unit> B)[]
        {
            ("iron", _ => { }, Iron("Count", 0)),
            ("how hot", Iron("Count", 1), Iron("Count", 2)),
            ("since when", Iron("LastAt", 1L), Iron("LastAt", 2L)),
            ("how hot it gets", Iron("Rule", new Heat(5, 150)), Iron("Rule", new Heat(6, 150))),
            ("when it cools", Iron("Rule", new Heat(5, 150)), Iron("Rule", new Heat(5, 151))),
            ("a thread", _ => { }, Tied("Share", 0.3f)),
            ("to whom", Tied("Other", one), Tied("Other", two)),
            ("and which life of its", Tied("Other", one), Tied("Other", later)),
            ("whose", Tied("Weaver", one), Tied("Weaver", two)),
            ("and which life of hers", Tied("Weaver", one), Tied("Weaver", later)),
            ("how much goes along it", Tied("Share", 0.3f), Tied("Share", 0.4f)),
            ("how far it stretches", Tied("Snap", 8f), Tied("Snap", 9f)),
            ("until when", Tied("Until", 90L), Tied("Until", 91L)),
            ("how long it was to last", Tied("Lasts", 90L), Tied("Lasts", 91L)),
            ("bees", _ => { }, Bees("Rank", 1)),
            ("how good", Bees("Rank", 1), Bees("Rank", 2)),
            ("whose bees", Bees("Beekeeper", one), Bees("Beekeeper", two)),
            ("and which life of the beekeeper", Bees("Beekeeper", one), Bees("Beekeeper", later)),
            ("until when they stay", Bees("Until", 90L), Bees("Until", 91L)),
            ("how long they were to", Bees("Lasts", 90L), Bees("Lasts", 91L)),
            ("when they sting", Bees("NextAt", 3L), Bees("NextAt", 4L)),
            ("what they have answered", Bees("Answered", 3L), Bees("Answered", 4L)),
            ("a gravedigger", _ => { }, With(u => u.Burial, ("Rule", rule))),
            ("when he digs again", With(u => u.Burial, ("Rule", rule), ("NextAt", 3L)), With(u => u.Burial, ("Rule", rule), ("NextAt", 4L))),
            ("when a grave was dug", Grave("SinceTick", 3L), Grave("SinceTick", 4L)),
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
