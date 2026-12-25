using System;
using System.Reflection;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>What the seventh five brought into the world is in its hash, and leaves a slot with the unit that had it.</summary>
public class SeventhFiveHashTests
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

    [Test]
    public void Each_of_it_changes_the_hash()
    {
        UnitId one = new UnitId(3, 1), two = new UnitId(4, 1), later = new UnitId(3, 2);
        Action<Unit> Chain(string property, object value) => With(u => u.Chain, ("Keeper", one), (property, value));
        Action<Unit> Debt(string property, object value) => With(u => u.Debt, ("Owed", 30f), ("Lender", one), (property, value));
        Action<Unit> Itself(string property, object value) => With(u => u, (property, value));
        var pairs = new (string What, Action<Unit> A, Action<Unit> B)[]
        {
            ("a chain", _ => { }, Chain("Length", 0f)),
            ("whose", Chain("Keeper", one), Chain("Keeper", two)),
            ("and which life of his", Chain("Keeper", one), Chain("Keeper", later)),
            ("how long it is", Chain("Length", 4f), Chain("Length", 5f)),
            ("how much more it takes", Chain("Slack", 3f), Chain("Slack", 4f)),
            ("until when", Chain("Until", 3L), Chain("Until", 4L)),
            ("the next jerk", Chain("NextAt", 3L), Chain("NextAt", 4L)),
            ("how often", Chain("EveryTicks", 3L), Chain("EveryTicks", 4L)),
            ("how hard", Chain("Rank", 1), Chain("Rank", 2)),
            ("a pelt", _ => { }, With(u => u.Pelts, ("Carried", Pelt.Wolf))),
            ("which", With(u => u.Pelts, ("Carried", Pelt.Raven)), With(u => u.Pelts, ("Carried", Pelt.Wolf))),
            ("who can wear one", _ => { }, With(u => u.Pelts, ("Rule", new PeltRule(Array.Empty<global::HollowCrown.Sim.Abilities.AbilityDefinition>())))),
            ("a debt", _ => { }, Debt("Owed", 30f)),
            ("how much", Debt("Owed", 30f), Debt("Owed", 31f)),
            ("to whom", Debt("Lender", one), Debt("Lender", two)),
            ("and which life of theirs", Debt("Lender", one), Debt("Lender", later)),
            ("when it lapses", Debt("LapsesAt", 3L), Debt("LapsesAt", 4L)),
            ("when it grows", Debt("InterestAt", 3L), Debt("InterestAt", 4L)),
            ("who lends", _ => { }, Itself("Usury", new Usury(0.2f, 0.1f, 180, 80f, 15f))),
            ("what is out", _ => { }, Itself("LentOut", 12f)),
            ("which way they lean", _ => { }, Itself("LeansRight", true)),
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
        With(u => u.Chain, ("Keeper", new UnitId(3, 1)))(unit);
        With(u => u.Debt, ("Owed", 30f))(unit);
        With(u => u.Pelts, ("Carried", Pelt.Boar), ("Rule", new PeltRule(Array.Empty<global::HollowCrown.Sim.Abilities.AbilityDefinition>())))(unit);
        With(u => u, ("Usury", new Usury(0.2f, 0.1f, 180, 80f, 15f)), ("LentOut", 5f), ("LeansRight", true))(unit);
        world.Units.Despawn(unit.Id);
        Unit next = world.Units.Spawn(TeamId.Team2, new Vec2(20, 20), 0.5f);
        Assert.That((next.Id.Index, next.Chain.IsOn, next.Debt.IsOwed, next.Pelts.Carried, next.Pelts.Rule == null, next.Usury.IsAny, next.LentOut, next.LeansRight),
            Is.EqualTo((unit.Id.Index, false, false, Pelt.Homespun, true, false, 0f, false)));
    }
}
