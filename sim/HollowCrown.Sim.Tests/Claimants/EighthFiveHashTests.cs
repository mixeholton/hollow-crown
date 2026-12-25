using System;
using System.Reflection;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>What the eighth five brought into the world is in its hash, and leaves a slot with the unit that had it.</summary>
public class EighthFiveHashTests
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
        var rule = new Rolling(10f, 0.05f, 0.01f);
        TaperEffect calm = Candle(false, 0.1f), steady = Candle(true, 0.1f), quick = Candle(false, 0.2f);
        Action<Unit> Roll(string property, object value) => With(u => u.Roll, ("Rule", rule), (property, value));
        Action<Unit> Taper(string property, object value) => With(u => u.Taper, ("Effect", calm), ("Chandler", one), ("Until", 90L), (property, value));
        Action<Unit> Itself(string property, object value) => With(u => u, (property, value));
        var pairs = new (string What, Action<Unit> A, Action<Unit> B)[]
        {
            ("who rolls", _ => { }, Roll("Metres", 0f)),
            ("how far", Roll("Metres", 3f), Roll("Metres", 4f)),
            ("which way", Roll("Heading", new Vec2(1f, 0f)), Roll("Heading", new Vec2(1f, 1f))),
            ("or that", Roll("Heading", new Vec2(1f, 0f)), Roll("Heading", new Vec2(0f, 0f))),
            ("from where", Roll("LastAt", new Vec2(1f, 0f)), Roll("LastAt", new Vec2(1f, 1f))),
            ("and there", Roll("LastAt", new Vec2(1f, 0f)), Roll("LastAt", new Vec2(0f, 0f))),
            ("since when he stands", Roll("LastMovedAt", 3L), Roll("LastMovedAt", 4L)),
            ("the grease", Roll("GreasedUntil", 3L), Roll("GreasedUntil", 4L)),
            ("the great wheel", Roll("KeepsUntil", 3L), Roll("KeepsUntil", 4L)),
            ("who drives", _ => { }, Itself("Backs", 0.3f)),
            ("who sets wire", _ => { }, Itself("Snares", new Snaring(ClaimantCatalogueTests.Abilities().Get("nell.caught"), 0.25f))),
            ("a candle", _ => { }, Taper("Burnt", 0)),
            ("whose", Taper("Chandler", one), Taper("Chandler", two)),
            ("and which life of hers", Taper("Chandler", one), Taper("Chandler", later)),
            ("what it mends", Taper("Amount", 3f), Taper("Amount", 4f)),
            ("since when", Taper("LitAt", 3L), Taper("LitAt", 4L)),
            ("until when", Taper("Until", 90L), Taper("Until", 91L)),
            ("how often it has", Taper("Burnt", 1), Taper("Burnt", 2)),
            ("whether wind puts it out", Taper("Effect", calm), Taper("Effect", steady)),
            ("how much more it mends", Taper("Effect", calm), Taper("Effect", quick)),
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
        With(u => u.Roll, ("Rule", new Rolling(10f, 0.05f, 0.01f)), ("Metres", 5f), ("GreasedUntil", 9L), ("KeepsUntil", 9L), ("LastAt", new Vec2(1f, 1f)))(unit);
        With(u => u.Taper, ("Effect", Candle(false, 0.1f)), ("Until", 90L), ("Burnt", 2))(unit);
        With(u => u, ("Backs", 0.3f), ("Snares", new Snaring(ClaimantCatalogueTests.Abilities().Get("nell.caught"), 0.25f)))(unit);
        world.Units.Despawn(unit.Id);
        Unit next = world.Units.Spawn(TeamId.Team2, new Vec2(20, 20), 0.5f);
        Assert.That((next.Id.Index, next.Roll.Rule.IsAny, next.Roll.Metres, next.Roll.GreasedUntil + next.Roll.KeepsUntil, next.Roll.LastAt, next.Taper.IsLit, next.Taper.Until, next.Backs, next.Snares == null),
            Is.EqualTo((unit.Id.Index, false, 0f, 0L, Vec2.Zero, false, 0L, 0f, true)));
    }

    private static TaperEffect Candle(bool windproof, float grow)
    {
        var effect = new TaperEffect();
        typeof(TaperEffect).GetProperty("Windproof")!.SetValue(effect, windproof);
        typeof(TaperEffect).GetProperty("Grow")!.SetValue(effect, grow);
        return effect;
    }
}
